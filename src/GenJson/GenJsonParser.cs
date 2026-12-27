using System;
using System.Buffers;
using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace GenJson
{
    public static class GenJsonParser
    {
        private static ReadOnlySpan<byte> NullBytes => new byte[] { (byte)'n', (byte)'u', (byte)'l', (byte)'l' };
        private static ReadOnlySpan<byte> TrueBytes => new byte[] { (byte)'t', (byte)'r', (byte)'u', (byte)'e' };
        private static ReadOnlySpan<byte> FalseBytes => new byte[] { (byte)'f', (byte)'a', (byte)'l', (byte)'s', (byte)'e' };


        public static bool TryExpect(ReadOnlySpan<char> json, ref int index, char expected)
        {
            if (index >= json.Length || json[index] != expected) return false;
            index++;
            return true;
        }

        public static bool TryParseStringSpan(ReadOnlySpan<char> json, ref int index, out ReadOnlySpan<char> result, out bool escaped)
        {
            result = default;
            escaped = false;
            if (!TryExpect(json, ref index, '"')) return false;

            var start = index;
            while (index < json.Length)
            {
                var c = json[index++];
                if (c == '"')
                {
                    result = json.Slice(start, index - start - 1);
                    return true;
                }

                if (c == '\\')
                {
                    escaped = true;
                    if (index >= json.Length) return false;
                    c = json[index++];
                    if (!IsValidJsonEscape(c)) return false;
                    if (c == 'u')
                    {
                        if (index + 4 > json.Length) return false;
                        if (!IsHexDigit(json[index]) ||
                            !IsHexDigit(json[index + 1]) ||
                            !IsHexDigit(json[index + 2]) ||
                            !IsHexDigit(json[index + 3]))
                        {
                            return false;
                        }
                        index += 4;
                    }
                }
                else if (c < ' ')
                {
                    return false;
                }
            }

            return false;
        }

        public static bool TryParseString(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out string? result)
        {
            result = null;
            if (!TryExpect(json, ref index, '"')) return false;

            var start = index;
            var escaped = false;
            while (index < json.Length)
            {
                var c = json[index++];
                if (c == '"')
                {
                    if (!escaped)
                    {
                        result = new string(json.Slice(start, index - start - 1));
                        return true;
                    }

                    var content = json.Slice(start, index - start - 1);
                    result = UnescapeString(content);
                    return true;
                }

                if (c == '\\')
                {
                    escaped = true;
                    if (index >= json.Length) return false;
                    c = json[index++];
                    if (!IsValidJsonEscape(c)) return false;
                    if (c == 'u')
                    {
                        if (index + 4 > json.Length) return false;
                        if (!IsHexDigit(json[index]) ||
                            !IsHexDigit(json[index + 1]) ||
                            !IsHexDigit(json[index + 2]) ||
                            !IsHexDigit(json[index + 3]))
                        {
                            return false;
                        }
                        index += 4;
                    }
                }
                else if (c < ' ')
                {
                    return false;
                }
            }

            return false;
        }



        private static char ParseHexFour(ReadOnlySpan<char> span)
        {
            var val = 0;
            for (var i = 0; i < 4; i++)
            {
                var h = span[i];
                val <<= 4;
                if (h >= '0' && h <= '9') val |= h - '0';
                else if (h >= 'a' && h <= 'f') val |= h - 'a' + 10;
                else if (h >= 'A' && h <= 'F') val |= h - 'A' + 10;
            }
            return (char)val;
        }

        private static char ParseHexFour(ReadOnlySpan<byte> span)
        {
            var val = 0;
            for (var i = 0; i < 4; i++)
            {
                var h = span[i];
                val <<= 4;
                if (h >= '0' && h <= '9') val |= h - '0';
                else if (h >= 'a' && h <= 'f') val |= h - 'a' + 10;
                else if (h >= 'A' && h <= 'F') val |= h - 'A' + 10;
            }
            return (char)val;
        }

        public static string UnescapeString(ReadOnlySpan<char> input)
        {
            var maxLen = input.Length;
            if (maxLen <= 128)
            {
                Span<char> buffer = stackalloc char[maxLen];
                var written = UnescapeInto(input, buffer);
                return new string(buffer.Slice(0, written));
            }

            var rented = ArrayPool<char>.Shared.Rent(maxLen);
            try
            {
                var written = UnescapeInto(input, rented);
                return new string(rented, 0, written);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        private static int UnescapeInto(ReadOnlySpan<char> input, Span<char> output)
        {
            var readIdx = 0;
            var writeIdx = 0;
            while (readIdx < input.Length)
            {
                var c = input[readIdx++];
                if (c == '\\')
                {
                    c = input[readIdx++];
                    switch (c)
                    {
                        case '"': output[writeIdx++] = '"'; break;
                        case '\\': output[writeIdx++] = '\\'; break;
                        case '/': output[writeIdx++] = '/'; break;
                        case 'b': output[writeIdx++] = '\b'; break;
                        case 'f': output[writeIdx++] = '\f'; break;
                        case 'n': output[writeIdx++] = '\n'; break;
                        case 'r': output[writeIdx++] = '\r'; break;
                        case 't': output[writeIdx++] = '\t'; break;
                        case 'u':
                            var hexSequence = input.Slice(readIdx, 4);
                            readIdx += 4;
                            output[writeIdx++] = ParseHexFour(hexSequence);
                            break;
                        default: output[writeIdx++] = c; break;
                    }
                }
                else
                {
                    output[writeIdx++] = c;
                }
            }

            return writeIdx;
        }

        public static string UnescapeStringUtf8(ReadOnlySpan<byte> input)
        {
            var maxLen = input.Length;
            if (maxLen <= 128)
            {
                Span<char> buffer = stackalloc char[maxLen];
                var written = UnescapeUtf8Into(input, buffer);
                return new string(buffer.Slice(0, written));
            }

            var rented = ArrayPool<char>.Shared.Rent(maxLen);
            try
            {
                var written = UnescapeUtf8Into(input, rented);
                return new string(rented, 0, written);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        private static int UnescapeUtf8Into(ReadOnlySpan<byte> input, Span<char> output)
        {
            int written = 0;
            int readIdx = 0;
            while (readIdx < input.Length)
            {
                var chunkStart = readIdx;
                while (readIdx < input.Length && input[readIdx] != (byte)'\\')
                {
                    readIdx++;
                }

                if (readIdx > chunkStart)
                {
                    written += Encoding.UTF8.GetChars(input.Slice(chunkStart, readIdx - chunkStart), output.Slice(written));
                }

                if (readIdx >= input.Length)
                {
                    break;
                }

                readIdx++;
                var c = (char)input[readIdx++];
                switch (c)
                {
                    case '"': output[written++] = '"'; break;
                    case '\\': output[written++] = '\\'; break;
                    case '/': output[written++] = '/'; break;
                    case 'b': output[written++] = '\b'; break;
                    case 'f': output[written++] = '\f'; break;
                    case 'n': output[written++] = '\n'; break;
                    case 'r': output[written++] = '\r'; break;
                    case 't': output[written++] = '\t'; break;
                    case 'u':
                        var hexSequence = input.Slice(readIdx, 4);
                        readIdx += 4;
                        output[written++] = ParseHexFour(hexSequence);
                        break;
                    default: output[written++] = c; break;
                }
            }
            return written;
        }


        public static bool TrySkipString(ReadOnlySpan<char> json, ref int index)
        {
            if (!TryExpect(json, ref index, '"')) return false;

            while (index < json.Length)
            {
                var slice = json.Slice(index);
                var offset = slice.IndexOfAny('"', '\\');
                if (offset < 0) return false;

                index += offset;
                var c = json[index++];
                if (c == '"') return true;
                if (c == '\\')
                {
                    if (index >= json.Length) return false;
                    index++;
                }
            }

            return false;
        }

        public static bool MatchesKey(ReadOnlySpan<char> json, ref int index, string expected)
        {
            var originalIndex = index;

            if (index >= json.Length || json[index] != '"')
            {
                index = originalIndex;
                return false;
            }

            // Fast path: Exact match, no escapes
            int requiredLength = expected.Length + 2; // +2 for quotes
            if (json.Length - index >= requiredLength)
            {
                var slice = json.Slice(index + 1, expected.Length);
                if (slice.SequenceEqual(expected.AsSpan()) && json[index + expected.Length + 1] == '"')
                {
                    index += requiredLength;
                    return true;
                }
            }

            index++; // '"'

            var expectedIndex = 0;
            while (index < json.Length)
            {
                var c = json[index++];
                if (c == '"')
                {
                    if (expectedIndex == expected.Length) return true;
                    index = originalIndex;
                    return false;
                }

                if (c == '\\')
                {
                    if (index >= json.Length) { index = originalIndex; return false; }
                    c = json[index++];
                    char unescaped;
                    switch (c)
                    {
                        case '"': unescaped = '"'; break;
                        case '\\': unescaped = '\\'; break;
                        case '/': unescaped = '/'; break;
                        case 'b': unescaped = '\b'; break;
                        case 'f': unescaped = '\f'; break;
                        case 'n': unescaped = '\n'; break;
                        case 'r': unescaped = '\r'; break;
                        case 't': unescaped = '\t'; break;
                        case 'u':
                            if (index + 4 > json.Length)
                            {
                                index = originalIndex;
                                return false;
                            }
                            if (!IsHexDigit(json[index]) ||
                                !IsHexDigit(json[index + 1]) ||
                                !IsHexDigit(json[index + 2]) ||
                                !IsHexDigit(json[index + 3]))
                            {
                                index = originalIndex;
                                return false;
                            }
                            unescaped = ParseHexFour(json.Slice(index, 4));
                            index += 4;
                            break;
                        default:
                            index = originalIndex;
                            return false;
                    }

                    if (expectedIndex >= expected.Length || expected[expectedIndex++] != unescaped)
                    {
                        index = originalIndex;
                        return false;
                    }
                }
                else
                {
                    if (expectedIndex >= expected.Length || expected[expectedIndex++] != c)
                    {
                        index = originalIndex;
                        return false;
                    }
                }
            }

            index = originalIndex;
            return false;
        }

        public static bool TryParseBoolean(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out bool? result)
        {
            if (json.Length - index >= 4 && json.Slice(index, 4).SequenceEqual("true".AsSpan()))
            {
                var nextIndex = index + 4;
                if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                {
                    index += 4;
                    result = true;
                    return true;
                }
            }

            if (json.Length - index >= 5 && json.Slice(index, 5).SequenceEqual("false".AsSpan()))
            {
                var nextIndex = index + 5;
                if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                {
                    index += 5;
                    result = false;
                    return true;
                }
            }

            result = null;
            return false;
        }

        public static bool TryParseBoolean(ReadOnlySpan<char> json, ref int index, out bool result)
        {
            if (json.Length - index >= 4 && json.Slice(index, 4).SequenceEqual("true".AsSpan()))
            {
                var nextIndex = index + 4;
                if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                {
                    index += 4;
                    result = true;
                    return true;
                }
            }

            if (json.Length - index >= 5 && json.Slice(index, 5).SequenceEqual("false".AsSpan()))
            {
                var nextIndex = index + 5;
                if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                {
                    index += 5;
                    result = false;
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseChar(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out char? result)
        {
            if (TryParseChar(json, ref index, out char value))
            {
                result = value;
                return true;
            }

            result = null;
            return false;
        }

        public static bool TryParseChar(ReadOnlySpan<char> json, ref int index, out char result)
        {
            var originalIndex = index;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (!escaped)
                {
                    if (span.Length == 1)
                    {
                        result = span[0];
                        return true;
                    }
                }
                else if (span.Length == 2 && span[0] == '\\')
                {
                    if (TryUnescapeSingleChar(span[1], out result))
                    {
                        return true;
                    }
                }
                else if (span.Length == 6 && span[0] == '\\' && span[1] == 'u')
                {
                    result = ParseHexFour(span.Slice(2, 4));
                    return true;
                }
            }

            index = originalIndex;
            result = default;
            return false;
        }

        public static bool TryParseInt(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out int? result)
        {
            if (TryParseInt(json, ref index, out int val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseInt(ReadOnlySpan<char> json, ref int index, out int result)
        {
            var start = index;
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (int.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == '-') curr++;
                while (curr < json.Length && (char.IsDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (int.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseUInt(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out uint? result)
        {
            if (TryParseUInt(json, ref index, out uint val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseUInt(ReadOnlySpan<char> json, ref int index, out uint result)
        {
            var start = index;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (uint.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (char.IsDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (uint.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseShort(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out short? result)
        {
            if (TryParseShort(json, ref index, out short val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseShort(ReadOnlySpan<char> json, ref int index, out short result)
        {
            var start = index;
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (short.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == '-') curr++;
                while (curr < json.Length && (char.IsDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (short.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseUShort(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out ushort? result)
        {
            if (TryParseUShort(json, ref index, out ushort val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseUShort(ReadOnlySpan<char> json, ref int index, out ushort result)
        {
            var start = index;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (ushort.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (char.IsDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (ushort.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseByte(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out byte? result)
        {
            if (TryParseByte(json, ref index, out byte val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseByte(ReadOnlySpan<char> json, ref int index, out byte result)
        {
            var start = index;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (byte.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (char.IsDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (byte.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseSByte(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out sbyte? result)
        {
            if (TryParseSByte(json, ref index, out sbyte val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseSByte(ReadOnlySpan<char> json, ref int index, out sbyte result)
        {
            var start = index;
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (sbyte.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == '-') curr++;
                while (curr < json.Length && (IsAsciiDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (sbyte.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseLong(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out long? result)
        {
            if (TryParseLong(json, ref index, out long val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseLong(ReadOnlySpan<char> json, ref int index, out long result)
        {
            var start = index;
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (long.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == '-') curr++;
                while (curr < json.Length && (IsAsciiDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (long.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseULong(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out ulong? result)
        {
            if (TryParseULong(json, ref index, out ulong val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseULong(ReadOnlySpan<char> json, ref int index, out ulong result)
        {
            var start = index;
            while (index < json.Length && (IsAsciiDigit(json[index]))) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (ulong.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (IsAsciiDigit(json[curr]))) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (ulong.TryParse(sliceFallback, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseDouble(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out double? result)
        {
            if (TryParseDouble(json, ref index, out double val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDouble(ReadOnlySpan<char> json, ref int index, out double result)
        {
            var start = index;
            if (index < json.Length && json[index] == '+')
            {
                result = default;
                return false;
            }
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]) || json[index] == '.' || json[index] == 'e' || json[index] == 'E' || json[index] == '+' || json[index] == '-')) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (double.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && (json[curr] == '-' || json[curr] == '+')) curr++;
                bool isNamed = false;
                if (curr < json.Length && (json[curr] == 'I' || json[curr] == 'N'))
                {
                    isNamed = true;
                    while (curr < json.Length && ((json[curr] >= 'a' && json[curr] <= 'z') || (json[curr] >= 'A' && json[curr] <= 'Z'))) curr++;
                }
                else
                {
                    while (curr < json.Length && (IsAsciiDigit(json[curr]) || json[curr] == '.' || json[curr] == 'e' || json[curr] == 'E' || json[curr] == '+' || json[curr] == '-')) curr++;
                }

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (isNamed)
                    {
                        if (sliceFallback.SequenceEqual("NaN".AsSpan())) { result = double.NaN; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual("Infinity".AsSpan()) || sliceFallback.SequenceEqual("+Infinity".AsSpan())) { result = double.PositiveInfinity; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual("-Infinity".AsSpan())) { result = double.NegativeInfinity; index = curr + 1; return true; }
                    }
                    else
                    {
                        if (double.TryParse(sliceFallback, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
                        {
                            index = curr + 1;
                            return true;
                        }
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseFloat(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out float? result)
        {
            if (TryParseFloat(json, ref index, out float val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseFloat(ReadOnlySpan<char> json, ref int index, out float result)
        {
            var start = index;
            if (index < json.Length && json[index] == '+')
            {
                result = default;
                return false;
            }
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]) || json[index] == '.' || json[index] == 'e' || json[index] == 'E' || json[index] == '+' || json[index] == '-')) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (float.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && (json[curr] == '-' || json[curr] == '+')) curr++;
                bool isNamed = false;
                if (curr < json.Length && (json[curr] == 'I' || json[curr] == 'N'))
                {
                    isNamed = true;
                    while (curr < json.Length && ((json[curr] >= 'a' && json[curr] <= 'z') || (json[curr] >= 'A' && json[curr] <= 'Z'))) curr++;
                }
                else
                {
                    while (curr < json.Length && (IsAsciiDigit(json[curr]) || json[curr] == '.' || json[curr] == 'e' || json[curr] == 'E' || json[curr] == '+' || json[curr] == '-')) curr++;
                }

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (isNamed)
                    {
                        if (sliceFallback.SequenceEqual("NaN".AsSpan())) { result = float.NaN; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual("Infinity".AsSpan()) || sliceFallback.SequenceEqual("+Infinity".AsSpan())) { result = float.PositiveInfinity; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual("-Infinity".AsSpan())) { result = float.NegativeInfinity; index = curr + 1; return true; }
                    }
                    else
                    {
                        if (float.TryParse(sliceFallback, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
                        {
                            index = curr + 1;
                            return true;
                        }
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseDecimal(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out decimal? result)
        {
            if (TryParseDecimal(json, ref index, out decimal val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDecimal(ReadOnlySpan<char> json, ref int index, out decimal result)
        {
            var start = index;
            if (index < json.Length && json[index] == '-') index++;
            while (index < json.Length && (IsAsciiDigit(json[index]) || json[index] == '.' || json[index] == 'e' || json[index] == 'E' || json[index] == '+' || json[index] == '-')) index++;
            if (index > start)
            {
                var slice = json.Slice(start, index - start);
                if (decimal.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return true;
            }
            index = start;

            if (index < json.Length && json[index] == '"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == '-') curr++;
                while (curr < json.Length && (IsAsciiDigit(json[curr]) || json[curr] == '.' || json[curr] == 'e' || json[curr] == 'E' || json[curr] == '+' || json[curr] == '-')) curr++;

                if (curr < json.Length && json[curr] == '"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (decimal.TryParse(sliceFallback, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseNull(ReadOnlySpan<char> json, ref int index)
        {
            if (json.Length - index >= 4 && json.Slice(index, 4).SequenceEqual("null".AsSpan()))
            {
                var nextIndex = index + 4;
                if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                {
                    index = nextIndex;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParseGuid(ReadOnlySpan<char> json, ref int index, out Guid result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (escaped ? TryParseGuidSlow(span, out result) : Guid.TryParse(span, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseGuidSlow(ReadOnlySpan<char> span, out Guid result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = UnescapeInto(span, buffer);
                return Guid.TryParse(buffer.Slice(0, written), out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = UnescapeInto(span, rented);
                return Guid.TryParse(rented.AsSpan(0, written), out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseDateTime(ReadOnlySpan<char> json, ref int index, out DateTime result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (escaped ? TryParseDateTimeSlow(span, out result) : DateTime.TryParse(span, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseDateTimeSlow(ReadOnlySpan<char> span, out DateTime result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = UnescapeInto(span, buffer);
                return DateTime.TryParse(buffer.Slice(0, written), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = UnescapeInto(span, rented);
                return DateTime.TryParse(rented.AsSpan(0, written), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseDateTimeOffset(ReadOnlySpan<char> json, ref int index, out DateTimeOffset result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (escaped ? TryParseDateTimeOffsetSlow(span, out result) : DateTimeOffset.TryParse(span, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseDateTimeOffsetSlow(ReadOnlySpan<char> span, out DateTimeOffset result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = UnescapeInto(span, buffer);
                return DateTimeOffset.TryParse(buffer.Slice(0, written), CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = UnescapeInto(span, rented);
                return DateTimeOffset.TryParse(rented.AsSpan(0, written), CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseTimeSpan(ReadOnlySpan<char> json, ref int index, out TimeSpan result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (escaped ? TryParseTimeSpanSlow(span, out result) : TimeSpan.TryParse(span, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseTimeSpanSlow(ReadOnlySpan<char> span, out TimeSpan result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = UnescapeInto(span, buffer);
                return TimeSpan.TryParse(buffer.Slice(0, written), out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = UnescapeInto(span, rented);
                return TimeSpan.TryParse(rented.AsSpan(0, written), out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseVersion(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out Version? result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (escaped ? TryParseVersionSlow(span, out result) : Version.TryParse(span, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseVersionSlow(ReadOnlySpan<char> span, [NotNullWhen(true)] out Version? result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = UnescapeInto(span, buffer);
                return Version.TryParse(buffer.Slice(0, written), out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = UnescapeInto(span, rented);
                return Version.TryParse(rented.AsSpan(0, written), out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseUri(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out Uri? result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                string s = escaped ? UnescapeString(span) : new string(span);
                if (Uri.TryCreate(s, UriKind.RelativeOrAbsolute, out result)) return true;
            }
            index = originalIndex;
            return false;
        }

        public static bool TryParseGuid(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out Guid? result)
        {
            if (TryParseGuid(json, ref index, out Guid val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDateTime(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out DateTime? result)
        {
            if (TryParseDateTime(json, ref index, out DateTime val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDateTimeOffset(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out DateTimeOffset? result)
        {
            if (TryParseDateTimeOffset(json, ref index, out DateTimeOffset val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseTimeSpan(ReadOnlySpan<char> json, ref int index, [NotNullWhen(true)] out TimeSpan? result)
        {
            if (TryParseTimeSpan(json, ref index, out TimeSpan val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TrySkipValue(ReadOnlySpan<char> json, ref int index)
        {
            if (index >= json.Length) return false;
            var c = json[index];
            if (c == '"') // string
                return TrySkipString(json, ref index);

            if (c == '{') //object
            {
                index++;
                while (index < json.Length)
                {
                    if (json[index] == '}')
                    {
                        index++;
                        return true;
                    }

                    if (!TrySkipValue(json, ref index)) return false;

                    if (index >= json.Length) return false;
                    if (json[index] == ':') index++;
                    if (!TrySkipValue(json, ref index)) return false;

                    if (index >= json.Length) return false;
                    if (json[index] == ',') index++;
                }
            }
            else if (c == '[') //collection
            {
                index++;
                while (index < json.Length)
                {
                    if (json[index] == ']')
                    {
                        index++;
                        return true;
                    }

                    if (!TrySkipValue(json, ref index)) return false;

                    if (index >= json.Length) return false;
                    if (json[index] == ',') index++;
                }
            }
            else if (IsAsciiDigit(c) || c == '-')
            {
                var slice = json.Slice(index);
                var offset = slice.IndexOfAny(',', '}', ']');
                if (offset >= 0)
                {
                    index += offset;
                }
                else
                {
                    index = json.Length;
                }
                return true;
            }
            else if (c == 't') //true
            {
                if (json.Length - index >= 4 && json.Slice(index, 4).SequenceEqual("true".AsSpan()))
                {
                    var nextIndex = index + 4;
                    if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                    {
                        index = nextIndex;
                        return true;
                    }
                }
                return false;
            }
            else if (c == 'f') //false
            {
                if (json.Length - index >= 5 && json.Slice(index, 5).SequenceEqual("false".AsSpan()))
                {
                    var nextIndex = index + 5;
                    if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                    {
                        index = nextIndex;
                        return true;
                    }
                }
                return false;
            }
            else if (c == 'n') //null
            {
                return TryParseNull(json, ref index);
            }
            else
            {
                return false;
            }

            return false;
        }

        public static int CountListItems(ReadOnlySpan<char> json, int index)
        {
            if (index >= json.Length || json[index] == ']') return 0;

            var count = 0;
            while (index < json.Length)
            {
                count++;
                TrySkipValue(json, ref index);

                if (index >= json.Length) return count;
                if (json[index] == ']') return count;
                if (json[index] == ',') index++;
                else return count;
            }

            return count;
        }

        public static int CountDictionaryItems(ReadOnlySpan<char> json, int index)
        {
            if (index >= json.Length || json[index] == '}') return 0;

            var count = 0;
            while (index < json.Length)
            {
                count++;
                if (!TrySkipString(json, ref index)) return count; // Skip Key

                if (index >= json.Length || json[index] != ':') return count;
                index++; // Skip colon
                if (!TrySkipValue(json, ref index)) return count; // Skip Value


                if (index >= json.Length) return count;
                if (json[index] == '}') return count;
                if (json[index] == ',') index++;
                else return count;
            }

            return count;
        }

        public static bool TryFindProperty(ReadOnlySpan<char> json, int startIndex, string propertyName,
            out int valueIndex)
        {
            valueIndex = -1;
            var index = startIndex;

            if (index >= json.Length || json[index] != '{') return false;
            index++;

            while (index < json.Length)
            {
                if (index >= json.Length || json[index] == '}') return false;

                if (MatchesKey(json, ref index, propertyName))
                {
                    if (index >= json.Length || json[index] != ':') return false;
                    index++;

                    valueIndex = index;
                    return true;
                }

                // Skip key
                if (!TrySkipString(json, ref index)) return false;

                if (index >= json.Length || json[index] != ':') return false;
                index++;

                if (!TrySkipValue(json, ref index)) return false;


                if (index >= json.Length) return false;
                if (json[index] == '}') return false;
                if (json[index] == ',') index++;
            }

            return false;
        }

        public static bool TryExpect(ReadOnlySpan<byte> json, ref int index, byte expected)
        {
            if (index >= json.Length || json[index] != expected) return false;
            index++;
            return true;
        }

        public static bool TryParseStringSpan(ReadOnlySpan<byte> json, ref int index, out ReadOnlySpan<byte> result, out bool escaped)
        {
            result = default;
            escaped = false;
            if (!TryExpect(json, ref index, (byte)'"')) return false;

            var start = index;
            while (index < json.Length)
            {
                var c = json[index++];
                if (c == '"')
                {
                    result = json.Slice(start, index - start - 1);
                    return true;
                }

                if (c == '\\')
                {
                    escaped = true;
                    if (index >= json.Length) return false;
                    c = json[index++];
                    if (!IsValidJsonEscape(c)) return false;
                    if (c == (byte)'u')
                    {
                        if (index + 4 > json.Length) return false;
                        if (!IsHexDigit(json[index]) ||
                            !IsHexDigit(json[index + 1]) ||
                            !IsHexDigit(json[index + 2]) ||
                            !IsHexDigit(json[index + 3]))
                        {
                            return false;
                        }
                        index += 4;
                    }
                }
                else if (c < 0x20)
                {
                    return false;
                }
            }

            return false;
        }

        public static bool TryParseString(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out string? result)
        {
            result = null;
            if (!TryExpect(json, ref index, (byte)'"')) return false;

            var start = index;
            var escaped = false;
            while (index < json.Length)
            {
                var c = json[index++];
                if (c == '"')
                {
                    if (!escaped)
                    {
                        result = Encoding.UTF8.GetString(json.Slice(start, index - start - 1));
                        return true;
                    }

                    result = UnescapeStringUtf8(json.Slice(start, index - start - 1));
                    return true;
                }

                if (c == '\\')
                {
                    escaped = true;
                    if (index >= json.Length) return false;
                    c = json[index++];
                    if (!IsValidJsonEscape(c)) return false;
                    if (c == (byte)'u')
                    {
                        if (index + 4 > json.Length) return false;
                        if (!IsHexDigit(json[index]) ||
                            !IsHexDigit(json[index + 1]) ||
                            !IsHexDigit(json[index + 2]) ||
                            !IsHexDigit(json[index + 3]))
                        {
                            return false;
                        }
                        index += 4;
                    }
                }
                else if (c < 0x20)
                {
                    return false;
                }
            }

            return false;
        }

        public static bool MatchesKey(ReadOnlySpan<byte> json, ref int index, string expected)
        {
            var originalIndex = index;

            if (index >= json.Length || json[index] != '"')
            {
                index = originalIndex;
                return false;
            }

            // Fast path: ASCII match, no escapes
            int requiredLength = expected.Length + 2; // +2 for quotes
            if (json.Length - index >= requiredLength)
            {
                bool fastMatch = true;
                for (int i = 0; i < expected.Length; i++)
                {
                    char c = expected[i];
                    if (c > 127 || json[index + 1 + i] != (byte)c)
                    {
                        fastMatch = false;
                        break;
                    }
                }

                if (fastMatch && json[index + expected.Length + 1] == (byte)'"')
                {
                    index += requiredLength;
                    return true;
                }
            }

            index++;

            var expectedIndex = 0;
            while (index < json.Length)
            {
                var b = json[index++];
                if (b == '"')
                {
                    if (expectedIndex == expected.Length) return true;
                    index = originalIndex;
                    return false;
                }

                if (b == '\\')
                {
                    if (index >= json.Length)
                    {
                        index = originalIndex;
                        return false;
                    }

                    b = json[index++];

                    char unescaped;
                    switch ((char)b)
                    {
                        case '"': unescaped = '"'; break;
                        case '\\': unescaped = '\\'; break;
                        case '/': unescaped = '/'; break;
                        case 'b': unescaped = '\b'; break;
                        case 'f': unescaped = '\f'; break;
                        case 'n': unescaped = '\n'; break;
                        case 'r': unescaped = '\r'; break;
                        case 't': unescaped = '\t'; break;
                        case 'u':
                            // Hex
                            if (index + 4 > json.Length)
                            {
                                index = originalIndex;
                                return false;
                            }

                            var val = 0;
                            for (var i = 0; i < 4; i++)
                            {
                                var h = json[index + i];
                                val <<= 4;
                                if (h >= '0' && h <= '9')
                                {
                                    val |= h - '0';
                                }
                                else if (h >= 'a' && h <= 'f')
                                {
                                    val |= h - 'a' + 10;
                                }
                                else if (h >= 'A' && h <= 'F')
                                {
                                    val |= h - 'A' + 10;
                                }
                                else
                                {
                                    index = originalIndex;
                                    return false;
                                }
                            }

                            index += 4;
                            unescaped = (char)val;
                            break;
                        default:
                            index = originalIndex;
                            return false;
                    }

                    if (expectedIndex >= expected.Length || expected[expectedIndex++] != unescaped)
                    {
                        index = originalIndex;
                        return false;
                    }
                }
                else
                {
                    if (b < 128)
                    {
                        if (expectedIndex >= expected.Length || expected[expectedIndex++] != (char)b)
                        {
                            index = originalIndex;
                            return false;
                        }
                    }
                    else
                    {
                        // Decode one UTF-8 codepoint manually to match against the UTF-16 expected string
                        var codepoint = 0;
                        var extraBytes = 0;
                        if ((b & 0xE0) == 0xC0)
                        {
                            codepoint = b & 0x1F;
                            extraBytes = 1;
                        }
                        else if ((b & 0xF0) == 0xE0)
                        {
                            codepoint = b & 0x0F;
                            extraBytes = 2;
                        }
                        else if ((b & 0xF8) == 0xF0)
                        {
                            codepoint = b & 0x07;
                            extraBytes = 3;
                        }
                        else
                        {
                            index = originalIndex;
                            return false;
                        } // Invalid start byte

                        if (index + extraBytes > json.Length)
                        {
                            index = originalIndex;
                            return false;
                        }

                        for (var i = 0; i < extraBytes; i++)
                        {
                            var next = json[index++];
                            if ((next & 0xC0) != 0x80)
                            {
                                index = originalIndex;
                                return false;
                            }

                            codepoint = (codepoint << 6) | (next & 0x3F);
                        }

                        if (codepoint <= 0xFFFF)
                        {
                            if (expectedIndex >= expected.Length || expected[expectedIndex++] != (char)codepoint)
                            {
                                index = originalIndex;
                                return false;
                            }
                        }
                        else
                        {
                            codepoint -= 0x10000;
                            char highSurrogate = (char)((codepoint >> 10) + 0xD800);
                            char lowSurrogate = (char)((codepoint & 0x3FF) + 0xDC00);

                            if (expectedIndex >= expected.Length || expected[expectedIndex++] != highSurrogate)
                            {
                                index = originalIndex;
                                return false;
                            }
                            if (expectedIndex >= expected.Length || expected[expectedIndex++] != lowSurrogate)
                            {
                                index = originalIndex;
                                return false;
                            }
                        }
                    }
                }
            }

            index = originalIndex;
            return false;
        }

        public static bool MatchesKey(ReadOnlySpan<byte> json, ref int index, string expected, ReadOnlySpan<byte> expectedUtf8)
        {
            int requiredLength = expectedUtf8.Length + 2;
            if (json.Length - index >= requiredLength)
            {
                if (json[index] == (byte)'"' &&
                    json[index + expectedUtf8.Length + 1] == (byte)'"' &&
                    json.Slice(index + 1, expectedUtf8.Length).SequenceEqual(expectedUtf8))
                {
                    index += requiredLength;
                    return true;
                }
            }
            // Fall back to original slow implementation, which will handle escapes
            return MatchesKey(json, ref index, expected);
        }

        public static bool TryParseBoolean(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out bool? result)
        {
            if (json.Length - index >= 4)
            {
                var slice = json.Slice(index, 4);
                if (slice.SequenceEqual(TrueBytes))
                {
                    var next = index + 4;
                    if (next >= json.Length || IsDelimiter(json[next]))
                    {
                        index += 4;
                        result = true;
                        return true;
                    }
                }
            }

            if (json.Length - index >= 5)
            {
                var slice = json.Slice(index, 5);
                if (slice.SequenceEqual(FalseBytes))
                {
                    var next = index + 5;
                    if (next >= json.Length || IsDelimiter(json[next]))
                    {
                        index += 5;
                        result = false;
                        return true;
                    }
                }
            }

            result = null;
            return false;
        }

        public static bool TryParseBoolean(ReadOnlySpan<byte> json, ref int index, out bool result)
        {
            if (json.Length - index >= 4)
            {
                var slice = json.Slice(index, 4);
                if (slice.SequenceEqual(TrueBytes))
                {
                    var next = index + 4;
                    if (next >= json.Length || IsDelimiter(json[next]))
                    {
                        index += 4;
                        result = true;
                        return true;
                    }
                }
            }

            if (json.Length - index >= 5)
            {
                var slice = json.Slice(index, 5);
                if (slice.SequenceEqual(FalseBytes))
                {
                    var next = index + 5;
                    if (next >= json.Length || IsDelimiter(json[next]))
                    {
                        index += 5;
                        result = false;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseChar(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out char? result)
        {
            if (TryParseChar(json, ref index, out char value))
            {
                result = value;
                return true;
            }

            result = null;
            return false;
        }

        public static bool TryParseChar(ReadOnlySpan<byte> json, ref int index, out char result)
        {
            var originalIndex = index;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (!escaped)
                {
                    if (TryDecodeUtf8SingleBmpChar(span, out result))
                    {
                        return true;
                    }
                }
                else if (span.Length == 2 && span[0] == (byte)'\\')
                {
                    if (TryUnescapeSingleChar((char)span[1], out result))
                    {
                        return true;
                    }
                }
                else if (span.Length == 6 && span[0] == (byte)'\\' && span[1] == (byte)'u')
                {
                    result = ParseHexFour(span.Slice(2, 4));
                    return true;
                }
            }

            index = originalIndex;
            result = default;
            return false;
        }

        public static bool TryParseInt(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out int? result)
        {
            if (TryParseInt(json, ref index, out int val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseInt(ReadOnlySpan<byte> json, ref int index, out int result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == (byte)'-') curr++;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseUInt(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out uint? result)
        {
            if (TryParseUInt(json, ref index, out uint val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseUInt(ReadOnlySpan<byte> json, ref int index, out uint result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseShort(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out short? result)
        {
            if (TryParseShort(json, ref index, out short val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseShort(ReadOnlySpan<byte> json, ref int index, out short result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == (byte)'-') curr++;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseUShort(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out ushort? result)
        {
            if (TryParseUShort(json, ref index, out ushort val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseUShort(ReadOnlySpan<byte> json, ref int index, out ushort result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseByte(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out byte? result)
        {
            if (TryParseByte(json, ref index, out byte val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseByte(ReadOnlySpan<byte> json, ref int index, out byte result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseSByte(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out sbyte? result)
        {
            if (TryParseSByte(json, ref index, out sbyte val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseSByte(ReadOnlySpan<byte> json, ref int index, out sbyte result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == (byte)'-') curr++;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool TryParseLong(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out long? result)
        {
            if (TryParseLong(json, ref index, out long val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseLong(ReadOnlySpan<byte> json, ref int index, out long result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == (byte)'-') curr++;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool TryParseULong(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out ulong? result)
        {
            if (TryParseULong(json, ref index, out ulong val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseULong(ReadOnlySpan<byte> json, ref int index, out ulong result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                while (curr < json.Length && (json[curr] >= (byte)'0' && json[curr] <= (byte)'9')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool TryParseDouble(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out double? result)
        {
            if (TryParseDouble(json, ref index, out double val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDouble(ReadOnlySpan<byte> json, ref int index, out double result)
        {
            if (index < json.Length && json[index] == (byte)'+')
            {
                result = default;
                return false;
            }
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && (json[curr] == (byte)'-' || json[curr] == (byte)'+')) curr++;

                bool isNamed = false;
                if (curr < json.Length && (json[curr] == (byte)'I' || json[curr] == (byte)'N'))
                {
                    isNamed = true;
                    while (curr < json.Length && ((json[curr] >= (byte)'a' && json[curr] <= (byte)'z') || (json[curr] >= (byte)'A' && json[curr] <= (byte)'Z'))) curr++;
                }
                else
                {
                    while (curr < json.Length && ((json[curr] >= (byte)'0' && json[curr] <= (byte)'9') || json[curr] == (byte)'.' || json[curr] == (byte)'e' || json[curr] == (byte)'E' || json[curr] == (byte)'+' || json[curr] == (byte)'-')) curr++;
                }

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (isNamed)
                    {
                        ReadOnlySpan<byte> nanBytes = new byte[] { (byte)'N', (byte)'a', (byte)'N' };
                        ReadOnlySpan<byte> infinityBytes = new byte[] { (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };
                        ReadOnlySpan<byte> plusInfinityBytes = new byte[] { (byte)'+', (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };
                        ReadOnlySpan<byte> minusInfinityBytes = new byte[] { (byte)'-', (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };

                        if (sliceFallback.SequenceEqual(nanBytes)) { result = double.NaN; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(infinityBytes) || sliceFallback.SequenceEqual(plusInfinityBytes)) { result = double.PositiveInfinity; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(minusInfinityBytes)) { result = double.NegativeInfinity; index = curr + 1; return true; }
                    }
                    else
                    {
                        if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                        {
                            index = curr + 1;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static bool TryParseFloat(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out float? result)
        {
            if (TryParseFloat(json, ref index, out float val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseFloat(ReadOnlySpan<byte> json, ref int index, out float result)
        {
            if (index < json.Length && json[index] == (byte)'+')
            {
                result = default;
                return false;
            }
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && (json[curr] == (byte)'-' || json[curr] == (byte)'+')) curr++;

                bool isNamed = false;
                if (curr < json.Length && (json[curr] == (byte)'I' || json[curr] == (byte)'N'))
                {
                    isNamed = true;
                    while (curr < json.Length && ((json[curr] >= (byte)'a' && json[curr] <= (byte)'z') || (json[curr] >= (byte)'A' && json[curr] <= (byte)'Z'))) curr++;
                }
                else
                {
                    while (curr < json.Length && ((json[curr] >= (byte)'0' && json[curr] <= (byte)'9') || json[curr] == (byte)'.' || json[curr] == (byte)'e' || json[curr] == (byte)'E' || json[curr] == (byte)'+' || json[curr] == (byte)'-')) curr++;
                }

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (isNamed)
                    {
                        ReadOnlySpan<byte> nanBytes = new byte[] { (byte)'N', (byte)'a', (byte)'N' };
                        ReadOnlySpan<byte> infinityBytes = new byte[] { (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };
                        ReadOnlySpan<byte> plusInfinityBytes = new byte[] { (byte)'+', (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };
                        ReadOnlySpan<byte> minusInfinityBytes = new byte[] { (byte)'-', (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };

                        if (sliceFallback.SequenceEqual(nanBytes)) { result = float.NaN; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(infinityBytes) || sliceFallback.SequenceEqual(plusInfinityBytes)) { result = float.PositiveInfinity; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(minusInfinityBytes)) { result = float.NegativeInfinity; index = curr + 1; return true; }
                    }
                    else
                    {
                        if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                        {
                            index = curr + 1;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static bool TryParseDecimal(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out decimal? result)
        {
            if (TryParseDecimal(json, ref index, out decimal val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDecimal(ReadOnlySpan<byte> json, ref int index, out decimal result)
        {
            if (Utf8Parser.TryParse(json.Slice(index), out result, out var bytesConsumed))
            {
                index += bytesConsumed;
                return true;
            }

            if (index < json.Length && json[index] == (byte)'"')
            {
                var valueStart = index + 1;
                var curr = valueStart;
                if (curr < json.Length && json[curr] == (byte)'-') curr++;
                while (curr < json.Length && ((json[curr] >= (byte)'0' && json[curr] <= (byte)'9') || json[curr] == (byte)'.' || json[curr] == (byte)'e' || json[curr] == (byte)'E' || json[curr] == (byte)'+' || json[curr] == (byte)'-')) curr++;

                if (curr < json.Length && json[curr] == (byte)'"')
                {
                    var sliceFallback = json.Slice(valueStart, curr - valueStart);
                    if (Utf8Parser.TryParse(sliceFallback, out result, out int consumed) && consumed == sliceFallback.Length)
                    {
                        index = curr + 1;
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool TryParseNull(ReadOnlySpan<byte> json, ref int index)
        {
            if (json.Length - index >= 4 && json.Slice(index, 4).SequenceEqual(NullBytes))
            {
                var nextIndex = index + 4;
                if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                {
                    index = nextIndex;
                    return true;
                }
            }

            return false;
        }

        public static bool TryParseGuid(ReadOnlySpan<byte> json, ref int index, out Guid result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (!escaped && Utf8Parser.TryParse(span, out result, out var bytesConsumed) && bytesConsumed == span.Length)
                {
                    return true;
                }
                if (TryParseGuidSlow(span, escaped, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseGuidSlow(ReadOnlySpan<byte> span, bool escaped, out Guid result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = escaped ? UnescapeUtf8Into(span, buffer) : Encoding.UTF8.GetChars(span, buffer);
                return Guid.TryParse(buffer.Slice(0, written), out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = escaped ? UnescapeUtf8Into(span, rented) : Encoding.UTF8.GetChars(span, rented);
                return Guid.TryParse(rented.AsSpan(0, written), out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseDateTime(ReadOnlySpan<byte> json, ref int index, out DateTime result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (!escaped && Utf8Parser.TryParse(span, out result, out var bytesConsumed, 'O') && bytesConsumed == span.Length)
                {
                    return true;
                }
                if (TryParseDateTimeSlow(span, escaped, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseDateTimeSlow(ReadOnlySpan<byte> span, bool escaped, out DateTime result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = escaped ? UnescapeUtf8Into(span, buffer) : Encoding.UTF8.GetChars(span, buffer);
                return DateTime.TryParse(buffer.Slice(0, written), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = escaped ? UnescapeUtf8Into(span, rented) : Encoding.UTF8.GetChars(span, rented);
                return DateTime.TryParse(rented.AsSpan(0, written), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseDateTimeOffset(ReadOnlySpan<byte> json, ref int index, out DateTimeOffset result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (!escaped && Utf8Parser.TryParse(span, out result, out var bytesConsumed, 'O') && bytesConsumed == span.Length)
                {
                    return true;
                }
                if (TryParseDateTimeOffsetSlow(span, escaped, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseDateTimeOffsetSlow(ReadOnlySpan<byte> span, bool escaped, out DateTimeOffset result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = escaped ? UnescapeUtf8Into(span, buffer) : Encoding.UTF8.GetChars(span, buffer);
                return DateTimeOffset.TryParse(buffer.Slice(0, written), CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = escaped ? UnescapeUtf8Into(span, rented) : Encoding.UTF8.GetChars(span, rented);
                return DateTimeOffset.TryParse(rented.AsSpan(0, written), CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseTimeSpan(ReadOnlySpan<byte> json, ref int index, out TimeSpan result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (!escaped && Utf8Parser.TryParse(span, out result, out var bytesConsumed, 'c') && bytesConsumed == span.Length)
                {
                    return true;
                }
                if (TryParseTimeSpanSlow(span, escaped, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        private static bool TryParseTimeSpanSlow(ReadOnlySpan<byte> span, bool escaped, out TimeSpan result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = escaped ? UnescapeUtf8Into(span, buffer) : Encoding.UTF8.GetChars(span, buffer);
                return TimeSpan.TryParse(buffer.Slice(0, written), out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = escaped ? UnescapeUtf8Into(span, rented) : Encoding.UTF8.GetChars(span, rented);
                return TimeSpan.TryParse(rented.AsSpan(0, written), out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseVersion(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out Version? result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                if (TryParseVersionSlow(span, escaped, out result))
                {
                    return true;
                }
            }
            index = originalIndex;
            return false;
        }

        public static bool TryParseVersionSpan(ReadOnlySpan<byte> span, [NotNullWhen(true)] out Version? result)
        {
            return TryParseVersionSlow(span, false, out result);
        }

        private static bool TryParseVersionSlow(ReadOnlySpan<byte> span, bool escaped, [NotNullWhen(true)] out Version? result)
        {
            if (span.Length <= 128)
            {
                Span<char> buffer = stackalloc char[128];
                var written = escaped ? UnescapeUtf8Into(span, buffer) : Encoding.UTF8.GetChars(span, buffer);
                return Version.TryParse(buffer.Slice(0, written), out result);
            }

            var rented = ArrayPool<char>.Shared.Rent(span.Length);
            try
            {
                var written = escaped ? UnescapeUtf8Into(span, rented) : Encoding.UTF8.GetChars(span, rented);
                return Version.TryParse(rented.AsSpan(0, written), out result);
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        public static bool TryParseUri(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out Uri? result)
        {
            var originalIndex = index;
            result = default;
            if (TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                string s = escaped ? UnescapeStringUtf8(span) : Encoding.UTF8.GetString(span);
                if (Uri.TryCreate(s, UriKind.RelativeOrAbsolute, out result)) return true;
            }
            index = originalIndex;
            return false;
        }

        public static bool TryParseGuid(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out Guid? result)
        {
            if (TryParseGuid(json, ref index, out Guid val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDateTime(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out DateTime? result)
        {
            if (TryParseDateTime(json, ref index, out DateTime val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseDateTimeOffset(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out DateTimeOffset? result)
        {
            if (TryParseDateTimeOffset(json, ref index, out DateTimeOffset val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TryParseTimeSpan(ReadOnlySpan<byte> json, ref int index, [NotNullWhen(true)] out TimeSpan? result)
        {
            if (TryParseTimeSpan(json, ref index, out TimeSpan val))
            {
                result = val;
                return true;
            }
            result = null;
            return false;
        }

        public static bool TrySkipValue(ReadOnlySpan<byte> json, ref int index)
        {
            if (index >= json.Length) return false;
            var c = json[index];
            if (c == '"') // string
                return TrySkipString(json, ref index);

            if (c == '{') //object
            {
                index++;
                while (index < json.Length)
                {
                    if (json[index] == '}')
                    {
                        index++;
                        return true;
                    }

                    if (!TrySkipValue(json, ref index)) return false;

                    if (index >= json.Length) return false;
                    if (json[index] == ':') index++;
                    if (!TrySkipValue(json, ref index)) return false;

                    if (index >= json.Length) return false;
                    if (json[index] == ',') index++;
                }
            }
            else if (c == '[') //collection
            {
                index++;
                while (index < json.Length)
                {
                    if (json[index] == ']')
                    {
                        index++;
                        return true;
                    }

                    if (!TrySkipValue(json, ref index)) return false;

                    if (index >= json.Length) return false;
                    if (json[index] == ',') index++;
                }
            }
            else if ((c >= '0' && c <= '9') || c == '-')
            {
                var slice = json.Slice(index);
                var offset = slice.IndexOfAny((byte)',', (byte)'}', (byte)']');
                if (offset >= 0)
                {
                    index += offset;
                }
                else
                {
                    index = json.Length;
                }
                return true;
            }
            else if (c == 't') //true
            {
                if (json.Length - index >= 4 && json.Slice(index, 4).SequenceEqual(TrueBytes))
                {
                    var nextIndex = index + 4;
                    if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                    {
                        index = nextIndex;
                        return true;
                    }
                }
                return false;
            }
            else if (c == 'f') //false
            {
                if (json.Length - index >= 5 && json.Slice(index, 5).SequenceEqual(FalseBytes))
                {
                    var nextIndex = index + 5;
                    if (nextIndex >= json.Length || IsDelimiter(json[nextIndex]))
                    {
                        index = nextIndex;
                        return true;
                    }
                }
                return false;
            }
            else if (c == 'n') //null
            {
                return TryParseNull(json, ref index);
            }
            else
            {
                return false;
            }

            return false;
        }

        public static bool TrySkipString(ReadOnlySpan<byte> json, ref int index)
        {
            if (!TryExpect(json, ref index, (byte)'"')) return false;

            while (index < json.Length)
            {
                var slice = json.Slice(index);
                var offset = slice.IndexOfAny((byte)'"', (byte)'\\');
                if (offset < 0) return false;

                index += offset;
                var c = json[index++];
                if (c == (byte)'"') return true;
                if (c == (byte)'\\')
                {
                    if (index >= json.Length) return false;
                    index++;
                }
            }

            return false;
        }

        public static int CountListItems(ReadOnlySpan<byte> json, int index)
        {
            if (index >= json.Length || json[index] == ']') return 0;

            var count = 0;
            while (index < json.Length)
            {
                count++;
                TrySkipValue(json, ref index);

                if (index >= json.Length) return count;
                if (json[index] == ']') return count;
                if (json[index] == ',') index++;
                else return count;
            }

            return count;
        }

        public static int CountDictionaryItems(ReadOnlySpan<byte> json, int index)
        {
            if (index >= json.Length || json[index] == '}') return 0;

            var count = 0;
            while (index < json.Length)
            {
                count++;
                if (!TrySkipString(json, ref index)) return count; // Skip Key

                if (index >= json.Length || json[index] != ':') return count;
                index++; // Skip colon
                if (!TrySkipValue(json, ref index)) return count; // Skip Value

                if (index >= json.Length) return count;
                if (json[index] == '}') return count;
                if (json[index] == ',') index++;
                else return count;
            }

            return count;
        }

        public static bool TryFindProperty(ReadOnlySpan<byte> json, int startIndex, string propertyName,
            out int valueIndex)
        {
            valueIndex = -1;
            var index = startIndex;

            if (index >= json.Length || json[index] != '{') return false;
            index++;

            while (index < json.Length)
            {
                if (json[index] == '}') return false;

                if (MatchesKey(json, ref index, propertyName))
                {
                    if (index >= json.Length || json[index] != ':') return false;
                    index++;

                    valueIndex = index;
                    return true;
                }

                // Skip key
                if (!TrySkipString(json, ref index)) return false;

                if (index >= json.Length || json[index] != ':') return false;
                index++;

                if (!TrySkipValue(json, ref index)) return false;

                if (index >= json.Length) return false;
                if (json[index] == '}') return false;
                if (json[index] == ',') index++;
            }

            return false;
        }


        private static bool IsDelimiter(char c)
        {
            return c is ',' or '}' or ']';
        }

        private static bool IsDelimiter(byte c)
        {
            return c == ',' || c == '}' || c == ']';
        }

        private static bool IsValidJsonEscape(char c)
        {
            switch (c)
            {
                case '"':
                case '\\':
                case '/':
                case 'b':
                case 'f':
                case 'n':
                case 'r':
                case 't':
                case 'u':
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsValidJsonEscape(byte c)
        {
            switch (c)
            {
                case (byte)'"':
                case (byte)'\\':
                case (byte)'/':
                case (byte)'b':
                case (byte)'f':
                case (byte)'n':
                case (byte)'r':
                case (byte)'t':
                case (byte)'u':
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsAsciiDigit(char c) => (uint)(c - '0') <= 9;

        private static bool IsHexDigit(char c)
        {
            return (c >= '0' && c <= '9') ||
                   (c >= 'a' && c <= 'f') ||
                   (c >= 'A' && c <= 'F');
        }

        private static bool IsHexDigit(byte c)
        {
            return (c >= (byte)'0' && c <= (byte)'9') ||
                   (c >= (byte)'a' && c <= (byte)'f') ||
                   (c >= (byte)'A' && c <= (byte)'F');
        }

        private static bool TryUnescapeSingleChar(char escape, out char result)
        {
            switch (escape)
            {
                case '"': result = '"'; return true;
                case '\\': result = '\\'; return true;
                case '/': result = '/'; return true;
                case 'b': result = '\b'; return true;
                case 'f': result = '\f'; return true;
                case 'n': result = '\n'; return true;
                case 'r': result = '\r'; return true;
                case 't': result = '\t'; return true;
                default: result = default; return false;
            }
        }

        private static bool TryDecodeUtf8SingleBmpChar(ReadOnlySpan<byte> span, out char result)
        {
            switch (span.Length)
            {
                case 1:
                    var b0 = span[0];
                    if (b0 <= 0x7F)
                    {
                        result = (char)b0;
                        return true;
                    }
                    break;

                case 2:
                    var c0 = span[0];
                    var c1 = span[1];
                    if (c0 >= 0xC2 && c0 <= 0xDF && (c1 & 0xC0) == 0x80)
                    {
                        result = (char)(((c0 & 0x1F) << 6) | (c1 & 0x3F));
                        return true;
                    }
                    break;

                case 3:
                    var d0 = span[0];
                    var d1 = span[1];
                    var d2 = span[2];
                    if ((d1 & 0xC0) == 0x80 && (d2 & 0xC0) == 0x80)
                    {
                        bool validLead;
                        switch (d0)
                        {
                            case 0xE0:
                                validLead = d1 >= 0xA0;
                                break;
                            case 0xED:
                                validLead = d1 <= 0x9F;
                                break;
                            default:
                                validLead = d0 >= 0xE1 && d0 <= 0xEF;
                                break;
                        }

                        if (validLead)
                        {
                            result = (char)(((d0 & 0x0F) << 12) | ((d1 & 0x3F) << 6) | (d2 & 0x3F));
                            return true;
                        }
                    }
                    break;
            }

            result = default;
            return false;
        }
    }
}

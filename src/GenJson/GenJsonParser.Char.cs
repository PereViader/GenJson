using System;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GenJson
{
    public static partial class GenJsonParser
    {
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
            if (!TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                result = null;
                return false;
            }

            result = escaped ? UnescapeString(span) : new string(span);
            return true;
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
                    if (c == 'u')
                    {
                        output[writeIdx++] = ParseHexFour(input.Slice(readIdx, 4));
                        readIdx += 4;
                    }
                    else
                    {
                        output[writeIdx++] = DecodeSimpleEscape(c);
                    }
                }
                else
                {
                    output[writeIdx++] = c;
                }
            }

            return writeIdx;
        }

        private static bool TryDecodeEscape(ReadOnlySpan<char> input, ref int index, out char unescaped)
        {
            if (index >= input.Length)
            {
                unescaped = default;
                return false;
            }

            var c = input[index++];
            if (c == 'u')
            {
                if (index + 4 > input.Length ||
                    !TryParseHexFour(input[index], input[index + 1], input[index + 2], input[index + 3], out unescaped))
                {
                    unescaped = default;
                    return false;
                }

                index += 4;
                return true;
            }

            return TryUnescapeSingleChar(c, out unescaped);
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
                    if (!TryDecodeEscape(json, ref index, out var unescaped) ||
                        expectedIndex >= expected.Length ||
                        expected[expectedIndex++] != unescaped)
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
            if (TryParseBoolean(json, ref index, out bool val))
            {
                result = val;
                return true;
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
            if (TryParseChar(json, ref index, out char val))
            {
                result = val;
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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
            while (index < json.Length && IsAsciiDigit(json[index])) index++;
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
                while (curr < json.Length && IsAsciiDigit(json[curr])) curr++;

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
    }
}

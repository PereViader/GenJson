using System;
using System.Buffers;
using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace GenJson
{
    public static partial class GenJsonParser
    {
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
            if (!TryParseStringSpan(json, ref index, out var span, out var escaped))
            {
                result = null;
                return false;
            }

            result = escaped ? UnescapeStringUtf8(span) : Encoding.UTF8.GetString(span);
            return true;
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
                if (c == 'u')
                {
                    output[written++] = ParseHexFour(input.Slice(readIdx, 4));
                    readIdx += 4;
                }
                else
                {
                    output[written++] = DecodeSimpleEscape(c);
                }
            }
            return written;
        }

        private static bool TryDecodeEscape(ReadOnlySpan<byte> input, ref int index, out char unescaped)
        {
            if (index >= input.Length)
            {
                unescaped = default;
                return false;
            }

            var b = input[index++];
            if (b == (byte)'u')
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

            return TryUnescapeSingleChar((char)b, out unescaped);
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
            if (TryParseBoolean(json, ref index, out bool val))
            {
                result = val;
                return true;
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
            if (TryParseChar(json, ref index, out char val))
            {
                result = val;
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
                        if (sliceFallback.SequenceEqual(NanBytes)) { result = double.NaN; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(InfinityBytes) || sliceFallback.SequenceEqual(PlusInfinityBytes)) { result = double.PositiveInfinity; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(MinusInfinityBytes)) { result = double.NegativeInfinity; index = curr + 1; return true; }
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
                        if (sliceFallback.SequenceEqual(NanBytes)) { result = float.NaN; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(InfinityBytes) || sliceFallback.SequenceEqual(PlusInfinityBytes)) { result = float.PositiveInfinity; index = curr + 1; return true; }
                        if (sliceFallback.SequenceEqual(MinusInfinityBytes)) { result = float.NegativeInfinity; index = curr + 1; return true; }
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
    }
}

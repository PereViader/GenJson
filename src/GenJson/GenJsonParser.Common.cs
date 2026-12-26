using System;

namespace GenJson
{
    public static partial class GenJsonParser
    {
        private static ReadOnlySpan<byte> NullBytes => new byte[] { (byte)'n', (byte)'u', (byte)'l', (byte)'l' };
        private static ReadOnlySpan<byte> TrueBytes => new byte[] { (byte)'t', (byte)'r', (byte)'u', (byte)'e' };
        private static ReadOnlySpan<byte> FalseBytes => new byte[] { (byte)'f', (byte)'a', (byte)'l', (byte)'s', (byte)'e' };
        private static ReadOnlySpan<byte> NanBytes => new byte[] { (byte)'N', (byte)'a', (byte)'N' };
        private static ReadOnlySpan<byte> InfinityBytes => new byte[] { (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };
        private static ReadOnlySpan<byte> PlusInfinityBytes => new byte[] { (byte)'+', (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };
        private static ReadOnlySpan<byte> MinusInfinityBytes => new byte[] { (byte)'-', (byte)'I', (byte)'n', (byte)'f', (byte)'i', (byte)'n', (byte)'i', (byte)'t', (byte)'y' };

        private static bool IsAsciiDigit(char c) => (uint)(c - '0') <= 9;

        private static bool IsDelimiter(int c)
        {
            return c is ',' or '}' or ']';
        }

        private static bool IsValidJsonEscape(int c) => c switch
        {
            '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't' or 'u' => true,
            _ => false
        };

        private static char DecodeSimpleEscape(char c) => c switch
        {
            '"' => '"',
            '\\' => '\\',
            '/' => '/',
            'b' => '\b',
            'f' => '\f',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            _ => c
        };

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

        private static bool IsHexDigit(int c) => c switch
        {
            >= '0' and <= '9' => true,
            >= 'a' and <= 'f' => true,
            >= 'A' and <= 'F' => true,
            _ => false
        };

        private static bool TryParseHexDigit(int c, out int value)
        {
            switch (c)
            {
                case >= '0' and <= '9':
                    value = c - '0';
                    return true;
                case >= 'a' and <= 'f':
                    value = c - 'a' + 10;
                    return true;
                case >= 'A' and <= 'F':
                    value = c - 'A' + 10;
                    return true;
                default:
                    value = 0;
                    return false;
            }
        }

        private static char ParseHexFour(ReadOnlySpan<char> span)
        {
            return ParseHexFour(span[0], span[1], span[2], span[3]);
        }

        private static char ParseHexFour(ReadOnlySpan<byte> span)
        {
            return ParseHexFour(span[0], span[1], span[2], span[3]);
        }

        private static char ParseHexFour(int h0, int h1, int h2, int h3)
        {
            TryParseHexDigit(h0, out var d0);
            TryParseHexDigit(h1, out var d1);
            TryParseHexDigit(h2, out var d2);
            TryParseHexDigit(h3, out var d3);
            return (char)((d0 << 12) | (d1 << 8) | (d2 << 4) | d3);
        }

        private static bool TryParseHexFour(int h0, int h1, int h2, int h3, out char result)
        {
            if (TryParseHexDigit(h0, out var d0) &&
                TryParseHexDigit(h1, out var d1) &&
                TryParseHexDigit(h2, out var d2) &&
                TryParseHexDigit(h3, out var d3))
            {
                result = (char)((d0 << 12) | (d1 << 8) | (d2 << 4) | d3);
                return true;
            }

            result = default;
            return false;
        }
    }
}

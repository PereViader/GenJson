#nullable enable
using System;
using System.Globalization;
using System.Text;

namespace GenJson
{
    public static class GenJsonSizeHelper
    {
        public static int GetSize(byte value)
        {
            if (value < 10) return 1;
            if (value < 100) return 2;
            return 3;
        }

        public static int GetSize(sbyte value) =>
            value >= 0 ? GetSize((byte)value) : 1 + GetSize((byte)(-(int)value));

        public static int GetSize(short value) =>
            value >= 0 ? GetSize((ushort)value) : 1 + GetSize((ushort)(-(int)value));

        public static int GetSize(ushort value)
        {
            if (value < 100)
            {
                if (value < 10) return 1;
                return 2;
            }
            if (value < 1000) return 3;
            if (value < 10000) return 4;
            return 5;
        }

        public static int GetSize(int value) =>
            value >= 0 ? GetSize((uint)value) : 1 + GetSize(unchecked((uint)(-value)));

        public static int GetSize(uint value)
        {
            if (value < 10000)
            {
                if (value < 100)
                {
                    if (value < 10) return 1;
                    return 2;
                }
                if (value < 1000) return 3;
                return 4;
            }
            if (value < 10000000)
            {
                if (value < 100000) return 5;
                if (value < 1000000) return 6;
                return 7;
            }
            if (value < 100000000) return 8;
            if (value < 1000000000) return 9;
            return 10;
        }

        public static int GetSize(long value) =>
            value >= 0 ? GetSize((ulong)value) : 1 + GetSize(unchecked((ulong)(-value)));

        public static int GetSize(ulong value)
        {
            if (value < 1000000000ul)
            {
                if (value < 10000)
                {
                    if (value < 100)
                    {
                        if (value < 10) return 1;
                        return 2;
                    }
                    if (value < 1000) return 3;
                    return 4;
                }
                if (value < 10000000)
                {
                    if (value < 100000) return 5;
                    if (value < 1000000) return 6;
                    return 7;
                }
                if (value < 100000000) return 8;
                return 9;
            }
            if (value < 100000000000000ul)
            {
                if (value < 100000000000ul)
                {
                    if (value < 10000000000ul) return 10;
                    return 11;
                }
                if (value < 1000000000000ul) return 12;
                if (value < 10000000000000ul) return 13;
                return 14;
            }
            if (value < 100000000000000000ul)
            {
                if (value < 1000000000000000ul) return 15;
                if (value < 10000000000000000ul) return 16;
                return 17;
            }
            if (value < 1000000000000000000ul) return 18;
            if (value < 10000000000000000000ul) return 19;
            return 20;
        }

        public static int GetSize(bool value) => value ? 4 : 5;

        public static int GetSize(char c) => c switch
        {
            '\n' => 4,
            '\r' => 4,
            '\t' => 4,
            '\b' => 4,
            '\f' => 4,
            '\\' => 4,
            '\"' => 4,
            '\uffff' => 8,
            '\0' => 8,
            _ when c < 32 => 8,
            _ => 3
        };

        public static int GetSize(ReadOnlySpan<char> input)
        {
            int len = input.Length;
            int i = 0;
            for (; i < len; i++)
            {
                char c = input[i];
                if (c == '"' || c == '\\' || c < 32 || c == 0xffff)
                {
                    break;
                }
            }
            if (i == len)
            {
                return len + 2;
            }

            int length = 2 + i;
            for (; i < len; i++)
            {
                char c = input[i];
                length += c switch
                {
                    '\n' => 2,
                    '\r' => 2,
                    '\t' => 2,
                    '\b' => 2,
                    '\f' => 2,
                    '\\' => 2,
                    '\"' => 2,
                    '\uffff' => 6,
                    '\0' => 6,
                    _ when c < 32 => 6,
                    _ => 1
                };
            }
            return length;
        }

        public static int GetSize(Guid _) => 38;

        public static int GetSize(double value)
        {
            Span<char> buffer = stackalloc char[128];
            value.TryFormat(buffer, out int written, "R", CultureInfo.InvariantCulture);
            if (double.IsNaN(value) || double.IsInfinity(value)) return written + 2;
            return written;
        }

        public static int GetSize(float value)
        {
            Span<char> buffer = stackalloc char[128];
            value.TryFormat(buffer, out int written, "R", CultureInfo.InvariantCulture);
            if (float.IsNaN(value) || float.IsInfinity(value)) return written + 2;
            return written;
        }

        public static int GetSize(decimal value)
        {
            Span<char> buffer = stackalloc char[128];
            value.TryFormat(buffer, out int written, "G", CultureInfo.InvariantCulture);
            return written;
        }

        public static int GetSize(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => 30,
            DateTimeKind.Local => 35,
            _ => 29
        };

        public static int GetSize(DateTimeOffset value) => 35;

        public static int GetSize(TimeSpan value)
        {
            Span<char> buffer = stackalloc char[128];
            value.TryFormat(buffer, out int written, "c", CultureInfo.InvariantCulture);
            return written + 2;
        }

        public static int GetSize(Version value)
        {
            Span<char> buffer = stackalloc char[128];
            value.TryFormat(buffer, out int written);
            return written + 2;
        }

        public static int GetSize(Uri value) => GetSize(value.OriginalString.AsSpan());

        public static int GetSizeUtf8(byte value) => GetSize(value);
        public static int GetSizeUtf8(sbyte value) => GetSize(value);
        public static int GetSizeUtf8(short value) => GetSize(value);
        public static int GetSizeUtf8(ushort value) => GetSize(value);
        public static int GetSizeUtf8(int value) => GetSize(value);
        public static int GetSizeUtf8(uint value) => GetSize(value);
        public static int GetSizeUtf8(long value) => GetSize(value);
        public static int GetSizeUtf8(ulong value) => GetSize(value);
        public static int GetSizeUtf8(bool value) => GetSize(value);
        public static int GetSizeUtf8(Guid value) => 38;

        public static int GetSizeUtf8(double value)
        {
            Span<byte> buffer = stackalloc byte[128];
            if (System.Buffers.Text.Utf8Formatter.TryFormat(value, buffer, out int written, new System.Buffers.StandardFormat('R')))
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) return written + 2;
                return written;
            }
            return 0;
        }

        public static int GetSizeUtf8(float value)
        {
            Span<byte> buffer = stackalloc byte[128];
            if (System.Buffers.Text.Utf8Formatter.TryFormat(value, buffer, out int written, new System.Buffers.StandardFormat('R')))
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) return written + 2;
                return written;
            }
            return 0;
        }

        public static int GetSizeUtf8(decimal value)
        {
            Span<byte> buffer = stackalloc byte[128];
            if (System.Buffers.Text.Utf8Formatter.TryFormat(value, buffer, out int written, new System.Buffers.StandardFormat('G')))
            {
                return written;
            }
            return 0;
        }

        public static int GetSizeUtf8(DateTime value) => GetSize(value);

        public static int GetSizeUtf8(DateTimeOffset value) => 35;

        public static int GetSizeUtf8(TimeSpan value)
        {
            Span<byte> buffer = stackalloc byte[128];
            if (System.Buffers.Text.Utf8Formatter.TryFormat(value, buffer, out int written, new System.Buffers.StandardFormat('c')))
            {
                return written + 2;
            }
            return 0;
        }

        public static int GetSizeUtf8(Version value) => GetSize(value);

        public static int GetSizeUtf8(Uri value) => GetSizeUtf8(value.OriginalString.AsSpan());

        public static int GetSizeUtf8(char c) => c switch
        {
            '"' or '\\' or '\b' or '\f' or '\n' or '\r' or '\t' => 4,
            '\uffff' or < (char)32 => 8,
            < (char)128 => 3,
            < (char)2048 => 4,
            _ => 5
        };

        public static int GetSizeUtf8(ReadOnlySpan<char> input)
        {
            int len = input.Length;
            int i = 0;
            for (; i < len; i++)
            {
                char c = input[i];
                if (c >= 128 || c == '"' || c == '\\' || c < 32 || c == 0xffff)
                {
                    break;
                }
            }
            if (i == len)
            {
                return len + 2;
            }

            int length = 2 + i;
            for (; i < len; i++)
            {
                char c = input[i];
                length += c switch
                {
                    '"' or '\\' or '\b' or '\f' or '\n' or '\r' or '\t' => 2,
                    '\uffff' or < (char)32 => 6,
                    < (char)128 => 1,
                    _ => GetNonAsciiRunByteCount(input, ref i)
                };
            }
            return length;
        }

        private static int GetNonAsciiRunByteCount(ReadOnlySpan<char> input, ref int index)
        {
            int start = index;
            int len = input.Length;
            index++;
            while (index < len && input[index] >= 128 && input[index] != 0xffff)
            {
                index++;
            }
            int byteCount = Encoding.UTF8.GetByteCount(input.Slice(start, index - start));
            index--;
            return byteCount;
        }
    }
}

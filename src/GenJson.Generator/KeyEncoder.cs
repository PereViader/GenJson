using System.Text;

namespace GenJson.Generator;

internal static class KeyEncoder
{
    internal static void GenerateKeyWrite(IndentedCodeWriter writer, string propJsonName, bool isUtf8, bool isCount)
    {
        if (isUtf8)
        {
            var bytes = EncodeKeyToUtf8Bytes(propJsonName, leadingComma: false, isCount: isCount);
            var bytesStr = string.Join(", ", bytes);
            writer.AppendLine($"((System.ReadOnlySpan<byte>)(new byte[] {{ {bytesStr} }})).CopyTo(span.Slice(index)); index += {bytes.Length};");
        }
        else
        {
            var (escapedKey, actualLength) = EncodeKeyToUtf16(propJsonName, isCount);
            writer.AppendLine($"global::System.MemoryExtensions.AsSpan(\"{escapedKey}\").CopyTo(span.Slice(index)); index += {actualLength};");
        }
    }

    internal static (string escaped, int actualLength) EncodeKeyToUtf16(string propName, bool isCount)
    {
        var sb = new StringBuilder();
        int length = 0;

        sb.Append("\\\"");
        length += 1;

        if (isCount)
        {
            sb.Append('$');
            length += 1;
        }

        foreach (char c in propName)
        {
            switch (c)
            {
                case '"':
                    sb.Append("\\\\\\\"");
                    length += 2;
                    break;
                case '\\':
                    sb.Append("\\\\\\\\");
                    length += 2;
                    break;
                case '\b':
                    sb.Append("\\\\b");
                    length += 2;
                    break;
                case '\f':
                    sb.Append("\\\\f");
                    length += 2;
                    break;
                case '\n':
                    sb.Append("\\\\n");
                    length += 2;
                    break;
                case '\r':
                    sb.Append("\\\\r");
                    length += 2;
                    break;
                case '\t':
                    sb.Append("\\\\t");
                    length += 2;
                    break;
                case char.MaxValue:
                    sb.Append("\\\\uffff");
                    length += 6;
                    break;
                case '\u0085':
                    sb.Append("\\u0085");
                    length += 1;
                    break;
                case '\u2028':
                    sb.Append("\\u2028");
                    length += 1;
                    break;
                case '\u2029':
                    sb.Append("\\u2029");
                    length += 1;
                    break;
                default:
                    if (c < ' ')
                    {
                        sb.Append("\\\\u00");
                        int val = c;
                        sb.Append(GetHexChar(val >> 4));
                        sb.Append(GetHexChar(val & 0xF));
                        length += 6;
                    }
                    else
                    {
                        sb.Append(c);
                        length += 1;
                    }
                    break;
            }
        }

        sb.Append("\\\":");
        length += 2;

        return (sb.ToString(), length);
    }

    internal static byte[] EncodeKeyToUtf8Bytes(string propName, bool leadingComma, bool isCount)
    {
        var sb = new StringBuilder();
        if (leadingComma) sb.Append(',');
        sb.Append(isCount ? "\"$" : "\"");

        foreach (char c in propName)
        {
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\b':
                    sb.Append("\\b");
                    break;
                case '\f':
                    sb.Append("\\f");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                case char.MaxValue:
                    sb.Append("\\uffff");
                    break;
                default:
                    if (c < ' ')
                    {
                        sb.Append("\\u00");
                        int val = c;
                        sb.Append(GetHexChar(val >> 4));
                        sb.Append(GetHexChar(val & 0xF));
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }

        sb.Append("\":");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    internal static int GetEscapedKeyLength(string propName, bool isUtf8, bool isCount)
    {
        return isUtf8
            ? EncodeKeyToUtf8Bytes(propName, leadingComma: false, isCount: isCount).Length
            : EncodeKeyToUtf16(propName, isCount).actualLength;
    }

    internal static int GetEscapedJsonStringLength(string value, bool isUtf8)
    {
        // Same as escaped key length without the trailing ':'
        return GetEscapedKeyLength(value, isUtf8, isCount: false) - 1;
    }

    internal static string EscapeCSharpStringLiteral(string value)
    {
        bool needsEscape = false;
        foreach (char c in value)
        {
            if (c is '"' or '\\' or < ' ' or '\u0085' or '\u2028' or '\u2029')
            {
                needsEscape = true;
                break;
            }
        }

        if (!needsEscape)
            return value;

        var sb = new StringBuilder(value.Length + 8);
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\0': sb.Append("\\0"); break;
                case '\a': sb.Append("\\a"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\v': sb.Append("\\v"); break;
                case '\u0085': sb.Append("\\u0085"); break;
                case '\u2028': sb.Append("\\u2028"); break;
                case '\u2029': sb.Append("\\u2029"); break;
                default:
                    if (c < ' ')
                    {
                        sb.Append("\\u00");
                        int val = c;
                        sb.Append(GetHexChar(val >> 4));
                        sb.Append(GetHexChar(val & 0xF));
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }

        return sb.ToString();
    }

    internal static char GetHexChar(int n) => (char)(n < 10 ? n + '0' : n - 10 + 'a');
}

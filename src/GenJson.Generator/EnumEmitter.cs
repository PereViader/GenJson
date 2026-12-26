using System.Linq;
using System.Text;

namespace GenJson.Generator;

internal static class EnumEmitter
{
    internal static void GenerateEnumSizeLogic(IndentedCodeWriter writer, GenJsonDataType.Enum enumType, string valueAccessor, bool isUtf8, bool unquoted)
    {
        if (enumType.AsString)
        {
            writer.AppendLine($"size += {valueAccessor} switch");
            writer.BeginBlock();
            foreach (var member in enumType.Members.Value)
            {
                int len = isUtf8 ? Encoding.UTF8.GetByteCount(member) : member.Length;
                writer.AppendLine($"{enumType.TypeName}.{member} => {len + (unquoted ? 0 : 2)},");
            }
            string sizeHelper = isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8" : "global::GenJson.GenJsonSizeHelper.GetSize";
            string quoteSuffix = unquoted ? "" : " + 2";
            writer.AppendLine($"_ => {sizeHelper}(({enumType.UnderlyingType}){valueAccessor}){quoteSuffix},");
            writer.EndBlock(";");
        }
        else
        {
            string sizeHelper = isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8" : "global::GenJson.GenJsonSizeHelper.GetSize";
            writer.AppendLine($"size += {sizeHelper}(({enumType.UnderlyingType}){valueAccessor});");
        }
    }

    internal static void GenerateEnumWriteLogic(IndentedCodeWriter writer, GenJsonDataType.Enum enumType, string valueAccessor, bool isUtf8, bool forceQuotes)
    {
        if (enumType.AsString)
        {
            writer.AppendLine($"switch ({valueAccessor})");
            writer.BeginBlock();
            foreach (var member in enumType.Members.Value)
            {
                writer.AppendLine($"case {enumType.TypeName}.{member}:");
                writer.Indent();
                writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, \"{member}\");");
                writer.AppendLine("break;");
                writer.Unindent();
            }
            writer.AppendLine("default:");
            writer.Indent();
            writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
            if (isUtf8)
            {
                writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat(({enumType.UnderlyingType}){valueAccessor}, span.Slice(index), out int written))");
            }
            else
            {
                writer.AppendLine($"if (!(({enumType.UnderlyingType}){valueAccessor}).TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
            }
            writer.BeginBlock();
            writer.AppendLine("throw new System.Exception(\"Buffer too small\");");
            writer.EndBlock();
            writer.AppendLine("index += written;");
            writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
            writer.AppendLine("break;");
            writer.Unindent();
            writer.EndBlock();
        }
        else
        {
            if (forceQuotes)
            {
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
            }

            writer.BeginBlock();
            if (isUtf8)
            {
                writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat(({enumType.UnderlyingType}){valueAccessor}, span.Slice(index), out int written))");
            }
            else
            {
                writer.AppendLine($"if (!(({enumType.UnderlyingType}){valueAccessor}).TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
            }
            writer.BeginBlock();
            writer.AppendLine("throw new System.Exception(\"Buffer too small\");");
            writer.EndBlock();
            writer.AppendLine("index += written;");
            writer.EndBlock();

            if (forceQuotes)
            {
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
            }
        }
    }

    internal static void GenerateEnumParseLogic(IndentedCodeWriter writer, GenJsonDataType.Enum en, string targetVar, bool isUtf8)
    {
        const string parserPrefix = "TryParse";
        string safeTarget = targetVar.Replace(".", "").Replace("[", "").Replace("]", "");

        if (en.AsString)
        {
            writer.AppendLine($"string enumStr_{safeTarget} = null!;");
            writer.AppendLine($"bool enumEscaped_{safeTarget} = false;");
            if (isUtf8)
            {
                writer.AppendLine($"global::System.ReadOnlySpan<byte> enumSpan_{safeTarget} = default;");
            }
            else
            {
                writer.AppendLine($"global::System.ReadOnlySpan<char> enumSpan_{safeTarget} = default;");
            }
            writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}StringSpan(json, ref index, out enumSpan_{safeTarget}, out enumEscaped_{safeTarget})) return null;");

            // Switch on span length first to avoid linear comparisons across all enum members
            writer.AppendLine($"bool enumFound_{safeTarget} = false;");
            writer.AppendLine($"if (!enumEscaped_{safeTarget})");
            writer.BeginBlock();
            var members = en.Members.Value;
            if (members.Count > 0)
            {
                var groups = members
                    .GroupBy(m => isUtf8 ? Encoding.UTF8.GetByteCount(m) : m.Length)
                    .OrderBy(g => g.Key);
                int mIdx = 0;

                writer.AppendLine($"switch (enumSpan_{safeTarget}.Length)");
                writer.BeginBlock();
                foreach (var group in groups)
                {
                    writer.AppendLine($"case {group.Key}:");
                    if (isUtf8)
                    {
                        writer.BeginBlock();
                        var groupMembers = group.ToList();
                        var startIdx = mIdx;
                        foreach (var member in groupMembers)
                        {
                            var utf8Bytes = Encoding.UTF8.GetBytes(member);
                            var utf8BytesStr = string.Join(", ", utf8Bytes.Select(b => $"(byte){b}"));
                            writer.AppendLine($"global::System.ReadOnlySpan<byte> expected_{safeTarget}_{mIdx++} = new byte[] {{ {utf8BytesStr} }};");
                        }
                        int checkIdx = startIdx;
                        bool firstInGroup = true;
                        foreach (var member in groupMembers)
                        {
                            if (!firstInGroup) writer.Append("else ");
                            writer.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual(enumSpan_{safeTarget}, expected_{safeTarget}_{checkIdx++})) {{ {targetVar} = {en.TypeName}.{member}; enumFound_{safeTarget} = true; }}");
                            firstInGroup = false;
                        }
                        writer.AppendLine("break;");
                        writer.EndBlock();
                    }
                    else
                    {
                        writer.Indent();
                        bool firstInGroup = true;
                        foreach (var member in group)
                        {
                            if (!firstInGroup) writer.Append("else ");
                            writer.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual(enumSpan_{safeTarget}, global::System.MemoryExtensions.AsSpan(\"{member}\"))) {{ {targetVar} = {en.TypeName}.{member}; enumFound_{safeTarget} = true; }}");
                            firstInGroup = false;
                        }
                        writer.AppendLine("break;");
                        writer.Unindent();
                    }
                }
                writer.EndBlock();
            }
            writer.EndBlock();
            writer.AppendLine("else");
            writer.BeginBlock();
            writer.AppendLine($"enumStr_{safeTarget} = global::GenJson.GenJsonParser.{(isUtf8 ? "UnescapeStringUtf8" : "UnescapeString")}(enumSpan_{safeTarget});");
            if (members.Count > 0)
            {
                writer.AppendLine($"switch (enumStr_{safeTarget})");
                writer.BeginBlock();
                foreach (var member in members)
                {
                    writer.AppendLine($"case \"{member}\": {targetVar} = {en.TypeName}.{member}; enumFound_{safeTarget} = true; break;");
                }
                writer.EndBlock();
            }
            writer.EndBlock();

            writer.AppendLine($"if (!enumFound_{safeTarget})");
            writer.BeginBlock();
            if (en.FallbackValue != null)
            {
                writer.AppendLine($"{targetVar} = {en.FallbackValue};");
            }
            else
            {
                writer.AppendLine("return null;");
            }
            writer.EndBlock();
        }
        else
        {
            writer.AppendLine($"{en.UnderlyingType} enumVal_{safeTarget};");
            string parser = TypeClassifier.GetPrimitiveParserName(en.UnderlyingType);
            writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}{parser}(json, ref index, out enumVal_{safeTarget}))");
            writer.BeginBlock();
            if (en.FallbackValue != null)
            {
                writer.AppendLine("global::GenJson.GenJsonParser.TrySkipValue(json, ref index);");
                writer.AppendLine($"{targetVar} = {en.FallbackValue};");
            }
            else
            {
                writer.AppendLine("return null;");
            }
            writer.EndBlock();
            writer.AppendLine("else");
            writer.BeginBlock();
            if (en.IsFlags)
            {
                writer.AppendLine($"{targetVar} = ({en.TypeName})enumVal_{safeTarget};");
            }
            else if (en.DistinctMembers.Value.Count == 0)
            {
                if (en.FallbackValue != null)
                {
                    writer.AppendLine($"{targetVar} = {en.FallbackValue};");
                }
                else
                {
                    writer.AppendLine("return null;");
                }
            }
            else
            {
                writer.AppendLine($"switch (({en.TypeName})enumVal_{safeTarget})");
                writer.BeginBlock();
                foreach (var member in en.DistinctMembers.Value)
                {
                    writer.AppendLine($"case {en.TypeName}.{member}:");
                }
                writer.Indent();
                writer.AppendLine($"{targetVar} = ({en.TypeName})enumVal_{safeTarget};");
                writer.AppendLine("break;");
                writer.Unindent();
                writer.AppendLine("default:");
                writer.Indent();
                if (en.FallbackValue != null)
                {
                    writer.AppendLine($"{targetVar} = {en.FallbackValue};");
                    writer.AppendLine("break;");
                }
                else
                {
                    writer.AppendLine("return null;");
                }
                writer.Unindent();
                writer.EndBlock();
            }
            writer.EndBlock();
        }
    }
}

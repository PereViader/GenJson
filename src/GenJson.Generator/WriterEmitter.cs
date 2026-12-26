using System.Collections.Generic;

namespace GenJson.Generator;

internal static class WriterEmitter
{
    internal static void GenerateToJson(IndentedCodeWriter writer, string newModifier, bool isUtf8)
    {
        string methodName = isUtf8 ? "ToJsonUtf8" : "ToJson";
        string returnType = isUtf8 ? "byte[]" : "string";

        writer.AppendLine($"public {newModifier}{returnType} {methodName}(bool useCountOptimization = false)");
        writer.BeginBlock();
        if (isUtf8)
        {
            writer.AppendLine("var bytes = new byte[CalculateJsonSizeUtf8(useCountOptimization)];");
            writer.AppendLine("System.Span<byte> span = bytes;");
            writer.AppendLine("int index = 0;");
            writer.AppendLine("WriteJsonUtf8(span, ref index, useCountOptimization);");
            writer.AppendLine("return bytes;");
        }
        else
        {
            writer.AppendLine("return string.Create(CalculateJsonSize(useCountOptimization), (this, useCountOptimization), (span, state) =>");
            writer.BeginBlock();
            writer.AppendLine("int index = 0;");
            writer.AppendLine("state.Item1.WriteJson(span, ref index, state.Item2);");
            writer.EndBlock(");");
        }
        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateWriteJson(IndentedCodeWriter writer, ClassData data, IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string spanType = isUtf8 ? "System.Span<byte>" : "System.Span<char>";
        string methodName = isUtf8 ? "WriteJsonUtf8" : "WriteJson";
        string methodContent = isUtf8 ? "WriteJsonContentUtf8" : "WriteJsonContent";

        writer.AppendLine($"public {newModifier}void {methodName}({spanType} span, ref int index, bool useCountOptimization = false)");
        writer.BeginBlock();
        if (data.DerivedTypes.Value.Count > 0)
        {
            writer.AppendLine("switch (this)");
            writer.BeginBlock();
            int derivedIdx = 0;
            foreach (var derived in data.DerivedTypes.Value)
            {
                derivedIdx++;
                writer.AppendLine($"case {derived.TypeName} d{derivedIdx}:");
                writer.BeginBlock();
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'{';" : "span[index++] = '{';");
                var discKey = data.PolymorphicDiscriminatorProp ?? "$type";
                writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral(discKey)}\");");
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)':';" : "span[index++] = ':';");
                if (derived.IsIntDiscriminator)
                {
                    foreach (char c in derived.DiscriminatorValue)
                    {
                        writer.AppendLine($"span[index++] = {(isUtf8 ? "(byte)" : "")}'{c}';");
                    }
                }
                else
                {
                    writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral(derived.DiscriminatorValue)}\");");
                }
                writer.AppendLine($"d{derivedIdx}.{methodContent}(span, ref index, useCountOptimization, hasLeadingProperty: true);");
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'}';" : "span[index++] = '}';");
                writer.AppendLine("return;");
                writer.EndBlock();
            }

            writer.AppendLine("default:");
            writer.Indent();
            if (data.IsAbstract)
            {
                writer.AppendLine("global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                writer.AppendLine("return;");
            }
            else
            {
                writer.AppendLine($"if (this.GetType() != typeof({data.ClassName}))");
                writer.BeginBlock();
                writer.AppendLine("global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                writer.EndBlock();
                writer.AppendLine("break;");
            }
            writer.Unindent();
            writer.EndBlock();

            if (data.IsAbstract)
            {
                writer.EndBlock();
                writer.AppendLine();
                return;
            }
        }
        writer.AppendLine(isUtf8 ? "span[index++] = (byte)'{';" : "span[index++] = '{';");
        writer.AppendLine($"{methodContent}(span, ref index, useCountOptimization);");
        writer.AppendLine(isUtf8 ? "span[index++] = (byte)'}';" : "span[index++] = '}';");
        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateWriteJsonContent(IndentedCodeWriter writer, ClassData data, IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string spanType = isUtf8 ? "System.Span<byte>" : "System.Span<char>";
        string methodName = isUtf8 ? "WriteJsonContentUtf8" : "WriteJsonContent";

        writer.AppendLine($"public {newModifier}void {methodName}({spanType} span, ref int index, bool useCountOptimization = false) => {methodName}(span, ref index, useCountOptimization, false);");
        writer.AppendLine();
        writer.AppendLine($"public {newModifier}void {methodName}({spanType} span, ref int index, bool useCountOptimization, bool hasLeadingProperty)");
        writer.BeginBlock();
        writer.AppendLine("bool first = !hasLeadingProperty;");

        foreach (var prop in allProperties)
        {
            string valueAccessor = $"this.{prop.Name}";
            if (prop.IsNullable)
            {
                writer.BeginBlock();
                writer.AppendLine($"var _prop = this.{prop.Name};");
                writer.AppendLine("if (_prop is not null)");
                writer.BeginBlock();
                valueAccessor = "_prop";
            }

            writer.AppendLine("if (!first)");
            writer.BeginBlock();
            writer.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
            writer.EndBlock();
            writer.AppendLine("first = false;");

            if (prop.Type is GenJsonDataType.Enumerable en)
            {
                writer.AppendLine("if (useCountOptimization)");
                writer.BeginBlock();
                if (en.IsArray)
                {
                    KeyEncoder.GenerateKeyWrite(writer, prop.JsonName, isUtf8, isCount: true);
                    writer.BeginBlock();
                    if (isUtf8)
                    {
                        writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}.Length, span.Slice(index), out int written))");
                    }
                    else
                    {
                        writer.AppendLine($"if (!{valueAccessor}.Length.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                    }
                    writer.BeginBlock();
                    writer.AppendLine("throw new System.Exception(\"Buffer too small (Count)\");");
                    writer.EndBlock();
                    writer.AppendLine("index += written;");
                    writer.EndBlock();
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                }
                else
                {
                    writer.BeginBlock();
                    SizeEmitter.GenerateGetCollectionCount(writer, valueAccessor, en.IsArray);
                    writer.AppendLine("if (_count >= 0)");
                    writer.BeginBlock();
                    KeyEncoder.GenerateKeyWrite(writer, prop.JsonName, isUtf8, isCount: true);
                    writer.BeginBlock();
                    if (isUtf8)
                    {
                        writer.AppendLine("if (!global::System.Buffers.Text.Utf8Formatter.TryFormat(_count, span.Slice(index), out int written))");
                    }
                    else
                    {
                        writer.AppendLine("if (!_count.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                    }
                    writer.BeginBlock();
                    writer.AppendLine("throw new System.Exception(\"Buffer too small (Count)\");");
                    writer.EndBlock();
                    writer.AppendLine("index += written;");
                    writer.EndBlock();
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                    writer.EndBlock();
                    writer.EndBlock();
                }
                writer.EndBlock();
            }
            else if (prop.Type is GenJsonDataType.Dictionary)
            {
                writer.AppendLine("if (useCountOptimization)");
                writer.BeginBlock();
                KeyEncoder.GenerateKeyWrite(writer, prop.JsonName, isUtf8, isCount: true);
                writer.BeginBlock();
                if (isUtf8)
                {
                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}.Count, span.Slice(index), out int written))");
                }
                else
                {
                    writer.AppendLine($"if (!{valueAccessor}.Count.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                }
                writer.BeginBlock();
                writer.AppendLine("throw new System.Exception(\"Buffer too small (Count)\");");
                writer.EndBlock();
                writer.AppendLine("index += written;");
                writer.EndBlock();
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                writer.EndBlock();
            }

            KeyEncoder.GenerateKeyWrite(writer, prop.JsonName, isUtf8, isCount: false);
            GenerateWriteJsonValue(writer, prop.Type, valueAccessor, 0, isUtf8);

            if (prop.IsNullable)
            {
                writer.EndBlock();
                writer.EndBlock();
            }
        }
        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateWriteJsonValue(IndentedCodeWriter writer, GenJsonDataType type, string valueAccessor, int depth, bool isUtf8)
    {
        string writeMethod = isUtf8 ? "WriteJsonUtf8" : "WriteJson";

        switch (type)
        {
            case GenJsonDataType.Primitive:
                writer.BeginBlock();
                if (isUtf8)
                {
                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}, span.Slice(index), out int written))");
                }
                else
                {
                    writer.AppendLine($"if (!{valueAccessor}.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                }
                writer.BeginBlock();
                writer.AppendLine("throw new System.Exception(\"Buffer too small (Primitive)\");");
                writer.EndBlock();
                writer.AppendLine("index += written;");
                writer.EndBlock();
                break;

            case GenJsonDataType.Boolean:
                writer.AppendLine($"if ({valueAccessor})");
                writer.BeginBlock();
                writer.AppendLine(isUtf8
                    ? "span[index++] = (byte)'t'; span[index++] = (byte)'r'; span[index++] = (byte)'u'; span[index++] = (byte)'e';"
                    : "span[index++] = 't'; span[index++] = 'r'; span[index++] = 'u'; span[index++] = 'e';");
                writer.EndBlock();
                writer.AppendLine("else");
                writer.BeginBlock();
                writer.AppendLine(isUtf8
                    ? "span[index++] = (byte)'f'; span[index++] = (byte)'a'; span[index++] = (byte)'l'; span[index++] = (byte)'s'; span[index++] = (byte)'e';"
                    : "span[index++] = 'f'; span[index++] = 'a'; span[index++] = 'l'; span[index++] = 's'; span[index++] = 'e';");
                writer.EndBlock();
                break;

            case GenJsonDataType.Char:
                writer.AppendLine($"global::GenJson.GenJsonWriter.WriteChar(span, ref index, {valueAccessor});");
                break;

            case GenJsonDataType.String:
                writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, {valueAccessor});");
                break;

            case GenJsonDataType.FloatingPoint fp:
                writer.BeginBlock();
                string? floatType = fp.TypeName.EndsWith("Double") || fp.TypeName.EndsWith("double") ? "double" :
                                    fp.TypeName.EndsWith("Single") || fp.TypeName.EndsWith("float") ? "float" : null;

                if (floatType != null)
                {
                    writer.AppendLine($"bool isSpecial = {floatType}.IsNaN({valueAccessor}) || {floatType}.IsInfinity({valueAccessor});");
                    writer.AppendLine($"if (isSpecial) {(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';")}");
                }

                string fmt = (!fp.TypeName.EndsWith("Decimal") && !fp.TypeName.EndsWith("decimal")) ? "R" : "G";
                if (isUtf8)
                {
                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}, span.Slice(index), out int written, new global::System.Buffers.StandardFormat('{fmt}')))");
                }
                else
                {
                    writer.AppendLine($"if (!{valueAccessor}.TryFormat(span.Slice(index), out int written, \"{fmt}\", System.Globalization.CultureInfo.InvariantCulture))");
                }
                writer.BeginBlock();
                writer.AppendLine("throw new System.Exception(\"Buffer too small (FloatingPoint)\");");
                writer.EndBlock();
                writer.AppendLine("index += written;");

                if (floatType != null)
                {
                    writer.AppendLine($"if (isSpecial) {(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';")}");
                }
                writer.EndBlock();
                break;

            case GenJsonDataType.Uri:
                writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, {valueAccessor}.OriginalString);");
                break;

            case GenJsonDataType.Guid:
            case GenJsonDataType.TimeSpan:
            case GenJsonDataType.DateTime:
            case GenJsonDataType.DateTimeOffset:
                writer.BeginBlock();
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                if (isUtf8)
                {
                    // Guid, DateTime, DateTimeOffset, TimeSpan supported.
                    char fmtChar = type switch
                    {
                        GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => 'O',
                        GenJsonDataType.TimeSpan => 'c',
                        GenJsonDataType.Guid => 'D',
                        _ => default
                    };
                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}, span.Slice(index), out int written, new global::System.Buffers.StandardFormat('{fmtChar}')))");
                }
                else
                {
                    string? fmt2 = type switch
                    {
                        GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => "O",
                        GenJsonDataType.TimeSpan => "c",
                        _ => null
                    };
                    writer.AppendLine(fmt2 != null
                        ? $"if (!{valueAccessor}.TryFormat(span.Slice(index), out int written, \"{fmt2}\", System.Globalization.CultureInfo.InvariantCulture))"
                        : $"if (!{valueAccessor}.TryFormat(span.Slice(index), out int written))");
                }
                writer.BeginBlock();
                writer.AppendLine("throw new System.Exception(\"Buffer too small (Formatted)\");");
                writer.EndBlock();
                writer.AppendLine("index += written;");
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                writer.EndBlock();
                break;

            case GenJsonDataType.Version:
                writer.BeginBlock();
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                if (isUtf8)
                {
                    writer.AppendLine("global::System.Span<char> versionBuffer = stackalloc char[64];");
                    writer.AppendLine($"if (!{valueAccessor}.TryFormat(versionBuffer, out int charsWritten))");
                    writer.BeginBlock();
                    writer.AppendLine("throw new System.Exception(\"Buffer too small (Version)\");");
                    writer.EndBlock();
                    writer.AppendLine("int bytesWritten = global::System.Text.Encoding.UTF8.GetBytes(versionBuffer.Slice(0, charsWritten), span.Slice(index));");
                    writer.AppendLine("index += bytesWritten;");
                }
                else
                {
                    writer.AppendLine($"if (!{valueAccessor}.TryFormat(span.Slice(index), out int written))");
                    writer.BeginBlock();
                    writer.AppendLine("throw new System.Exception(\"Buffer too small (Version)\");");
                    writer.EndBlock();
                    writer.AppendLine("index += written;");
                }
                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                writer.EndBlock();
                break;

            case GenJsonDataType.Object:
                writer.AppendLine($"{valueAccessor}.{writeMethod}(span, ref index, useCountOptimization);");
                break;

            case GenJsonDataType.Nullable nullable:
                writer.AppendLine($"if ({valueAccessor} is null)");
                writer.BeginBlock();
                writer.AppendLine(isUtf8
                    ? "span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';"
                    : "span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
                writer.EndBlock();
                writer.AppendLine("else");
                writer.BeginBlock();
                GenerateWriteJsonValue(writer, nullable.Underlying, $"{valueAccessor}.Value", depth, isUtf8);
                writer.EndBlock();
                break;

            case GenJsonDataType.Enumerable enumerable:
                {
                    writer.BeginBlock();
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)'[';" : "span[index++] = '[';");
                    string firstItemVar = $"firstItem{depth}";
                    string itemVar = $"item{depth}";
                    writer.AppendLine($"bool {firstItemVar} = true;");
                    writer.AppendLine($"foreach (var {itemVar} in {valueAccessor})");
                    writer.BeginBlock();
                    writer.AppendLine($"if (!{firstItemVar})");
                    writer.BeginBlock();
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                    writer.EndBlock();
                    writer.AppendLine($"{firstItemVar} = false;");
                    if (!enumerable.IsElementValueType && enumerable.ElementType is not GenJsonDataType.Nullable)
                    {
                        writer.AppendLine($"if ({itemVar} is null)");
                        writer.BeginBlock();
                        writer.AppendLine(isUtf8
                            ? "span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';"
                            : "span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
                        writer.EndBlock();
                        writer.AppendLine("else");
                        writer.BeginBlock();
                        GenerateWriteJsonValue(writer, enumerable.ElementType, itemVar, depth + 1, isUtf8);
                        writer.EndBlock();
                    }
                    else
                    {
                        GenerateWriteJsonValue(writer, enumerable.ElementType, itemVar, depth + 1, isUtf8);
                    }
                    writer.EndBlock(); // end foreach
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)']';" : "span[index++] = ']';");
                    writer.EndBlock(); // end block
                }
                break;

            case GenJsonDataType.Dictionary dictionary:
                {
                    writer.BeginBlock();
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)'{';" : "span[index++] = '{';");
                    string firstItemVarDict = $"firstItem{depth}";
                    string kvpVar = $"kvp{depth}";
                    writer.AppendLine($"bool {firstItemVarDict} = true;");
                    writer.AppendLine($"foreach (var {kvpVar} in {valueAccessor})");
                    writer.BeginBlock();
                    writer.AppendLine($"if (!{firstItemVarDict})");
                    writer.BeginBlock();
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                    writer.EndBlock();
                    writer.AppendLine($"{firstItemVarDict} = false;");

                    // Key
                    switch (dictionary.KeyType)
                    {
                        case GenJsonDataType.CustomConverter customKeyConverter:
                            writer.AppendLine($"{customKeyConverter.ConverterTypeName}.{writeMethod}(span, ref index, {kvpVar}.Key);");
                            break;
                        case GenJsonDataType.Enum en:
                            EnumEmitter.GenerateEnumWriteLogic(writer, en, $"{kvpVar}.Key", isUtf8, forceQuotes: true);
                            break;
                        case GenJsonDataType.Uri:
                            writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, {kvpVar}.Key.OriginalString);");
                            break;
                        case GenJsonDataType.Version:
                            {
                                string keyVal = $"{kvpVar}.Key";
                                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                writer.BeginBlock();
                                if (isUtf8)
                                {
                                    writer.AppendLine("global::System.Span<char> versionBuffer = stackalloc char[64];");
                                    writer.AppendLine($"if (!{keyVal}.TryFormat(versionBuffer, out int charsWritten)) throw new System.Exception(\"Buffer too small (Key)\");");
                                    writer.AppendLine("int bytesWritten = global::System.Text.Encoding.UTF8.GetBytes(versionBuffer.Slice(0, charsWritten), span.Slice(index));");
                                    writer.AppendLine("index += bytesWritten;");
                                }
                                else
                                {
                                    writer.AppendLine($"if (!{keyVal}.TryFormat(span.Slice(index), out int written)) throw new System.Exception(\"Buffer too small (Key)\");");
                                    writer.AppendLine("index += written;");
                                }
                                writer.EndBlock();
                                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                break;
                            }
                        case GenJsonDataType.Primitive:
                        case GenJsonDataType.FloatingPoint:
                        case GenJsonDataType.Guid:
                        case GenJsonDataType.DateTime:
                        case GenJsonDataType.TimeSpan:
                        case GenJsonDataType.DateTimeOffset:
                            {
                                string keyVal = $"{kvpVar}.Key";
                                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                writer.BeginBlock();
                                if (isUtf8)
                                {
                                    char fmtChar2 = dictionary.KeyType switch
                                    {
                                        GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => 'O',
                                        GenJsonDataType.TimeSpan => 'c',
                                        GenJsonDataType.Guid => 'D',
                                        GenJsonDataType.FloatingPoint fp2 when !fp2.TypeName.EndsWith("Decimal") => 'R',
                                        GenJsonDataType.FloatingPoint => 'G',
                                        _ => 'G'
                                    };
                                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({keyVal}, span.Slice(index), out int written, new global::System.Buffers.StandardFormat('{fmtChar2}')))");
                                }
                                else
                                {
                                    string? fmtKey = dictionary.KeyType switch
                                    {
                                        GenJsonDataType.FloatingPoint fp => !fp.TypeName.EndsWith("Decimal") ? "R" : "G",
                                        GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => "O",
                                        GenJsonDataType.TimeSpan => "c",
                                        _ => null
                                    };
                                    writer.AppendLine(fmtKey != null
                                        ? $"if (!{keyVal}.TryFormat(span.Slice(index), out int written, \"{fmtKey}\", System.Globalization.CultureInfo.InvariantCulture))"
                                        : $"if (!{keyVal}.TryFormat(span.Slice(index), out int written))");
                                }
                                writer.BeginBlock();
                                writer.AppendLine("throw new System.Exception(\"Buffer too small (Key)\");");
                                writer.EndBlock();
                                writer.AppendLine("index += written;");
                                writer.EndBlock();
                                writer.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                break;
                            }
                        case GenJsonDataType.Boolean:
                            if (isUtf8)
                            {
                                writer.AppendLine($"if ({kvpVar}.Key) {{ span[index++] = (byte)'\"'; span[index++] = (byte)'t'; span[index++] = (byte)'r'; span[index++] = (byte)'u'; span[index++] = (byte)'e'; span[index++] = (byte)'\"'; }}");
                                writer.AppendLine("else { span[index++] = (byte)'\"'; span[index++] = (byte)'f'; span[index++] = (byte)'a'; span[index++] = (byte)'l'; span[index++] = (byte)'s'; span[index++] = (byte)'e'; span[index++] = (byte)'\"'; }");
                            }
                            else
                            {
                                writer.AppendLine($"if ({kvpVar}.Key) {{ span[index++] = '\"'; span[index++] = 't'; span[index++] = 'r'; span[index++] = 'u'; span[index++] = 'e'; span[index++] = '\"'; }}");
                                writer.AppendLine("else { span[index++] = '\"'; span[index++] = 'f'; span[index++] = 'a'; span[index++] = 'l'; span[index++] = 's'; span[index++] = 'e'; span[index++] = '\"'; }");
                            }
                            break;
                        case GenJsonDataType.Char:
                            writer.AppendLine($"global::GenJson.GenJsonWriter.WriteChar(span, ref index, {kvpVar}.Key);");
                            break;
                        case GenJsonDataType.String:
                            writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, {kvpVar}.Key);");
                            break;
                        default:
                            writer.AppendLine($"global::GenJson.GenJsonWriter.WriteString(span, ref index, {kvpVar}.Key.ToString());");
                            break;
                    }

                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)':';" : "span[index++] = ':';");

                    // Value
                    if (!dictionary.IsValueValueType && dictionary.ValueType is not GenJsonDataType.Nullable)
                    {
                        writer.AppendLine($"if ({kvpVar}.Value is null)");
                        writer.BeginBlock();
                        writer.AppendLine(isUtf8
                            ? "span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';"
                            : "span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
                        writer.EndBlock();
                        writer.AppendLine("else");
                        writer.BeginBlock();
                        GenerateWriteJsonValue(writer, dictionary.ValueType, $"{kvpVar}.Value", depth + 1, isUtf8);
                        writer.EndBlock();
                    }
                    else
                    {
                        GenerateWriteJsonValue(writer, dictionary.ValueType, $"{kvpVar}.Value", depth + 1, isUtf8);
                    }

                    writer.EndBlock(); // end foreach
                    writer.AppendLine(isUtf8 ? "span[index++] = (byte)'}';" : "span[index++] = '}';");
                    writer.EndBlock(); // end block
                }
                break;

            case GenJsonDataType.Enum enumType:
                EnumEmitter.GenerateEnumWriteLogic(writer, enumType, valueAccessor, isUtf8, forceQuotes: false);
                break;

            case GenJsonDataType.CustomConverter customConverter:
                writer.Append($"{customConverter.ConverterTypeName}.{writeMethod}(span, ref index, {valueAccessor}");
                if (customConverter.IsValueType && customConverter.IsNullable) writer.Append(".Value");
                writer.AppendLine(");");
                break;
        }
    }
}

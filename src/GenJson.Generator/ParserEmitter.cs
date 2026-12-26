using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GenJson.Generator;

internal static class ParserEmitter
{
    internal static void GenerateFromJson(IndentedCodeWriter writer, ClassData data, string newModifier, bool isUtf8)
    {
        string inputType = isUtf8 ? "System.ReadOnlySpan<byte>" : "System.ReadOnlySpan<char>";
        string methodName = isUtf8 ? "FromJsonUtf8" : "FromJson";
        string parseMethod = isUtf8 ? "ParseUtf8" : "Parse";

        writer.AppendLine($"public static {newModifier}{data.ClassName}? {methodName}({inputType} json, bool useCountOptimization = false)");
        writer.BeginBlock();
        writer.AppendLine("int index = 0;");
        writer.AppendLine($"return {parseMethod}(json, ref index, useCountOptimization);");
        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateTryFromJson(IndentedCodeWriter writer, ClassData data, string newModifier, bool isUtf8)
    {
        string inputType = isUtf8 ? "System.ReadOnlySpan<byte>" : "System.ReadOnlySpan<char>";
        string methodName = isUtf8 ? "TryFromJsonUtf8" : "TryFromJson";
        string fromJsonMethod = isUtf8 ? "FromJsonUtf8" : "FromJson";
        bool isStruct = data.Keyword.Contains("struct");
        string nullableSuffix = isStruct ? "" : "?";

        writer.AppendLine($"public static {newModifier}bool {methodName}({inputType} json, bool useCountOptimization, out {data.ClassName}{nullableSuffix} result)");
        writer.BeginBlock();
        writer.AppendLine($"var parsed = {fromJsonMethod}(json, useCountOptimization);");
        writer.AppendLine("if (parsed != null)");
        writer.BeginBlock();
        writer.AppendLine(isStruct ? "result = parsed.Value;" : "result = parsed;");
        writer.AppendLine("return true;");
        writer.EndBlock();
        writer.AppendLine("result = default;");
        writer.AppendLine("return false;");
        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateParse(IndentedCodeWriter writer, ClassData data, IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string spanType = isUtf8 ? "System.ReadOnlySpan<byte>" : "System.ReadOnlySpan<char>";
        string methodName = isUtf8 ? "ParseUtf8" : "Parse";
        const string parserPrefix = "TryParse";

        writer.AppendLine($"internal static {newModifier}{data.ClassName}? {methodName}({spanType} json, ref int index, bool useCountOptimization = false)");
        writer.BeginBlock();

        // Ensure Expect '{'
        writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)'{'" : "'{'")}))");
        writer.Indent();
        writer.AppendLine("return null;");
        writer.Unindent();
        writer.AppendLine();

        // Cached Byte arrays for Utf8 keys
        if (isUtf8)
        {
            foreach (var prop in allProperties)
            {
                var bytes = Encoding.UTF8.GetBytes(prop.JsonName);
                writer.AppendLine($"System.ReadOnlySpan<byte> _Utf8{prop.Name} = new byte[] {{ {string.Join(", ", bytes)} }};");

                if (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
                {
                    var countBytes = Encoding.UTF8.GetBytes("$" + prop.JsonName);
                    writer.AppendLine($"System.ReadOnlySpan<byte> _Utf8_count_{prop.Name} = new byte[] {{ {string.Join(", ", countBytes)} }};");
                }
            }
            if (data.PolymorphicDiscriminatorProp != null)
            {
                var bytes = Encoding.UTF8.GetBytes(data.PolymorphicDiscriminatorProp);
                writer.AppendLine($"System.ReadOnlySpan<byte> _Utf8_type = new byte[] {{ {string.Join(", ", bytes)} }};");
            }
            writer.AppendLine();
        }

        // Polymorphic Discriminator Logic
        if (data.DerivedTypes.Value.Count > 0)
        {
            var discName = data.PolymorphicDiscriminatorProp ?? "$type";
            // Optimization: If discriminator is first or early, we can shortcut to derived parser.
            // But we need to scan for it or just check if next property is it.
            // For now, let's just attempt to find it proactively if we suspect derived type?
            // Actually, simplest is to just parse normally and if we encounter discriminator, switch?
            // But constructor structure requires values.
            // Strategy:
            // 1. Scan for discriminator property first (inefficient but correct for polymorphism without rewriting parser flow completely).
            // 2. Or assume if it exists it is first? JSON standard doesn't guarantee order.
            // Let's stick to the previous logic which seemed to try to find property.

            writer.AppendLine($"if (global::GenJson.GenJsonParser.TryFindProperty(json, index - 1, \"{KeyEncoder.EscapeCSharpStringLiteral(discName)}\", out var valIndex))");
            writer.BeginBlock();
            writer.AppendLine("int tempIndex = valIndex;");
            writer.AppendLine("if (tempIndex < json.Length)");
            writer.BeginBlock();
            string cType = isUtf8 ? "byte" : "char";
            writer.AppendLine($"{cType} c = json[tempIndex];");
            writer.AppendLine(isUtf8 ? "if (c == (byte)'\"')" : "if (c == '\"')");
            writer.BeginBlock();

            foreach (var derived in data.DerivedTypes.Value.Where(d => !d.IsIntDiscriminator))
            {
                writer.AppendLine($"if (global::GenJson.GenJsonParser.MatchesKey(json, ref tempIndex, \"{KeyEncoder.EscapeCSharpStringLiteral(derived.DiscriminatorValue)}\"))");
                writer.BeginBlock();
                writer.AppendLine("int i = index - 1;");
                writer.AppendLine($"var result = {derived.TypeName}.{methodName}(json, ref i, useCountOptimization);");
                writer.AppendLine("index = i;");
                writer.AppendLine("return result;");
                writer.EndBlock();
            }
            writer.EndBlock();

            writer.AppendLine(isUtf8
                ? "else if ((c >= (byte)'0' && c <= (byte)'9') || c == (byte)'-')"
                : "else if (char.IsDigit(c) || c == '-')");
            writer.BeginBlock();
            writer.AppendLine($"if (global::GenJson.GenJsonParser.{parserPrefix}Int(json, ref tempIndex, out int iVal))");
            writer.BeginBlock();
            if (data.DerivedTypes.Value.Any(d => d.IsIntDiscriminator))
            {
                writer.AppendLine("switch (iVal)");
                writer.BeginBlock();
                foreach (var derived in data.DerivedTypes.Value.Where(d => d.IsIntDiscriminator))
                {
                    writer.AppendLine($"case {derived.DiscriminatorValue}:");
                    writer.BeginBlock();
                    writer.AppendLine("int i = index - 1;");
                    writer.AppendLine($"var result = {derived.TypeName}.{methodName}(json, ref i, useCountOptimization);");
                    writer.AppendLine("index = i;");
                    writer.AppendLine("return result;");
                    writer.EndBlock();
                }
                writer.EndBlock();
            }
            writer.EndBlock();
            writer.EndBlock();

            writer.EndBlock();
            writer.EndBlock();
            writer.AppendLine();
        }

        // Locals for properties
        foreach (var prop in allProperties)
        {
            writer.Append(prop.TypeName);
            if (prop.IsNullable) writer.Append('?');
            writer.AppendLine($" _{prop.Name} = default;");

            if (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
            {
                writer.AppendLine($"int _{prop.Name}_count = -1;");
            }

            if (data.IsNullableContext && !prop.IsNullable)
            {
                writer.AppendLine($"bool _found{prop.Name} = false;");
            }
        }
        writer.AppendLine();

        writer.AppendLine("bool _closed = false;");
        writer.AppendLine("while (index < json.Length)");
        writer.BeginBlock();

        writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)'}'" : "'}'")})");
        writer.BeginBlock();
        writer.AppendLine("index++;");
        writer.AppendLine("_closed = true;");
        writer.AppendLine("break;");
        writer.EndBlock();

        // Parse Key
        writer.AppendLine("// Parse Key");
        writer.AppendLine("bool _parsedAny = false;");

        // Optimization: Linear independent ifs
        foreach (var prop in allProperties)
        {
            if (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
            {
                if (isUtf8)
                {
                    writer.AppendLine($"if (useCountOptimization && global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral("$" + prop.JsonName)}\", _Utf8_count_{prop.Name}))");
                }
                else
                {
                    writer.AppendLine($"if (useCountOptimization && global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral("$" + prop.JsonName)}\"))");
                }
                writer.BeginBlock();
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
                if (isUtf8)
                {
                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse(json.Slice(index), out _{prop.Name}_count, out int consumed)) return null; index += consumed;");
                }
                else
                {
                    writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseInt(json, ref index, out _{prop.Name}_count)) return null;");
                }
                writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
                writer.AppendLine("_parsedAny = true;");
                writer.EndBlock();
            }

            if (isUtf8)
            {
                writer.AppendLine($"if (global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral(prop.JsonName)}\", _Utf8{prop.Name}))");
            }
            else
            {
                writer.AppendLine($"if (global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral(prop.JsonName)}\"))");
            }
            writer.BeginBlock();
            writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");

            string? explicitCountVar = (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
                ? $"(useCountOptimization ? _{prop.Name}_count : -1)"
                : null;

            if (prop.IsNullable)
            {
                writer.AppendLine("if (global::GenJson.GenJsonParser.TryParseNull(json, ref index))");
                writer.BeginBlock();
                writer.AppendLine($"_{prop.Name} = null;");
                writer.EndBlock();
                writer.AppendLine("else");
                writer.BeginBlock();
                GenerateParseValue(writer, prop.Type, "_" + prop.Name, 0, isUtf8, explicitCountVar);
                writer.EndBlock();
            }
            else
            {
                GenerateParseValue(writer, prop.Type, "_" + prop.Name, 0, isUtf8, explicitCountVar);
            }

            if (data.IsNullableContext && !prop.IsNullable)
            {
                writer.AppendLine($"_found{prop.Name} = true;");
            }
            writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
            writer.AppendLine("_parsedAny = true;");
            writer.EndBlock();
        }

        if (data.PolymorphicDiscriminatorProp != null)
        {
            if (isUtf8)
            {
                writer.AppendLine($"if (global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral(data.PolymorphicDiscriminatorProp)}\", _Utf8_type))");
            }
            else
            {
                writer.AppendLine($"if (global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"{KeyEncoder.EscapeCSharpStringLiteral(data.PolymorphicDiscriminatorProp)}\"))");
            }
            writer.BeginBlock();
            writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
            writer.AppendLine("global::GenJson.GenJsonParser.TrySkipValue(json, ref index);");
            writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
            writer.AppendLine("_parsedAny = true;");
            writer.EndBlock();
        }

        writer.AppendLine("if (!_parsedAny)");
        writer.BeginBlock();
        writer.AppendLine("if (!global::GenJson.GenJsonParser.TrySkipString(json, ref index)) return null;");
        writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
        writer.AppendLine("if (!global::GenJson.GenJsonParser.TrySkipValue(json, ref index)) return null;");
        writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
        writer.EndBlock();

        writer.EndBlock(); // End While

        writer.AppendLine("if (!_closed) return null;");

        // Validation & Return
        if (data.IsNullableContext)
        {
            foreach (var prop in allProperties)
            {
                if (!prop.IsNullable)
                {
                    writer.AppendLine($"if (!_found{prop.Name}) return null;");
                }
            }
        }

        if (data.IsAbstract)
        {
            writer.AppendLine("return null;");
            writer.EndBlock();
            writer.AppendLine();
            return;
        }

        writer.Append($"return new {data.ClassName}");

        var ctorArgs = data.ConstructorArgs.Value;
        if (ctorArgs.Count > 0)
        {
            writer.AppendLine("(");
            writer.Indent();
            for (int i = 0; i < ctorArgs.Count; i++)
            {
                var prop = ctorArgs[i];
                writer.Append($"{prop.ConstructorParamName ?? prop.Name}: _{prop.Name}");
                if (i < ctorArgs.Count - 1) writer.AppendLine(",");
                else writer.AppendLine();
            }
            writer.Unindent();
            writer.Append(")");
        }
        else
        {
            writer.Append("()");
        }

        var initProps = data.InitProperties.Value;
        if (initProps.Count > 0)
        {
            writer.AppendLine();
            writer.BeginBlock();
            foreach (var prop in initProps)
            {
                writer.AppendLine($"{prop.Name} = _{prop.Name},");
            }
            writer.EndBlock(";");
        }
        else
        {
            writer.AppendLine(";");
        }

        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateParseValue(IndentedCodeWriter writer, GenJsonDataType type, string targetVar, int depth, bool isUtf8, string? explicitCountVar = null)
    {
        string parseMethod = isUtf8 ? "ParseUtf8" : "Parse";
        const string parserPrefix = "TryParse";

        switch (type)
        {
            case GenJsonDataType.CustomConverter customConverter:
                {
                    string fromJsonCall = isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);";
                    if (customConverter.IsNullable && !customConverter.IsValueType)
                    {
                        writer.AppendLine($"{targetVar} = {customConverter.ConverterTypeName}{fromJsonCall}");
                    }
                    else if (!customConverter.IsNullable && !customConverter.IsValueType)
                    {
                        writer.AppendLine($"{targetVar} = {customConverter.ConverterTypeName}{fromJsonCall}");
                        writer.AppendLine($"if ({targetVar} == null) return null;");
                    }
                    else
                    {
                        writer.AppendLine($"var tempCustom{depth} = {customConverter.ConverterTypeName}{fromJsonCall}");
                        if (!customConverter.IsNullable)
                        {
                            writer.AppendLine($"if (tempCustom{depth} == null) return null;");
                        }
                        writer.AppendLine(customConverter.IsNullable
                            ? $"{targetVar} = tempCustom{depth};"
                            : $"{targetVar} = ({customConverter.ExpectedTypeName})tempCustom{depth};");
                    }
                }
                break;

            case GenJsonDataType.Boolean:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}Boolean(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.String:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}String(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.Char:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}Char(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.FloatingPoint p:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}{TypeClassifier.GetPrimitiveParserName(p.TypeName)}(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.Guid:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseGuid(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.DateTime:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseDateTime(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.TimeSpan:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseTimeSpan(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.DateTimeOffset:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseDateTimeOffset(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.Version:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseVersion(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.Uri:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseUri(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.Enum en:
                EnumEmitter.GenerateEnumParseLogic(writer, en, targetVar, isUtf8);
                break;

            case GenJsonDataType.Primitive p:
                writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}{TypeClassifier.GetPrimitiveParserName(p.TypeName)}(json, ref index, out {targetVar})) return null;");
                break;

            case GenJsonDataType.Object o:
                writer.AppendLine($"{targetVar} = {o.TypeName}.{parseMethod}(json, ref index, useCountOptimization);");
                writer.AppendLine($"if ({targetVar} == null) return null;");
                break;

            case GenJsonDataType.Nullable n:
                writer.AppendLine($"if (global::GenJson.GenJsonParser.{parserPrefix}Null(json, ref index))");
                writer.BeginBlock();
                //NOTE: This is not really necessary now
                writer.AppendLine($"{targetVar} = null;");
                writer.EndBlock();
                writer.AppendLine("else");
                writer.BeginBlock();
                GenerateParseValue(writer, n.Underlying, targetVar, depth, isUtf8, explicitCountVar);
                writer.EndBlock();
                break;

            case GenJsonDataType.Enumerable e:
                {
                    writer.BeginBlock();

                    var listVar = $"list{depth}";
                    writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)'['" : "'['")})) return null;");

                    string countVar = $"count{depth}";
                    if (explicitCountVar != null)
                    {
                        writer.AppendLine($"int {countVar} = ({explicitCountVar} >= 0) ? {explicitCountVar} : global::GenJson.GenJsonParser.CountListItems(json, index);");
                    }
                    else
                    {
                        writer.AppendLine($"var {countVar} = global::GenJson.GenJsonParser.CountListItems(json, index);");
                    }

                    if (e.IsArray)
                    {
                        string ctorType = e.ElementTypeName;
                        int arrayRankStart = -1;
                        int genericDepth = 0;
                        for (int i = 0; i < ctorType.Length; i++)
                        {
                            if (ctorType[i] == '<') genericDepth++;
                            else if (ctorType[i] == '>') genericDepth--;
                            else if (genericDepth == 0 && ctorType[i] == '[' && i + 1 < ctorType.Length && ctorType[i + 1] == ']')
                            {
                                arrayRankStart = i;
                                break;
                            }
                        }
                        if (arrayRankStart >= 0)
                        {
                            writer.AppendLine($"var {listVar} = new {ctorType.Substring(0, arrayRankStart)}[{countVar}]{ctorType.Substring(arrayRankStart)};");
                        }
                        else
                        {
                            writer.AppendLine($"var {listVar} = new {ctorType}[{countVar}];");
                        }
                    }
                    else if (e.HasCapacityConstructor)
                    {
                        writer.AppendLine($"var {listVar} = new {e.ConstructionTypeName}({countVar});");
                    }
                    else
                    {
                        writer.AppendLine($"var {listVar} = new {e.ConstructionTypeName}();");
                    }

                    string itemIndexVar = $"itemIndex{depth}";
                    if (e.IsArray)
                    {
                        writer.AppendLine($"var {itemIndexVar} = 0;");
                    }
                    string closedVar = $"_closed{depth}";
                    writer.AppendLine($"bool {closedVar} = false;");
                    writer.AppendLine("while (index < json.Length)");
                    writer.BeginBlock();

                    writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)']'" : "']'")})");
                    writer.BeginBlock();
                    if (e.IsArray)
                    {
                        writer.AppendLine($"if ({itemIndexVar} != {listVar}.Length) return null;");
                    }
                    writer.AppendLine("index++;");
                    writer.AppendLine($"{targetVar} = {listVar};");
                    writer.AppendLine($"{closedVar} = true;");
                    writer.AppendLine("break;");
                    writer.EndBlock();

                    if (e.IsArray)
                    {
                        writer.AppendLine($"if ({itemIndexVar} >= {listVar}.Length) return null;");
                    }

                    string itemVar = $"item{depth}";
                    writer.Append(e.ElementTypeName);
                    if (!e.IsElementValueType && !e.ElementTypeName.EndsWith("?")) writer.Append('?');
                    writer.AppendLine($" {itemVar} = default;");

                    if (!e.IsElementValueType && e.ElementType is not GenJsonDataType.Nullable)
                    {
                        writer.AppendLine("if (global::GenJson.GenJsonParser.TryParseNull(json, ref index))");
                        writer.BeginBlock();
                        writer.AppendLine($"{itemVar} = default;");
                        writer.EndBlock();
                        writer.AppendLine("else");
                        writer.BeginBlock();
                        GenerateParseValue(writer, e.ElementType, itemVar, depth + 1, isUtf8, null);
                        writer.EndBlock();
                    }
                    else
                    {
                        GenerateParseValue(writer, e.ElementType, itemVar, depth + 1, isUtf8, null);
                    }

                    string nullForgiving = !e.IsElementValueType ? "!" : "";
                    if (e.IsArray)
                    {
                        writer.AppendLine($"{listVar}[{itemIndexVar}++] = {itemVar}{nullForgiving};");
                    }
                    else
                    {
                        writer.AppendLine($"{listVar}.Add({itemVar}{nullForgiving});");
                    }

                    writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")})");
                    writer.BeginBlock();
                    writer.AppendLine("index++;");
                    writer.EndBlock();

                    writer.EndBlock();
                    writer.AppendLine($"if (!{closedVar}) return null;");
                    writer.EndBlock();
                }
                break;

            case GenJsonDataType.Dictionary d:
                {
                    writer.BeginBlock();

                    writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)'{'" : "'{'")})) return null;");

                    string countVar = $"count{depth}";
                    if (explicitCountVar != null)
                    {
                        writer.AppendLine($"int {countVar} = ({explicitCountVar} >= 0) ? {explicitCountVar} : global::GenJson.GenJsonParser.CountDictionaryItems(json, index);");
                    }
                    else
                    {
                        writer.AppendLine($"var {countVar} = global::GenJson.GenJsonParser.CountDictionaryItems(json, index);");
                    }

                    string dictVar = $"dict{depth}";
                    writer.AppendLine(d.HasCapacityConstructor
                        ? $"var {dictVar} = new {d.ConstructionTypeName}({countVar});"
                        : $"var {dictVar} = new {d.ConstructionTypeName}();");

                    string closedVar = $"_closed{depth}";
                    writer.AppendLine($"bool {closedVar} = false;");

                    writer.AppendLine("while (index < json.Length)");
                    writer.BeginBlock();

                    writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)'}'" : "'}'")})");
                    writer.BeginBlock();
                    writer.AppendLine("index++;");
                    writer.AppendLine($"{targetVar} = {dictVar};");
                    writer.AppendLine($"{closedVar} = true;");
                    writer.AppendLine("break;");
                    writer.EndBlock();

                    bool keyAlwaysInvalid = d.KeyType is GenJsonDataType.Enum emptyEnumKey
                        && !emptyEnumKey.AsString
                        && !emptyEnumKey.IsFlags
                        && emptyEnumKey.DistinctMembers.Value.Count == 0;

                    string keyVar = $"key{depth}";
                    if (!keyAlwaysInvalid)
                    {
                        writer.AppendLine($"{d.KeyTypeName} {keyVar} = default!;");
                    }

                    if (d.KeyType is GenJsonDataType.CustomConverter customKeyConverter)
                    {
                        string fromJsonCall = isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);";
                        if (customKeyConverter.IsNullable || !customKeyConverter.IsValueType)
                        {
                            writer.AppendLine($"{keyVar} = {customKeyConverter.ConverterTypeName}{fromJsonCall}");
                            writer.AppendLine($"if ({keyVar} == null) return null;");
                        }
                        else
                        {
                            writer.AppendLine($"var tempKeyCustom{depth} = {customKeyConverter.ConverterTypeName}{fromJsonCall}");
                            writer.AppendLine($"if (tempKeyCustom{depth} == null) return null;");
                            writer.AppendLine($"{keyVar} = ({customKeyConverter.ExpectedTypeName})tempKeyCustom{depth};");
                        }

                        writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
                    }
                    else
                    {
                        string keyStrVar = $"keyStr{depth}";
                        string escapedVar = $"escaped{depth}";
                        writer.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}StringSpan(json, ref index, out var {keyStrVar}, out var {escapedVar})) return null;");

                        if (d.KeyType is not (GenJsonDataType.String or GenJsonDataType.Uri or GenJsonDataType.Char))
                        {
                            writer.AppendLine($"if ({escapedVar}) return null;");
                        }

                        writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");

                        string skipInvalidDictionaryEnumKey = d.KeyType is GenJsonDataType.Enum enumKeyTypeForFallback && enumKeyTypeForFallback.FallbackValue != null
                            ? $"{{ global::GenJson.GenJsonParser.TrySkipValue(json, ref index); if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++; continue; }}"
                            : "return null;";

                        if (d.KeyType is GenJsonDataType.Enum enumKeyType)
                        {
                            if (enumKeyType.AsString)
                            {
                                var members = enumKeyType.Members.Value;
                                if (members.Count == 0)
                                {
                                    writer.AppendLine(skipInvalidDictionaryEnumKey);
                                }
                                else
                                {
                                    var groups = members
                                        .GroupBy(m => isUtf8 ? Encoding.UTF8.GetByteCount(m) : m.Length)
                                        .OrderBy(g => g.Key);
                                    int mIdx = 0;

                                    writer.AppendLine($"switch ({keyStrVar}.Length)");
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
                                                writer.AppendLine($"global::System.ReadOnlySpan<byte> expectedDictEnum_{depth}_{mIdx++} = new byte[] {{ {utf8BytesStr} }};");
                                            }
                                            int checkIdx = startIdx;
                                            bool firstInGroup = true;
                                            foreach (var member in groupMembers)
                                            {
                                                if (!firstInGroup) writer.Append("else ");
                                                writer.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual({keyStrVar}, expectedDictEnum_{depth}_{checkIdx++})) {keyVar} = {enumKeyType.TypeName}.{member};");
                                                firstInGroup = false;
                                            }
                                            writer.AppendLine($"else {skipInvalidDictionaryEnumKey}");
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
                                                writer.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual({keyStrVar}, global::System.MemoryExtensions.AsSpan(\"{member}\"))) {keyVar} = {enumKeyType.TypeName}.{member};");
                                                firstInGroup = false;
                                            }
                                            writer.AppendLine($"else {skipInvalidDictionaryEnumKey}");
                                            writer.AppendLine("break;");
                                            writer.Unindent();
                                        }
                                    }
                                    writer.AppendLine("default:");
                                    writer.Indent();
                                    writer.AppendLine(skipInvalidDictionaryEnumKey);
                                    writer.Unindent();
                                    writer.EndBlock();
                                }
                            }
                            else
                            {
                                if (keyAlwaysInvalid)
                                {
                                    writer.AppendLine(skipInvalidDictionaryEnumKey);
                                }
                                else
                                {
                                    writer.AppendLine($"{enumKeyType.UnderlyingType} dictEnumVal{depth};");
                                    if (isUtf8)
                                    {
                                        writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out dictEnumVal{depth}, out _)) {skipInvalidDictionaryEnumKey}");
                                    }
                                    else
                                    {
                                        writer.AppendLine($"if (!{enumKeyType.UnderlyingType}.TryParse({keyStrVar}, out dictEnumVal{depth})) {skipInvalidDictionaryEnumKey}");
                                    }
                                    if (!enumKeyType.IsFlags)
                                    {
                                        writer.AppendLine($"switch (({enumKeyType.TypeName})dictEnumVal{depth})");
                                        writer.BeginBlock();
                                        foreach (var member in enumKeyType.DistinctMembers.Value)
                                        {
                                            writer.AppendLine($"case {enumKeyType.TypeName}.{member}:");
                                        }
                                        writer.Indent();
                                        writer.AppendLine("break;");
                                        writer.Unindent();
                                        writer.AppendLine("default:");
                                        writer.Indent();
                                        writer.AppendLine(skipInvalidDictionaryEnumKey);
                                        writer.Unindent();
                                        writer.EndBlock();
                                    }
                                    writer.AppendLine($"{keyVar} = ({enumKeyType.TypeName})dictEnumVal{depth};");
                                }
                            }
                        }
                        else
                        {
                            switch (d.KeyType)
                            {
                                case GenJsonDataType.Uri:
                                    {
                                        string uriKeyStr = isUtf8
                                            ? $"({escapedVar} ? global::GenJson.GenJsonParser.UnescapeStringUtf8({keyStrVar}) : global::System.Text.Encoding.UTF8.GetString({keyStrVar}))"
                                            : $"({escapedVar} ? global::GenJson.GenJsonParser.UnescapeString({keyStrVar}) : new string({keyStrVar}))";
                                        writer.AppendLine($"if (!System.Uri.TryCreate({uriKeyStr}, System.UriKind.RelativeOrAbsolute, out {keyVar})) return null;");
                                    }
                                    break;
                                case GenJsonDataType.String:
                                    writer.AppendLine($"{keyVar} = {escapedVar} ? global::GenJson.GenJsonParser.{(isUtf8 ? "UnescapeStringUtf8" : "UnescapeString")}({keyStrVar}) : {(isUtf8 ? $"global::System.Text.Encoding.UTF8.GetString({keyStrVar})" : $"new string({keyStrVar})")};");
                                    break;
                                case GenJsonDataType.Char:
                                    if (isUtf8)
                                    {
                                        writer.AppendLine($"if (!{escapedVar} && {keyStrVar}.Length == 1 && {keyStrVar}[0] < 128) {{ {keyVar} = (char){keyStrVar}[0]; }}");
                                        writer.AppendLine($"else {{ var charKeyStr{depth} = {escapedVar} ? global::GenJson.GenJsonParser.UnescapeStringUtf8({keyStrVar}) : global::System.Text.Encoding.UTF8.GetString({keyStrVar}); if (charKeyStr{depth}.Length != 1) return null; {keyVar} = charKeyStr{depth}[0]; }}");
                                    }
                                    else
                                    {
                                        writer.AppendLine($"if (!{escapedVar}) {{ if ({keyStrVar}.Length != 1) return null; {keyVar} = {keyStrVar}[0]; }}");
                                        writer.AppendLine($"else {{ var charKeyStr{depth} = global::GenJson.GenJsonParser.UnescapeString({keyStrVar}); if (charKeyStr{depth}.Length != 1) return null; {keyVar} = charKeyStr{depth}[0]; }}");
                                    }
                                    break;
                                case GenJsonDataType.Primitive:
                                case GenJsonDataType.FloatingPoint:
                                case GenJsonDataType.Guid:
                                case GenJsonDataType.DateTime:
                                case GenJsonDataType.TimeSpan:
                                case GenJsonDataType.DateTimeOffset:
                                case GenJsonDataType.Version:
                                    {
                                        if (isUtf8)
                                        {
                                            if (d.KeyType is GenJsonDataType.Version)
                                            {
                                                writer.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseVersionSpan({keyStrVar}, out {keyVar})) return null;");
                                            }
                                            else
                                            {
                                                char fmtChar = d.KeyType switch
                                                {
                                                    GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => 'O',
                                                    GenJsonDataType.TimeSpan => 'c',
                                                    GenJsonDataType.Guid => 'D',
                                                    _ => default
                                                };

                                                if (fmtChar != default)
                                                {
                                                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out {keyVar}, out _, '{fmtChar}')) return null;");
                                                }
                                                else
                                                {
                                                    writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out {keyVar}, out _)) return null;");
                                                }
                                            }
                                        }
                                        else
                                        {
                                            string cultureArg = d.KeyType switch
                                            {
                                                GenJsonDataType.FloatingPoint => ", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture",
                                                GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => ", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind",
                                                _ => ""
                                            };
                                            writer.AppendLine($"if (!{d.KeyTypeName}.TryParse({keyStrVar}{cultureArg}, out {keyVar})) return null;");
                                        }
                                        break;
                                    }
                                default:
                                    if (isUtf8)
                                    {
                                        writer.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out {keyVar}, out _)) return null;");
                                    }
                                    else
                                    {
                                        writer.AppendLine($"if (!{d.KeyTypeName}.TryParse({keyStrVar}, out {keyVar})) return null;");
                                    }
                                    break;
                            }
                        }
                    }

                    if (!keyAlwaysInvalid)
                    {
                        string valVar = $"val{depth}";
                        writer.Append(d.ValueTypeName);
                        if (!d.IsValueValueType && !d.ValueTypeName.EndsWith("?")) writer.Append('?');
                        writer.AppendLine($" {valVar} = default;");

                        if (!d.IsValueValueType && d.ValueType is not GenJsonDataType.Nullable)
                        {
                            writer.AppendLine("if (global::GenJson.GenJsonParser.TryParseNull(json, ref index))");
                            writer.BeginBlock();
                            writer.AppendLine($"{valVar} = default;");
                            writer.EndBlock();
                            writer.AppendLine("else");
                            writer.BeginBlock();
                            GenerateParseValue(writer, d.ValueType, valVar, depth + 1, isUtf8, null);
                            writer.EndBlock();
                        }
                        else
                        {
                            GenerateParseValue(writer, d.ValueType, valVar, depth + 1, isUtf8, null);
                        }

                        writer.AppendLine($"{dictVar}.Add({keyVar}, {valVar}{(!d.IsValueValueType ? "!" : "")});");

                        writer.AppendLine($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")})");
                        writer.BeginBlock();
                        writer.AppendLine("index++;");
                        writer.EndBlock();
                    }

                    writer.EndBlock();
                    writer.AppendLine($"if (!{closedVar}) return null;");
                    writer.EndBlock();
                }
                break;
        }
    }
}

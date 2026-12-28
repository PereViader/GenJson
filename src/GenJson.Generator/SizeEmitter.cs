using System.Collections.Generic;
using System.Text;

namespace GenJson.Generator;

internal static class SizeEmitter
{
    internal static void GenerateCalculateJsonSize(IndentedCodeWriter writer, ClassData data, IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string methodName = isUtf8 ? "CalculateJsonSizeUtf8" : "CalculateJsonSize";
        string sizeHelper = isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8" : "global::GenJson.GenJsonSizeHelper.GetSize";

        writer.AppendLine($"public {newModifier}int {methodName}(bool useCountOptimization = false) => {methodName}(useCountOptimization, false);");
        writer.AppendLine();
        writer.AppendLine($"public {newModifier}int {methodName}(bool useCountOptimization, bool hasLeadingProperty)");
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
                var discKey = data.PolymorphicDiscriminatorProp ?? "$type";
                int overhead = KeyEncoder.GetEscapedKeyLength(discKey, isUtf8, isCount: false);
                overhead += derived.IsIntDiscriminator
                    ? derived.DiscriminatorValue.Length
                    : KeyEncoder.GetEscapedJsonStringLength(derived.DiscriminatorValue, isUtf8);
                writer.Indent();
                writer.AppendLine($"return d{derivedIdx}.{methodName}(useCountOptimization, hasLeadingProperty: true) + {overhead};");
                writer.Unindent();
            }
            writer.AppendLine("default:");
            writer.Indent();
            if (data.IsAbstract)
            {
                writer.AppendLine("global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                writer.AppendLine("return default;");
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

        writer.AppendLine("int size = 2;");
        writer.AppendLine("int propertyCount = hasLeadingProperty ? 1 : 0;");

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

            writer.AppendLine("propertyCount++;");
            if (prop.Type is GenJsonDataType.Enumerable en)
            {
                int countOverhead = KeyEncoder.GetEscapedKeyLength(prop.JsonName, isUtf8, isCount: true); // "$Name":
                writer.AppendLine("if (useCountOptimization)");
                writer.BeginBlock();
                if (en.IsArray)
                {
                    writer.AppendLine($"size += {countOverhead};");
                    writer.AppendLine($"size += {sizeHelper}({valueAccessor}.Length);");
                    writer.AppendLine("size += 1;"); // Comma
                }
                else
                {
                    writer.BeginBlock();
                    GenerateGetCollectionCount(writer, valueAccessor, en.IsArray);
                    writer.AppendLine("if (_count >= 0)");
                    writer.BeginBlock();
                    writer.AppendLine($"size += {countOverhead};");
                    writer.AppendLine($"size += {sizeHelper}(_count);");
                    writer.AppendLine("size += 1;");
                    writer.EndBlock();
                    writer.EndBlock();
                }
                writer.EndBlock();
            }
            else if (prop.Type is GenJsonDataType.Dictionary)
            {
                int countOverhead = KeyEncoder.GetEscapedKeyLength(prop.JsonName, isUtf8, isCount: true); // "$Name":
                writer.AppendLine("if (useCountOptimization)");
                writer.BeginBlock();
                writer.AppendLine($"size += {countOverhead};");
                writer.AppendLine($"size += {sizeHelper}({valueAccessor}.Count);");
                writer.AppendLine("size += 1;"); // Comma
                writer.EndBlock();
            }

            writer.AppendLine($"size += {KeyEncoder.GetEscapedKeyLength(prop.JsonName, isUtf8, isCount: false)};"); // "Key":
            GenerateSizeValue(writer, prop.Type, valueAccessor, 0, isUtf8);

            if (prop.IsNullable)
            {
                writer.EndBlock();
                writer.EndBlock();
            }
        }

        writer.AppendLine("if (propertyCount > 0) size += propertyCount - 1;");
        writer.AppendLine("return size;");
        writer.EndBlock();
        writer.AppendLine();
    }

    internal static void GenerateSizeValue(IndentedCodeWriter writer, GenJsonDataType type, string valueAccessor, int depth, bool isUtf8, bool unquoted = false)
    {
        string sizeHelper = isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8" : "global::GenJson.GenJsonSizeHelper.GetSize";
        string calcMethod = isUtf8 ? "CalculateJsonSizeUtf8" : "CalculateJsonSize";

        switch (type)
        {
            case GenJsonDataType.Primitive:
            case GenJsonDataType.Boolean:
                writer.AppendLine($"size += {sizeHelper}({valueAccessor});");
                break;

            case GenJsonDataType.FloatingPoint fp:
                writer.Append($"size += {sizeHelper}({valueAccessor})");
                if (unquoted)
                {
                    string? floatType = fp.TypeName.EndsWith("Double") || fp.TypeName.EndsWith("double") ? "double" :
                                        fp.TypeName.EndsWith("Single") || fp.TypeName.EndsWith("float") ? "float" : null;
                    if (floatType != null)
                    {
                        writer.Append($" - (({floatType}.IsNaN({valueAccessor}) || {floatType}.IsInfinity({valueAccessor})) ? 2 : 0)");
                    }
                }
                writer.AppendLine(";");
                break;

            case GenJsonDataType.Char:
            case GenJsonDataType.String:
            case GenJsonDataType.Guid:
            case GenJsonDataType.DateTime:
            case GenJsonDataType.DateTimeOffset:
            case GenJsonDataType.Version:
            case GenJsonDataType.Uri:
            case GenJsonDataType.TimeSpan:
                writer.Append($"size += {sizeHelper}({valueAccessor})");
                if (unquoted) writer.Append(" - 2");
                writer.AppendLine(";");
                break;

            case GenJsonDataType.Object:
                writer.AppendLine($"size += {valueAccessor}.{calcMethod}(useCountOptimization);");
                break;

            case GenJsonDataType.Nullable nullable:
                writer.AppendLine($"if ({valueAccessor} is null)");
                writer.BeginBlock();
                writer.AppendLine("size += 4;");
                writer.EndBlock();
                writer.AppendLine("else");
                writer.BeginBlock();
                GenerateSizeValue(writer, nullable.Underlying, $"{valueAccessor}.Value", depth, isUtf8, unquoted);
                writer.EndBlock();
                break;

            case GenJsonDataType.Enumerable enumerable:
                {
                    writer.BeginBlock();
                    writer.AppendLine("size += 2;"); // []

                    string itemVar = $"item{depth}";
                    string countVar = $"count{depth}";
                    writer.AppendLine($"int {countVar} = 0;");
                    writer.AppendLine($"foreach (var {itemVar} in {valueAccessor})");
                    writer.BeginBlock();
                    writer.AppendLine($"{countVar}++;");
                    if (!enumerable.IsElementValueType && enumerable.ElementType is not GenJsonDataType.Nullable)
                    {
                        writer.AppendLine($"if ({itemVar} is null)");
                        writer.BeginBlock();
                        writer.AppendLine("size += 4;");
                        writer.EndBlock();
                        writer.AppendLine("else");
                        writer.BeginBlock();
                        GenerateSizeValue(writer, enumerable.ElementType, itemVar, depth + 1, isUtf8);
                        writer.EndBlock();
                    }
                    else
                    {
                        GenerateSizeValue(writer, enumerable.ElementType, itemVar, depth + 1, isUtf8);
                    }
                    writer.EndBlock(); // end foreach

                    writer.AppendLine($"if ({countVar} > 1) size += {countVar} - 1;"); // Commas
                    writer.EndBlock(); // end block
                }
                break;

            case GenJsonDataType.Dictionary dictionary:
                {
                    writer.BeginBlock();
                    writer.AppendLine("size += 2;"); // {}

                    string kvpVar = $"kvp{depth}";
                    string countVar = $"count{depth}";
                    writer.AppendLine($"int {countVar} = 0;");
                    writer.AppendLine($"foreach (var {kvpVar} in {valueAccessor})");
                    writer.BeginBlock();
                    writer.AppendLine($"{countVar}++;");

                    // Key
                    writer.AppendLine("size += 3;"); // "":
                    GenerateSizeValue(writer, dictionary.KeyType, $"{kvpVar}.Key", depth + 1, isUtf8, true);

                    // Value
                    if (!dictionary.IsValueValueType && dictionary.ValueType is not GenJsonDataType.Nullable)
                    {
                        writer.AppendLine($"if ({kvpVar}.Value is null)");
                        writer.BeginBlock();
                        writer.AppendLine("size += 4;");
                        writer.EndBlock();
                        writer.AppendLine("else");
                        writer.BeginBlock();
                        GenerateSizeValue(writer, dictionary.ValueType, $"{kvpVar}.Value", depth + 1, isUtf8);
                        writer.EndBlock();
                    }
                    else
                    {
                        GenerateSizeValue(writer, dictionary.ValueType, $"{kvpVar}.Value", depth + 1, isUtf8);
                    }

                    writer.EndBlock(); // end foreach

                    writer.AppendLine($"if ({countVar} > 1) size += {countVar} - 1;"); // Commas
                    writer.EndBlock(); // end block
                }
                break;

            case GenJsonDataType.Enum enumType:
                EnumEmitter.GenerateEnumSizeLogic(writer, enumType, valueAccessor, isUtf8, unquoted);
                break;

            case GenJsonDataType.CustomConverter customConverter:
                writer.Append($"size += {customConverter.ConverterTypeName}.{(isUtf8 ? "GetSizeUtf8" : "GetSize")}({valueAccessor}");
                if (customConverter.IsValueType && customConverter.IsNullable) writer.Append(".Value");
                writer.Append(")");
                if (unquoted) writer.Append(" - 2");
                writer.AppendLine(";");
                break;
        }
    }

    internal static void GenerateGetCollectionCount(IndentedCodeWriter writer, string valueAccessor, bool isArray)
    {
        writer.AppendLine("int _count = -1;");
        string memberName = isArray ? "Length" : "Count";
        writer.AppendLine($"if ({valueAccessor} != null) _count = {valueAccessor}.{memberName};");
    }
}

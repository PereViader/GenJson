using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace GenJson.Generator;

internal static class TypeClassifier
{
    internal static GenJsonDataType? GetGenJsonDataType(
        ISymbol? propertySymbol,
        IParameterSymbol? parameterSymbol,
        ITypeSymbol type,
        ConverterRegistry registry,
        ITypeSymbol? customConverterOverride = null)
    {
        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string? converterTypeName = customConverterOverride?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        if (converterTypeName == null)
        {
            AttributeData? converterAttr = null;
            if (propertySymbol != null || parameterSymbol != null)
            {
                converterAttr = propertySymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        !GetBoolNamedArgument(a, "Key") && !GetBoolNamedArgument(a, "Value")) ??
                    parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        !GetBoolNamedArgument(a, "Key") && !GetBoolNamedArgument(a, "Value"));
            }

            if (converterAttr != null && converterAttr.ConstructorArguments.Length > 0 && converterAttr.ConstructorArguments[0].Value is ITypeSymbol attrConvType)
            {
                converterTypeName = attrConvType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            }
            else
            {
                converterTypeName = registry.GetConverterForType(typeName);
            }
        }

        if (converterTypeName != null)
        {
            bool isNullableTarget = type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
                                    type.NullableAnnotation == NullableAnnotation.Annotated ||
                                    (!type.IsValueType && type.NullableAnnotation == NullableAnnotation.None);
            bool isValueTypeTarget = type.IsValueType;

            return new GenJsonDataType.CustomConverter(
                converterTypeName,
                typeName,
                isNullableTarget,
                isValueTypeTarget);
        }

        if (type.TypeKind == TypeKind.Enum && type is INamedTypeSymbol enumType)
        {
            var propertyHasAsText = (propertySymbol?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsTextAttribute") ?? false) ||
                                    (parameterSymbol?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsTextAttribute") ?? false);
            var propertyHasAsNumber = (propertySymbol?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsNumberAttribute") ?? false) ||
                                      (parameterSymbol?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsNumberAttribute") ?? false);
            var typeHasAsText = type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsTextAttribute");

            var fallbackAttr = type.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumFallbackAttribute");
            string? fallbackValue = null;
            if (fallbackAttr != null && fallbackAttr.ConstructorArguments.Length > 0)
            {
                var arg = fallbackAttr.ConstructorArguments[0];
                if (arg.Value != null && arg.Type != null)
                {
                    fallbackValue = $"({arg.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({arg.Value})";
                }
            }

            var asString = propertyHasAsText || (!propertyHasAsNumber && typeHasAsText);
            var underlyingType = enumType.EnumUnderlyingType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? "int";
            var (members, distinctMembers) = GetEnumMembers(enumType);
            var isFlags = enumType.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");
            return new GenJsonDataType.Enum(typeName, asString, underlyingType, fallbackValue, members, distinctMembers, isFlags);
        }

        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            type is INamedTypeSymbol { TypeArguments.Length: > 0 } namedRaw)
        {
            var underlyingType = GetGenJsonDataType(propertySymbol, parameterSymbol, namedRaw.TypeArguments[0], registry);
            return underlyingType != null ? new GenJsonDataType.Nullable(underlyingType) : null;
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String:
                return GenJsonDataType.String.Instance;
            case SpecialType.System_Boolean:
                return GenJsonDataType.Boolean.Instance;
            case SpecialType.System_Char:
                return GenJsonDataType.Char.Instance;
            case SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal:
                return new GenJsonDataType.FloatingPoint(typeName);
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
                return new GenJsonDataType.Primitive(typeName);
        }

        switch (typeName)
        {
            case "global::System.Guid" or "System.Guid":
                return GenJsonDataType.Guid.Instance;
            case "global::System.DateTime":
            case "System.DateTime":
                return GenJsonDataType.DateTime.Instance;
            case "global::System.TimeSpan":
            case "System.TimeSpan":
                return GenJsonDataType.TimeSpan.Instance;
            case "global::System.DateTimeOffset":
            case "System.DateTimeOffset":
                return GenJsonDataType.DateTimeOffset.Instance;
            case "global::System.Version":
            case "System.Version":
                return GenJsonDataType.Version.Instance;
            case "global::System.Uri":
            case "System.Uri":
                return GenJsonDataType.Uri.Instance;
        }

        if (ModelExtractor.HasGenJsonAttribute(type))
        {
            return new GenJsonDataType.Object(typeName);
        }

        if (TryGetDictionaryTypes(type, out var keyType, out var valueType))
        {
            ITypeSymbol? keyConverterOverride = null;
            ITypeSymbol? valueConverterOverride = null;

            if (propertySymbol != null || parameterSymbol != null)
            {
                var keyConverterAttr = propertySymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        GetBoolNamedArgument(a, "Key")) ??
                    parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        GetBoolNamedArgument(a, "Key"));
                if (keyConverterAttr != null && keyConverterAttr.ConstructorArguments.Length > 0 && keyConverterAttr.ConstructorArguments[0].Value is ITypeSymbol keyConvType)
                {
                    keyConverterOverride = keyConvType;
                }

                var valueConverterAttr = propertySymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        GetBoolNamedArgument(a, "Value")) ??
                    parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        GetBoolNamedArgument(a, "Value"));
                if (valueConverterAttr != null && valueConverterAttr.ConstructorArguments.Length > 0 && valueConverterAttr.ConstructorArguments[0].Value is ITypeSymbol valueConvType)
                {
                    valueConverterOverride = valueConvType;
                }
            }

            var keyGenType = GetGenJsonDataType(propertySymbol, parameterSymbol, keyType!, registry, keyConverterOverride);
            if (keyGenType == null)
            {
                return null;
            }

            var valueGenType = GetGenJsonDataType(propertySymbol, parameterSymbol, valueType!, registry, valueConverterOverride);
            if (valueGenType == null)
            {
                return null;
            }

            var keyTypeName = keyType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var valueTypeName = valueType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string constructionTypeName;
            bool hasCapacityConstructor = false;

            if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            {
                constructionTypeName = $"global::System.Collections.Generic.Dictionary<{keyTypeName}, {valueTypeName}>";
                hasCapacityConstructor = true;
            }
            else
            {
                constructionTypeName = typeName;
                if (type is INamedTypeSymbol namedType)
                {
                    hasCapacityConstructor = namedType.Constructors.Any(c =>
                        c.Parameters.Length == 1 &&
                        c.Parameters[0].Type.SpecialType == SpecialType.System_Int32);
                }
            }

            return new GenJsonDataType.Dictionary(
                keyGenType,
                valueGenType,
                constructionTypeName,
                keyTypeName,
                valueTypeName,
                valueType!.IsValueType,
                hasCapacityConstructor);
        }

        ITypeSymbol? resolvedElementType = GetEnumerableElementType(type);
        if (resolvedElementType != null)
        {
            ITypeSymbol? elementConverterOverride = null;
            if (propertySymbol != null || parameterSymbol != null)
            {
                var elementConverterAttr = propertySymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        GetBoolNamedArgument(a, "Value")) ??
                    parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                        GetBoolNamedArgument(a, "Value"));
                if (elementConverterAttr != null && elementConverterAttr.ConstructorArguments.Length > 0 && elementConverterAttr.ConstructorArguments[0].Value is ITypeSymbol elementConvType)
                {
                    elementConverterOverride = elementConvType;
                }
            }

            var elementGenType = GetGenJsonDataType(propertySymbol, parameterSymbol, resolvedElementType, registry, elementConverterOverride);
            if (elementGenType == null)
            {
                return null;
            }

            var elementTypeName = resolvedElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var isArray = type is IArrayTypeSymbol;
            string constructionTypeName;
            bool hasCapacityConstructor = false;

            if (isArray)
            {
                constructionTypeName = null!;
            }
            else if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            {
                constructionTypeName = $"global::System.Collections.Generic.List<{elementTypeName}>";
                hasCapacityConstructor = true;
            }
            else
            {
                constructionTypeName = typeName;
                if (type is INamedTypeSymbol namedType)
                {
                    hasCapacityConstructor = namedType.Constructors.Any(c =>
                        c.Parameters.Length == 1 &&
                        c.Parameters[0].Type.SpecialType == SpecialType.System_Int32);
                }
            }

            return new GenJsonDataType.Enumerable(
                elementGenType,
                isArray,
                constructionTypeName!,
                elementTypeName,
                resolvedElementType.IsValueType,
                hasCapacityConstructor);
        }

        return null;
    }

    private static (EquatableList<string> Members, EquatableList<string> DistinctMembers) GetEnumMembers(INamedTypeSymbol enumType)
    {
        var members = new List<string>();
        var distinctMembers = new List<string>();
        var seenValues = new HashSet<object>();
        foreach (var member in enumType.GetMembers())
        {
            if (member is IFieldSymbol { ConstantValue: { } constantValue } field)
            {
                members.Add(field.Name);
                if (seenValues.Add(constantValue))
                {
                    distinctMembers.Add(field.Name);
                }
            }
        }
        return (new EquatableList<string>(members), new EquatableList<string>(distinctMembers));
    }

    internal static bool GetBoolNamedArgument(AttributeData attr, string name)
    {
        foreach (var arg in attr.NamedArguments)
        {
            if (arg.Key == name && arg.Value.Value is bool b)
            {
                return b;
            }
        }
        return false;
    }

    internal static bool TryGetDictionaryTypes(ITypeSymbol type, out ITypeSymbol? keyType, out ITypeSymbol? valueType)
    {
        keyType = null;
        valueType = null;

        if (type is INamedTypeSymbol namedType)
        {
            if (IsDictionary(namedType))
            {
                keyType = namedType.TypeArguments[0];
                valueType = namedType.TypeArguments[1];
                return true;
            }

            // Check interfaces
            var dictInterface = namedType.AllInterfaces.FirstOrDefault(IsDictionary);

            if (dictInterface != null)
            {
                keyType = dictInterface.TypeArguments[0];
                valueType = dictInterface.TypeArguments[1];
                return true;
            }
        }

        return false;
    }

    internal static bool IsDictionary(INamedTypeSymbol type)
    {
        return type.OriginalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
               type.OriginalDefinition.Name == "IDictionary" &&
               type.OriginalDefinition.Arity == 2;
    }

    internal static bool IsCollection(INamedTypeSymbol type)
    {
        return type.OriginalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
               type.OriginalDefinition.Name == "ICollection" &&
               type.OriginalDefinition.Arity == 1;
    }

    internal static ITypeSymbol? GetEnumerableElementType(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol arrayType:
                return arrayType.ElementType;

            case INamedTypeSymbol namedTypeSym:
                {
                    if (IsCollection(namedTypeSym))
                    {
                        return namedTypeSym.TypeArguments[0];
                    }

                    var collInterface = namedTypeSym.AllInterfaces.FirstOrDefault(IsCollection);
                    if (collInterface != null)
                    {
                        return collInterface.TypeArguments[0];
                    }

                    break;
                }
        }

        return null;
    }

    internal static string GetPrimitiveParserName(string typeName)
    {
        if (typeName.StartsWith("global::")) typeName = typeName.Substring(8);
        return typeName switch
        {
            "int" or "System.Int32" => "Int",
            "uint" or "System.UInt32" => "UInt",
            "long" or "System.Int64" => "Long",
            "ulong" or "System.UInt64" => "ULong",
            "short" or "System.Int16" => "Short",
            "ushort" or "System.UInt16" => "UShort",
            "byte" or "System.Byte" => "Byte",
            "sbyte" or "System.SByte" => "SByte",
            "float" or "System.Single" => "Float",
            "double" or "System.Double" => "Double",
            "decimal" or "System.Decimal" => "Decimal",
            _ => "Int"
        };
    }
}

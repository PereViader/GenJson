using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace GenJson.Generator;

internal static class TypeClassifier
{
    internal static GenJsonDataType GetGenJsonDataType(
        ISymbol propertySymbol,
        IParameterSymbol? parameterSymbol,
        ITypeSymbol type,
        Compilation compilation,
        ConverterRegistry registry,
        ITypeSymbol? customConverterOverride = null)
    {
        ITypeSymbol? converterType = customConverterOverride;

        if (converterType == null)
        {
            var converterAttr = propertySymbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                !GetBoolNamedArgument(a, "Key") && !GetBoolNamedArgument(a, "Value")) ??
                                parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                !GetBoolNamedArgument(a, "Key") && !GetBoolNamedArgument(a, "Value"));

            if (converterAttr != null && converterAttr.ConstructorArguments.Length > 0 && converterAttr.ConstructorArguments[0].Value is ITypeSymbol attrConvType)
            {
                converterType = attrConvType;
            }
            else
            {
                var targetTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                var converterTypeName = registry.GetConverterForType(targetTypeName);
                if (converterTypeName != null)
                {
                    converterType = GetTypeByFullyQualifiedName(compilation, converterTypeName);
                }
            }
        }

        if (converterType != null)
        {
            bool isNullableTarget = type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
                                    type.NullableAnnotation == NullableAnnotation.Annotated ||
                                    (!type.IsValueType && type.NullableAnnotation == NullableAnnotation.None);
            bool isValueTypeTarget = type.IsValueType;

            return new GenJsonDataType.CustomConverter(
                converterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                isNullableTarget,
                isValueTypeTarget);
        }

        if (type.TypeKind == TypeKind.Enum && type is INamedTypeSymbol enumType)
        {
            var propertyHasAsText = propertySymbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsTextAttribute") ||
                                    (parameterSymbol?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsTextAttribute") ?? false);
            var propertyHasAsNumber = propertySymbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonEnumAsNumberAttribute") ||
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
            return new GenJsonDataType.Enum(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), asString, underlyingType, fallbackValue, members, distinctMembers, isFlags);
        }

        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            type is INamedTypeSymbol { TypeArguments.Length: > 0 } namedRaw)
        {
            return new GenJsonDataType.Nullable(GetGenJsonDataType(propertySymbol, parameterSymbol, namedRaw.TypeArguments[0], compilation, registry));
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
                return new GenJsonDataType.FloatingPoint(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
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
            return new GenJsonDataType.Object(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        if (TryGetDictionaryTypes(type, out var keyType, out var valueType))
        {
            ITypeSymbol? keyConverterOverride = null;
            var keyConverterAttr = propertySymbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                GetBoolNamedArgument(a, "Key")) ??
                                   parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                GetBoolNamedArgument(a, "Key"));
            if (keyConverterAttr != null && keyConverterAttr.ConstructorArguments.Length > 0 && keyConverterAttr.ConstructorArguments[0].Value is ITypeSymbol keyConvType)
            {
                keyConverterOverride = keyConvType;
            }

            ITypeSymbol? valueConverterOverride = null;
            var valueConverterAttr = propertySymbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                GetBoolNamedArgument(a, "Value")) ??
                                     parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                GetBoolNamedArgument(a, "Value"));
            if (valueConverterAttr != null && valueConverterAttr.ConstructorArguments.Length > 0 && valueConverterAttr.ConstructorArguments[0].Value is ITypeSymbol valueConvType)
            {
                valueConverterOverride = valueConvType;
            }

            var keyGenType = GetGenJsonDataType(propertySymbol, parameterSymbol, keyType!, compilation, registry, keyConverterOverride);
            var valueGenType = GetGenJsonDataType(propertySymbol, parameterSymbol, valueType!, compilation, registry, valueConverterOverride);

            string constructionTypeName;
            bool hasCapacityConstructor = false;

            if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            {
                constructionTypeName = $"global::System.Collections.Generic.Dictionary<{keyType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}, {valueType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>";
                hasCapacityConstructor = true;
            }
            else
            {
                constructionTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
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
                keyType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                valueType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                valueType!.IsValueType,
                hasCapacityConstructor);
        }

        ITypeSymbol? resolvedElementType = GetEnumerableElementType(type);
        if (resolvedElementType != null)
        {
            ITypeSymbol? elementConverterOverride = null;
            var elementConverterAttr = propertySymbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                GetBoolNamedArgument(a, "Value")) ??
                                       parameterSymbol?.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                GetBoolNamedArgument(a, "Value"));
            if (elementConverterAttr != null && elementConverterAttr.ConstructorArguments.Length > 0 && elementConverterAttr.ConstructorArguments[0].Value is ITypeSymbol elementConvType)
            {
                elementConverterOverride = elementConvType;
            }

            var isArray = type is IArrayTypeSymbol;
            string constructionTypeName;
            bool hasCapacityConstructor = false;

            if (isArray)
            {
                constructionTypeName = null!;
            }
            else if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            {
                constructionTypeName = $"global::System.Collections.Generic.List<{resolvedElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>";
                hasCapacityConstructor = true;
            }
            else
            {
                constructionTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                if (type is INamedTypeSymbol namedType)
                {
                    hasCapacityConstructor = namedType.Constructors.Any(c =>
                        c.Parameters.Length == 1 &&
                        c.Parameters[0].Type.SpecialType == SpecialType.System_Int32);
                }
            }

            return new GenJsonDataType.Enumerable(
                GetGenJsonDataType(propertySymbol, parameterSymbol, resolvedElementType, compilation, registry, elementConverterOverride),
                isArray,
                constructionTypeName!,
                resolvedElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                resolvedElementType.IsValueType,
                hasCapacityConstructor);
        }

        return new GenJsonDataType.Primitive(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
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

    internal static GenJsonDataType GetRootGenJsonDataType(
        ITypeSymbol type,
        Compilation compilation,
        ConverterRegistry registry)
    {
        ITypeSymbol? converterType = null;
        var targetTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var converterTypeName = registry.GetConverterForType(targetTypeName);
        if (converterTypeName != null)
        {
            converterType = GetTypeByFullyQualifiedName(compilation, converterTypeName);
        }

        if (converterType != null)
        {
            bool isNullable = type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
                              type.NullableAnnotation == NullableAnnotation.Annotated ||
                              (!type.IsValueType && type.NullableAnnotation == NullableAnnotation.None);
            bool isValueType = type.IsValueType;

            return new GenJsonDataType.CustomConverter(
                converterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                isNullable,
                isValueType);
        }

        if (type.TypeKind == TypeKind.Enum && type is INamedTypeSymbol enumType)
        {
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

            var underlyingType = enumType.EnumUnderlyingType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? "int";
            var (members, distinctMembers) = GetEnumMembers(enumType);
            var isFlags = enumType.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");
            return new GenJsonDataType.Enum(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), typeHasAsText, underlyingType, fallbackValue, members, distinctMembers, isFlags);
        }

        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            type is INamedTypeSymbol { TypeArguments.Length: > 0 } namedRaw)
        {
            return new GenJsonDataType.Nullable(GetRootGenJsonDataType(namedRaw.TypeArguments[0], compilation, registry));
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
                return new GenJsonDataType.FloatingPoint(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
                return new GenJsonDataType.Primitive(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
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
            return new GenJsonDataType.Object(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        if (TryGetDictionaryTypes(type, out var keyType, out var valueType))
        {
            var keyGenType = GetRootGenJsonDataType(keyType!, compilation, registry);
            var valueGenType = GetRootGenJsonDataType(valueType!, compilation, registry);

            string constructionTypeName;
            bool hasCapacityConstructor = false;

            if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            {
                constructionTypeName = $"global::System.Collections.Generic.Dictionary<{keyType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}, {valueType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>";
                hasCapacityConstructor = true;
            }
            else
            {
                constructionTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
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
                keyType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                valueType!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                valueType!.IsValueType,
                hasCapacityConstructor);
        }

        ITypeSymbol? resolvedElementType = GetEnumerableElementType(type);
        if (resolvedElementType != null)
        {
            var isArray = type is IArrayTypeSymbol;
            string constructionTypeName;
            bool hasCapacityConstructor = false;

            if (isArray)
            {
                constructionTypeName = null!;
            }
            else if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            {
                constructionTypeName = $"global::System.Collections.Generic.List<{resolvedElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>";
                hasCapacityConstructor = true;
            }
            else
            {
                constructionTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                if (type is INamedTypeSymbol namedType)
                {
                    hasCapacityConstructor = namedType.Constructors.Any(c =>
                        c.Parameters.Length == 1 &&
                        c.Parameters[0].Type.SpecialType == SpecialType.System_Int32);
                }
            }

            return new GenJsonDataType.Enumerable(
                GetRootGenJsonDataType(resolvedElementType, compilation, registry),
                isArray,
                constructionTypeName!,
                resolvedElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                resolvedElementType.IsValueType,
                hasCapacityConstructor);
        }

        return new GenJsonDataType.Primitive(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
    }

    internal static bool IsSupportedType(ITypeSymbol type, Compilation compilation, ConverterRegistry registry)
    {
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            type is INamedTypeSymbol { TypeArguments.Length: > 0 } namedRaw)
        {
            return IsSupportedType(namedRaw.TypeArguments[0], compilation, registry);
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String:
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
                return true;
        }

        var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        switch (typeName)
        {
            case "global::System.Guid" or "System.Guid":
            case "global::System.DateTime" or "System.DateTime":
            case "global::System.TimeSpan" or "System.TimeSpan":
            case "global::System.DateTimeOffset" or "System.DateTimeOffset":
            case "global::System.Version" or "System.Version":
            case "global::System.Uri" or "System.Uri":
                return true;
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return true;
        }

        if (ModelExtractor.HasGenJsonAttribute(type))
        {
            return true;
        }

        var targetTypeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (registry.GetConverterForType(targetTypeName) != null)
        {
            return true;
        }

        if (TryGetDictionaryTypes(type, out var keyType, out var valueType))
        {
            return IsSupportedType(keyType!, compilation, registry) && IsSupportedType(valueType!, compilation, registry);
        }

        var resolvedElementType = GetEnumerableElementType(type);
        if (resolvedElementType != null)
        {
            return IsSupportedType(resolvedElementType, compilation, registry);
        }

        return false;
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

    internal static INamedTypeSymbol? GetTypeByFullyQualifiedName(Compilation compilation, string name)
    {
        if (name.StartsWith("global::"))
        {
            name = name.Substring(8);
        }

        var type = compilation.GetTypeByMetadataName(name);
        if (type != null) return type;

        int lastDot = name.LastIndexOf('.');
        while (lastDot != -1)
        {
            name = name.Substring(0, lastDot) + "+" + name.Substring(lastDot + 1);
            type = compilation.GetTypeByMetadataName(name);
            if (type != null) return type;
            lastDot = name.LastIndexOf('.', lastDot - 1);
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

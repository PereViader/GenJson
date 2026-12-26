using Microsoft.CodeAnalysis;

namespace GenJson.RoslynShared
{
    internal static class TypeSymbolHelpers
    {
        public static bool IsSupportedType(ITypeSymbol type, ConverterRegistry registry)
        {
            if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
                type is INamedTypeSymbol { TypeArguments.Length: > 0 } namedRaw)
            {
                return IsSupportedType(namedRaw.TypeArguments[0], registry);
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

            if (type.TypeKind == TypeKind.Enum)
            {
                return true;
            }

            if (HasGenJsonAttribute(type))
            {
                return true;
            }

            var typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            switch (typeName)
            {
                case "global::System.Guid":
                case "System.Guid":
                case "global::System.DateTime":
                case "System.DateTime":
                case "global::System.TimeSpan":
                case "System.TimeSpan":
                case "global::System.DateTimeOffset":
                case "System.DateTimeOffset":
                case "global::System.Version":
                case "System.Version":
                case "global::System.Uri":
                case "System.Uri":
                    return true;
            }

            if (registry.GetConverterForType(typeName) != null)
            {
                return true;
            }

            if (TryGetDictionaryTypes(type, out var keyType, out var valueType))
            {
                return IsSupportedType(keyType!, registry) && IsSupportedType(valueType!, registry);
            }

            var resolvedElementType = GetEnumerableElementType(type);
            if (resolvedElementType != null)
            {
                return IsSupportedType(resolvedElementType, registry);
            }

            return false;
        }

        public static bool TryGetDictionaryTypes(ITypeSymbol type, out ITypeSymbol? keyType, out ITypeSymbol? valueType)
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

                foreach (var iface in namedType.AllInterfaces)
                {
                    if (IsDictionary(iface))
                    {
                        keyType = iface.TypeArguments[0];
                        valueType = iface.TypeArguments[1];
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool IsDictionary(INamedTypeSymbol type)
        {
            return type.OriginalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
                   type.OriginalDefinition.Name == "IDictionary" &&
                   type.OriginalDefinition.Arity == 2;
        }

        public static bool IsCollection(INamedTypeSymbol type)
        {
            return type.OriginalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
                   type.OriginalDefinition.Name == "ICollection" &&
                   type.OriginalDefinition.Arity == 1;
        }

        public static ITypeSymbol? GetEnumerableElementType(ITypeSymbol type)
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

                        foreach (var iface in namedTypeSym.AllInterfaces)
                        {
                            if (IsCollection(iface))
                            {
                                return iface.TypeArguments[0];
                            }
                        }

                        break;
                    }
            }

            return null;
        }

        public static bool HasGenJsonAttribute(ITypeSymbol type)
        {
            foreach (var attr in type.GetAttributes())
            {
                if (attr.AttributeClass?.ToDisplayString() == "GenJson.GenJsonAttribute")
                {
                    return true;
                }
            }

            return false;
        }
    }
}

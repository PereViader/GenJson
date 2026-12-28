using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using GenJson.RoslynShared;

namespace GenJson.Generator;

internal static class ModelExtractor
{
    private static readonly EquatableList<ContainingTypeInfo> EmptyContainingTypes = new(new List<ContainingTypeInfo>());

    internal static ClassData? GetClassData(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        var typeDeclaration = (TypeDeclarationSyntax)context.TargetNode;
        var typeSymbol = context.TargetSymbol as INamedTypeSymbol;
        if (typeSymbol is null)
        {
            return null;
        }

        bool isStatic = typeDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword);
        bool isPartial = typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword);

        if (isStatic || !isPartial || typeSymbol.IsGenericType)
        {
            return null;
        }

        EquatableList<ContainingTypeInfo> containingTypes;
        if (typeSymbol.ContainingType is null)
        {
            containingTypes = EmptyContainingTypes;
        }
        else
        {
            var containingTypesList = new List<ContainingTypeInfo>();
            for (var containing = typeSymbol.ContainingType; containing != null; containing = containing.ContainingType)
            {
                if (containing.IsGenericType)
                {
                    return null;
                }

                containingTypesList.Add(new ContainingTypeInfo(containing.Name, GetTypeDeclarationKeyword(containing)));
            }

            containingTypesList.Reverse();
            containingTypes = new EquatableList<ContainingTypeInfo>(containingTypesList);
        }

        if (typeSymbol.DeclaringSyntaxReferences.Length > 1)
        {
            var firstRef = typeSymbol.DeclaringSyntaxReferences[0];
            if (firstRef.SyntaxTree != context.TargetNode.SyntaxTree || firstRef.Span != context.TargetNode.Span)
            {
                return null; // We only want to generate code once for partial classes
            }
        }

        var genJsonAttr = typeSymbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonAttribute");
        var namingPolicy = GenJsonNamingPolicy.Unspecified;
        if (genJsonAttr != null)
        {
            foreach (var arg in genJsonAttr.NamedArguments)
            {
                if (arg.Key == "NamingPolicy")
                {
                    if (arg.Value.Value != null)
                    {
                        namingPolicy = (GenJsonNamingPolicy)Convert.ToInt32(arg.Value.Value);
                    }
                    break;
                }
            }
        }

        var properties = new List<PropertyData>();
        var propertiesMap = new Dictionary<string, (PropertyData Data, ISymbol Symbol)>(StringComparer.OrdinalIgnoreCase);

        var currentType = typeSymbol;
        var typeHierarchy = new Stack<INamedTypeSymbol>();
        while (currentType != null && currentType.SpecialType != SpecialType.System_Object)
        {
            typeHierarchy.Push(currentType);
            currentType = currentType.BaseType;
        }

        foreach (var t in typeHierarchy)
        {
            bool includeAllPrivate = t.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonIncludePrivateMemberAttribute");

            foreach (var member in t.GetMembers())
            {
                ITypeSymbol? memberType = null;
                NullableAnnotation nullableAnnotation = NullableAnnotation.None;

                bool isPublic = member.DeclaredAccessibility == Accessibility.Public;
                bool isPrivateMemberIncluded = false;

                if (!isPublic)
                {
                    bool isAccessible = SymbolEqualityComparer.Default.Equals(t, typeSymbol) || member.DeclaredAccessibility != Accessibility.Private;
                    if (isAccessible)
                    {
                        bool hasIncludeAttr = member.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonIncludePrivateMemberAttribute");
                        if (hasIncludeAttr || includeAllPrivate)
                        {
                            isPrivateMemberIncluded = true;
                        }
                    }
                }

                if (isPublic || isPrivateMemberIncluded)
                {
                    bool isBackingField = member is IFieldSymbol fs && (fs.IsImplicitlyDeclared || fs.Name.StartsWith("<"));
                    if (!isBackingField)
                    {
                        if (member is IPropertySymbol propertySymbol &&
                            !propertySymbol.IsStatic)
                        {
                            memberType = propertySymbol.Type;
                            nullableAnnotation = propertySymbol.NullableAnnotation;
                        }
                        else if (member is IFieldSymbol fieldSymbol &&
                                 !fieldSymbol.IsStatic &&
                                 !fieldSymbol.IsConst)
                        {
                            memberType = fieldSymbol.Type;
                            nullableAnnotation = fieldSymbol.NullableAnnotation;
                        }
                    }
                }

                if (memberType != null)
                {
                    bool isNullable = memberType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
                                      nullableAnnotation == NullableAnnotation.Annotated ||
                                      (!memberType.IsValueType && nullableAnnotation == NullableAnnotation.None);

                    var type = TypeClassifier.GetGenJsonDataType(member, null, memberType);
                    bool isValueType = memberType.IsValueType;

                    var propName = GetJsonName(member, null, namingPolicy);

                    var declaredType = memberType;
                    if (declaredType.IsValueType && declaredType is INamedTypeSymbol namedType && namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                    {
                        declaredType = namedType.TypeArguments[0];
                    }

                    var nonNullableType = declaredType.WithNullableAnnotation(NullableAnnotation.None);
                    var typeName = nonNullableType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                    var propData = new PropertyData(member.Name, propName, typeName, isNullable, isValueType, type);

                    if (propertiesMap.TryGetValue(member.Name, out var existing))
                    {
                        properties.Remove(existing.Data);
                    }

                    properties.Add(propData);
                    propertiesMap[member.Name] = (propData, member);
                }
            }
        }

        var constructorArgs = new List<PropertyData>();
        var utilizedPropertyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var ctor = typeSymbol.Constructors
            .OrderByDescending(c => c.Parameters.Length)
            .FirstOrDefault();
        if (ctor is { Parameters.Length: > 0 })
        {
            foreach (var param in ctor.Parameters)
            {
                var propData = GetPropertyForParameter(param, propertiesMap, context.SemanticModel.Compilation);

                if (propData != null)
                {
                    // We found a matching property (either direct or via base)
                    // Re-evaluate types/names in context of the parameter
                    var originalSymbol = propertiesMap[propData.Name].Symbol;
                    ITypeSymbol originalType = originalSymbol switch
                    {
                        IPropertySymbol p => p.Type,
                        IFieldSymbol f => f.Type,
                        _ => throw new InvalidOperationException()
                    };

                    var newType = TypeClassifier.GetGenJsonDataType(originalSymbol, param, originalType);
                    // IMPORTANT: For inherited parameters like "C" mapped to "A", we want to use the parameter's attributes if any,
                    // BUT if the parameter is just a pass-through (like C -> A), and C has NO attributes, we want A's JSON name.
                    // GetJsonName checks param first, then property.
                    // If param C has no attributes, it returns "C" (param.Name) by default in some logic?
                    // Wait, GetJsonName(prop, param): checks Attr on Prop. checks Attr on Param.
                    // If neither, returns prop.Name.
                    // So for C -> A mapping: Prop is A. Param is C.
                    // If C has no Attr, GetJsonName returns "A". Perfect.
                    var newJsonName = GetJsonName(originalSymbol, param, namingPolicy);

                    var newPropData = propData with { Type = newType, JsonName = newJsonName, ConstructorParamName = param.Name };

                    // If param name differs from property name (mapping), remove the param-named property if it exists
                    // This prevents serializing 'C' when it just maps to base 'A'
                    if (!StringComparer.OrdinalIgnoreCase.Equals(param.Name, propData.Name) && propertiesMap.TryGetValue(param.Name, out var selfProp))
                    {
                        properties.Remove(selfProp.Data);
                    }

                    // Update the main list with new data to keep consistency
                    var index = properties.IndexOf(propData);
                    if (index >= 0)
                    {
                        properties[index] = newPropData;
                    }

                    // Add to constructor args with the NAME OF THE PROPERTY (because we parse properties by JSON key -> _PropName)
                    // Yes, we need to pass _PropName to constructor.
                    // But wait.
                    // If we map Param C -> Property A.
                    // We parse JSON key "A" -> variable `_A`.
                    // Constructor expects `_A`.
                    // But generated code loop:
                    // foreach(var arg in data.ConstructorArgs.Value) { append("_" + arg.Name) }
                    // arg.Name must be "A".
                    // newPropData.Name is "A".
                    // Correct.

                    constructorArgs.Add(newPropData);
                    utilizedPropertyNames.Add(propData.Name);
                }
            }
        }

        // Filter out ignored properties
        // We do this AFTER processing constructor arguments because we want to keep constructor arguments even if they are ignored or readonly
        // (readonly properties are common in records, and we still need to set them via constructor)
        for (int i = properties.Count - 1; i >= 0; i--)
        {
            var propName = properties[i].Name;
            var propSymbol = propertiesMap[propName].Symbol;

            if (utilizedPropertyNames.Contains(propName)) continue;

            if (propSymbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonIgnoreAttribute"))
            {
                properties.RemoveAt(i);
                continue;
            }

            bool isReadOnly = propSymbol switch
            {
                IPropertySymbol p => p.IsReadOnly,
                IFieldSymbol f => f.IsReadOnly || f.IsConst,
                _ => false
            };

            if (isReadOnly)
            {
                properties.RemoveAt(i);
                continue;
            }
        }

        var initProperties = properties.Where(p => !utilizedPropertyNames.Contains(p.Name)).ToList();

        var keyword = typeDeclaration switch
        {
            RecordDeclarationSyntax recordDeclarationSyntax => recordDeclarationSyntax.ClassOrStructKeyword.Text == "struct"
                ? "record struct"
                : "record class",
            _ => typeDeclaration.Keyword.Text
        };

        var typeNameSpace = typeSymbol.ContainingNamespace is { IsGlobalNamespace: false } ns
            ? ns.ToDisplayString()
            : "";

        var nullableContext = context.SemanticModel.GetNullableContext(typeDeclaration.SpanStart);
        var isNullableContext = (nullableContext & NullableContext.Enabled) == NullableContext.Enabled ||
                                (context.SemanticModel.Compilation.Options.NullableContextOptions == NullableContextOptions.Enable && (nullableContext & NullableContext.Disabled) != NullableContext.Disabled);

        bool hasGenJsonBase = false;
        var checkBase = typeSymbol.BaseType;
        while (checkBase != null && checkBase.SpecialType != SpecialType.System_Object)
        {
            if (TypeSymbolHelpers.HasGenJsonAttribute(checkBase))
            {
                hasGenJsonBase = true;
                break;
            }
            checkBase = checkBase.BaseType;
        }

        string? polymorphicDiscriminatorProp = null;
        var polyAttr = typeSymbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonPolymorphicAttribute");
        if (polyAttr != null)
        {
            polymorphicDiscriminatorProp = polyAttr.ConstructorArguments.Length > 0 && polyAttr.ConstructorArguments[0].Value is string s ? s : "$type";
        }

        var derivedTypes = new List<DerivedTypeData>();
        foreach (var attr in typeSymbol.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonDerivedTypeAttribute"))
        {
            if (attr.ConstructorArguments.Length >= 2 && attr.ConstructorArguments[0].Value is ITypeSymbol derivedType && attr.ConstructorArguments[1].Value is object discVal)
            {
                bool isInt = discVal is int or byte or short or long; // or other integer types
                string valStr = discVal.ToString();
                derivedTypes.Add(new DerivedTypeData(derivedType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), valStr, isInt));
            }
        }

        return new ClassData(typeSymbol.Name, typeNameSpace, containingTypes, new EquatableList<PropertyData>(constructorArgs), new EquatableList<PropertyData>(initProperties), new EquatableList<PropertyData>(properties), keyword, typeSymbol.IsAbstract, hasGenJsonBase, isNullableContext, polymorphicDiscriminatorProp, new EquatableList<DerivedTypeData>(derivedTypes));
    }

    private static string GetTypeDeclarationKeyword(INamedTypeSymbol typeSymbol)
    {
        return (typeSymbol.TypeKind, typeSymbol.IsRecord, typeSymbol.IsValueType) switch
        {
            (TypeKind.Interface, _, _) => "interface",
            (_, true, true) => "record struct",
            (_, true, false) => "record",
            (_, false, true) => "struct",
            (_, false, false) => "class"
        };
    }

    internal static SerializerClassData? GetSerializerClassData(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        var typeDeclaration = (TypeDeclarationSyntax)context.TargetNode;
        var typeSymbol = context.TargetSymbol as INamedTypeSymbol;
        if (typeSymbol is null)
        {
            return null;
        }

        var isStatic = typeDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword);
        var isPartial = typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword);

        if (!isStatic || !isPartial)
        {
            return null;
        }

        var attributes = typeSymbol.GetAttributes();
        var serializableAttr = attributes.FirstOrDefault(attr => attr.AttributeClass?.ToDisplayString() == "GenJson.GenJsonSerializableAttribute");
        if (serializableAttr == null ||
            serializableAttr.ConstructorArguments.Length != 1 ||
            serializableAttr.ConstructorArguments[0].Value is not ITypeSymbol typeSymbolArg)
        {
            return null;
        }

        var resolvedType = TypeClassifier.GetGenJsonDataType(null, null, typeSymbolArg);
        var rawTypeName = typeSymbolArg.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var rootType = new RootTypeInfo(rawTypeName, resolvedType);

        var keyword = typeDeclaration.Keyword.Text;
        var typeNameSpace = (typeSymbol.ContainingNamespace == null || typeSymbol.ContainingNamespace.IsGlobalNamespace)
            ? ""
            : typeSymbol.ContainingNamespace.ToDisplayString();

        return new SerializerClassData(
            typeSymbol.Name,
            typeNameSpace,
            keyword,
            rootType);
    }

    internal static ClassData ResolveClassConverters(ClassData raw, ConverterRegistry registry)
    {
        var resolvedConstructorArgs = ResolvePropertyList(raw.ConstructorArgs, registry);
        var resolvedInitProperties = ResolvePropertyList(raw.InitProperties, registry);
        var resolvedAllProperties = ResolvePropertyList(raw.AllProperties, registry);

        if (ReferenceEquals(resolvedConstructorArgs, raw.ConstructorArgs) &&
            ReferenceEquals(resolvedInitProperties, raw.InitProperties) &&
            ReferenceEquals(resolvedAllProperties, raw.AllProperties))
        {
            return raw;
        }

        return raw with
        {
            ConstructorArgs = resolvedConstructorArgs,
            InitProperties = resolvedInitProperties,
            AllProperties = resolvedAllProperties
        };
    }

    private static EquatableList<PropertyData> ResolvePropertyList(EquatableList<PropertyData> properties, ConverterRegistry registry)
    {
        var source = properties.Value;
        if (source.Count == 0)
        {
            return properties;
        }

        List<PropertyData>? resolved = null;
        for (int i = 0; i < source.Count; i++)
        {
            var prop = source[i];
            var resolvedType = ResolveConverters(prop.Type, registry);
            if (resolvedType == null)
            {
                if (resolved == null)
                {
                    resolved = new List<PropertyData>(source.Count);
                    for (int j = 0; j < i; j++)
                    {
                        resolved.Add(source[j]);
                    }
                }
                continue;
            }

            if (!ReferenceEquals(resolvedType, prop.Type))
            {
                if (resolved == null)
                {
                    resolved = new List<PropertyData>(source.Count);
                    for (int j = 0; j < i; j++)
                    {
                        resolved.Add(source[j]);
                    }
                }
                resolved.Add(prop with { Type = resolvedType });
            }
            else if (resolved != null)
            {
                resolved.Add(prop);
            }
        }

        return resolved != null ? new EquatableList<PropertyData>(resolved) : properties;
    }

    internal static SerializerClassData? ResolveSerializerConverters(SerializerClassData raw, ConverterRegistry registry)
    {
        if (raw.RootType == null)
        {
            return null;
        }

        var resolvedType = ResolveConverters(raw.RootType.Type, registry);
        if (resolvedType == null)
        {
            return null;
        }

        return ReferenceEquals(resolvedType, raw.RootType.Type)
            ? raw
            : raw with { RootType = raw.RootType with { Type = resolvedType } };
    }

    private static GenJsonDataType? ResolveConverters(GenJsonDataType type, ConverterRegistry registry)
    {
        switch (type)
        {
            case GenJsonDataType.PendingGlobalConverter pending:
            {
                var converterTypeName = registry.GetConverterForType(pending.TargetTypeName);
                if (converterTypeName != null)
                {
                    return new GenJsonDataType.CustomConverter(
                        converterTypeName,
                        pending.TargetTypeName,
                        pending.IsNullable,
                        pending.IsValueType);
                }

                return pending.FallbackType == null
                    ? null
                    : ResolveConverters(pending.FallbackType, registry);
            }
            case GenJsonDataType.Nullable nullable:
            {
                var resolvedUnderlying = ResolveConverters(nullable.Underlying, registry);
                if (resolvedUnderlying == null)
                {
                    return null;
                }

                return ReferenceEquals(resolvedUnderlying, nullable.Underlying)
                    ? nullable
                    : new GenJsonDataType.Nullable(resolvedUnderlying);
            }
            case GenJsonDataType.Enumerable enumerable:
            {
                var resolvedElement = ResolveConverters(enumerable.ElementType, registry);
                if (resolvedElement == null)
                {
                    return null;
                }

                return ReferenceEquals(resolvedElement, enumerable.ElementType)
                    ? enumerable
                    : enumerable with { ElementType = resolvedElement };
            }
            case GenJsonDataType.Dictionary dictionary:
            {
                var resolvedKey = ResolveConverters(dictionary.KeyType, registry);
                if (resolvedKey == null)
                {
                    return null;
                }

                var resolvedValue = ResolveConverters(dictionary.ValueType, registry);
                if (resolvedValue == null)
                {
                    return null;
                }

                return ReferenceEquals(resolvedKey, dictionary.KeyType) && ReferenceEquals(resolvedValue, dictionary.ValueType)
                    ? dictionary
                    : dictionary with { KeyType = resolvedKey, ValueType = resolvedValue };
            }
            default:
                return type;
        }
    }

    internal static PropertyData? GetPropertyForParameter(
        IParameterSymbol parameter,
        Dictionary<string, (PropertyData Data, ISymbol Symbol)> propertiesMap,
        Compilation compilation)
    {
        // 1. Check if parameter is passed to base constructor (Prioritize base mapping to resolve renames/redundancy)
        var containingType = parameter.ContainingType;
        if (containingType != null)
        {
            var syntaxRef = containingType.DeclaringSyntaxReferences.FirstOrDefault();
            if (syntaxRef != null)
            {
                var typeDecl = syntaxRef.GetSyntax() as TypeDeclarationSyntax;
                var parameterList = typeDecl?.ChildNodes().OfType<ParameterListSyntax>().FirstOrDefault();
                if (typeDecl != null && parameterList != null)
                {
                    // Find index of parameter in declaration
                    int paramIndex = -1;
                    for (int i = 0; i < parameterList.Parameters.Count; i++)
                    {
                        if (parameterList.Parameters[i].Identifier.Text == parameter.Name)
                        {
                            paramIndex = i;
                            break;
                        }
                    }

                    if (paramIndex != -1 && typeDecl.BaseList != null)
                    {
                        var baseInit = typeDecl.BaseList.Types.FirstOrDefault(t => t is PrimaryConstructorBaseTypeSyntax) as PrimaryConstructorBaseTypeSyntax;
                        if (baseInit != null)
                        {
                            // Find which argument uses our parameter
                            // Roslyn annotates ArgumentList as non-nullable, but it can be null at runtime under syntax errors/incomplete code
                            if (baseInit.ArgumentList is { } argumentList)
                            {
                                var args = argumentList.Arguments;
                                for (int j = 0; j < args.Count; j++)
                                {
                                    if (args[j].Expression is IdentifierNameSyntax id && id.Identifier.Text == parameter.Name)
                                    {
                                        // This parameter matches base arg at index j
                                        // Find base constructor parameter at index j
                                        var model = compilation.GetSemanticModel(typeDecl.SyntaxTree);
                                        var baseType = model.GetTypeInfo(baseInit.Type).Type as INamedTypeSymbol;

                                        if (baseType != null)
                                        {
                                            var baseCtor = baseType.Constructors.OrderByDescending(c => c.Parameters.Length).FirstOrDefault();
                                            if (baseCtor != null && j < baseCtor.Parameters.Length)
                                            {
                                                var baseParam = baseCtor.Parameters[j];
                                                var baseResult = GetPropertyForParameter(baseParam, propertiesMap, compilation);
                                                if (baseResult != null) return baseResult;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        // 2. Check if parameter maps directly to a declared property
        if (propertiesMap.TryGetValue(parameter.Name, out var prop))
        {
            return prop.Data;
        }

        return null;
    }

    internal static string GetJsonName(ISymbol propertySymbol, IParameterSymbol? parameterSymbol, GenJsonNamingPolicy namingPolicy)
    {
        var converterAttr = propertySymbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonPropertyNameAttribute") ??
                            parameterSymbol?.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonPropertyNameAttribute");

        if (converterAttr is { ConstructorArguments.Length: > 0 } && converterAttr.ConstructorArguments[0].Value is string name)
        {
            return name;
        }

        var baseName = propertySymbol.Name;
        return ApplyNamingPolicy(baseName, namingPolicy);
    }

    internal static string ApplyNamingPolicy(string name, GenJsonNamingPolicy policy)
    {
        switch (policy)
        {
            case GenJsonNamingPolicy.CamelCase:
                return JsonNamingPolicy.CamelCase.ConvertName(name);
            case GenJsonNamingPolicy.KebabCaseLower:
                return JsonNamingPolicy.KebabCaseLower.ConvertName(name);
            case GenJsonNamingPolicy.KebabCaseUpper:
                return JsonNamingPolicy.KebabCaseUpper.ConvertName(name);
            case GenJsonNamingPolicy.SnakeCaseLower:
                return JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
            case GenJsonNamingPolicy.SnakeCaseUpper:
                return JsonNamingPolicy.SnakeCaseUpper.ConvertName(name);
            default:
                return name;
        }
    }
}

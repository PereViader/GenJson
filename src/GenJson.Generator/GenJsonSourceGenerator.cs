using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace GenJson.Generator;

[Generator]
public class GenJsonSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var localConverters = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "GenJson.GenJsonConverterAttribute",
                (node, _) => node is TypeDeclarationSyntax,
                (ctx, ct) => {
                    var converterSymbol = (INamedTypeSymbol)ctx.TargetSymbol;
                    var attr = ctx.Attributes.FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute");
                    if (attr != null && attr.ConstructorArguments.Length == 1 && attr.ConstructorArguments[0].Value is ITypeSymbol targetType)
                    {
                        return (ConverterMapping?)new ConverterMapping(
                            targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                            converterSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
                    }
                    return (ConverterMapping?)null;
                })
            .Where(x => x.HasValue)
            .Select((x, _) => x.GetValueOrDefault())
            .Collect();

        var assemblyConverters = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: (node, _) => node is AttributeListSyntax attrList && attrList.Target?.Identifier.ValueText == "assembly",
                transform: (ctx, ct) => {
                    var attrList = (AttributeListSyntax)ctx.Node;
                    var list = new List<ConverterMapping>();
                    foreach (var attr in attrList.Attributes)
                    {
                        var symbol = ctx.SemanticModel.GetSymbolInfo(attr, ct).Symbol as IMethodSymbol;
                        if (symbol?.ContainingType?.ToDisplayString() == "GenJson.GenJsonConverterAttribute")
                        {
                            if (attr.ArgumentList != null && attr.ArgumentList.Arguments.Count == 1)
                            {
                                var argExpr = attr.ArgumentList.Arguments[0].Expression;
                                ITypeSymbol? converterType = null;
                                if (argExpr is TypeOfExpressionSyntax typeofExpr)
                                {
                                    converterType = ctx.SemanticModel.GetTypeInfo(typeofExpr.Type, ct).Type;
                                }
                                else
                                {
                                    converterType = ctx.SemanticModel.GetTypeInfo(argExpr, ct).Type;
                                }
                                if (converterType is { })
                                {
                                    var converterAttr = converterType.GetAttributes().FirstOrDefault(a =>
                                        a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute");
                                    if (converterAttr != null && converterAttr.ConstructorArguments.Length == 1 &&
                                        converterAttr.ConstructorArguments[0].Value is ITypeSymbol targetType)
                                    {
                                        list.Add(new ConverterMapping(
                                            targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                            converterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
                                    }
                                }
                            }
                        }
                    }
                    return new EquatableList<ConverterMapping>(list);
                })
            .Collect()
            .Select((lists, _) => {
                var merged = new List<ConverterMapping>();
                foreach (var list in lists)
                {
                    merged.AddRange(list.Value);
                }
                return new EquatableList<ConverterMapping>(merged);
            });

        var registryProvider = localConverters.Combine(assemblyConverters)
            .Select((tuple, ct) => {
                var (local, assemblyList) = tuple;
                var map = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (var mapping in local)
                {
                    map[mapping.TargetTypeName] = mapping.ConverterTypeName;
                }

                foreach (var mapping in assemblyList.Value)
                {
                    map[mapping.TargetTypeName] = mapping.ConverterTypeName;
                }

                var sortedMappings = map.Select(kvp => new ConverterMapping(kvp.Key, kvp.Value))
                    .OrderBy(m => m.TargetTypeName)
                    .ToList();

                return new ConverterRegistry(new EquatableList<ConverterMapping>(sortedMappings));
            });

        var rawClassContexts = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "GenJson.GenJsonAttribute",
                (node, ct) => node is TypeDeclarationSyntax,
                (ctx, _) => ctx);
        
        var classData = rawClassContexts
            .Combine(registryProvider)
            .Select((tuple, ct) => GetClassData(tuple.Left, tuple.Right, ct))
            .Where(x => x is not null);

        context.RegisterSourceOutput(classData, Generate!);

        var assemblyNameProvider = context.CompilationProvider.Select((compilation, _) => compilation.Assembly?.Name);
        
        var collectedWithAssembly = classData
            .Select((data, _) => {
                if (data == null) return new InitializerTypeInfo("", false, false, false);
                var fullyQualifiedName = string.IsNullOrEmpty(data.Namespace)
                    ? $"global::{data.ClassName}"
                    : $"global::{data.Namespace}.{data.ClassName}";
                bool isStruct = data.Keyword.Contains("struct");
                return new InitializerTypeInfo(fullyQualifiedName, isStruct, data.IsAbstract, data.DerivedTypes.Value.Count > 0);
            })
            .Where(info => !string.IsNullOrEmpty(info.FullyQualifiedName))
            .Collect()
            .Combine(assemblyNameProvider);
        
        context.RegisterSourceOutput(collectedWithAssembly, GenerateAssemblyInitializer!);
        
        var serializerData = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "GenJson.GenJsonSerializableAttribute",
                IsClassSyntaxNodeValid,
                (ctx, _) => ctx)
            .Combine(registryProvider)
            .Select((tuple, ct) => GetSerializerClassData(tuple.Left, tuple.Right, ct))
            .Where(x => x is not null);

        context.RegisterSourceOutput(serializerData, GenerateSerializerClass!);
    }

    private static ClassData? GetClassData(GeneratorAttributeSyntaxContext context, ConverterRegistry registry, CancellationToken ct)
    {
        var typeDeclaration = (TypeDeclarationSyntax)context.TargetNode;
        var typeSymbol = context.TargetSymbol as INamedTypeSymbol;
        if (typeSymbol is null)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var assembly = compilation.Assembly;

        bool isStatic = typeDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword);
        bool isPartial = typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword);

        if (isStatic || !isPartial)
        {
            return null;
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

                    var type = GetGenJsonDataType(member, null, memberType, compilation, registry);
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

                    var newType = GetGenJsonDataType(originalSymbol, param, originalType, compilation, registry);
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
            if (HasGenJsonAttribute(checkBase))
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

        return new ClassData(typeSymbol.Name, typeNameSpace, new EquatableList<PropertyData>(constructorArgs), new EquatableList<PropertyData>(initProperties), new EquatableList<PropertyData>(properties), keyword, typeSymbol.IsAbstract, hasGenJsonBase, isNullableContext, polymorphicDiscriminatorProp, new EquatableList<DerivedTypeData>(derivedTypes));
    }

    private static PropertyData? GetPropertyForParameter(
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

    private static GenJsonDataType GetGenJsonDataType(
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

        if (HasGenJsonAttribute(type))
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



    private static bool GetBoolNamedArgument(AttributeData attr, string name)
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

    private static bool TryGetDictionaryTypes(ITypeSymbol type, out ITypeSymbol? keyType, out ITypeSymbol? valueType)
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

    private static bool IsDictionary(INamedTypeSymbol type)
    {
        return type.OriginalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
               type.OriginalDefinition.Name == "IDictionary" &&
               type.OriginalDefinition.Arity == 2;
    }

    private static bool IsCollection(INamedTypeSymbol type)
    {
        return type.OriginalDefinition.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic" &&
               type.OriginalDefinition.Name == "ICollection" &&
               type.OriginalDefinition.Arity == 1;
    }

    private static bool HasGenJsonAttribute(ITypeSymbol type)
    {
        return type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonAttribute");
    }

    private static ITypeSymbol? GetEnumerableElementType(ITypeSymbol type)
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

    private static string GetJsonName(ISymbol propertySymbol, IParameterSymbol? parameterSymbol, GenJsonNamingPolicy namingPolicy)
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

    private static string ApplyNamingPolicy(string name, GenJsonNamingPolicy policy)
    {
        switch (policy)
        {
            case GenJsonNamingPolicy.CamelCase:
                return System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(name);
            case GenJsonNamingPolicy.KebabCaseLower:
                return System.Text.Json.JsonNamingPolicy.KebabCaseLower.ConvertName(name);
            case GenJsonNamingPolicy.KebabCaseUpper:
                return System.Text.Json.JsonNamingPolicy.KebabCaseUpper.ConvertName(name);
            case GenJsonNamingPolicy.SnakeCaseLower:
                return System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
            case GenJsonNamingPolicy.SnakeCaseUpper:
                return System.Text.Json.JsonNamingPolicy.SnakeCaseUpper.ConvertName(name);
            default:
                return name;
        }
    }

    private void Generate(SourceProductionContext context, ClassData? data)
    {
        if (data is null)
        {
            return;
        }

        if (data.IsAbstract && data.DerivedTypes.Value.Count == 0)
        {
            return;
        }

        var sb = new StringBuilder();

        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable");
        if (!string.IsNullOrEmpty(data.Namespace))
        {
            sb.Append("namespace ");
            sb.Append(data.Namespace);
            sb.AppendLine();
            sb.AppendLine("{");
        }

        sb.Append("    partial ");
        sb.Append(data.Keyword);
        sb.Append(" ");
        sb.Append(data.ClassName);
        sb.AppendLine();
        sb.AppendLine("    {");





        var allProperties = data.AllProperties.Value;
        var newModifier = data.HasGenJsonBase ? "new " : "";

        GenerateCalculateJsonSize(sb, data, allProperties, newModifier, false);
        GenerateCalculateJsonSize(sb, data, allProperties, newModifier, true);
        GenerateToJson(sb, newModifier, false);
        GenerateToJson(sb, newModifier, true);
        GenerateWriteJson(sb, data, allProperties, newModifier, false);
        GenerateWriteJson(sb, data, allProperties, newModifier, true);
        GenerateWriteJsonContent(sb, data, allProperties, newModifier, false);
        GenerateWriteJsonContent(sb, data, allProperties, newModifier, true);
        sb.AppendLine();
        sb.AppendLine();

        GenerateFromJson(sb, data, newModifier, false);
        GenerateFromJson(sb, data, newModifier, true);
        GenerateTryFromJson(sb, data, newModifier, false);
        GenerateTryFromJson(sb, data, newModifier, true);
        GenerateParse(sb, data, allProperties, newModifier, false);
        GenerateParse(sb, data, allProperties, newModifier, true);

        sb.AppendLine("    }");

        if (!string.IsNullOrEmpty(data.Namespace))
        {
            sb.AppendLine("}");
        }

        var hintName = string.IsNullOrEmpty(data.Namespace)
            ? $"{data.ClassName}.GenJson.g.cs"
            : $"{data.Namespace}_{data.ClassName}.GenJson.g.cs";
        context.AddSource(hintName, sb.ToString());
    }

    private void GenerateParseValue(StringBuilder sb, GenJsonDataType type, string targetVar, string indent, int depth, bool isUtf8, string? explicitCountVar = null)
    {
        string parseMethod = isUtf8 ? "ParseUtf8" : "Parse";
        string parserPrefix = "TryParse";
        string spanType = isUtf8 ? "byte" : "char";

        switch (type)
        {
            case GenJsonDataType.CustomConverter customConverter:
                {
                    if (customConverter.IsNullable && !customConverter.IsValueType)
                    {
                        sb.Append(indent);
                        sb.Append(targetVar);
                        sb.Append(" = ");
                        sb.Append(customConverter.ConverterTypeName);
                        sb.AppendLine(isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);");
                    }
                    else if (!customConverter.IsNullable && !customConverter.IsValueType)
                    {
                        sb.Append(indent);
                        sb.Append(targetVar);
                        sb.Append(" = ");
                        sb.Append(customConverter.ConverterTypeName);
                        sb.AppendLine(isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);");

                        sb.Append(indent);
                        sb.Append("if (");
                        sb.Append(targetVar);
                        sb.AppendLine(" == null) return null;");
                    }
                    else
                    {
                        sb.Append(indent);
                        sb.Append($"var tempCustom{depth} = ");
                        sb.Append(customConverter.ConverterTypeName);
                        sb.AppendLine(isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);");

                        if (!customConverter.IsNullable)
                        {
                            sb.Append(indent);
                            sb.AppendLine($"if (tempCustom{depth} == null) return null;");
                        }

                        sb.Append(indent);
                        sb.Append(targetVar);
                        sb.Append(" = ");
                        sb.Append(customConverter.IsNullable ? $"tempCustom{depth};" : $"({customConverter.ExpectedTypeName})tempCustom{depth};");
                        sb.AppendLine();
                    }
                }
                break;

            case GenJsonDataType.Boolean:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}Boolean(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.String:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}String(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.Char:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}Char(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.FloatingPoint p:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}{GetPrimitiveParserName(p.TypeName)}(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.Guid:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.TryParseGuid(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.DateTime:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.TryParseDateTime(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.TimeSpan:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.TryParseTimeSpan(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.DateTimeOffset:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.TryParseDateTimeOffset(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.Version:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.TryParseVersion(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.Uri:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.TryParseUri(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.Enum en:
                GenerateEnumParseLogic(sb, en, targetVar, indent, isUtf8);
                break;

            case GenJsonDataType.Primitive p:
                sb.Append(indent);
                sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}{GetPrimitiveParserName(p.TypeName)}(json, ref index, out {targetVar}))");
                sb.Append($" return null;"); sb.AppendLine();
                break;

            case GenJsonDataType.Object o:
                sb.Append(indent);
                sb.Append(targetVar);
                sb.Append(" = ");
                sb.Append(o.TypeName); // Assuming generated class has Parse
                sb.Append($".{parseMethod}(json, ref index, useCountOptimization);");
                sb.AppendLine();
                sb.Append(indent);
                sb.AppendLine($"if ({targetVar} == null) return null;");
                break;

            case GenJsonDataType.Nullable n:
                sb.Append(indent);
                sb.Append($"if (global::GenJson.GenJsonParser.{parserPrefix}Null(json, ref index))");
                sb.AppendLine();
                sb.Append(indent);
                sb.AppendLine("{");
                //NOTE: This is not really necessary now
                sb.Append(indent);
                sb.Append("    ");
                sb.Append(targetVar);
                sb.AppendLine(" = null;");
                sb.Append(indent);
                sb.AppendLine("}");
                sb.Append(indent);
                sb.AppendLine("else");
                sb.Append(indent);
                sb.AppendLine("{");
                GenerateParseValue(sb, n.Underlying, targetVar, indent + "    ", depth, isUtf8, explicitCountVar);
                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Enumerable e:
                {
                    sb.Append(indent);
                    sb.AppendLine("{");
                    string scopedIndent = indent + "    ";

                    var listVar = $"list{depth}";
                    sb.Append(scopedIndent);
                    sb.Append($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)'['" : "'['")})) return null;");
                    sb.AppendLine();

                    string countVar = $"count{depth}";
                    if (explicitCountVar != null)
                    {
                        sb.Append(scopedIndent);
                        sb.Append($"int {countVar} = ({explicitCountVar} >= 0) ? {explicitCountVar} : ");
                        sb.AppendLine($"global::GenJson.GenJsonParser.CountListItems(json, index);");
                    }
                    else
                    {
                        sb.Append(scopedIndent);
                        sb.AppendLine($"var {countVar} = global::GenJson.GenJsonParser.CountListItems(json, index);");
                    }

                    sb.Append(scopedIndent);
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
                            sb.AppendLine($"var {listVar} = new {ctorType.Substring(0, arrayRankStart)}[{countVar}]{ctorType.Substring(arrayRankStart)};");
                        }
                        else
                        {
                            sb.AppendLine($"var {listVar} = new {ctorType}[{countVar}];");
                        }
                    }
                    else
                    {
                        if (e.HasCapacityConstructor)
                        {
                            sb.AppendLine($"var {listVar} = new {e.ConstructionTypeName}({countVar});");
                        }
                        else
                        {
                            sb.AppendLine($"var {listVar} = new {e.ConstructionTypeName}();");
                        }
                    }

                    string itemIndexVar = $"itemIndex{depth}";
                    if (e.IsArray)
                    {
                        sb.Append(scopedIndent);
                        sb.AppendLine($"var {itemIndexVar} = 0;");
                    }

                    string closedVar = $"_closed{depth}";
                    sb.Append(scopedIndent);
                    sb.AppendLine($"bool {closedVar} = false;");

                    sb.Append(scopedIndent);
                    sb.AppendLine("while (index < json.Length)");
                    sb.Append(scopedIndent);
                    sb.AppendLine("{");

                    string loopIndent = scopedIndent + "    ";

                    sb.Append(loopIndent);
                    sb.Append($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)']'" : "']'")})");
                    sb.AppendLine();
                    sb.Append(loopIndent);
                    sb.AppendLine("{");
                    if (e.IsArray)
                    {
                        sb.Append(loopIndent + "    ");
                        sb.AppendLine($"if ({itemIndexVar} != {listVar}.Length) return null;");
                    }
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine("index++;");
                    sb.Append(loopIndent + "    ");
                    sb.Append(targetVar);
                    sb.AppendLine($" = {listVar};");
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine($"{closedVar} = true;");
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine("break;");
                    sb.Append(loopIndent);
                    sb.AppendLine("}");

                    if (e.IsArray)
                    {
                        sb.Append(loopIndent);
                        sb.AppendLine($"if ({itemIndexVar} >= {listVar}.Length) return null;");
                    }

                    string itemVar = $"item{depth}";
                    sb.Append(loopIndent);
                    sb.Append($"{e.ElementTypeName}");
                    if (!e.IsElementValueType && !e.ElementTypeName.EndsWith("?")) sb.Append("?");
                    sb.AppendLine($" {itemVar} = default;");

                    if (!e.IsElementValueType && e.ElementType is not GenJsonDataType.Nullable)
                    {
                        sb.Append(loopIndent);
                        sb.AppendLine($"if (global::GenJson.GenJsonParser.TryParseNull(json, ref index))");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        sb.Append(loopIndent);
                        sb.AppendLine($"    {itemVar} = default;");
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                        sb.Append(loopIndent);
                        sb.AppendLine("else");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        GenerateParseValue(sb, e.ElementType, itemVar, loopIndent + "    ", depth + 1, isUtf8, null);
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                    }
                    else
                    {
                        GenerateParseValue(sb, e.ElementType, itemVar, loopIndent, depth + 1, isUtf8, null);
                    }

                    if (e.IsArray)
                    {
                        sb.Append(loopIndent);
                        sb.Append($"{listVar}[{itemIndexVar}++] = {itemVar}");
                        if (!e.IsElementValueType) sb.Append("!");
                        sb.AppendLine(";");
                    }
                    else
                    {
                        sb.Append(loopIndent);
                        sb.Append($"{listVar}.Add({itemVar}");
                        if (!e.IsElementValueType) sb.Append("!");
                        sb.AppendLine(");");
                    }

                    sb.Append(loopIndent);
                    sb.Append($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")})");
                    sb.AppendLine();
                    sb.Append(loopIndent);
                    sb.AppendLine("{");
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine("index++;");
                    sb.Append(loopIndent);
                    sb.AppendLine("}");
                    sb.Append(scopedIndent);
                    sb.AppendLine("}");
                    sb.Append(scopedIndent);
                    sb.AppendLine($"if (!{closedVar}) return null;");
                    sb.Append(indent);
                    sb.AppendLine("}");
                }
                break;

            case GenJsonDataType.Dictionary d:
                {
                    sb.Append(indent);
                    sb.AppendLine("{");
                    string scopedIndent = indent + "    ";

                    sb.Append(scopedIndent);
                    sb.Append($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)'{'" : "'{'")})) return null;");
                    sb.AppendLine();

                    string countVar = $"count{depth}";
                    if (explicitCountVar != null)
                    {
                        sb.Append(scopedIndent);
                        sb.Append($"int {countVar} = ({explicitCountVar} >= 0) ? {explicitCountVar} : ");
                        sb.AppendLine($"global::GenJson.GenJsonParser.CountDictionaryItems(json, index);");
                    }
                    else
                    {
                        sb.Append(scopedIndent);
                        sb.AppendLine($"var {countVar} = global::GenJson.GenJsonParser.CountDictionaryItems(json, index);");
                    }

                    string dictVar = $"dict{depth}";
                    sb.Append(scopedIndent);
                    if (d.HasCapacityConstructor)
                    {
                        sb.AppendLine($"var {dictVar} = new {d.ConstructionTypeName}({countVar});");
                    }
                    else
                    {
                        sb.AppendLine($"var {dictVar} = new {d.ConstructionTypeName}();");
                    }

                    string closedVar = $"_closed{depth}";
                    sb.Append(scopedIndent);
                    sb.AppendLine($"bool {closedVar} = false;");

                    sb.Append(scopedIndent);
                    sb.AppendLine("while (index < json.Length)");
                    sb.Append(scopedIndent);
                    sb.AppendLine("{");

                    string loopIndent = scopedIndent + "    ";

                    sb.Append(loopIndent);
                    sb.Append($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)'}'" : "'}'")})");
                    sb.AppendLine();
                    sb.Append(loopIndent);
                    sb.AppendLine("{");
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine("index++;");
                    sb.Append(loopIndent + "    ");
                    sb.Append(targetVar);
                    sb.AppendLine($" = {dictVar};");
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine($"{closedVar} = true;");
                    sb.Append(loopIndent + "    ");
                    sb.AppendLine("break;");
                    sb.Append(loopIndent);
                    sb.AppendLine("}");

                    bool keyAlwaysInvalid = d.KeyType is GenJsonDataType.Enum emptyEnumKey
                        && !emptyEnumKey.AsString
                        && !emptyEnumKey.IsFlags
                        && emptyEnumKey.DistinctMembers.Value.Count == 0;

                    string keyVar = $"key{depth}";
                    if (!keyAlwaysInvalid)
                    {
                        sb.Append(loopIndent);
                        sb.Append($"{d.KeyTypeName} {keyVar} = default!;");
                        sb.AppendLine();
                    }

                    if (d.KeyType is GenJsonDataType.CustomConverter customKeyConverter)
                    {
                        if (customKeyConverter.IsNullable || !customKeyConverter.IsValueType)
                        {
                            sb.Append(loopIndent);
                            sb.Append($"{keyVar} = ");
                            sb.Append(customKeyConverter.ConverterTypeName);
                            sb.AppendLine(isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);");

                            sb.Append(loopIndent);
                            sb.Append("if (");
                            sb.Append($"{keyVar}");
                            sb.AppendLine(" == null) return null;");
                        }
                        else
                        {
                            sb.Append(loopIndent);
                            sb.Append($"var tempKeyCustom{depth} = ");
                            sb.Append(customKeyConverter.ConverterTypeName);
                            sb.AppendLine(isUtf8 ? ".FromJsonUtf8(json, ref index);" : ".FromJson(json, ref index);");

                            sb.Append(loopIndent);
                            sb.AppendLine($"if (tempKeyCustom{depth} == null) return null;");

                            sb.Append(loopIndent);
                            sb.Append($"{keyVar} = ");
                            sb.Append($"({customKeyConverter.ExpectedTypeName})tempKeyCustom{depth};");
                            sb.AppendLine();
                        }

                        sb.Append(loopIndent);
                        sb.Append($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
                        sb.AppendLine();
                    }
                    else
                    {
                        string keyStrVar = $"keyStr{depth}";
                        string escapedVar = $"escaped{depth}";
                        sb.Append(loopIndent);
                        sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}StringSpan(json, ref index, out var {keyStrVar}, out var {escapedVar})) return null;");
                        sb.AppendLine();

                        if (!(d.KeyType is GenJsonDataType.String || d.KeyType is GenJsonDataType.Uri || d.KeyType is GenJsonDataType.Char))
                        {
                            sb.Append(loopIndent);
                            sb.AppendLine($"if ({escapedVar}) return null;");
                        }

                        sb.Append(loopIndent);
                        sb.Append($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
                        sb.AppendLine();

                        string skipInvalidDictionaryEnumKey;
                        if (d.KeyType is GenJsonDataType.Enum enumKeyTypeForFallback && enumKeyTypeForFallback.FallbackValue != null)
                        {
                            skipInvalidDictionaryEnumKey = $"{{ global::GenJson.GenJsonParser.TrySkipValue(json, ref index); if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++; continue; }}";
                        }
                        else
                        {
                            skipInvalidDictionaryEnumKey = "return null;";
                        }

                        if (d.KeyType is GenJsonDataType.Enum enumKeyType)
                        {
                            if (enumKeyType.AsString)
                            {
                                var members = enumKeyType.Members.Value;
                                if (members.Count == 0)
                                {
                                    sb.Append(loopIndent);
                                    sb.AppendLine(skipInvalidDictionaryEnumKey);
                                }
                                else
                                {
                                    var groups = members
                                        .GroupBy(m => isUtf8 ? System.Text.Encoding.UTF8.GetByteCount(m) : m.Length)
                                        .OrderBy(g => g.Key);
                                    int mIdx = 0;

                                    sb.Append(loopIndent);
                                    sb.AppendLine($"switch ({keyStrVar}.Length)");
                                    sb.Append(loopIndent);
                                    sb.AppendLine("{");
                                    foreach (var group in groups)
                                    {
                                        sb.Append(loopIndent);
                                        sb.AppendLine($"    case {group.Key}:");
                                        if (isUtf8)
                                        {
                                            sb.Append(loopIndent);
                                            sb.AppendLine("    {");
                                            var groupMembers = group.ToList();
                                            var startIdx = mIdx;
                                            foreach (var member in groupMembers)
                                            {
                                                var utf8Bytes = System.Text.Encoding.UTF8.GetBytes(member);
                                                var utf8BytesStr = string.Join(", ", utf8Bytes.Select(b => $"(byte){b}"));
                                                sb.Append(loopIndent);
                                                sb.AppendLine($"        global::System.ReadOnlySpan<byte> expectedDictEnum_{depth}_{mIdx++} = new byte[] {{ {utf8BytesStr} }};");
                                            }
                                            int checkIdx = startIdx;
                                            bool firstInGroup = true;
                                            foreach (var member in groupMembers)
                                            {
                                                sb.Append(loopIndent);
                                                sb.Append("        ");
                                                if (!firstInGroup) sb.Append("else ");
                                                sb.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual({keyStrVar}, expectedDictEnum_{depth}_{checkIdx++})) {keyVar} = {enumKeyType.TypeName}.{member};");
                                                firstInGroup = false;
                                            }
                                            sb.Append(loopIndent);
                                            sb.AppendLine($"        else {skipInvalidDictionaryEnumKey}");
                                            sb.Append(loopIndent);
                                            sb.AppendLine("        break;");
                                            sb.Append(loopIndent);
                                            sb.AppendLine("    }");
                                        }
                                        else
                                        {
                                            bool firstInGroup = true;
                                            foreach (var member in group)
                                            {
                                                sb.Append(loopIndent);
                                                sb.Append("        ");
                                                if (!firstInGroup) sb.Append("else ");
                                                sb.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual({keyStrVar}, global::System.MemoryExtensions.AsSpan(\"{member}\"))) {keyVar} = {enumKeyType.TypeName}.{member};");
                                                firstInGroup = false;
                                            }
                                            sb.Append(loopIndent);
                                            sb.AppendLine($"        else {skipInvalidDictionaryEnumKey}");
                                            sb.Append(loopIndent);
                                            sb.AppendLine("        break;");
                                        }
                                    }
                                    sb.Append(loopIndent);
                                    sb.AppendLine("    default:");
                                    sb.Append(loopIndent);
                                    sb.AppendLine($"        {skipInvalidDictionaryEnumKey}");
                                    sb.Append(loopIndent);
                                    sb.AppendLine("}");
                                }
                            }
                            else
                            {
                                if (keyAlwaysInvalid)
                                {
                                    sb.Append(loopIndent);
                                    sb.AppendLine(skipInvalidDictionaryEnumKey);
                                }
                                else
                                {
                                    sb.Append(loopIndent);
                                    sb.AppendLine($"{enumKeyType.UnderlyingType} dictEnumVal{depth};");
                                    sb.Append(loopIndent);
                                    if (isUtf8)
                                    {
                                        sb.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out dictEnumVal{depth}, out _)) {skipInvalidDictionaryEnumKey}");
                                    }
                                    else
                                    {
                                        sb.AppendLine($"if (!{enumKeyType.UnderlyingType}.TryParse({keyStrVar}, out dictEnumVal{depth})) {skipInvalidDictionaryEnumKey}");
                                    }
                                    if (!enumKeyType.IsFlags)
                                    {
                                        sb.Append(loopIndent);
                                        sb.AppendLine($"switch (({enumKeyType.TypeName})dictEnumVal{depth})");
                                        sb.Append(loopIndent);
                                        sb.AppendLine("{");
                                        foreach (var member in enumKeyType.DistinctMembers.Value)
                                        {
                                            sb.Append(loopIndent);
                                            sb.AppendLine($"    case {enumKeyType.TypeName}.{member}:");
                                        }
                                        sb.Append(loopIndent);
                                        sb.AppendLine("        break;");
                                        sb.Append(loopIndent);
                                        sb.AppendLine("    default:");
                                        sb.Append(loopIndent);
                                        sb.AppendLine($"        {skipInvalidDictionaryEnumKey}");
                                        sb.Append(loopIndent);
                                        sb.AppendLine("}");
                                    }
                                    sb.Append(loopIndent);
                                    sb.AppendLine($"{keyVar} = ({enumKeyType.TypeName})dictEnumVal{depth};");
                                }
                            }
                        }
                        else
                        {
                            switch (d.KeyType)
                            {
                                case GenJsonDataType.Uri:
                                    {
                                        sb.Append(loopIndent);
                                        string uriKeyStr = isUtf8
                                            ? $"({escapedVar} ? global::GenJson.GenJsonParser.UnescapeStringUtf8({keyStrVar}) : global::System.Text.Encoding.UTF8.GetString({keyStrVar}))"
                                            : $"({escapedVar} ? global::GenJson.GenJsonParser.UnescapeString({keyStrVar}) : new string({keyStrVar}))";
                                        sb.AppendLine($"if (!System.Uri.TryCreate({uriKeyStr}, System.UriKind.RelativeOrAbsolute, out {keyVar})) return null;");
                                    }
                                    break;
                                case GenJsonDataType.String:
                                    sb.Append(loopIndent);
                                    sb.AppendLine($"{keyVar} = {escapedVar} ? global::GenJson.GenJsonParser.{(isUtf8 ? "UnescapeStringUtf8" : "UnescapeString")}({keyStrVar}) : {(isUtf8 ? $"global::System.Text.Encoding.UTF8.GetString({keyStrVar})" : $"new string({keyStrVar})")};");
                                    break;
                                case GenJsonDataType.Char:
                                    sb.Append(loopIndent);
                                    if (isUtf8)
                                    {
                                        sb.AppendLine($"if (!{escapedVar} && {keyStrVar}.Length == 1 && {keyStrVar}[0] < 128) {{ {keyVar} = (char){keyStrVar}[0]; }}");
                                        sb.Append(loopIndent);
                                        sb.AppendLine($"else {{ var charKeyStr{depth} = {escapedVar} ? global::GenJson.GenJsonParser.UnescapeStringUtf8({keyStrVar}) : global::System.Text.Encoding.UTF8.GetString({keyStrVar}); if (charKeyStr{depth}.Length != 1) return null; {keyVar} = charKeyStr{depth}[0]; }}");
                                    }
                                    else
                                    {
                                        sb.AppendLine($"if (!{escapedVar}) {{ if ({keyStrVar}.Length != 1) return null; {keyVar} = {keyStrVar}[0]; }}");
                                        sb.Append(loopIndent);
                                        sb.AppendLine($"else {{ var charKeyStr{depth} = global::GenJson.GenJsonParser.UnescapeString({keyStrVar}); if (charKeyStr{depth}.Length != 1) return null; {keyVar} = charKeyStr{depth}[0]; }}");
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
                                        sb.Append(loopIndent);
                                        if (isUtf8)
                                        {
                                            if (d.KeyType is GenJsonDataType.Version)
                                            {
                                                sb.AppendLine($"if (!global::GenJson.GenJsonParser.TryParseVersionSpan({keyStrVar}, out {keyVar})) return null;");
                                            }
                                            else
                                            {
                                                char fmtChar = (d.KeyType is GenJsonDataType.DateTime || d.KeyType is GenJsonDataType.DateTimeOffset) ? 'O' :
                                                           (d.KeyType is GenJsonDataType.TimeSpan) ? 'c' :
                                                           (d.KeyType is GenJsonDataType.Guid) ? 'D' : default;

                                                if (fmtChar != default(char))
                                                {
                                                    sb.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out {keyVar}, out _, '{fmtChar}')) return null;");
                                                }
                                                else
                                                {
                                                    sb.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out {keyVar}, out _)) return null;");
                                                }
                                            }
                                        }
                                        else
                                        {
                                            string parseMethodName = d.KeyType is GenJsonDataType.FloatingPoint ? "TryParse" : "TryParse";
                                            string cultureArg = d.KeyType is GenJsonDataType.FloatingPoint ? ", System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture" : "";
                                            if (d.KeyType is GenJsonDataType.DateTime || d.KeyType is GenJsonDataType.DateTimeOffset)
                                            {
                                                cultureArg = ", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind";
                                            }
                                            sb.AppendLine($"if (!{d.KeyTypeName}.{parseMethodName}({keyStrVar}{cultureArg}, out {keyVar})) return null;");
                                        }
                                        break;
                                    }
                                default:
                                    sb.Append(loopIndent);
                                    if (isUtf8)
                                    {
                                        sb.AppendLine($"if (!global::System.Buffers.Text.Utf8Parser.TryParse({keyStrVar}, out {keyVar}, out _)) return null;");
                                    }
                                    else
                                    {
                                        sb.AppendLine($"if (!{d.KeyTypeName}.TryParse({keyStrVar}, out {keyVar})) return null;");
                                    }
                                    break;
                            }
                        }
                    }

                    if (!keyAlwaysInvalid)
                    {
                        string valVar = $"val{depth}";
                        sb.Append(loopIndent);
                        sb.Append($"{d.ValueTypeName}");
                        if (!d.IsValueValueType && !d.ValueTypeName.EndsWith("?")) sb.Append("?");
                        sb.AppendLine($" {valVar} = default;");

                        if (!d.IsValueValueType && d.ValueType is not GenJsonDataType.Nullable)
                        {
                            sb.Append(loopIndent);
                            sb.AppendLine($"if (global::GenJson.GenJsonParser.TryParseNull(json, ref index))");
                            sb.Append(loopIndent);
                            sb.AppendLine("{");
                            sb.Append(loopIndent);
                            sb.AppendLine($"    {valVar} = default;");
                            sb.Append(loopIndent);
                            sb.AppendLine("}");
                            sb.Append(loopIndent);
                            sb.AppendLine("else");
                            sb.Append(loopIndent);
                            sb.AppendLine("{");
                            GenerateParseValue(sb, d.ValueType, valVar, loopIndent + "    ", depth + 1, isUtf8, null);
                            sb.Append(loopIndent);
                            sb.AppendLine("}");
                        }
                        else
                        {
                            GenerateParseValue(sb, d.ValueType, valVar, loopIndent, depth + 1, isUtf8, null);
                        }

                        sb.Append(loopIndent);
                        sb.Append($"{dictVar}.Add({keyVar}, {valVar}");
                        if (!d.IsValueValueType) sb.Append("!");
                        sb.AppendLine(");");

                        sb.Append(loopIndent);
                        sb.Append($"if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")})");
                        sb.AppendLine();
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        sb.Append(loopIndent + "    ");
                        sb.AppendLine("index++;");
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                    }

                    sb.Append(scopedIndent);
                    sb.AppendLine("}");
                    sb.Append(scopedIndent);
                    sb.AppendLine($"if (!{closedVar}) return null;");
                    sb.Append(indent);
                    sb.AppendLine("}");
                }
                break;
        }
    }



    private string GetPrimitiveParserName(string typeName)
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



    private void GenerateSizeValue(StringBuilder sb, GenJsonDataType type, string valueAccessor, string indent, int depth, bool isUtf8, bool unquoted = false)
    {
        string sizeHelper = isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8" : "global::GenJson.GenJsonSizeHelper.GetSize";
        string calcMethod = isUtf8 ? "CalculateJsonSizeUtf8" : "CalculateJsonSize";

        switch (type)
        {
            case GenJsonDataType.Primitive:
            case GenJsonDataType.Boolean:
                sb.Append(indent);
                sb.Append($"size += {sizeHelper}(");
                sb.Append(valueAccessor);
                sb.AppendLine(");");
                break;

            case GenJsonDataType.FloatingPoint fp:
                sb.Append(indent);
                sb.Append($"size += {sizeHelper}(");
                sb.Append(valueAccessor);
                sb.Append(")");
                if (unquoted)
                {
                    string? floatType = fp.TypeName.EndsWith("Double") || fp.TypeName.EndsWith("double") ? "double" :
                                       fp.TypeName.EndsWith("Single") || fp.TypeName.EndsWith("float") ? "float" : null;
                    if (floatType != null)
                    {
                        sb.Append($" - (({floatType}.IsNaN({valueAccessor}) || {floatType}.IsInfinity({valueAccessor})) ? 2 : 0)");
                    }
                }
                sb.AppendLine(";");
                break;

            case GenJsonDataType.Char:
            case GenJsonDataType.String:
            case GenJsonDataType.Guid:
            case GenJsonDataType.DateTime:
            case GenJsonDataType.DateTimeOffset:
            case GenJsonDataType.Version:
            case GenJsonDataType.Uri:
            case GenJsonDataType.TimeSpan:
                sb.Append(indent);
                sb.Append($"size += {sizeHelper}(");
                sb.Append(valueAccessor);
                sb.Append(")");
                if (unquoted) sb.Append(" - 2");
                sb.AppendLine(";");
                break;

            case GenJsonDataType.Object:
                sb.Append(indent);
                sb.Append("size += ");
                sb.Append(valueAccessor);
                sb.AppendLine($".{calcMethod}(useCountOptimization);");
                break;

            case GenJsonDataType.Nullable nullable:
                sb.Append(indent);
                sb.Append("if (");
                sb.Append(valueAccessor);
                sb.AppendLine(" is null)");
                sb.Append(indent);
                sb.AppendLine("{");
                sb.Append(indent);
                sb.AppendLine("    size += 4;");
                sb.Append(indent);
                sb.AppendLine("}");
                sb.Append(indent);
                sb.AppendLine("else");
                sb.Append(indent);
                sb.AppendLine("{");
                GenerateSizeValue(sb, nullable.Underlying, $"{valueAccessor}.Value", indent + "    ", depth, isUtf8, unquoted);
                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Enumerable enumerable:
                {
                    sb.Append(indent);
                    sb.AppendLine("{");
                    string arrayIndent = indent + "    ";

                    sb.Append(arrayIndent);
                    sb.AppendLine("size += 2;"); // []

                    string itemVar = $"item{depth}";
                    string countVar = $"count{depth}";
                    sb.Append(arrayIndent);
                    sb.AppendLine($"int {countVar} = 0;");

                    sb.Append(arrayIndent);
                    sb.Append("foreach (var ");
                    sb.Append(itemVar);
                    sb.Append(" in ");
                    sb.Append(valueAccessor);
                    sb.AppendLine(")");
                    sb.Append(arrayIndent);
                    sb.AppendLine("{");

                    string loopIndent = arrayIndent + "    ";

                    sb.Append(loopIndent);
                    sb.AppendLine($"{countVar}++;");

                    if (!enumerable.IsElementValueType && enumerable.ElementType is not GenJsonDataType.Nullable)
                    {
                        sb.Append(loopIndent);
                        sb.Append("if (");
                        sb.Append(itemVar);
                        sb.AppendLine(" is null)");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        sb.Append(loopIndent);
                        sb.AppendLine("    size += 4;");
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                        sb.Append(loopIndent);
                        sb.AppendLine("else");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        GenerateSizeValue(sb, enumerable.ElementType, itemVar, loopIndent + "    ", depth + 1, isUtf8);
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                    }
                    else
                    {
                        GenerateSizeValue(sb, enumerable.ElementType, itemVar, loopIndent, depth + 1, isUtf8);
                    }

                    sb.Append(arrayIndent);
                    sb.AppendLine("}"); // end foreach

                    sb.Append(arrayIndent);
                    sb.AppendLine($"if ({countVar} > 1) size += {countVar} - 1;"); // Commas

                    sb.Append(indent);
                    sb.AppendLine("}"); // end block
                }
                break;

            case GenJsonDataType.Dictionary dictionary:
                {
                    sb.Append(indent);
                    sb.AppendLine("{");
                    string dictIndent = indent + "    ";

                    sb.Append(dictIndent);
                    sb.AppendLine("size += 2;"); // {}

                    string kvpVar = $"kvp{depth}";
                    string countVar = $"count{depth}";
                    sb.Append(dictIndent);
                    sb.AppendLine($"int {countVar} = 0;");

                    sb.Append(dictIndent);
                    sb.Append("foreach (var ");
                    sb.Append(kvpVar);
                    sb.Append(" in ");
                    sb.Append(valueAccessor);
                    sb.AppendLine(")");
                    sb.Append(dictIndent);
                    sb.AppendLine("{");

                    string loopIndent = dictIndent + "    ";

                    sb.Append(loopIndent);
                    sb.AppendLine($"{countVar}++;");

                    // Key
                    sb.Append(loopIndent);
                    sb.AppendLine("size += 3;"); // "":
                    GenerateSizeValue(sb, dictionary.KeyType, $"{kvpVar}.Key", loopIndent, depth + 1, isUtf8, true);

                    // Value
                    if (!dictionary.IsValueValueType && dictionary.ValueType is not GenJsonDataType.Nullable)
                    {
                        sb.Append(loopIndent);
                        sb.Append("if (");
                        sb.Append(kvpVar);
                        sb.AppendLine(".Value is null)");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        sb.Append(loopIndent);
                        sb.AppendLine("    size += 4;");
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                        sb.Append(loopIndent);
                        sb.AppendLine("else");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        GenerateSizeValue(sb, dictionary.ValueType, $"{kvpVar}.Value", loopIndent + "    ", depth + 1, isUtf8);
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                    }
                    else
                    {
                        GenerateSizeValue(sb, dictionary.ValueType, $"{kvpVar}.Value", loopIndent, depth + 1, isUtf8);
                    }

                    sb.Append(dictIndent);
                    sb.AppendLine("}"); // end foreach

                    sb.Append(dictIndent);
                    sb.AppendLine($"if ({countVar} > 1) size += {countVar} - 1;"); // Commas

                    sb.Append(indent);
                    sb.AppendLine("}"); // end block
                }
                break;



            case GenJsonDataType.Enum enumType:
                GenerateEnumSizeLogic(sb, enumType, valueAccessor, indent, isUtf8, unquoted);
                break;

            case GenJsonDataType.CustomConverter customConverter:
                sb.Append(indent);
                sb.Append("size += ");
                sb.Append(customConverter.ConverterTypeName);
                sb.Append($".{(isUtf8 ? "GetSizeUtf8" : "GetSize")}(");
                sb.Append(valueAccessor);
                if (customConverter.IsValueType && customConverter.IsNullable) sb.Append(".Value");
                sb.Append(")");
                if (unquoted) sb.Append(" - 2");
                sb.AppendLine(";");
                break;
        }
    }

    private void GenerateEnumSizeLogic(StringBuilder sb, GenJsonDataType.Enum enumType, string valueAccessor, string indent, bool isUtf8, bool unquoted)
    {
        if (enumType.AsString)
        {
            sb.Append(indent);
            sb.Append("size += ");
            sb.Append(valueAccessor);
            sb.AppendLine(" switch");
            sb.Append(indent);
            sb.AppendLine("{");
            foreach (var member in enumType.Members.Value)
            {
                sb.Append(indent);
                sb.Append("    ");
                sb.Append(enumType.TypeName);
                sb.Append(".");
                sb.Append(member);
                sb.Append(" => ");
                int len = isUtf8 ? System.Text.Encoding.UTF8.GetByteCount(member) : member.Length;
                sb.Append(len + (unquoted ? 0 : 2));
                sb.AppendLine(",");
            }
            sb.Append(indent);
            sb.Append("    _ => ");
            sb.Append(isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8((" : "global::GenJson.GenJsonSizeHelper.GetSize((");
            sb.Append(enumType.UnderlyingType);
            sb.Append(")");
            sb.Append(valueAccessor);
            sb.Append(")");
            if (!unquoted) sb.Append(" + 2");
            sb.AppendLine(",");
            sb.Append(indent);
            sb.AppendLine("};");
        }
        else
        {
            sb.Append(indent);
            sb.Append("size += ");
            sb.Append(isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8((" : "global::GenJson.GenJsonSizeHelper.GetSize((");
            sb.Append(enumType.UnderlyingType);
            sb.Append(")");
            sb.Append(valueAccessor);
            sb.AppendLine(");");
        }
    }

    private void GenerateEnumWriteLogic(StringBuilder sb, GenJsonDataType.Enum enumType, string valueAccessor, string indent, bool isUtf8, bool forceQuotes)
    {
        string spanType = isUtf8 ? "byte" : "char";

        sb.Append(indent);
        if (enumType.AsString)
        {
            sb.Append("switch (");
            sb.Append(valueAccessor);
            sb.AppendLine(")");
            sb.Append(indent);
            sb.AppendLine("{");
            foreach (var member in enumType.Members.Value)
            {
                sb.Append(indent);
                sb.Append("    case ");
                sb.Append(enumType.TypeName);
                sb.Append(".");
                sb.Append(member);
                sb.AppendLine(":");
                sb.Append(indent);
                sb.Append("        global::GenJson.GenJsonWriter.WriteString(span, ref index, \"");
                sb.Append(member);
                sb.AppendLine("\");");
                sb.Append(indent);
                sb.AppendLine("        break;");
            }
            sb.Append(indent);
            sb.AppendLine("    default:");
            sb.Append(indent);
            sb.AppendLine(isUtf8 ? "        span[index++] = (byte)'\"';" : "        span[index++] = '\"';");
            sb.Append(indent);
            if (isUtf8)
            {
                sb.Append("        if (!global::System.Buffers.Text.Utf8Formatter.TryFormat");
                sb.Append($"(({enumType.UnderlyingType}){valueAccessor}, span.Slice(index), out int written))");
            }
            else
            {
                sb.Append("        if (!");
                sb.Append($"(({enumType.UnderlyingType}){valueAccessor})");
                sb.AppendLine(".TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
            }

            if (isUtf8) sb.AppendLine();
            sb.Append(indent);
            sb.AppendLine("        {");
            sb.Append(indent);
            sb.AppendLine("            throw new System.Exception(\"Buffer too small\");");
            sb.Append(indent);
            sb.AppendLine("        }");
            sb.Append(indent);
            sb.AppendLine("        index += written;");
            sb.Append(indent);
            sb.AppendLine(isUtf8 ? "        span[index++] = (byte)'\"';" : "        span[index++] = '\"';");
            sb.Append(indent);
            sb.AppendLine("        break;");
            sb.Append(indent);
            sb.AppendLine("}");
        }
        else
        {
            if (forceQuotes)
            {
                sb.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                sb.Append(indent);
            }

            sb.AppendLine("{");
            sb.Append(indent);
            sb.Append("    if (!");
            if (isUtf8)
            {
                sb.AppendLine($"global::System.Buffers.Text.Utf8Formatter.TryFormat(({enumType.UnderlyingType}){valueAccessor}, span.Slice(index), out int written))");
            }
            else
            {
                sb.AppendLine($"(({enumType.UnderlyingType}){valueAccessor}).TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
            }
            sb.Append(indent);
            sb.AppendLine("    {");
            sb.Append(indent);
            sb.AppendLine("        throw new System.Exception(\"Buffer too small\");");
            sb.Append(indent);
            sb.AppendLine("    }");
            sb.Append(indent);
            sb.AppendLine("    index += written;");
            sb.Append(indent);
            sb.AppendLine("}");

            if (forceQuotes)
            {
                sb.Append(indent);
                sb.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
            }
        }
    }

    private void GenerateWriteJsonValue(StringBuilder sb, GenJsonDataType type, string valueAccessor, string indent, int depth, bool isUtf8)
    {
        string spanType = isUtf8 ? "byte" : "char";
        string writeMethod = isUtf8 ? "WriteJsonUtf8" : "WriteJson";

        switch (type)
        {
            case GenJsonDataType.Primitive:
                sb.Append(indent);
                sb.AppendLine("{");
                sb.Append(indent);
                sb.Append("    if (!");
                if (isUtf8)
                {
                    sb.AppendLine($"global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}, span.Slice(index), out int written))");
                }
                else
                {
                    sb.AppendLine($"{valueAccessor}.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                }
                sb.Append(indent);
                sb.AppendLine("    {");
                sb.Append(indent);
                sb.AppendLine("        throw new System.Exception(\"Buffer too small (Primitive)\");");
                sb.Append(indent);
                sb.AppendLine("    }");
                sb.Append(indent);
                sb.AppendLine("    index += written;");
                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Boolean:
                sb.Append(indent);
                sb.Append("if (");
                sb.Append(valueAccessor);
                if (isUtf8)
                {
                    sb.AppendLine(")");
                    sb.Append(indent);
                    sb.AppendLine("{");
                    sb.Append(indent);
                    sb.AppendLine("    span[index++] = (byte)'t'; span[index++] = (byte)'r'; span[index++] = (byte)'u'; span[index++] = (byte)'e';");
                    sb.Append(indent);
                    sb.AppendLine("}");
                    sb.Append(indent);
                    sb.AppendLine("else");
                    sb.Append(indent);
                    sb.AppendLine("{");
                    sb.Append(indent);
                    sb.AppendLine("    span[index++] = (byte)'f'; span[index++] = (byte)'a'; span[index++] = (byte)'l'; span[index++] = (byte)'s'; span[index++] = (byte)'e';");
                    sb.Append(indent);
                    sb.AppendLine("}");
                }
                else
                {
                    sb.AppendLine(")");
                    sb.Append(indent);
                    sb.AppendLine("{");
                    sb.Append(indent);
                    sb.AppendLine("    span[index++] = 't'; span[index++] = 'r'; span[index++] = 'u'; span[index++] = 'e';");
                    sb.Append(indent);
                    sb.AppendLine("}");
                    sb.Append(indent);
                    sb.AppendLine("else");
                    sb.Append(indent);
                    sb.AppendLine("{");
                    sb.Append(indent);
                    sb.AppendLine("    span[index++] = 'f'; span[index++] = 'a'; span[index++] = 'l'; span[index++] = 's'; span[index++] = 'e';");
                    sb.Append(indent);
                    sb.AppendLine("}");
                }
                break;

            case GenJsonDataType.Char:
                sb.Append(indent);
                sb.Append("global::GenJson.GenJsonWriter.WriteChar(span, ref index, ");
                sb.Append(valueAccessor);
                sb.AppendLine(");");
                break;

            case GenJsonDataType.String:
                sb.Append(indent);
                sb.Append("global::GenJson.GenJsonWriter.WriteString(span, ref index, ");
                sb.Append(valueAccessor);
                sb.AppendLine(");");
                break;

            case GenJsonDataType.FloatingPoint fp:
                sb.Append(indent);
                sb.AppendLine("{");

                string? floatType = fp.TypeName.EndsWith("Double") || fp.TypeName.EndsWith("double") ? "double" :
                                   fp.TypeName.EndsWith("Single") || fp.TypeName.EndsWith("float") ? "float" : null;

                if (floatType != null)
                {
                    sb.Append(indent);
                    sb.AppendLine($"    bool isSpecial = {floatType}.IsNaN({valueAccessor}) || {floatType}.IsInfinity({valueAccessor});");
                    sb.Append(indent);
                    sb.AppendLine($"    if (isSpecial) {(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';")}");
                }

                sb.Append(indent);
                sb.Append("    if (!");

                string fmt = (!fp.TypeName.EndsWith("Decimal") && !fp.TypeName.EndsWith("decimal")) ? "R" : "G";

                if (isUtf8)
                {
                    sb.AppendLine($"global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}, span.Slice(index), out int written, new global::System.Buffers.StandardFormat('{fmt}')))");
                }
                else
                {
                    sb.AppendLine($"{valueAccessor}.TryFormat(span.Slice(index), out int written, \"{fmt}\", System.Globalization.CultureInfo.InvariantCulture))");
                }
                sb.Append(indent);
                sb.AppendLine("    {");
                sb.Append(indent);
                sb.AppendLine("        throw new System.Exception(\"Buffer too small (FloatingPoint)\");");
                sb.Append(indent);
                sb.AppendLine("    }");
                sb.Append(indent);
                sb.AppendLine("    index += written;");

                if (floatType != null)
                {
                    sb.Append(indent);
                    sb.AppendLine($"    if (isSpecial) {(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';")}");
                }

                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Uri:
                sb.Append(indent);
                sb.Append("global::GenJson.GenJsonWriter.WriteString(span, ref index, ");
                sb.Append(valueAccessor);
                sb.AppendLine(".OriginalString);");
                break;

            case GenJsonDataType.Guid:
            case GenJsonDataType.TimeSpan:
            case GenJsonDataType.DateTime:
            case GenJsonDataType.DateTimeOffset:
                sb.Append(indent);
                sb.AppendLine("{");
                sb.Append(indent);
                sb.AppendLine(isUtf8 ? "    span[index++] = (byte)'\"';" : "    span[index++] = '\"';");
                sb.Append(indent);
                sb.Append("    if (!");

                if (isUtf8)
                {
                    // Guid, DateTime, DateTimeOffset, TimeSpan supported.
                    char fmtChar = (type is GenJsonDataType.DateTime || type is GenJsonDataType.DateTimeOffset) ? 'O' :
                                   (type is GenJsonDataType.TimeSpan) ? 'c' :
                                   (type is GenJsonDataType.Guid) ? 'D' : default; // Guid default D

                    sb.AppendLine($"global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}, span.Slice(index), out int written, new global::System.Buffers.StandardFormat('{fmtChar}')))");
                }
                else
                {
                    sb.Append(valueAccessor);
                    string? fmt2 = (type is GenJsonDataType.DateTime || type is GenJsonDataType.DateTimeOffset) ? "O" :
                                 (type is GenJsonDataType.TimeSpan) ? "c" : default;
                    sb.AppendLine(fmt2 != null
                        ? $".TryFormat(span.Slice(index), out int written, \"{fmt2}\", System.Globalization.CultureInfo.InvariantCulture))"
                        : $".TryFormat(span.Slice(index), out int written))");
                }
                sb.Append(indent);
                sb.AppendLine("    {");
                sb.Append(indent);
                sb.AppendLine("        throw new System.Exception(\"Buffer too small (Formatted)\");");
                sb.Append(indent);
                sb.AppendLine("    }");
                sb.Append(indent);
                sb.AppendLine("    index += written;");
                sb.Append(indent);
                sb.AppendLine(isUtf8 ? "    span[index++] = (byte)'\"';" : "    span[index++] = '\"';");
                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Version:
                sb.Append(indent);
                sb.AppendLine("{");
                sb.Append(indent);
                sb.AppendLine(isUtf8 ? "    span[index++] = (byte)'\"';" : "    span[index++] = '\"';");
                sb.Append(indent);
                if (isUtf8)
                {
                    sb.AppendLine("    global::System.Span<char> versionBuffer = stackalloc char[64];");
                    sb.Append(indent);
                    sb.AppendLine($"    if (!{valueAccessor}.TryFormat(versionBuffer, out int charsWritten))");
                    sb.Append(indent);
                    sb.AppendLine("    {");
                    sb.Append(indent);
                    sb.AppendLine("        throw new System.Exception(\"Buffer too small (Version)\");");
                    sb.Append(indent);
                    sb.AppendLine("    }");
                    sb.Append(indent);
                    sb.AppendLine($"    int bytesWritten = global::System.Text.Encoding.UTF8.GetBytes(versionBuffer.Slice(0, charsWritten), span.Slice(index));");
                    sb.Append(indent);
                    sb.AppendLine("    index += bytesWritten;");
                }
                else
                {
                    sb.AppendLine($"    if (!{valueAccessor}.TryFormat(span.Slice(index), out int written))");
                    sb.Append(indent);
                    sb.AppendLine("    {");
                    sb.Append(indent);
                    sb.AppendLine("        throw new System.Exception(\"Buffer too small (Version)\");");
                    sb.Append(indent);
                    sb.AppendLine("    }");
                    sb.Append(indent);
                    sb.AppendLine("    index += written;");
                }
                sb.Append(indent);
                sb.AppendLine(isUtf8 ? "    span[index++] = (byte)'\"';" : "    span[index++] = '\"';");
                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Object:
                sb.Append(indent);
                sb.Append(valueAccessor);
                sb.AppendLine($".{writeMethod}(span, ref index, useCountOptimization);");
                break;

            case GenJsonDataType.Nullable nullable:
                sb.Append(indent);
                sb.Append("if (");
                sb.Append(valueAccessor);
                sb.AppendLine(" is null)");
                sb.Append(indent);
                sb.AppendLine("{");
                sb.Append(indent);
                if (isUtf8)
                {
                    sb.AppendLine("    span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';");
                }
                else
                {
                    sb.AppendLine("    span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
                }
                sb.Append(indent);
                sb.AppendLine("}");
                sb.Append(indent);
                sb.AppendLine("else");
                sb.Append(indent);
                sb.AppendLine("{");
                GenerateWriteJsonValue(sb, nullable.Underlying, $"{valueAccessor}.Value", indent + "    ", depth, isUtf8);
                sb.Append(indent);
                sb.AppendLine("}");
                break;

            case GenJsonDataType.Enumerable enumerable:
                {
                    sb.Append(indent);
                    sb.AppendLine("{");

                    string arrayIndent = indent + "    ";

                    sb.Append(arrayIndent);
                    sb.AppendLine(isUtf8 ? "span[index++] = (byte)'[';" : "span[index++] = '[';");

                    sb.Append(arrayIndent);
                    string firstItemVar = $"firstItem{depth}";
                    sb.Append("bool ");
                    sb.Append(firstItemVar);
                    sb.AppendLine(" = true;");

                    string itemVar = $"item{depth}";

                    sb.Append(arrayIndent);
                    sb.Append("foreach (var ");
                    sb.Append(itemVar);
                    sb.Append(" in ");
                    sb.Append(valueAccessor);
                    sb.AppendLine(")");
                    sb.Append(arrayIndent);
                    sb.AppendLine("{");

                    string loopIndent = arrayIndent + "    ";

                    sb.Append(loopIndent);
                    sb.Append("if (!");
                    sb.Append(firstItemVar);
                    sb.AppendLine(")");
                    sb.Append(loopIndent);
                    sb.AppendLine("{");
                    sb.Append(loopIndent);
                    sb.AppendLine(isUtf8 ? "    span[index++] = (byte)',';" : "    span[index++] = ',';");
                    sb.Append(loopIndent);
                    sb.AppendLine("}");
                    sb.Append(loopIndent);
                    sb.Append(firstItemVar);
                    sb.AppendLine(" = false;");

                    if (!enumerable.IsElementValueType && enumerable.ElementType is not GenJsonDataType.Nullable)
                    {
                        sb.Append(loopIndent);
                        sb.Append("if (");
                        sb.Append(itemVar);
                        sb.AppendLine(" is null)");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        sb.Append(loopIndent);
                        sb.AppendLine(isUtf8
                            ? "    span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';"
                            : "    span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                        sb.Append(loopIndent);
                        sb.AppendLine("else");
                        sb.Append(loopIndent);
                        sb.AppendLine("{");
                        GenerateWriteJsonValue(sb, enumerable.ElementType, itemVar, loopIndent + "    ", depth + 1, isUtf8);
                        sb.Append(loopIndent);
                        sb.AppendLine("}");
                    }
                    else
                    {
                        GenerateWriteJsonValue(sb, enumerable.ElementType, itemVar, loopIndent, depth + 1, isUtf8);
                    }

                    sb.Append(arrayIndent);
                    sb.AppendLine("}"); // end foreach

                    sb.Append(arrayIndent);
                    sb.AppendLine(isUtf8 ? "span[index++] = (byte)']';" : "span[index++] = ']';");

                    sb.Append(indent);
                    sb.AppendLine("}"); // end block
                }
                break;

            case GenJsonDataType.Dictionary dictionary:
                {
                    sb.Append(indent);
                    sb.AppendLine("{");

                    string dictIndent = indent + "    ";

                    sb.Append(dictIndent);
                    sb.AppendLine(isUtf8 ? "span[index++] = (byte)'{';" : "span[index++] = '{';");

                    sb.Append(dictIndent);
                    string firstItemVarDict = $"firstItem{depth}";
                    sb.Append("bool ");
                    sb.Append(firstItemVarDict);
                    sb.AppendLine(" = true;");

                    string kvpVar = $"kvp{depth}";

                    sb.Append(dictIndent);
                    sb.Append("foreach (var ");
                    sb.Append(kvpVar);
                    sb.Append(" in ");
                    sb.Append(valueAccessor);
                    sb.AppendLine(")");
                    sb.Append(dictIndent);
                    sb.AppendLine("{");

                    string loopIndentDict = dictIndent + "    ";

                    sb.Append(loopIndentDict);
                    sb.Append("if (!");
                    sb.Append(firstItemVarDict);
                    sb.AppendLine(")");
                    sb.Append(loopIndentDict);
                    sb.AppendLine("{");
                    sb.Append(loopIndentDict);
                    sb.AppendLine(isUtf8 ? "    span[index++] = (byte)',';" : "    span[index++] = ',';");
                    sb.Append(loopIndentDict);
                    sb.AppendLine("}");
                    sb.Append(loopIndentDict);
                    sb.Append(firstItemVarDict);
                    sb.AppendLine(" = false;");

                    // Key
                    sb.Append(loopIndentDict);
                    switch (dictionary.KeyType)
                    {
                        case GenJsonDataType.CustomConverter customKeyConverter:
                            sb.Append(customKeyConverter.ConverterTypeName);
                            sb.Append($".{writeMethod}(span, ref index, ");
                            sb.Append($"{kvpVar}.Key");
                            sb.AppendLine(");");
                            break;
                        case GenJsonDataType.Enum en:
                            GenerateEnumWriteLogic(sb, en, $"{kvpVar}.Key", loopIndentDict, isUtf8, forceQuotes: true);
                            break;
                        case GenJsonDataType.Uri:
                            sb.Append("global::GenJson.GenJsonWriter.WriteString(span, ref index, ");
                            sb.Append(kvpVar);
                            sb.AppendLine(".Key.OriginalString);");
                            break;
                        case GenJsonDataType.Version:
                            {
                                sb.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                sb.Append(loopIndentDict);
                                string keyVal = $"{kvpVar}.Key";
                                if (isUtf8)
                                {
                                    sb.AppendLine("{ global::System.Span<char> versionBuffer = stackalloc char[64];");
                                    sb.Append(loopIndentDict);
                                    sb.AppendLine($"  if (!{keyVal}.TryFormat(versionBuffer, out int charsWritten)) throw new System.Exception(\"Buffer too small (Key)\");");
                                    sb.Append(loopIndentDict);
                                    sb.AppendLine($"  int bytesWritten = global::System.Text.Encoding.UTF8.GetBytes(versionBuffer.Slice(0, charsWritten), span.Slice(index));");
                                    sb.Append(loopIndentDict);
                                    sb.AppendLine("  index += bytesWritten; }");
                                }
                                else
                                {
                                    sb.AppendLine($"{{ if (!{keyVal}.TryFormat(span.Slice(index), out int written)) throw new System.Exception(\"Buffer too small (Key)\");");
                                    sb.Append(loopIndentDict);
                                    sb.AppendLine("  index += written; }");
                                }
                                sb.Append(loopIndentDict);
                                sb.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                break;
                            }
                        case GenJsonDataType.Primitive:
                        case GenJsonDataType.FloatingPoint:
                        case GenJsonDataType.Guid:
                        case GenJsonDataType.DateTime:
                        case GenJsonDataType.TimeSpan:
                        case GenJsonDataType.DateTimeOffset:
                            {
                                sb.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                sb.Append(loopIndentDict);

                                string keyVal = $"{kvpVar}.Key";

                                string? fmtKey = dictionary.KeyType switch
                                {
                                    GenJsonDataType.FloatingPoint fp => !fp.TypeName.EndsWith("Decimal") ? "R" : "G",
                                    GenJsonDataType.DateTime or GenJsonDataType.DateTimeOffset => "O",
                                    GenJsonDataType.TimeSpan => "c",
                                    _ => null
                                };

                                sb.Append("{ if (!");

                                if (isUtf8)
                                {
                                    char fmtChar2 = (dictionary.KeyType is GenJsonDataType.DateTime || dictionary.KeyType is GenJsonDataType.DateTimeOffset) ? 'O' :
                                                   (dictionary.KeyType is GenJsonDataType.TimeSpan) ? 'c' :
                                                   (dictionary.KeyType is GenJsonDataType.Guid) ? 'D' :
                                                    (dictionary.KeyType is GenJsonDataType.FloatingPoint fp2 && !fp2.TypeName.EndsWith("Decimal")) ? 'R' :
                                                    (dictionary.KeyType is GenJsonDataType.FloatingPoint fp3 && fp3.TypeName.EndsWith("Decimal")) ? 'G' :
                                                    'G';

                                    sb.Append($"global::System.Buffers.Text.Utf8Formatter.TryFormat({keyVal}, span.Slice(index), out int written, new global::System.Buffers.StandardFormat('{fmtChar2}')))");
                                }
                                else
                                {
                                    sb.Append(keyVal);
                                    sb.Append(fmtKey != null
                                        ? $".TryFormat(span.Slice(index), out int written, \"{fmtKey}\", System.Globalization.CultureInfo.InvariantCulture))"
                                        : $".TryFormat(span.Slice(index), out int written))");
                                }

                                sb.Append(loopIndentDict);
                                sb.AppendLine("    { throw new System.Exception(\"Buffer too small (Key)\"); }");
                                sb.Append(loopIndentDict);
                                sb.AppendLine("index += written; }");
                                sb.Append(loopIndentDict);
                                sb.AppendLine(isUtf8 ? "span[index++] = (byte)'\"';" : "span[index++] = '\"';");
                                break;
                            }
                        case GenJsonDataType.Boolean:
                            if (isUtf8)
                            {
                                sb.AppendLine($"if ({kvpVar}.Key) {{ span[index++] = (byte)'\"'; span[index++] = (byte)'t'; span[index++] = (byte)'r'; span[index++] = (byte)'u'; span[index++] = (byte)'e'; span[index++] = (byte)'\"'; }}");
                                sb.Append(loopIndentDict);
                                sb.AppendLine("else { span[index++] = (byte)'\"'; span[index++] = (byte)'f'; span[index++] = (byte)'a'; span[index++] = (byte)'l'; span[index++] = (byte)'s'; span[index++] = (byte)'e'; span[index++] = (byte)'\"'; }");
                            }
                            else
                            {
                                sb.AppendLine($"if ({kvpVar}.Key) {{ span[index++] = '\"'; span[index++] = 't'; span[index++] = 'r'; span[index++] = 'u'; span[index++] = 'e'; span[index++] = '\"'; }}");
                                sb.Append(loopIndentDict);
                                sb.AppendLine("else { span[index++] = '\"'; span[index++] = 'f'; span[index++] = 'a'; span[index++] = 'l'; span[index++] = 's'; span[index++] = 'e'; span[index++] = '\"'; }");
                            }
                            break;
                        case GenJsonDataType.Char:
                            sb.Append("global::GenJson.GenJsonWriter.WriteChar(span, ref index, ");
                            sb.Append(kvpVar);
                            sb.AppendLine(".Key);");
                            break;
                        case GenJsonDataType.String:
                            sb.Append("global::GenJson.GenJsonWriter.WriteString(span, ref index, ");
                            sb.Append(kvpVar);
                            sb.AppendLine(".Key);");
                            break;
                        default:
                            sb.Append("global::GenJson.GenJsonWriter.WriteString(span, ref index, ");
                            sb.Append(kvpVar);
                            sb.AppendLine(".Key.ToString());");
                            break;
                    }
                    sb.Append(loopIndentDict);
                    sb.AppendLine(isUtf8 ? "span[index++] = (byte)':';" : "span[index++] = ':';");

                    // Value
                    if (!dictionary.IsValueValueType && dictionary.ValueType is not GenJsonDataType.Nullable)
                    {
                        sb.Append(loopIndentDict);
                        sb.Append("if (");
                        sb.Append(kvpVar);
                        sb.AppendLine(".Value is null)");
                        sb.Append(loopIndentDict);
                        sb.AppendLine("{");
                        sb.Append(loopIndentDict);
                        sb.AppendLine(isUtf8
                            ? "    span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';"
                            : "    span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
                        sb.Append(loopIndentDict);
                        sb.AppendLine("}");
                        sb.Append(loopIndentDict);
                        sb.AppendLine("else");
                        sb.Append(loopIndentDict);
                        sb.AppendLine("{");
                        GenerateWriteJsonValue(sb, dictionary.ValueType, $"{kvpVar}.Value", loopIndentDict + "    ", depth + 1, isUtf8);
                        sb.Append(loopIndentDict);
                        sb.AppendLine("}");
                    }
                    else
                    {
                        GenerateWriteJsonValue(sb, dictionary.ValueType, $"{kvpVar}.Value", loopIndentDict, depth + 1, isUtf8);
                    }

                    sb.Append(dictIndent);
                    sb.AppendLine("}"); // end foreach

                    sb.Append(dictIndent);
                    sb.AppendLine(isUtf8 ? "span[index++] = (byte)'}';" : "span[index++] = '}';");

                    sb.Append(indent);
                    sb.AppendLine("}"); // end block
                }
                break;

            case GenJsonDataType.Enum enumType:
                GenerateEnumWriteLogic(sb, enumType, valueAccessor, indent, isUtf8, forceQuotes: false);
                break;

            case GenJsonDataType.CustomConverter customConverter:
                sb.Append(indent);
                sb.Append(customConverter.ConverterTypeName);
                sb.Append($".{writeMethod}(span, ref index, ");
                sb.Append(valueAccessor);
                if (customConverter.IsValueType && customConverter.IsNullable) sb.Append(".Value");
                sb.AppendLine(");");
                break;
        }
    }

    private void GenerateCalculateJsonSize(StringBuilder sb, ClassData data, System.Collections.Generic.IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string methodName = isUtf8 ? "CalculateJsonSizeUtf8" : "CalculateJsonSize";
        string sizeHelper = isUtf8 ? "global::GenJson.GenJsonSizeHelper.GetSizeUtf8" : "global::GenJson.GenJsonSizeHelper.GetSize";

        sb.Append("        public ");
        sb.Append(newModifier);
        sb.AppendLine($"int {methodName}(bool useCountOptimization = false) => {methodName}(useCountOptimization, false);");
        sb.AppendLine();
        sb.Append("        public ");
        sb.Append(newModifier);
        sb.AppendLine($"int {methodName}(bool useCountOptimization, bool hasLeadingProperty)");
        sb.AppendLine("        {");
        if (data.DerivedTypes.Value.Count > 0)
        {
            sb.AppendLine("            switch (this)");
            sb.AppendLine("            {");
            int derivedIdx = 0;
            foreach (var derived in data.DerivedTypes.Value)
            {
                derivedIdx++;
                sb.AppendLine("                case " + derived.TypeName + " d" + derivedIdx + ":");
                var discKey = data.PolymorphicDiscriminatorProp ?? "$type";
                int overhead = GetEscapedKeyLength(discKey, isUtf8, isCount: false);
                overhead += derived.IsIntDiscriminator
                    ? derived.DiscriminatorValue.Length
                    : GetEscapedJsonStringLength(derived.DiscriminatorValue, isUtf8);
                sb.AppendLine($"                    return d" + derivedIdx + $".{methodName}(useCountOptimization, hasLeadingProperty: true) + " + overhead + ";");
            }
            sb.AppendLine("                default:");
            if (data.IsAbstract)
            {
                sb.AppendLine("                    global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                sb.AppendLine("                    return default;");
            }
            else
            {
                sb.AppendLine("                    if (this.GetType() != typeof(" + data.ClassName + "))");
                sb.AppendLine("                    {");
                sb.AppendLine("                        global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                sb.AppendLine("                    }");
                sb.AppendLine("                    break;");
            }
            sb.AppendLine("            }");

            if (data.IsAbstract)
            {
                sb.AppendLine("        }");
                sb.AppendLine();
                return;
            }
        }
        sb.AppendLine("            int size = 2;");
        sb.AppendLine("            int propertyCount = hasLeadingProperty ? 1 : 0;");

        foreach (var prop in allProperties)
        {
            string indent = "            ";
            string valueAccessor = $"this.{prop.Name}";
            if (prop.IsNullable)
            {
                sb.AppendLine("            {");
                sb.AppendLine($"                var _prop = this.{prop.Name};");
                sb.AppendLine("                if (_prop is not null)");
                sb.AppendLine("                {");
                indent = "                    ";
                valueAccessor = "_prop";
            }

            sb.Append(indent);
            sb.AppendLine("propertyCount++;");
            if (prop.Type is GenJsonDataType.Enumerable en)
            {
                int countOverhead = GetEscapedKeyLength(prop.JsonName, isUtf8, isCount: true); // "$Name":
                sb.Append(indent);
                sb.AppendLine("if (useCountOptimization)");
                sb.Append(indent);
                sb.AppendLine("{");
                string subIndent = indent + "    ";
                if (en.IsArray)
                {
                    sb.Append(subIndent);
                    sb.Append("size += ");
                    sb.Append(countOverhead);
                    sb.AppendLine(";");

                    sb.Append(subIndent);
                    sb.Append($"size += {sizeHelper}({valueAccessor}");
                    sb.AppendLine(".Length);");

                    sb.Append(subIndent);
                    sb.AppendLine("size += 1;"); // Comma
                }
                else
                {
                    sb.Append(subIndent);
                    sb.AppendLine("{");
                    GenerateGetCollectionCount(sb, subIndent, valueAccessor, en.IsArray);

                    sb.Append(subIndent);
                    sb.AppendLine("    if (_count >= 0)");
                    sb.Append(subIndent);
                    sb.AppendLine("    {");
                    sb.Append(subIndent);
                    sb.Append("        size += ");
                    sb.Append(countOverhead);
                    sb.AppendLine(";");
                    sb.Append(subIndent);
                    sb.AppendLine($"        size += {sizeHelper}(_count);");
                    sb.Append(subIndent);
                    sb.AppendLine("        size += 1;");
                    sb.Append(subIndent);
                    sb.AppendLine("    }");
                    sb.Append(subIndent);
                    sb.AppendLine("}");
                }
                sb.Append(indent);
                sb.AppendLine("}");
            }
            else if (prop.Type is GenJsonDataType.Dictionary)
            {
                int countOverhead = GetEscapedKeyLength(prop.JsonName, isUtf8, isCount: true); // "$Name":
                sb.Append(indent);
                sb.AppendLine("if (useCountOptimization)");
                sb.Append(indent);
                sb.AppendLine("{");
                string subIndent = indent + "    ";
                sb.Append(subIndent);
                sb.Append("size += ");
                sb.Append(countOverhead);
                sb.AppendLine(";");

                sb.Append(subIndent);
                sb.Append($"size += {sizeHelper}({valueAccessor}");
                sb.AppendLine(".Count);");

                sb.Append(subIndent);
                sb.AppendLine("size += 1;"); // Comma
                sb.Append(indent);
                sb.AppendLine("}");
            }

            sb.Append(indent);
            sb.Append("size += ");
            sb.Append(GetEscapedKeyLength(prop.JsonName, isUtf8, isCount: false)); // "Key":
            sb.AppendLine(";");

            GenerateSizeValue(sb, prop.Type, valueAccessor, indent, 0, isUtf8);

            if (prop.IsNullable)
            {
                sb.AppendLine("                }");
                sb.AppendLine("            }");
            }
        }

        sb.AppendLine("            if (propertyCount > 0) size += propertyCount - 1;");
        sb.AppendLine("            return size;");
        sb.AppendLine("        }");
        sb.AppendLine();
    }

    private void GenerateToJson(StringBuilder sb, string newModifier, bool isUtf8)
    {
        string methodName = isUtf8 ? "ToJsonUtf8" : "ToJson";
        string returnType = isUtf8 ? "byte[]" : "string";
        string methodSig = $"public {newModifier}{returnType} {methodName}(bool useCountOptimization = false)";

        sb.AppendLine($"        {methodSig}");
        sb.AppendLine("        {");
        if (isUtf8)
        {
            sb.AppendLine("            var bytes = new byte[CalculateJsonSizeUtf8(useCountOptimization)];");
            sb.AppendLine("            System.Span<byte> span = bytes;");
            sb.AppendLine("            int index = 0;");
            sb.AppendLine("            WriteJsonUtf8(span, ref index, useCountOptimization);");
            sb.AppendLine("            return bytes;");
        }
        else
        {
            sb.AppendLine("            return string.Create(CalculateJsonSize(useCountOptimization), (this, useCountOptimization), (span, state) =>");
            sb.AppendLine("            {");
            sb.AppendLine("                int index = 0;");
            sb.AppendLine("                state.Item1.WriteJson(span, ref index, state.Item2);");
            sb.AppendLine("            });");
        }
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine();
    }

    private void GenerateWriteJson(StringBuilder sb, ClassData data, System.Collections.Generic.IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string spanType = isUtf8 ? "System.Span<byte>" : "System.Span<char>";
        string methodName = isUtf8 ? "WriteJsonUtf8" : "WriteJson";
        string methodContent = isUtf8 ? "WriteJsonContentUtf8" : "WriteJsonContent";

        sb.Append("        public ");
        sb.Append(newModifier);
        sb.AppendLine($"void {methodName}({spanType} span, ref int index, bool useCountOptimization = false)");
        sb.AppendLine("        {");
        if (data.DerivedTypes.Value.Count > 0)
        {
            sb.AppendLine("            switch (this)");
            sb.AppendLine("            {");
            int derivedIdx = 0;
            foreach (var derived in data.DerivedTypes.Value)
            {
                derivedIdx++;
                sb.AppendLine("                case " + derived.TypeName + " d" + derivedIdx + ":");
                sb.AppendLine("                {");
                sb.AppendLine(isUtf8 ? "                    span[index++] = (byte)'{';" : "                    span[index++] = '{';");
                var discKey = data.PolymorphicDiscriminatorProp ?? "$type";
                sb.AppendLine($"                    global::GenJson.GenJsonWriter.WriteString(span, ref index, \"{EscapeCSharpStringLiteral(discKey)}\");");
                sb.AppendLine(isUtf8 ? "                    span[index++] = (byte)':';" : "                    span[index++] = ':';");
                if (derived.IsIntDiscriminator)
                {
                    foreach (char c in derived.DiscriminatorValue)
                        sb.AppendLine("                    span[index++] = " + (isUtf8 ? "(byte)" : "") + "'" + c + "';");
                }
                else
                {
                    sb.AppendLine($"                    global::GenJson.GenJsonWriter.WriteString(span, ref index, \"{EscapeCSharpStringLiteral(derived.DiscriminatorValue)}\");");
                }
                sb.AppendLine("                    d" + derivedIdx + $".{methodContent}(span, ref index, useCountOptimization, hasLeadingProperty: true);");
                sb.AppendLine(isUtf8 ? "                    span[index++] = (byte)'}';" : "                    span[index++] = '}';");
                sb.AppendLine("                    return;");
                sb.AppendLine("                }");
            }

            sb.AppendLine("                default:");
            if (data.IsAbstract)
            {
                // ...
                sb.AppendLine("                    global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                sb.AppendLine("                    return;");
            }
            else
            {
                sb.AppendLine("                    if (this.GetType() != typeof(" + data.ClassName + "))");
                sb.AppendLine("                    {");
                sb.AppendLine("                        global::GenJson.ThrowHelper.ThrowUnknownDerivedType(this.GetType());");
                sb.AppendLine("                    }");
                sb.AppendLine("                    break;");
            }
            sb.AppendLine("            }");

            if (data.IsAbstract)
            {
                sb.AppendLine("        }");
                sb.AppendLine();
                return;
            }
        }
        sb.AppendLine(isUtf8 ? "            span[index++] = (byte)'{';" : "            span[index++] = '{';");
        sb.AppendLine($"            {methodContent}(span, ref index, useCountOptimization);");
        sb.AppendLine(isUtf8 ? "            span[index++] = (byte)'}';" : "            span[index++] = '}';");
        sb.AppendLine("        }");

        sb.AppendLine();
    }


    private void GenerateKeyWrite(StringBuilder sb, string indent, string propJsonName, bool isUtf8, bool isCount)
    {
        if (isUtf8)
        {
            var bytes = EncodeKeyToUtf8Bytes(propJsonName, leadingComma: false, isCount: isCount);
            var bytesStr = string.Join(", ", bytes);
            sb.Append(indent);
            sb.AppendLine($"((System.ReadOnlySpan<byte>)(new byte[] {{ {bytesStr} }})).CopyTo(span.Slice(index)); index += {bytes.Length};");
        }
        else
        {
            var (escapedKey, actualLength) = EncodeKeyToUtf16(propJsonName, isCount);
            sb.Append(indent);
            sb.AppendLine($"global::System.MemoryExtensions.AsSpan(\"{escapedKey}\").CopyTo(span.Slice(index)); index += {actualLength};");
        }
    }

    private static (string escaped, int actualLength) EncodeKeyToUtf16(string propName, bool isCount)
    {
        var sb = new System.Text.StringBuilder();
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
                case '"': sb.Append("\\\\\\\""); length += 2; break;
                case '\\': sb.Append("\\\\\\\\"); length += 2; break;
                case '\b': sb.Append("\\\\b"); length += 2; break;
                case '\f': sb.Append("\\\\f"); length += 2; break;
                case '\n': sb.Append("\\\\n"); length += 2; break;
                case '\r': sb.Append("\\\\r"); length += 2; break;
                case '\t': sb.Append("\\\\t"); length += 2; break;
                case char.MaxValue: sb.Append("\\\\uffff"); length += 6; break;
                case '\u0085': sb.Append("\\u0085"); length += 1; break;
                case '\u2028': sb.Append("\\u2028"); length += 1; break;
                case '\u2029': sb.Append("\\u2029"); length += 1; break;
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

    private static byte[] EncodeKeyToUtf8Bytes(string propName, bool leadingComma, bool isCount)
    {
        var sb = new System.Text.StringBuilder();
        if (leadingComma) sb.Append(',');
        if (isCount) sb.Append("\"$");
        else sb.Append('"');
        
        foreach (char c in propName)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case char.MaxValue: sb.Append("\\uffff"); break;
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
        
        return System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static int GetEscapedKeyLength(string propName, bool isUtf8, bool isCount)
    {
        return isUtf8
            ? EncodeKeyToUtf8Bytes(propName, leadingComma: false, isCount: isCount).Length
            : EncodeKeyToUtf16(propName, isCount).actualLength;
    }

    private static int GetEscapedJsonStringLength(string value, bool isUtf8)
    {
        // Same as escaped key length without the trailing ':'
        return GetEscapedKeyLength(value, isUtf8, isCount: false) - 1;
    }

    private static string EscapeCSharpStringLiteral(string value)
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

    private static char GetHexChar(int n) => (char)(n < 10 ? n + '0' : n - 10 + 'a');

    private void GenerateWriteJsonContent(StringBuilder sb, ClassData data, System.Collections.Generic.IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string spanType = isUtf8 ? "System.Span<byte>" : "System.Span<char>";
        string methodName = isUtf8 ? "WriteJsonContentUtf8" : "WriteJsonContent";

        sb.Append("        public ");
        sb.Append(newModifier);
        sb.AppendLine($"void {methodName}({spanType} span, ref int index, bool useCountOptimization = false) => {methodName}(span, ref index, useCountOptimization, false);");
        sb.AppendLine();
        sb.Append("        public ");
        sb.Append(newModifier);
        sb.AppendLine($"void {methodName}({spanType} span, ref int index, bool useCountOptimization, bool hasLeadingProperty)");
        sb.AppendLine("        {");
        sb.AppendLine("            bool first = !hasLeadingProperty;");

        foreach (var prop in allProperties)
        {
            string indent = "            ";
            string valueAccessor = $"this.{prop.Name}";
            if (prop.IsNullable)
            {
                sb.AppendLine("            {");
                sb.AppendLine($"                var _prop = this.{prop.Name};");
                sb.AppendLine("                if (_prop is not null)");
                sb.AppendLine("                {");
                indent = "                    ";
                valueAccessor = "_prop";
            }

            sb.Append(indent);
            sb.AppendLine("if (!first)");
            sb.Append(indent);
            sb.AppendLine("{");
            sb.Append(indent);
            sb.AppendLine(isUtf8 ? "    span[index++] = (byte)',';" : "    span[index++] = ',';");
            sb.Append(indent);
            sb.AppendLine("}");
            sb.Append(indent);
            sb.AppendLine("first = false;");

            if (prop.Type is GenJsonDataType.Enumerable en)
            {
                sb.Append(indent);
                sb.AppendLine("if (useCountOptimization)");
                sb.Append(indent);
                sb.AppendLine("{");
                string subIndent = indent + "    ";
                if (en.IsArray)
                {
                    GenerateKeyWrite(sb, subIndent, prop.JsonName, isUtf8, isCount: true);

                    sb.Append(subIndent);
                    if (isUtf8)
                    {
                        sb.Append($"{{ if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}");
                        sb.AppendLine(".Length, span.Slice(index), out int written))");
                    }
                    else
                    {
                        sb.Append($"{{ if (!{valueAccessor}");
                        sb.AppendLine(".Length.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                    }
                    sb.Append(subIndent);
                    sb.AppendLine("    { throw new System.Exception(\"Buffer too small (Count)\"); }");
                    sb.Append(subIndent);
                    sb.AppendLine("    index += written; }");

                    sb.Append(subIndent);
                    sb.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                }
                else
                {
                    sb.Append(subIndent);
                    sb.AppendLine("{");
                    GenerateGetCollectionCount(sb, subIndent, valueAccessor, en.IsArray);

                    sb.Append(subIndent);
                    sb.AppendLine("    if (_count >= 0)");
                    sb.Append(subIndent);
                    sb.AppendLine("    {");
                    GenerateKeyWrite(sb, subIndent + "        ", prop.JsonName, isUtf8, isCount: true);

                    sb.Append(subIndent);
                    if (isUtf8)
                    {
                        sb.AppendLine("        { if (!global::System.Buffers.Text.Utf8Formatter.TryFormat(_count, span.Slice(index), out int written))");
                    }
                    else
                    {
                        sb.AppendLine("        { if (!_count.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                    }
                    sb.Append(subIndent);
                    sb.AppendLine("            { throw new System.Exception(\"Buffer too small (Count)\"); }");
                    sb.Append(subIndent);
                    sb.AppendLine("            index += written; }");

                    sb.Append(subIndent);
                    sb.AppendLine(isUtf8 ? "        span[index++] = (byte)',';" : "        span[index++] = ',';");
                    sb.Append(subIndent);
                    sb.AppendLine("    }");
                    sb.Append(subIndent);
                    sb.AppendLine("}");
                }
                sb.Append(indent);
                sb.AppendLine("}");
            }
            else if (prop.Type is GenJsonDataType.Dictionary)
            {
                sb.Append(indent);
                sb.AppendLine("if (useCountOptimization)");
                sb.Append(indent);
                sb.AppendLine("{");
                string subIndent = indent + "    ";
                GenerateKeyWrite(sb, subIndent, prop.JsonName, isUtf8, isCount: true);

                sb.Append(subIndent);
                if (isUtf8)
                {
                    sb.Append($"{{ if (!global::System.Buffers.Text.Utf8Formatter.TryFormat({valueAccessor}");
                    sb.AppendLine(".Count, span.Slice(index), out int written))");
                }
                else
                {
                    sb.Append($"{{ if (!{valueAccessor}");
                    sb.AppendLine(".Count.TryFormat(span.Slice(index), out int written, default, System.Globalization.CultureInfo.InvariantCulture))");
                }
                sb.Append(subIndent);
                sb.AppendLine("    { throw new System.Exception(\"Buffer too small (Count)\"); }");
                sb.Append(subIndent);
                sb.AppendLine("    index += written; }");

                sb.Append(subIndent);
                sb.AppendLine(isUtf8 ? "span[index++] = (byte)',';" : "span[index++] = ',';");
                sb.Append(indent);
                sb.AppendLine("}");
            }

            GenerateKeyWrite(sb, indent, prop.JsonName, isUtf8, isCount: false);

            GenerateWriteJsonValue(sb, prop.Type, valueAccessor, indent, 0, isUtf8);

            if (prop.IsNullable)
            {
                sb.AppendLine("                }");
                sb.AppendLine("            }");
            }
        }
        sb.AppendLine("        }");
    }



    private void GenerateGetCollectionCount(StringBuilder sb, string indent, string valueAccessor, bool isArray)
    {
        sb.Append(indent);
        sb.AppendLine("    int _count = -1;");
        sb.Append(indent);
        string memberName = isArray ? "Length" : "Count";
        sb.AppendLine($"    if ({valueAccessor} != null) _count = {valueAccessor}.{memberName};");
    }

    private void GenerateFromJson(StringBuilder sb, ClassData data, string newModifier, bool isUtf8)
    {
        string inputType = isUtf8 ? "System.ReadOnlySpan<byte>" : "System.ReadOnlySpan<char>";
        string methodName = isUtf8 ? "FromJsonUtf8" : "FromJson";
        string parseMethod = isUtf8 ? "ParseUtf8" : "Parse";

        sb.Append("        public static ");
        sb.Append(newModifier);
        sb.AppendLine(data.ClassName + $"? {methodName}({inputType} json, bool useCountOptimization = false)");
        sb.AppendLine("        {");
        sb.AppendLine($"            int index = 0;");
        sb.AppendLine($"            return {parseMethod}(json, ref index, useCountOptimization);");
        sb.AppendLine("        }");
        sb.AppendLine();
    }

    private void GenerateTryFromJson(StringBuilder sb, ClassData data, string newModifier, bool isUtf8)
    {
        string inputType = isUtf8 ? "System.ReadOnlySpan<byte>" : "System.ReadOnlySpan<char>";
        string methodName = isUtf8 ? "TryFromJsonUtf8" : "TryFromJson";
        string fromJsonMethod = isUtf8 ? "FromJsonUtf8" : "FromJson";
        bool isStruct = data.Keyword.Contains("struct");
        string nullableSuffix = isStruct ? "" : "?";

        sb.Append("        public static ");
        sb.Append(newModifier);
        sb.AppendLine($"bool {methodName}({inputType} json, bool useCountOptimization, out {data.ClassName}{nullableSuffix} result)");
        sb.AppendLine("        {");
        sb.AppendLine($"            var parsed = {fromJsonMethod}(json, useCountOptimization);");
        sb.AppendLine("            if (parsed != null)");
        sb.AppendLine("            {");
        if (isStruct)
        {
            sb.AppendLine("                result = parsed.Value;");
        }
        else
        {
            sb.AppendLine("                result = parsed;");
        }
        sb.AppendLine("                return true;");
        sb.AppendLine("            }");
        sb.AppendLine("            result = default;");
        sb.AppendLine("            return false;");
        sb.AppendLine("        }");
        sb.AppendLine();
    }

    private void GenerateParse(StringBuilder sb, ClassData data, System.Collections.Generic.IReadOnlyList<PropertyData> allProperties, string newModifier, bool isUtf8)
    {
        string spanType = isUtf8 ? "System.ReadOnlySpan<byte>" : "System.ReadOnlySpan<char>";
        string methodName = isUtf8 ? "ParseUtf8" : "Parse";
        string parserPrefix = "TryParse";
        string indent = "            ";

        sb.Append("        internal static ");
        sb.Append(newModifier);
        sb.AppendLine(data.ClassName + $"? {methodName}({spanType} json, ref int index, bool useCountOptimization = false)");
        sb.AppendLine("        {");

        // Ensure Expect '{'
        sb.Append(indent);
        sb.Append($"if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, ");
        sb.AppendLine(isUtf8 ? "(byte)'{'))" : "'{'))");
        sb.Append(indent);
        sb.AppendLine("    return null;");
        sb.AppendLine();

        // Cached Byte arrays for Utf8 keys
        if (isUtf8)
        {
            foreach (var prop in allProperties)
            {
                sb.Append(indent);
                sb.Append($"System.ReadOnlySpan<byte> _Utf8");
                sb.Append(prop.Name);
                sb.Append($" = new byte[] {{ ");
                var bytes = System.Text.Encoding.UTF8.GetBytes(prop.JsonName);
                sb.Append(string.Join(", ", bytes));
                sb.AppendLine($" }};");

                if (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
                {
                    sb.Append(indent);
                    sb.Append($"System.ReadOnlySpan<byte> _Utf8_count_");
                    sb.Append(prop.Name);
                    sb.Append($" = new byte[] {{ ");
                    var countBytes = System.Text.Encoding.UTF8.GetBytes("$" + prop.JsonName);
                    sb.Append(string.Join(", ", countBytes));
                    sb.AppendLine($" }};");
                }
            }
            if (data.PolymorphicDiscriminatorProp != null)
            {
                sb.Append(indent);
                sb.Append($"System.ReadOnlySpan<byte> _Utf8_type = new byte[] {{ ");
                var bytes = System.Text.Encoding.UTF8.GetBytes(data.PolymorphicDiscriminatorProp);
                sb.Append(string.Join(", ", bytes));
                sb.AppendLine($" }};");
            }
            sb.AppendLine();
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

            sb.Append(indent);
            sb.Append($"if (global::GenJson.GenJsonParser.TryFindProperty(json, index - 1, \"{EscapeCSharpStringLiteral(discName)}\", out var valIndex))");
            sb.AppendLine();
            sb.Append(indent);
            sb.AppendLine("{");
            sb.Append(indent);
            sb.AppendLine("    int tempIndex = valIndex;");

            sb.Append(indent);
            sb.AppendLine("    if (tempIndex < json.Length)");
            sb.Append(indent);
            sb.AppendLine("    {");
            sb.Append(indent);
            string cType = isUtf8 ? "byte" : "char";
            sb.AppendLine($"        {cType} c = json[tempIndex];");

            sb.Append(indent);
            sb.AppendLine(isUtf8 ? "        if (c == (byte)'\"')" : "        if (c == '\"')");
            sb.Append(indent);
            sb.AppendLine("        {");

            foreach (var derived in data.DerivedTypes.Value.Where(d => !d.IsIntDiscriminator))
            {
                sb.Append(indent);
                sb.Append($"            if (global::GenJson.GenJsonParser.MatchesKey(json, ref tempIndex, \"{EscapeCSharpStringLiteral(derived.DiscriminatorValue)}\"))");
                sb.AppendLine();
                sb.Append(indent);
                sb.AppendLine("            {");
                sb.Append(indent);
                sb.AppendLine("                int i = index - 1;");
                sb.Append(indent);
                sb.AppendLine($"                var result = {derived.TypeName}.{methodName}(json, ref i, useCountOptimization);");
                sb.Append(indent);
                sb.AppendLine("                index = i;");
                sb.Append(indent);
                sb.AppendLine("                return result;");
                sb.Append(indent);
                sb.AppendLine("            }");
            }
            sb.Append(indent);
            sb.AppendLine("        }");

            sb.Append(indent);
            sb.AppendLine(isUtf8 ? "        else if ((c >= (byte)'0' && c <= (byte)'9') || c == (byte)'-')" : "        else if (char.IsDigit(c) || c == '-')");
            sb.Append(indent);
            sb.AppendLine("        {");
            sb.Append(indent);
            sb.AppendLine($"            if (global::GenJson.GenJsonParser.{parserPrefix}Int(json, ref tempIndex, out int iVal))");
            sb.Append(indent);
            sb.AppendLine("            {");
            if (data.DerivedTypes.Value.Any(d => d.IsIntDiscriminator))
            {
                sb.Append(indent);
                sb.AppendLine("                switch (iVal)");
                sb.Append(indent);
                sb.AppendLine("                {");
                foreach (var derived in data.DerivedTypes.Value.Where(d => d.IsIntDiscriminator))
                {
                    sb.Append(indent);
                    sb.AppendLine($"                    case {derived.DiscriminatorValue}:");
                    sb.Append(indent);
                    sb.AppendLine("                    {");
                    sb.Append(indent);
                    sb.AppendLine("                        int i = index - 1;");
                    sb.Append(indent);
                    sb.AppendLine($"                        var result = {derived.TypeName}.{methodName}(json, ref i, useCountOptimization);");
                    sb.Append(indent);
                    sb.AppendLine("                        index = i;");
                    sb.Append(indent);
                    sb.AppendLine("                        return result;");
                    sb.Append(indent);
                    sb.AppendLine("                    }");
                }
                sb.Append(indent);
                sb.AppendLine("                }");
            }
            sb.Append(indent);
            sb.AppendLine("            }");
            sb.Append(indent);
            sb.AppendLine("        }");

            sb.Append(indent);
            sb.AppendLine("    }");
            sb.Append(indent);
            sb.AppendLine("}");
            sb.AppendLine();
        }

        // Locals for properties
        foreach (var prop in allProperties)
        {
            sb.Append(indent);
            sb.Append(prop.TypeName);
            if (prop.IsNullable) sb.Append("?");
            sb.Append(" _");
            sb.Append(prop.Name);
            sb.AppendLine(" = default;");

            if (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
            {
                sb.Append(indent);
                sb.Append("int _");
                sb.Append(prop.Name);
                sb.AppendLine("_count = -1;");
            }

            if (data.IsNullableContext && !prop.IsNullable)
            {
                sb.Append(indent);
                sb.Append("bool _found");
                sb.Append(prop.Name);
                sb.AppendLine(" = false;");
            }
        }
        sb.AppendLine();

        sb.Append(indent);
        sb.AppendLine("bool _closed = false;");
        sb.Append(indent);
        sb.AppendLine("while (index < json.Length)");
        sb.Append(indent);
        sb.AppendLine("{");

        sb.Append(indent);
        sb.Append($"    if (index < json.Length && json[index] == {(isUtf8 ? "(byte)'}'" : "'}'")})");
        sb.AppendLine();
        sb.Append(indent);
        sb.AppendLine("    {");
        sb.Append(indent);
        sb.AppendLine("        index++;");
        sb.Append(indent);
        sb.AppendLine("        _closed = true;");
        sb.Append(indent);
        sb.AppendLine("        break;");
        sb.Append(indent);
        sb.AppendLine("    }");

        // Parse Key
        sb.Append(indent);
        sb.AppendLine("    // Parse Key");

        sb.Append(indent);
        sb.AppendLine("    bool _parsedAny = false;");

        // Optimization: Linear independent ifs
        foreach (var prop in allProperties)
        {
            if (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary)
            {
                sb.Append(indent);
                sb.Append("    if (useCountOptimization && ");
                if (isUtf8)
                {
                    sb.Append("global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"");
                    sb.Append(EscapeCSharpStringLiteral("$" + prop.JsonName));
                    sb.Append($"\", _Utf8_count_{prop.Name}");
                    sb.AppendLine("))");
                }
                else
                {
                    sb.Append("global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"");
                    sb.Append(EscapeCSharpStringLiteral("$" + prop.JsonName));
                    sb.AppendLine("\"))");
                }
                sb.Append(indent);
                sb.AppendLine("    {");
                sb.Append(indent);
                sb.AppendLine($"        if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
                sb.Append(indent);
                if (isUtf8)
                {
                    sb.Append("        if (!global::System.Buffers.Text.Utf8Parser.TryParse(json.Slice(index), out _");
                    sb.Append(prop.Name);
                    sb.AppendLine("_count, out int consumed)) return null; index += consumed;");
                }
                else
                {
                    sb.Append("        if (!global::GenJson.GenJsonParser.TryParseInt(json, ref index, out _");
                    sb.Append(prop.Name);
                    sb.AppendLine("_count)) return null;");
                }
                sb.Append(indent);
                sb.AppendLine($"        if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
                sb.Append(indent);
                sb.AppendLine("        _parsedAny = true;");
                sb.Append(indent);
                sb.AppendLine("    }");
            }

            sb.Append(indent);
            sb.Append("    if (");
            if (isUtf8)
            {
                sb.Append("global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"");
                sb.Append(EscapeCSharpStringLiteral(prop.JsonName));
                sb.Append($"\", _Utf8{prop.Name}");
                sb.AppendLine("))");
            }
            else
            {
                sb.Append("global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"");
                sb.Append(EscapeCSharpStringLiteral(prop.JsonName));
                sb.AppendLine("\"))");
            }
            sb.Append(indent);
            sb.AppendLine("    {");
            sb.Append(indent);
            sb.AppendLine($"        if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");

            if (prop.IsNullable)
            {
                sb.Append(indent);
                sb.AppendLine($"        if (global::GenJson.GenJsonParser.TryParseNull(json, ref index))");
                sb.Append(indent);
                sb.AppendLine("        {");
                sb.Append(indent);
                sb.AppendLine($"            _{prop.Name} = null;");
                sb.Append(indent);
                sb.AppendLine("        }");
                sb.Append(indent);
                sb.AppendLine("        else");
                sb.Append(indent);
                sb.AppendLine("        {");
                GenerateParseValue(sb, prop.Type, "_" + prop.Name, indent + "            ", 0, isUtf8, (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary) ? $"(useCountOptimization ? _{prop.Name}_count : -1)" : null);
                sb.Append(indent);
                sb.AppendLine("        }");
            }
            else
            {
                GenerateParseValue(sb, prop.Type, "_" + prop.Name, indent + "        ", 0, isUtf8, (prop.Type is GenJsonDataType.Enumerable or GenJsonDataType.Dictionary) ? $"(useCountOptimization ? _{prop.Name}_count : -1)" : null);
            }

            if (data.IsNullableContext && !prop.IsNullable)
            {
                sb.Append(indent);
                sb.Append("        _found");
                sb.Append(prop.Name);
                sb.AppendLine(" = true;");
            }
            sb.Append(indent);
            sb.AppendLine($"        if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
            sb.Append(indent);
            sb.AppendLine("        _parsedAny = true;");
            sb.Append(indent);
            sb.AppendLine("    }");
        }

        if (data.PolymorphicDiscriminatorProp != null)
        {
            sb.Append(indent);
            sb.Append("    if (");
            if (isUtf8)
            {
                sb.Append("global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"");
                sb.Append(EscapeCSharpStringLiteral(data.PolymorphicDiscriminatorProp));
                sb.AppendLine("\", _Utf8_type))");
            }
            else
            {
                sb.Append("global::GenJson.GenJsonParser.MatchesKey(json, ref index, \"");
                sb.Append(EscapeCSharpStringLiteral(data.PolymorphicDiscriminatorProp));
                sb.AppendLine("\"))");
            }
            sb.Append(indent);
            sb.AppendLine("    {");
            sb.Append(indent);
            sb.AppendLine($"        if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
            sb.Append(indent);
            sb.AppendLine("        global::GenJson.GenJsonParser.TrySkipValue(json, ref index);");
            sb.Append(indent);
            sb.AppendLine($"        if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
            sb.Append(indent);
            sb.AppendLine("        _parsedAny = true;");
            sb.Append(indent);
            sb.AppendLine("    }");
        }

        sb.Append(indent);
        sb.AppendLine("    if (!_parsedAny)");
        sb.Append(indent);
        sb.AppendLine("    {");
        sb.Append(indent);
        sb.AppendLine("        if (!global::GenJson.GenJsonParser.TrySkipString(json, ref index)) return null;");
        sb.Append(indent);
        sb.AppendLine($"        if (!global::GenJson.GenJsonParser.TryExpect(json, ref index, {(isUtf8 ? "(byte)':'" : "':'")})) return null;");
        sb.Append(indent);
        sb.AppendLine("        if (!global::GenJson.GenJsonParser.TrySkipValue(json, ref index)) return null;");
        sb.Append(indent);
        sb.AppendLine($"        if (index < json.Length && json[index] == {(isUtf8 ? "(byte)','" : "','")}) index++;");
        sb.Append(indent);
        sb.AppendLine("    }");

        sb.Append(indent);
        sb.AppendLine("}"); // End While

        sb.Append(indent);
        sb.AppendLine($"if (!_closed) return null;");

        // Validation & Return
        if (data.IsNullableContext)
        {
            foreach (var prop in allProperties)
            {
                if (!prop.IsNullable)
                {
                    sb.Append(indent);
                    sb.AppendLine($"if (!_found{prop.Name}) return null;");
                }
            }
        }

        if (data.IsAbstract)
        {
            sb.Append(indent);
            sb.Append($" return null;"); sb.AppendLine();
            sb.AppendLine("        }");
            sb.AppendLine();
            return;
        }

        sb.Append(indent);
        sb.Append("return new ");
        sb.Append(data.ClassName);

        var ctorArgs = data.ConstructorArgs.Value;

        if (ctorArgs.Count > 0)
        {
            sb.AppendLine("(");
            for (int i = 0; i < ctorArgs.Count; i++)
            {
                var prop = ctorArgs[i];
                sb.Append(indent);
                sb.Append("    ");
                sb.Append(prop.ConstructorParamName ?? prop.Name);
                sb.Append(": _");
                sb.Append(prop.Name);
                if (i < ctorArgs.Count - 1) sb.AppendLine(",");
                else sb.AppendLine();
            }
            sb.Append(indent);
            sb.Append(")");
        }
        else
        {
            sb.Append("()");
        }

        var initProps = data.InitProperties.Value;

        if (initProps.Count > 0)
        {
            sb.AppendLine();
            sb.Append(indent);
            sb.AppendLine("{");

            foreach (var prop in initProps)
            {
                sb.Append(indent);
                sb.Append("    ");
                sb.Append(prop.Name);
                sb.Append(" = _");
                sb.Append(prop.Name);
                sb.AppendLine(",");
            }
            sb.Append(indent);
            sb.AppendLine("};");
        }
        else
        {
            sb.AppendLine(";");
        }

        sb.AppendLine("        }");
        sb.AppendLine();
    }

    private void GenerateEnumParseLogic(StringBuilder sb, GenJsonDataType.Enum en, string targetVar, string indent, bool isUtf8)
    {
        string parserPrefix = "TryParse";

        if (en.AsString)
        {
            string safeTarget = targetVar.Replace(".", "").Replace("[", "").Replace("]", "");
            sb.Append(indent);
            sb.AppendLine($"string enumStr_{safeTarget} = null!;");
            sb.Append(indent);
            sb.AppendLine($"bool enumEscaped_{safeTarget} = false;");
            sb.Append(indent);
            if (isUtf8)
            {
                sb.AppendLine($"global::System.ReadOnlySpan<byte> enumSpan_{safeTarget} = default;");
            }
            else
            {
                sb.AppendLine($"global::System.ReadOnlySpan<char> enumSpan_{safeTarget} = default;");
            }
            sb.Append(indent);
            sb.Append($"if (!global::GenJson.GenJsonParser.{parserPrefix}StringSpan(json, ref index, out enumSpan_{safeTarget}, out enumEscaped_{safeTarget}))");
            sb.Append($" return null;"); sb.AppendLine();

            // Switch on span length first to avoid linear comparisons across all enum members
            sb.Append(indent);
            sb.AppendLine($"bool enumFound_{safeTarget} = false;");
            sb.Append(indent);
            sb.AppendLine($"if (!enumEscaped_{safeTarget})");
            sb.Append(indent);
            sb.AppendLine("{");
            var members = en.Members.Value;
            if (members.Count > 0)
            {
                var groups = members
                    .GroupBy(m => isUtf8 ? System.Text.Encoding.UTF8.GetByteCount(m) : m.Length)
                    .OrderBy(g => g.Key);
                int mIdx = 0;

                sb.Append(indent);
                sb.AppendLine($"    switch (enumSpan_{safeTarget}.Length)");
                sb.Append(indent);
                sb.AppendLine("    {");
                foreach (var group in groups)
                {
                    sb.Append(indent);
                    sb.AppendLine($"        case {group.Key}:");
                    if (isUtf8)
                    {
                        sb.Append(indent);
                        sb.AppendLine("        {");
                        var groupMembers = group.ToList();
                        var startIdx = mIdx;
                        foreach (var member in groupMembers)
                        {
                            var utf8Bytes = System.Text.Encoding.UTF8.GetBytes(member);
                            var utf8BytesStr = string.Join(", ", utf8Bytes.Select(b => $"(byte){b}"));
                            sb.Append(indent);
                            sb.AppendLine($"            global::System.ReadOnlySpan<byte> expected_{safeTarget}_{mIdx++} = new byte[] {{ {utf8BytesStr} }};");
                        }
                        int checkIdx = startIdx;
                        bool firstInGroup = true;
                        foreach (var member in groupMembers)
                        {
                            sb.Append(indent);
                            sb.Append("            ");
                            if (!firstInGroup) sb.Append("else ");
                            sb.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual(enumSpan_{safeTarget}, expected_{safeTarget}_{checkIdx++})) {{ {targetVar} = {en.TypeName}.{member}; enumFound_{safeTarget} = true; }}");
                            firstInGroup = false;
                        }
                        sb.Append(indent);
                        sb.AppendLine("            break;");
                        sb.Append(indent);
                        sb.AppendLine("        }");
                    }
                    else
                    {
                        bool firstInGroup = true;
                        foreach (var member in group)
                        {
                            sb.Append(indent);
                            sb.Append("            ");
                            if (!firstInGroup) sb.Append("else ");
                            sb.AppendLine($"if (global::System.MemoryExtensions.SequenceEqual(enumSpan_{safeTarget}, global::System.MemoryExtensions.AsSpan(\"{member}\"))) {{ {targetVar} = {en.TypeName}.{member}; enumFound_{safeTarget} = true; }}");
                            firstInGroup = false;
                        }
                        sb.Append(indent);
                        sb.AppendLine("            break;");
                    }
                }
                sb.Append(indent);
                sb.AppendLine("    }");
            }
            sb.Append(indent);
            sb.AppendLine("}");
            sb.Append(indent);
            sb.AppendLine("else");
            sb.Append(indent);
            sb.AppendLine("{");
            sb.Append(indent);
            sb.AppendLine($"    enumStr_{safeTarget} = global::GenJson.GenJsonParser.{(isUtf8 ? "UnescapeStringUtf8" : "UnescapeString")}(enumSpan_{safeTarget});");
            if (members.Count > 0)
            {
                sb.Append(indent);
                sb.AppendLine($"    switch (enumStr_{safeTarget})");
                sb.Append(indent);
                sb.AppendLine("    {");
                foreach (var member in members)
                {
                    sb.Append(indent);
                    sb.AppendLine($"        case \"{member}\": {targetVar} = {en.TypeName}.{member}; enumFound_{safeTarget} = true; break;");
                }
                sb.Append(indent);
                sb.AppendLine("    }");
            }
            sb.Append(indent);
            sb.AppendLine("}");

            sb.Append(indent);
            sb.AppendLine($"if (!enumFound_{safeTarget})");
            sb.Append(indent);
            sb.AppendLine("{");
            if (en.FallbackValue != null)
            {
                sb.Append(indent);
                sb.Append("    ");
                sb.Append(targetVar);
                sb.Append(" = ");
                sb.Append(en.FallbackValue);
                sb.AppendLine(";");
            }
            else
            {
                sb.Append(indent);
                if (isUtf8)
                {
                    sb.Append($" return null;"); sb.AppendLine();
                }
                else
                {
                    sb.Append($" return null;"); sb.AppendLine();
                }
            }
            sb.Append(indent);
            sb.AppendLine("}");
        }
        else
        {
            string safeTarget = targetVar.Replace(".", "").Replace("[", "").Replace("]", "");
            sb.Append(indent);
            sb.Append(en.UnderlyingType);
            sb.AppendLine($" enumVal_{safeTarget};");
            sb.Append(indent);
            string parser = GetPrimitiveParserName(en.UnderlyingType);
            sb.AppendLine($"if (!global::GenJson.GenJsonParser.{parserPrefix}{parser}(json, ref index, out enumVal_{safeTarget}))");
            sb.Append(indent);
            sb.AppendLine("{");
            if (en.FallbackValue != null)
            {
                sb.Append(indent);
                sb.AppendLine("    global::GenJson.GenJsonParser.TrySkipValue(json, ref index);");
                sb.Append(indent);
                sb.AppendLine($"    {targetVar} = {en.FallbackValue};");
            }
            else
            {
                sb.Append(indent);
                sb.Append($" return null;"); sb.AppendLine();
            }
            sb.Append(indent);
            sb.AppendLine("}");
            sb.Append(indent);
            sb.AppendLine("else");
            sb.Append(indent);
            sb.AppendLine("{");
            if (en.IsFlags)
            {
                sb.Append(indent);
                sb.Append("    ");
                sb.Append(targetVar);
                sb.Append(" = (");
                sb.Append(en.TypeName);
                sb.AppendLine($")enumVal_{safeTarget};");
            }
            else if (en.DistinctMembers.Value.Count == 0)
            {
                if (en.FallbackValue != null)
                {
                    sb.Append(indent);
                    sb.Append("    ");
                    sb.Append(targetVar);
                    sb.Append(" = ");
                    sb.Append(en.FallbackValue);
                    sb.AppendLine(";");
                }
                else
                {
                    sb.Append(indent);
                    sb.AppendLine("    return null;");
                }
            }
            else
            {
                sb.Append(indent);
                sb.AppendLine($"    switch (({en.TypeName})enumVal_{safeTarget})");
                sb.Append(indent);
                sb.AppendLine("    {");
                foreach (var member in en.DistinctMembers.Value)
                {
                    sb.Append(indent);
                    sb.AppendLine($"        case {en.TypeName}.{member}:");
                }
                sb.Append(indent);
                sb.Append("            ");
                sb.Append(targetVar);
                sb.Append(" = (");
                sb.Append(en.TypeName);
                sb.AppendLine($")enumVal_{safeTarget};");
                sb.Append(indent);
                sb.AppendLine("            break;");
                sb.Append(indent);
                sb.AppendLine("        default:");
                if (en.FallbackValue != null)
                {
                    sb.Append(indent);
                    sb.Append("            ");
                    sb.Append(targetVar);
                    sb.Append(" = ");
                    sb.Append(en.FallbackValue);
                    sb.AppendLine(";");
                    sb.Append(indent);
                    sb.AppendLine("            break;");
                }
                else
                {
                    sb.Append(indent);
                    sb.AppendLine("            return null;");
                }
                sb.Append(indent);
                sb.AppendLine("    }");
            }
            sb.Append(indent);
            sb.AppendLine("}");
        }
    }

    private static bool IsSupportedType(ITypeSymbol type, Compilation compilation, ConverterRegistry registry)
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
        if (typeName == "global::System.Guid" || typeName == "System.Guid" ||
            typeName == "global::System.DateTime" || typeName == "System.DateTime" ||
            typeName == "global::System.TimeSpan" || typeName == "System.TimeSpan" ||
            typeName == "global::System.DateTimeOffset" || typeName == "System.DateTimeOffset" ||
            typeName == "global::System.Version" || typeName == "System.Version" ||
            typeName == "global::System.Uri" || typeName == "System.Uri")
        {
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

    private static GenJsonDataType GetRootGenJsonDataType(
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

        if (HasGenJsonAttribute(type))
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

    private string GetSanitizedName(string typeName)
    {
        return typeName
            .Replace("global::", "")
            .Replace("System.Collections.Generic.", "")
            .Replace("<", "_")
            .Replace(">", "_")
            .Replace(",", "_")
            .Replace(" ", "")
            .Replace("[", "_Array")
            .Replace("]", "")
            .Replace(".", "_")
            .Replace("?", "_Nullable")
            .Trim('_');
    }

    private static bool IsClassSyntaxNodeValid(SyntaxNode node, CancellationToken ct)
    {
        return node is ClassDeclarationSyntax;
    }

    private static SerializerClassData? GetSerializerClassData(GeneratorAttributeSyntaxContext context, ConverterRegistry registry, CancellationToken ct)
    {
        var typeDeclaration = (TypeDeclarationSyntax)context.TargetNode;
        var typeSymbol = context.TargetSymbol as INamedTypeSymbol;
        if (typeSymbol is null)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var isStatic = typeDeclaration.Modifiers.Any(SyntaxKind.StaticKeyword);
        var isPartial = typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword);

        if (!isStatic || !isPartial)
        {
            return null;
        }

        RootTypeInfo? rootType = null;
        var attributes = typeSymbol.GetAttributes();
        var serializableAttr = attributes.FirstOrDefault(attr => attr.AttributeClass?.ToDisplayString() == "GenJson.GenJsonSerializableAttribute");
        if (serializableAttr != null &&
            serializableAttr.ConstructorArguments.Length == 1 &&
            serializableAttr.ConstructorArguments[0].Value is ITypeSymbol typeSymbolArg)
        {
            if (!IsSupportedType(typeSymbolArg, compilation, registry))
            {
                return null;
            }
            else
            {
                var resolvedType = GetRootGenJsonDataType(typeSymbolArg, compilation, registry);
                var rawTypeName = typeSymbolArg.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                rootType = new RootTypeInfo(rawTypeName, resolvedType);
            }
        }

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

    private void GenerateSerializerClass(SourceProductionContext context, SerializerClassData data)
    {
        if (data.RootType == null)
        {
            return;
        }

        var root = data.RootType;
        var sanitized = GetSanitizedName(root.RawTypeName);

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable");
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine();

        if (!string.IsNullOrEmpty(data.Namespace))
        {
            sb.AppendLine($"namespace {data.Namespace}");
            sb.AppendLine("{");
        }

        sb.AppendLine($"    static partial class {data.ClassName}");
        sb.AppendLine("    {");

        // Helper class
        if (root.Type is not GenJsonDataType.Object)
        {
            sb.AppendLine("        internal static class GenJsonSerializerHelpers");
            sb.AppendLine("        {");

            // String-based helpers:
            // 1. Size
            sb.AppendLine($"            public static int CalculateSize_{sanitized}({root.RawTypeName}? value, bool useCountOptimization)");
            sb.AppendLine("            {");
            sb.AppendLine("                if (value == null) return 4;");
            sb.AppendLine("                int size = 0;");
            GenerateSizeValue(sb, root.Type, "value", "                ", 0, false);
            sb.AppendLine("                return size;");
            sb.AppendLine("            }");
            sb.AppendLine();

            // 2. Write
            sb.AppendLine($"            public static void WriteJson_{sanitized}(System.Span<char> span, ref int index, {root.RawTypeName}? value, bool useCountOptimization)");
            sb.AppendLine("            {");
            sb.AppendLine("                if (value == null)");
            sb.AppendLine("                {");
            sb.AppendLine("                    span[index++] = 'n'; span[index++] = 'u'; span[index++] = 'l'; span[index++] = 'l';");
            sb.AppendLine("                    return;");
            sb.AppendLine("                }");
            GenerateWriteJsonValue(sb, root.Type, "value", "                ", 0, false);
            sb.AppendLine("            }");
            sb.AppendLine();

            // 3. Parse
            sb.AppendLine($"            public static {root.RawTypeName}? Parse_{sanitized}(System.ReadOnlySpan<char> json, ref int index, bool useCountOptimization)");
            sb.AppendLine("            {");
            sb.AppendLine($"                {root.RawTypeName}? result = default;");
            GenerateParseValue(sb, root.Type, "result", "                ", 0, false);
            sb.AppendLine("                return result;");
            sb.AppendLine("            }");
            sb.AppendLine();

            // UTF-8-based helpers:
            // 1. Size
            sb.AppendLine($"            public static int CalculateSizeUtf8_{sanitized}({root.RawTypeName}? value, bool useCountOptimization)");
            sb.AppendLine("            {");
            sb.AppendLine("                if (value == null) return 4;");
            sb.AppendLine("                int size = 0;");
            GenerateSizeValue(sb, root.Type, "value", "                ", 0, true);
            sb.AppendLine("                return size;");
            sb.AppendLine("            }");
            sb.AppendLine();

            // 2. Write
            sb.AppendLine($"            public static void WriteJsonUtf8_{sanitized}(System.Span<byte> span, ref int index, {root.RawTypeName}? value, bool useCountOptimization)");
            sb.AppendLine("            {");
            sb.AppendLine("                if (value == null)");
            sb.AppendLine("                {");
            sb.AppendLine("                    span[index++] = (byte)'n'; span[index++] = (byte)'u'; span[index++] = (byte)'l'; span[index++] = (byte)'l';");
            sb.AppendLine("                    return;");
            sb.AppendLine("                }");
            GenerateWriteJsonValue(sb, root.Type, "value", "                ", 0, true);
            sb.AppendLine("            }");
            sb.AppendLine();

            // 3. Parse
            sb.AppendLine($"            public static {root.RawTypeName}? ParseUtf8_{sanitized}(System.ReadOnlySpan<byte> json, ref int index, bool useCountOptimization)");
            sb.AppendLine("            {");
            sb.AppendLine($"                {root.RawTypeName}? result = default;");
            GenerateParseValue(sb, root.Type, "result", "                ", 0, true);
            sb.AppendLine("                return result;");
            sb.AppendLine("            }");
            sb.AppendLine();

            sb.AppendLine("        }");
            sb.AppendLine();
        }

        // ToJson (extension method & static entry point)
        sb.AppendLine($"        public static string ToJson(this {root.RawTypeName}? value, bool useCountOptimization = false)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (value == null) return \"null\";");
        if (root.Type is GenJsonDataType.Object)
        {
            sb.AppendLine($"            return value.ToJson(useCountOptimization);");
        }
        else
        {
            sb.AppendLine($"            return string.Create(GenJsonSerializerHelpers.CalculateSize_{sanitized}(value, useCountOptimization), (value, useCountOptimization), (span, state) =>");
            sb.AppendLine("            {");
            sb.AppendLine("                int index = 0;");
            sb.AppendLine($"                GenJsonSerializerHelpers.WriteJson_{sanitized}(span, ref index, state.value, state.useCountOptimization);");
            sb.AppendLine("            });");
        }
        sb.AppendLine("        }");
        sb.AppendLine();

        // ToJsonUtf8 (extension method & static entry point)
        sb.AppendLine($"        public static byte[] ToJsonUtf8(this {root.RawTypeName}? value, bool useCountOptimization = false)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (value == null) return new byte[] { (byte)'n', (byte)'u', (byte)'l', (byte)'l' };");
        if (root.Type is GenJsonDataType.Object)
        {
            sb.AppendLine($"            return value.ToJsonUtf8(useCountOptimization);");
        }
        else
        {
            sb.AppendLine($"            var bytes = new byte[GenJsonSerializerHelpers.CalculateSizeUtf8_{sanitized}(value, useCountOptimization)];");
            sb.AppendLine("            int index = 0;");
            sb.AppendLine($"            GenJsonSerializerHelpers.WriteJsonUtf8_{sanitized}(bytes, ref index, value, useCountOptimization);");
            sb.AppendLine("            return bytes;");
        }
        sb.AppendLine("        }");
        sb.AppendLine();

        // FromJson
        sb.AppendLine($"        public static {root.RawTypeName}? FromJson(System.ReadOnlySpan<char> json, bool useCountOptimization = false)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (json.SequenceEqual(\"null\".AsSpan())) return default;");
        if (root.Type is GenJsonDataType.Object)
        {
            sb.AppendLine($"            return {root.RawTypeName}.FromJson(json, useCountOptimization);");
        }
        else
        {
            sb.AppendLine("            int index = 0;");
            sb.AppendLine($"            return GenJsonSerializerHelpers.Parse_{sanitized}(json, ref index, useCountOptimization);");
        }
        sb.AppendLine("        }");
        sb.AppendLine();

        // FromJsonUtf8
        sb.AppendLine($"        public static {root.RawTypeName}? FromJsonUtf8(System.ReadOnlySpan<byte> json, bool useCountOptimization = false)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (json.SequenceEqual(new byte[] { (byte)'n', (byte)'u', (byte)'l', (byte)'l' })) return default;");
        if (root.Type is GenJsonDataType.Object)
        {
            sb.AppendLine($"            return {root.RawTypeName}.FromJsonUtf8(json, useCountOptimization);");
        }
        else
        {
            sb.AppendLine("            int index = 0;");
            sb.AppendLine($"            return GenJsonSerializerHelpers.ParseUtf8_{sanitized}(json, ref index, useCountOptimization);");
        }
        sb.AppendLine("        }");
        sb.AppendLine();

        sb.AppendLine("    }");

        if (!string.IsNullOrEmpty(data.Namespace))
        {
            sb.AppendLine("}");
        }

        context.AddSource($"{(string.IsNullOrEmpty(data.Namespace) ? "" : data.Namespace + "_")}{data.ClassName}.GenJson.g.cs", sb.ToString());
    }

    private void GenerateAssemblyInitializer(SourceProductionContext context, (System.Collections.Immutable.ImmutableArray<InitializerTypeInfo> Results, string? AssemblyName) input)
    {
        var assemblyName = input.AssemblyName;
        if (string.IsNullOrEmpty(assemblyName))
        {
            return;
        }
        var results = input.Results;
        var sanitizedAssembly = SanitizeIdentifier(assemblyName);
        var className = $"GenJson_{sanitizedAssembly}_AssemblyInitializer";

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable");
        sb.AppendLine();
        sb.AppendLine("namespace GenJson");
        sb.AppendLine("{");
        sb.AppendLine($"    public static class {className}");
        sb.AppendLine("    {");
        sb.AppendLine("        private static bool _initialized;");
        sb.AppendLine();
        sb.AppendLine("        public static void Initialize()");
        sb.AppendLine("        {");
        sb.AppendLine("            if (_initialized) return;");
        sb.AppendLine("            _initialized = true;");
        sb.AppendLine();

        foreach (var data in results)
        {
            if (data.IsAbstract && !data.HasDerivedTypes)
            {
                continue;
            }

            var fullyQualifiedName = data.FullyQualifiedName;

            if (data.IsStruct)
            {
                sb.AppendLine($"            global::GenJson.GenJsonGenericRegistry.Register<{fullyQualifiedName}>(");
                sb.AppendLine($"                (val, opt) => val.ToJson(opt),");
                sb.AppendLine($"                (val, opt) => val.ToJsonUtf8(opt),");
                sb.AppendLine($"                {fullyQualifiedName}.TryFromJson,");
                sb.AppendLine($"                {fullyQualifiedName}.TryFromJsonUtf8");
                sb.AppendLine($"            );");
            }
            else
            {
                sb.AppendLine($"            global::GenJson.GenJsonGenericRegistry.Register<{fullyQualifiedName}>(");
                sb.AppendLine($"                (val, opt) => val == null ? \"null\" : val.ToJson(opt),");
                sb.AppendLine($"                (val, opt) => val == null ? new byte[] {{ (byte)'n', (byte)'u', (byte)'l', (byte)'l' }} : val.ToJsonUtf8(opt),");
                sb.AppendLine($"                {fullyQualifiedName}.TryFromJson,");
                sb.AppendLine($"                {fullyQualifiedName}.TryFromJsonUtf8");
                sb.AppendLine($"            );");
            }
        }

        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        public static void Deinitialize()");
        sb.AppendLine("        {");
        sb.AppendLine("            if (!_initialized) return;");
        sb.AppendLine("            _initialized = false;");
        sb.AppendLine();

        foreach (var data in results)
        {
            if (data.IsAbstract && !data.HasDerivedTypes)
            {
                continue;
            }

            var fullyQualifiedName = data.FullyQualifiedName;

            sb.AppendLine($"            global::GenJson.GenJsonGenericRegistry.Deregister<{fullyQualifiedName}>();");
        }

        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        context.AddSource($"{className}.g.cs", sb.ToString());
    }

    private static string SanitizeIdentifier(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "Assembly";
        }
        var sb = new StringBuilder();
        foreach (char c in name!)
        {
            if (char.IsLetterOrDigit(c) || c == '_')
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('_');
            }
        }
        return sb.ToString();
    }


    private static INamedTypeSymbol? GetTypeByFullyQualifiedName(Compilation compilation, string name)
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
}

public record struct ConverterMapping(string TargetTypeName, string ConverterTypeName);

public class ConverterRegistry : IEquatable<ConverterRegistry>
{
    private readonly Dictionary<string, string> _map;
    public readonly EquatableList<ConverterMapping> Mappings;

    public ConverterRegistry(EquatableList<ConverterMapping> mappings)
    {
        Mappings = mappings;
        _map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var mapping in mappings.Value)
        {
            _map[mapping.TargetTypeName] = mapping.ConverterTypeName;
        }
    }

    public string? GetConverterForType(string targetTypeName)
    {
        return _map.TryGetValue(targetTypeName, out var converterTypeName) ? converterTypeName : null;
    }

    public bool Equals(ConverterRegistry? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return Mappings.Equals(other.Mappings);
    }

    public override bool Equals(object? obj) => Equals(obj as ConverterRegistry);
    public override int GetHashCode() => Mappings.GetHashCode();
}


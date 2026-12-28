using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using GenJson.RoslynShared;

namespace GenJson.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class GenJsonAnalyzer : DiagnosticAnalyzer
    {
        public static readonly DiagnosticDescriptor GENJSON001 = new DiagnosticDescriptor(
            "GENJSON001",
            "GenJson attribute cannot be applied to static types",
            "The type '{0}' is static. GenJson attribute cannot be applied to static types.",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor GENJSON002 = new DiagnosticDescriptor(
            "GENJSON002",
            "GenJson attribute can only be applied to partial types",
            "The type '{0}' must be declared as partial to use the GenJson attribute.",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor GENJSON003 = new DiagnosticDescriptor(
            "GENJSON003",
            "Custom converter methods must return a nullable type",
            "The custom converter '{0}' has a FromJson or FromJsonUtf8 method that returns a non-nullable type. Custom converter methods must return a nullable type (either a reference type or a Nullable<T>).",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor GENJSON004 = new DiagnosticDescriptor(
            "GENJSON004",
            "Unsupported type in root registration",
            "The type '{0}' registered as a root type is not supported. It must be a primitive, enum, marked with [GenJson], or have a registered custom converter.",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor GENJSON005 = new DiagnosticDescriptor(
            "GENJSON005",
            "Serializer class must be static and partial",
            "The class '{0}' decorated with [GenJsonSerializable] must be both static and partial.",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor GENJSON006 = new DiagnosticDescriptor(
            "GENJSON006",
            "Converter class is missing required converter members",
            "The converter class '{0}' is missing required converter members for type '{1}'.",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor GENJSON007 = new DiagnosticDescriptor(
            "GENJSON007",
            "GenJson attribute cannot be applied to generic types",
            "The type '{0}' is generic or nested inside a generic type. GenJson attribute cannot be applied to generic types.",
            "Usage",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(GENJSON001, GENJSON002, GENJSON003, GENJSON004, GENJSON005, GENJSON006, GENJSON007);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();

            context.RegisterCompilationStartAction(compilationContext =>
            {
                var lazyRegistry = new Lazy<ConverterRegistry>(
                    () => BuildRegistry(compilationContext.Compilation),
                    LazyThreadSafetyMode.ExecutionAndPublication);

                compilationContext.RegisterSyntaxNodeAction(
                    ctx => AnalyzeTypeDeclaration(ctx, lazyRegistry),
                    SyntaxKind.ClassDeclaration,
                    SyntaxKind.StructDeclaration,
                    SyntaxKind.RecordDeclaration,
                    SyntaxKind.RecordStructDeclaration);
            });

            context.RegisterSyntaxNodeAction(AnalyzePropertyDeclaration, SyntaxKind.PropertyDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeFieldDeclaration, SyntaxKind.FieldDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeParameter, SyntaxKind.Parameter);
        }

        private static void AnalyzeTypeDeclaration(SyntaxNodeAnalysisContext context, Lazy<ConverterRegistry> lazyRegistry)
        {
            var typeDecl = (TypeDeclarationSyntax)context.Node;
            var symbol = context.SemanticModel.GetDeclaredSymbol(typeDecl, context.CancellationToken);
            if (symbol == null) return;

            // Check GenJsonAttribute rules
            var hasGenJson = TypeSymbolHelpers.HasGenJsonAttribute(symbol);
            if (hasGenJson)
            {
                bool isStatic = typeDecl.Modifiers.Any(SyntaxKind.StaticKeyword);
                bool isPartial = typeDecl.Modifiers.Any(SyntaxKind.PartialKeyword);

                if (isStatic)
                {
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON001, typeDecl.Identifier.GetLocation(), symbol.Name));
                }

                if (!isPartial)
                {
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON002, typeDecl.Identifier.GetLocation(), symbol.Name));
                }

                if (IsGenericOrNestedInGeneric(symbol))
                {
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON007, typeDecl.Identifier.GetLocation(), symbol.Name));
                }
            }

            // Check GenJsonConverterAttribute on type declaration
            foreach (var converterAttr in symbol.GetAttributes())
            {
                if (converterAttr.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute")
                {
                    ValidateConverter(context, symbol, converterAttr.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken)?.GetLocation() ?? typeDecl.Identifier.GetLocation());
                    CheckMissingConverterMembers(context, typeDecl, symbol, converterAttr);
                }
            }

            // Check GenJsonSerializableAttribute rules
            var serializableAttr = symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonSerializableAttribute");
            if (serializableAttr != null)
            {
                bool isStatic = typeDecl.Modifiers.Any(SyntaxKind.StaticKeyword);
                bool isPartial = typeDecl.Modifiers.Any(SyntaxKind.PartialKeyword);
                var errorLocation = typeDecl.Identifier.GetLocation();

                if (!isStatic || !isPartial)
                {
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON005, errorLocation, symbol.Name));
                }

                if (serializableAttr.ConstructorArguments.Length == 1 && serializableAttr.ConstructorArguments[0].Value is ITypeSymbol typeSymbolArg)
                {
                    var registry = lazyRegistry.Value;
                    if (!TypeSymbolHelpers.IsSupportedType(typeSymbolArg, registry))
                    {
                        var attrLocation = serializableAttr.ApplicationSyntaxReference?.GetSyntax()?.GetLocation() ?? errorLocation;
                        context.ReportDiagnostic(Diagnostic.Create(GENJSON004, attrLocation, typeSymbolArg.ToDisplayString()));
                    }
                }
            }
        }

        private static bool IsGenericOrNestedInGeneric(INamedTypeSymbol symbol)
        {
            for (var current = symbol; current != null; current = current.ContainingType)
            {
                if (current.IsGenericType)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AnalyzePropertyDeclaration(SyntaxNodeAnalysisContext context)
        {
            var propertyDecl = (PropertyDeclarationSyntax)context.Node;
            var symbol = context.SemanticModel.GetDeclaredSymbol(propertyDecl, context.CancellationToken);
            if (symbol == null) return;

            ValidateConverterAttributes(context, symbol, propertyDecl.Identifier.GetLocation());
        }

        private static void AnalyzeFieldDeclaration(SyntaxNodeAnalysisContext context)
        {
            var fieldDecl = (FieldDeclarationSyntax)context.Node;
            foreach (var variable in fieldDecl.Declaration.Variables)
            {
                var symbol = context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken);
                if (symbol == null) continue;

                ValidateConverterAttributes(context, symbol, variable.Identifier.GetLocation());
            }
        }

        private static void AnalyzeParameter(SyntaxNodeAnalysisContext context)
        {
            var paramSyntax = (ParameterSyntax)context.Node;
            var symbol = context.SemanticModel.GetDeclaredSymbol(paramSyntax, context.CancellationToken);
            if (symbol == null) return;

            ValidateConverterAttributes(context, symbol, paramSyntax.Identifier.GetLocation());
        }

        private static void ValidateConverterAttributes(SyntaxNodeAnalysisContext context, ISymbol symbol, Location fallbackLocation)
        {
            foreach (var converterAttr in symbol.GetAttributes())
            {
                if (converterAttr.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute" &&
                    converterAttr.ConstructorArguments.Length == 1 &&
                    converterAttr.ConstructorArguments[0].Value is ITypeSymbol converterType)
                {
                    ValidateConverter(context, converterType, converterAttr.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken)?.GetLocation() ?? fallbackLocation);
                }
            }
        }

        private static void ValidateConverter(SyntaxNodeAnalysisContext context, ITypeSymbol converterType, Location location)
        {
            var fromJsonMethod = converterType.GetMembers("FromJson")
                .OfType<IMethodSymbol>()
                .FirstOrDefault(m => m.Parameters.Length == 2 && m.IsStatic);
            if (fromJsonMethod != null)
            {
                var ret = fromJsonMethod.ReturnType;
                bool isNullable = ret.IsReferenceType || ret.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
                if (!isNullable)
                {
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON003, location, converterType.Name));
                    return;
                }
            }

            var fromJsonUtf8Method = converterType.GetMembers("FromJsonUtf8")
                .OfType<IMethodSymbol>()
                .FirstOrDefault(m => m.Parameters.Length == 2 && m.IsStatic);
            if (fromJsonUtf8Method != null)
            {
                var ret = fromJsonUtf8Method.ReturnType;
                bool isNullable = ret.IsReferenceType || ret.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
                if (!isNullable)
                {
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON003, location, converterType.Name));
                }
            }
        }

        private static ConverterRegistry BuildRegistry(Compilation compilation)
        {
            var mappings = new List<ConverterMapping>();

            // Current assembly
            FindConverters(compilation.Assembly.GlobalNamespace, mappings);

            // Assembly attributes of current assembly
            foreach (var attr in compilation.Assembly.GetAttributes())
            {
                if (attr.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute")
                {
                    if (attr.ConstructorArguments.Length == 1 && attr.ConstructorArguments[0].Value is ITypeSymbol converterType)
                    {
                        var converterAttr = converterType.GetAttributes().FirstOrDefault(a =>
                            a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute");
                        if (converterAttr != null && converterAttr.ConstructorArguments.Length == 1 &&
                            converterAttr.ConstructorArguments[0].Value is ITypeSymbol targetType)
                        {
                            mappings.Add(new ConverterMapping(
                                targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                converterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
                        }
                    }
                }
            }

            return new ConverterRegistry(mappings);
        }

        private static void FindConverters(INamespaceSymbol ns, List<ConverterMapping> mappings)
        {
            foreach (var member in ns.GetMembers())
            {
                if (member is INamespaceSymbol childNs)
                {
                    FindConverters(childNs, mappings);
                }
                else if (member is INamedTypeSymbol typeSymbol)
                {
                    FindConvertersInType(typeSymbol, mappings);
                }
            }
        }

        private static void FindConvertersInType(INamedTypeSymbol typeSymbol, List<ConverterMapping> mappings)
        {
            var attr = typeSymbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "GenJson.GenJsonConverterAttribute");
            if (attr != null && attr.ConstructorArguments.Length == 1 && attr.ConstructorArguments[0].Value is ITypeSymbol targetType)
            {
                mappings.Add(new ConverterMapping(
                    targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
            }

            foreach (var nested in typeSymbol.GetTypeMembers())
            {
                FindConvertersInType(nested, mappings);
            }
        }

        private static void CheckMissingConverterMembers(SyntaxNodeAnalysisContext context, TypeDeclarationSyntax typeDecl, INamedTypeSymbol symbol, AttributeData converterAttr)
        {
            if (converterAttr.ConstructorArguments.Length == 1 && converterAttr.ConstructorArguments[0].Value is ITypeSymbol targetType)
            {
                bool missing = !HasGetSize(symbol, targetType) ||
                               !HasWriteJson(symbol, targetType) ||
                               !HasFromJson(symbol, targetType) ||
                               !HasGetSizeUtf8(symbol, targetType) ||
                               !HasWriteJsonUtf8(symbol, targetType) ||
                               !HasFromJsonUtf8(symbol, targetType);

                if (missing)
                {
                    var location = typeDecl.Identifier.GetLocation();
                    context.ReportDiagnostic(Diagnostic.Create(GENJSON006, location, symbol.Name, targetType.Name));
                }
            }
        }

        internal static bool IsTargetOrNullableTarget(ITypeSymbol type, ITypeSymbol targetType)
        {
            if (SymbolEqualityComparer.Default.Equals(type, targetType))
                return true;
            if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
                type is INamedTypeSymbol named &&
                named.TypeArguments.Length == 1 &&
                SymbolEqualityComparer.Default.Equals(named.TypeArguments[0], targetType))
            {
                return true;
            }
            return false;
        }

        internal static bool HasGetSize(INamedTypeSymbol converterType, ITypeSymbol targetType)
        {
            return converterType.GetMembers("GetSize")
                .OfType<IMethodSymbol>()
                .Any(m => m.IsStatic && m.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, targetType));
        }

        internal static bool HasWriteJson(INamedTypeSymbol converterType, ITypeSymbol targetType)
        {
            return converterType.GetMembers("WriteJson")
                .OfType<IMethodSymbol>()
                .Any(m => m.IsStatic && 
                          m.Parameters.Length == 3 && 
                          m.Parameters[1].RefKind == RefKind.Ref && 
                          SymbolEqualityComparer.Default.Equals(m.Parameters[2].Type, targetType));
        }

        internal static bool HasFromJson(INamedTypeSymbol converterType, ITypeSymbol targetType)
        {
            return converterType.GetMembers("FromJson")
                .OfType<IMethodSymbol>()
                .Any(m => m.IsStatic && 
                          m.Parameters.Length == 2 && 
                          m.Parameters[1].RefKind == RefKind.Ref &&
                          IsTargetOrNullableTarget(m.ReturnType, targetType));
        }

        internal static bool HasGetSizeUtf8(INamedTypeSymbol converterType, ITypeSymbol targetType)
        {
            return converterType.GetMembers("GetSizeUtf8")
                .OfType<IMethodSymbol>()
                .Any(m => m.IsStatic && m.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, targetType));
        }

        internal static bool HasWriteJsonUtf8(INamedTypeSymbol converterType, ITypeSymbol targetType)
        {
            return converterType.GetMembers("WriteJsonUtf8")
                .OfType<IMethodSymbol>()
                .Any(m => m.IsStatic && 
                          m.Parameters.Length == 3 && 
                          m.Parameters[1].RefKind == RefKind.Ref && 
                          SymbolEqualityComparer.Default.Equals(m.Parameters[2].Type, targetType));
        }

        internal static bool HasFromJsonUtf8(INamedTypeSymbol converterType, ITypeSymbol targetType)
        {
            return converterType.GetMembers("FromJsonUtf8")
                .OfType<IMethodSymbol>()
                .Any(m => m.IsStatic && 
                          m.Parameters.Length == 2 && 
                          m.Parameters[1].RefKind == RefKind.Ref &&
                          IsTargetOrNullableTarget(m.ReturnType, targetType));
        }
    }
}

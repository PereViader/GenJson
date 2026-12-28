using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using GenJson.RoslynShared;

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
                                ITypeSymbol? converterType = argExpr is TypeOfExpressionSyntax typeofExpr
                                    ? ctx.SemanticModel.GetTypeInfo(typeofExpr.Type, ct).Type
                                    : ctx.SemanticModel.GetTypeInfo(argExpr, ct).Type;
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

                return new ConverterRegistry(sortedMappings);
            });

        var rawClassData = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "GenJson.GenJsonAttribute",
                (node, ct) => node is TypeDeclarationSyntax,
                (ctx, ct) => ModelExtractor.GetClassData(ctx, ct))
            .Where(x => x is not null);

        var classData = rawClassData
            .Combine(registryProvider)
            .Select((tuple, _) => ModelExtractor.ResolveClassConverters(tuple.Left!, tuple.Right));

        context.RegisterSourceOutput(classData, Generate!);

        var assemblyNameProvider = context.CompilationProvider.Select((compilation, _) => compilation.Assembly?.Name);

        var collectedWithAssembly = classData
            .Select((data, _) => {
                if (data == null) return new InitializerTypeInfo("", false, false, false);
                var fullyQualifiedName = GetFullyQualifiedName(data);
                bool isStruct = data.Keyword.Contains("struct");
                return new InitializerTypeInfo(fullyQualifiedName, isStruct, data.IsAbstract, data.DerivedTypes.Value.Count > 0);
            })
            .Where(info => !string.IsNullOrEmpty(info.FullyQualifiedName))
            .Collect()
            .Combine(assemblyNameProvider);

        context.RegisterSourceOutput(collectedWithAssembly, AssemblyInitializerEmitter.GenerateAssemblyInitializer!);

        var rawSerializerData = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "GenJson.GenJsonSerializableAttribute",
                IsClassSyntaxNodeValid,
                (ctx, ct) => ModelExtractor.GetSerializerClassData(ctx, ct))
            .Where(x => x is not null);

        var serializerData = rawSerializerData
            .Combine(registryProvider)
            .Select((tuple, _) => ModelExtractor.ResolveSerializerConverters(tuple.Left!, tuple.Right))
            .Where(x => x is not null);

        context.RegisterSourceOutput(serializerData, SerializerClassEmitter.GenerateSerializerClass!);
    }

    private static bool IsClassSyntaxNodeValid(SyntaxNode node, CancellationToken ct)
    {
        return node is ClassDeclarationSyntax;
    }

    private static string GetFullyQualifiedName(ClassData data)
    {
        if (data.ContainingTypes.Value.Count == 0)
        {
            return string.IsNullOrEmpty(data.Namespace)
                ? $"global::{data.ClassName}"
                : $"global::{data.Namespace}.{data.ClassName}";
        }

        var sb = new StringBuilder("global::");
        if (!string.IsNullOrEmpty(data.Namespace))
        {
            sb.Append(data.Namespace);
            sb.Append('.');
        }

        foreach (var containing in data.ContainingTypes.Value)
        {
            sb.Append(containing.Name);
            sb.Append('.');
        }

        sb.Append(data.ClassName);
        return sb.ToString();
    }

    private static string GetHintName(ClassData data)
    {
        if (data.ContainingTypes.Value.Count == 0)
        {
            return string.IsNullOrEmpty(data.Namespace)
                ? $"{data.ClassName}.GenJson.g.cs"
                : $"{data.Namespace}_{data.ClassName}.GenJson.g.cs";
        }

        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(data.Namespace))
        {
            sb.Append(data.Namespace);
            sb.Append('_');
        }

        foreach (var containing in data.ContainingTypes.Value)
        {
            sb.Append(containing.Name);
            sb.Append('_');
        }

        sb.Append(data.ClassName);
        sb.Append(".GenJson.g.cs");
        return sb.ToString();
    }

    private static void Generate(SourceProductionContext context, ClassData? data)
    {
        if (data is null)
        {
            return;
        }

        if (data.IsAbstract && data.DerivedTypes.Value.Count == 0)
        {
            return;
        }

        var writer = new IndentedCodeWriter();

        writer.AppendLine("// <auto-generated />");
        writer.AppendLine("#nullable enable");
        writer.AppendLine("#pragma warning disable");
        if (!string.IsNullOrEmpty(data.Namespace))
        {
            writer.AppendLine($"namespace {data.Namespace}");
            writer.BeginBlock();
        }

        foreach (var containing in data.ContainingTypes.Value)
        {
            writer.AppendLine($"partial {containing.Keyword} {containing.Name}");
            writer.BeginBlock();
        }

        writer.AppendLine($"partial {data.Keyword} {data.ClassName}");
        writer.BeginBlock();

        var allProperties = data.AllProperties.Value;
        var newModifier = data.HasGenJsonBase ? "new " : "";

        SizeEmitter.GenerateCalculateJsonSize(writer, data, allProperties, newModifier, false);
        SizeEmitter.GenerateCalculateJsonSize(writer, data, allProperties, newModifier, true);
        WriterEmitter.GenerateToJson(writer, newModifier, false);
        WriterEmitter.GenerateToJson(writer, newModifier, true);
        WriterEmitter.GenerateWriteJson(writer, data, allProperties, newModifier, false);
        WriterEmitter.GenerateWriteJson(writer, data, allProperties, newModifier, true);
        WriterEmitter.GenerateWriteJsonContent(writer, data, allProperties, newModifier, false);
        WriterEmitter.GenerateWriteJsonContent(writer, data, allProperties, newModifier, true);
        writer.AppendLine();

        ParserEmitter.GenerateFromJson(writer, data, newModifier, false);
        ParserEmitter.GenerateFromJson(writer, data, newModifier, true);
        ParserEmitter.GenerateTryFromJson(writer, data, newModifier, false);
        ParserEmitter.GenerateTryFromJson(writer, data, newModifier, true);
        ParserEmitter.GenerateParse(writer, data, allProperties, newModifier, false);
        ParserEmitter.GenerateParse(writer, data, allProperties, newModifier, true);

        writer.EndBlock();

        for (int i = 0; i < data.ContainingTypes.Value.Count; i++)
        {
            writer.EndBlock();
        }

        if (!string.IsNullOrEmpty(data.Namespace))
        {
            writer.EndBlock();
        }

        context.AddSource(GetHintName(data), writer.ToString());
    }
}

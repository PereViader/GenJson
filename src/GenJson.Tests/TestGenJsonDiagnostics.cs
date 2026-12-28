using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using GenJson.Generator;
using Microsoft.CodeAnalysis.Diagnostics;

namespace GenJson.Tests;

[TestFixture]
public class TestGenJsonDiagnostics
{
    [Test]
    public void StaticClass_ReportsError()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            [GenJson]
            public static class StaticTestClass
            {
                public static string Name { get; set; } = "";
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON001", Severity: DiagnosticSeverity.Error }), Is.True, 
            "GENJSON001 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void NonPartialClass_ReportsError()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            [GenJson]
            public class NonPartialTestClass
            {
                public string Name { get; set; } = "";
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON002", Severity: DiagnosticSeverity.Error }), Is.True, 
            "GENJSON002 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void PartialClass_NoErrors()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            [GenJson]
            public partial class ValidTestClass
            {
                public string Name { get; set; } = "";
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Where(d => d.Id.StartsWith("GENJSON")), Is.Empty);
    }

    [Test]
    public void NonNullableCustomConverter_ReportsError()
    {
        var code = """
            using System;
            using GenJson;

            namespace TestNamespace;

            public static class BadConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int FromJson(ReadOnlySpan<char> span, ref int index) => 0;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => 0;
            }

            [GenJson]
            public partial class BadModel
            {
                [GenJsonConverter(typeof(BadConverter))]
                public int Value { get; set; }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON003", Severity: DiagnosticSeverity.Error }), Is.True, 
            "GENJSON003 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void UnsupportedRootType_ReportsError()
    {
        var code = """
            using System.Collections.Generic;
            using GenJson;

            namespace TestNamespace;

            [GenJsonSerializable(typeof(List<NotAnnotatedClass>))]
            public static partial class MySerializer
            {
            }

            public class NotAnnotatedClass
            {
                public string Name { get; set; } = "";
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON004", Severity: DiagnosticSeverity.Error }), Is.True, 
            "GENJSON004 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void NonStaticOrNonPartialSerializer_ReportsError()
    {
        var code = """
            using System.Collections.Generic;
            using GenJson;

            namespace TestNamespace;

            [GenJsonSerializable(typeof(List<int>))]
            public class MySerializer
            {
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON005", Severity: DiagnosticSeverity.Error }), Is.True, 
            "GENJSON005 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void MissingConverterMembers_ReportsError()
    {
        var code = """
            using System;
            using GenJson;

            namespace TestNamespace;

            public struct ResId
            {
                public int Value { get; }
            }

            [GenJsonConverter(typeof(ResId))]
            public static class ResIdConverter
            {
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON006", Severity: DiagnosticSeverity.Error }), Is.True, 
            "GENJSON006 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void ConverterWithMembers_NoErrors()
    {
        var code = """
            using System;
            using GenJson;

            namespace TestNamespace;

            public struct ResId
            {
                public int Value { get; }
            }

            [GenJsonConverter(typeof(ResId))]
            public static class ResIdConverter
            {
                public static int GetSize(ResId value) => 0;
                public static void WriteJson(Span<char> span, ref int index, ResId value) {}
                public static ResId? FromJson(ReadOnlySpan<char> span, ref int index) => null;
                public static int GetSizeUtf8(ResId value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, ResId value) {}
                public static ResId? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d.Id == "GENJSON006"), Is.False, 
            "GENJSON006 found but not expected. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void GenericClass_ReportsGenJson007()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            [GenJson]
            public partial class GenericClass<T>
            {
                public T? Value { get; set; }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON007", Severity: DiagnosticSeverity.Error }), Is.True,
            "GENJSON007 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void GenericStruct_ReportsGenJson007()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            [GenJson]
            public partial struct GenericStruct<T>
            {
                public T Value { get; set; }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON007", Severity: DiagnosticSeverity.Error }), Is.True,
            "GENJSON007 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void GenericRecord_ReportsGenJson007()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            [GenJson]
            public partial record GenericRecord<T>(T Value);
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON007", Severity: DiagnosticSeverity.Error }), Is.True,
            "GENJSON007 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void NestedTypeInsideGenericContainingType_ReportsGenJson007()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            public partial class GenericOuter<T>
            {
                [GenJson]
                public partial class Inner
                {
                    public int Value { get; set; }
                }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON007", Severity: DiagnosticSeverity.Error }), Is.True,
            "GENJSON007 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void DeeplyNestedTypeInsideGenericContainingType_ReportsGenJson007()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            public partial class GenericOuter<T>
            {
                public partial class Middle
                {
                    [GenJson]
                    public partial class DeepInner
                    {
                        public int Value { get; set; }
                    }
                }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON007", Severity: DiagnosticSeverity.Error }), Is.True,
            "GENJSON007 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void NestedNonGenericType_NoGenJsonDiagnostics()
    {
        var code = """
            using GenJson;

            namespace TestNamespace;

            public partial class Outer
            {
                [GenJson]
                public partial class Inner
                {
                    public string Name { get; set; } = "";
                }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        Assert.That(diagnostics.Where(d => d.Id.StartsWith("GENJSON")), Is.Empty,
            "Unexpected GENJSON diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
        Assert.That(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty,
            "Unexpected error diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }



    [Test]
    public void MultiAttributePropertyConverter_SecondBadConverter_ReportsError()
    {
        var code = """
            using System;
            using System.Collections.Generic;
            using GenJson;

            namespace TestNamespace;

            public static class GoodConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int? FromJson(ReadOnlySpan<char> span, ref int index) => null;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
            }

            public static class BadConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int FromJson(ReadOnlySpan<char> span, ref int index) => 0;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => 0;
            }

            [GenJson]
            public partial class DictionaryModel
            {
                [GenJsonConverter(typeof(GoodConverter), Key = true)]
                [GenJsonConverter(typeof(BadConverter), Value = true)]
                public Dictionary<int, int> Values { get; set; } = new();
            }
            """;

        var diagnostics = GetDiagnostics(code);
        var genJson003 = diagnostics.Where(d => d is { Id: "GENJSON003", Severity: DiagnosticSeverity.Error }).ToList();
        Assert.That(genJson003, Has.Count.EqualTo(1),
            "Expected exactly one GENJSON003. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
        Assert.That(genJson003[0].GetMessage(), Does.Contain("BadConverter"));
    }

    [Test]
    public void MultiAttributeFieldConverter_SecondBadConverter_ReportsError()
    {
        var code = """
            using System;
            using System.Collections.Generic;
            using GenJson;

            namespace TestNamespace;

            public static class GoodConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int? FromJson(ReadOnlySpan<char> span, ref int index) => null;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
            }

            public static class BadConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int FromJson(ReadOnlySpan<char> span, ref int index) => 0;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => 0;
            }

            [GenJson]
            public partial class DictionaryFieldModel
            {
                [GenJsonConverter(typeof(GoodConverter), Key = true)]
                [GenJsonConverter(typeof(BadConverter), Value = true)]
                public Dictionary<int, int> Values = new();
            }
            """;

        var diagnostics = GetDiagnostics(code);
        var genJson003 = diagnostics.Where(d => d is { Id: "GENJSON003", Severity: DiagnosticSeverity.Error }).ToList();
        Assert.That(genJson003, Has.Count.EqualTo(1),
            "Expected exactly one GENJSON003. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
        Assert.That(genJson003[0].GetMessage(), Does.Contain("BadConverter"));
    }

    [Test]
    public void MultiAttributeParameterConverter_SecondBadConverter_ReportsError()
    {
        var code = """
            using System;
            using System.Collections.Generic;
            using GenJson;

            namespace TestNamespace;

            public static class GoodConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int? FromJson(ReadOnlySpan<char> span, ref int index) => null;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
            }

            public static class BadConverter
            {
                public static int GetSize(int value) => 0;
                public static void WriteJson(Span<char> span, ref int index, int value) {}
                public static int FromJson(ReadOnlySpan<char> span, ref int index) => 0;
                public static int GetSizeUtf8(int value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, int value) {}
                public static int FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => 0;
            }

            [GenJson]
            public partial class DictionaryParamModel
            {
                public Dictionary<int, int> Values { get; }

                public DictionaryParamModel(
                    [GenJsonConverter(typeof(GoodConverter), Key = true)]
                    [GenJsonConverter(typeof(BadConverter), Value = true)]
                    Dictionary<int, int> values)
                {
                    Values = values;
                }
            }
            """;

        var diagnostics = GetDiagnostics(code);
        var genJson003 = diagnostics.Where(d => d is { Id: "GENJSON003", Severity: DiagnosticSeverity.Error }).ToList();
        Assert.That(genJson003, Has.Count.EqualTo(1),
            "Expected exactly one GENJSON003. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
        Assert.That(genJson003[0].GetMessage(), Does.Contain("BadConverter"));
    }

    [Test]
    public void MultiAttributeTypeConverter_SecondTargetMissingMembers_ReportsError()
    {
        var code = """
            using System;
            using GenJson;

            namespace TestNamespace;

            public struct TargetA
            {
                public int Value { get; }
            }

            public struct TargetB
            {
                public int Value { get; }
            }

            [GenJsonConverter(typeof(TargetA))]
            [GenJsonConverter(typeof(TargetB))]
            public static class MultiConverter
            {
                public static int GetSize(TargetA value) => 0;
                public static void WriteJson(Span<char> span, ref int index, TargetA value) {}
                public static TargetA? FromJson(ReadOnlySpan<char> span, ref int index) => null;
                public static int GetSizeUtf8(TargetA value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, TargetA value) {}
                public static TargetA? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
            }
            """;

        var diagnostics = GetDiagnostics(code);
        var genJson006 = diagnostics.Where(d => d is { Id: "GENJSON006", Severity: DiagnosticSeverity.Error }).ToList();
        Assert.That(genJson006, Has.Count.EqualTo(1),
            "Expected exactly one GENJSON006. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
        Assert.That(genJson006[0].GetMessage(), Does.Contain("TargetB"));
    }

    [Test]
    public void ExternalConverterWithoutAssemblyAttribute_ReportsGENJSON004()
    {
        var externalRef = CreateExternalConverterReference();
        var code = """
            using GenJson;
            using ExternalNamespace;

            namespace TestNamespace;

            [GenJsonSerializable(typeof(ExternalValue))]
            public static partial class MySerializer
            {
            }
            """;

        var diagnostics = GetDiagnostics(code, externalRef);
        Assert.That(diagnostics.Any(d => d is { Id: "GENJSON004", Severity: DiagnosticSeverity.Error }), Is.True,
            "GENJSON004 not found. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    [Test]
    public void ExternalConverterWithAssemblyAttribute_NoGENJSON004()
    {
        var externalRef = CreateExternalConverterReference();
        var code = """
            using GenJson;
            using ExternalNamespace;

            [assembly: GenJsonConverter(typeof(ExternalValueConverter))]

            namespace TestNamespace;

            [GenJsonSerializable(typeof(ExternalValue))]
            public static partial class MySerializer
            {
            }
            """;

        var diagnostics = GetDiagnostics(code, externalRef);
        Assert.That(diagnostics.Any(d => d.Id == "GENJSON004"), Is.False,
            "GENJSON004 found but not expected. All diagnostics:\n" + string.Join("\n", diagnostics.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}")));
    }

    private static MetadataReference CreateExternalConverterReference()
    {
        var externalCode = """
            using System;
            using GenJson;

            namespace ExternalNamespace;

            public struct ExternalValue
            {
                public int Value { get; }
            }

            [GenJsonConverter(typeof(ExternalValue))]
            public static class ExternalValueConverter
            {
                public static int GetSize(ExternalValue value) => 0;
                public static void WriteJson(Span<char> span, ref int index, ExternalValue value) {}
                public static ExternalValue? FromJson(ReadOnlySpan<char> span, ref int index) => null;
                public static int GetSizeUtf8(ExternalValue value) => 0;
                public static void WriteJsonUtf8(Span<byte> span, ref int index, ExternalValue value) {}
                public static ExternalValue? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
            }
            """;

        var references = GetBaseReferences();
        var compilation = CSharpCompilation.Create("ExternalConvertersAssembly",
            [CSharpSyntaxTree.ParseText(SourceText.From(externalCode, Encoding.UTF8), new CSharpParseOptions(LanguageVersion.Latest))],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        using var ms = new MemoryStream();
        var emitResult = compilation.Emit(ms);
        Assert.That(emitResult.Success, Is.True,
            "Failed to emit external converter assembly:\n" + string.Join("\n", emitResult.Diagnostics));

        return MetadataReference.CreateFromImage(ms.ToArray());
    }

    private static List<MetadataReference> GetBaseReferences()
    {
        var references = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("GenJson.Tests.dll"))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .ToList();

        references.Add(MetadataReference.CreateFromFile(typeof(GenJsonAttribute).Assembly.Location));
        return references;
    }

    private static ImmutableArray<Diagnostic> GetDiagnostics(string code, params MetadataReference[] additionalReferences)
    {
        var references = GetBaseReferences();
        references.AddRange(additionalReferences);

        var compilation = CSharpCompilation.Create("TestAssembly",
            [CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8), new CSharpParseOptions(LanguageVersion.Latest))],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        var driver = CSharpGeneratorDriver.Create(new GenJsonSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);

        // Run GenJsonAnalyzer
        var compilationWithAnalyzers = outputCompilation.WithAnalyzers(
            ImmutableArray.Create<Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer>(new GenJson.Analyzer.GenJsonAnalyzer()));
        var analyzerDiagnostics = compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();

        return outputCompilation.GetDiagnostics()
            .AddRange(generatorDiagnostics)
            .AddRange(analyzerDiagnostics);
    }
}

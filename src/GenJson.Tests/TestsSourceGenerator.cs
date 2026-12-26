using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using System.Threading.Tasks;
using GenJson.Generator;
using VerifyNUnit;

namespace GenJson.Tests;

[TestFixture]
public class TestsSourceGenerator
{
    [Test]
    public void Generated()
    {
        var code = File.ReadAllText("TestSourceGenerator.Source.cs");
        var generated = Generate(code);

        Assert.That(generated.diagnostics, Is.Empty);
        
        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("global::System.Buffers.Text.Utf8Formatter.TryFormat(this."));
        Assert.That(combinedCode, Does.Contain("global::System.Buffers.Text.Utf8Formatter.TryFormat(_count"));
    }

    [Test]
    public void CustomConverterGeneratorTest()
    {
        var code = """
using System;
using GenJson;

namespace MyTest
{
    public struct CustomId
    {
        public int Id { get; }
        public CustomId(int id) => Id = id;
    }

    [GenJsonConverter(typeof(CustomId))]
    public static class CustomIdConverter
    {
        public static int GetSize(CustomId value) => 5;
        public static void WriteJson(Span<char> span, ref int index, CustomId value) {}
        public static CustomId? FromJson(ReadOnlySpan<char> span, ref int index) => null;
        public static int GetSizeUtf8(CustomId value) => 5;
        public static void WriteJsonUtf8(Span<byte> span, ref int index, CustomId value) {}
        public static CustomId? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
    }

    [GenJson]
    public partial class Player
    {
        public CustomId Id { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);
        
        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("global::MyTest.CustomIdConverter.WriteJson"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.CustomIdConverter.FromJson"));
    }

    [Test]
    public void AssemblyInitializerDeinitializeTest()
    {
        var code = """
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class Player
    {
        public string? Name { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);
        
        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("public static void Deinitialize()"));
        Assert.That(combinedCode, Does.Contain("global::GenJson.GenJsonGenericRegistry.Deregister<global::MyTest.Player>();"));
    }

    [Test]
    public void SourceFilenameCollisionTest()
    {
        var code = """
using GenJson;

namespace NamespaceA
{
    [GenJson]
    public partial class User
    {
        public int Id { get; set; }
    }
}

namespace NamespaceB
{
    [GenJson]
    public partial class User
    {
        public string? Name { get; set; }
    }
}
""";

        var generated = Generate(code);
        var files = generated.code.ToList();
        
        // Let's print out the file contents or their count
        foreach (var file in files)
        {
            Console.WriteLine("GENERATED FILE:\n" + file + "\n---");
        }
        
        Assert.That(generated.diagnostics, Is.Empty);
        Assert.That(files.Count, Is.EqualTo(3)); // 1 assembly initializer + 2 classes
    }

    [Test]
    public void DictionaryKeyParsingTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class DictionaryHolder
    {
        public Dictionary<int, string>? IntKeyDict { get; set; }
        public Dictionary<double, string>? DoubleKeyDict { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);
    }

    [Test]
    public void EnumIsDefinedGenericCompatibilityTest()
    {
        var code = """
using GenJson;

namespace MyTest
{
    public enum MyEnum
    {
        A, B
    }

    [GenJson]
    public partial class EnumHolder
    {
        public MyEnum Value { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);
        
        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Not.Contain("Enum.IsDefined"));
        Assert.That(combinedCode, Does.Contain("switch ((global::MyTest.MyEnum)"));
    }

    [Test]
    public void NumericEnumSwitchNoBoxingAndEdgeCasesTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    public enum AliasedEnum
    {
        First = 1,
        AliasOfFirst = 1,
        Second = 2
    }

    public enum EmptyEnum
    {
    }

    [GenJsonEnumFallback((EmptyFallbackEnum)0)]
    public enum EmptyFallbackEnum
    {
    }

    [GenJsonEnumFallback(Unknown)]
    public enum FallbackEnum
    {
        Unknown = 0,
        One = 1
    }

    [GenJson]
    public partial class EnumEdgeCasesHolder
    {
        public AliasedEnum Aliased { get; set; }
        public EmptyEnum Empty { get; set; }
        public EmptyFallbackEnum EmptyFallback { get; set; }
        public FallbackEnum Fallback { get; set; }
        public Dictionary<AliasedEnum, int>? AliasedDict { get; set; }
        public Dictionary<EmptyEnum, int>? EmptyDict { get; set; }
        public Dictionary<EmptyFallbackEnum, int>? EmptyFallbackDict { get; set; }
        public Dictionary<FallbackEnum, int>? FallbackDict { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Not.Contain("Enum.IsDefined"));
        Assert.That(combinedCode, Does.Contain("switch ((global::MyTest.AliasedEnum)"));
        Assert.That(combinedCode, Does.Contain("case global::MyTest.AliasedEnum.First:"));
        Assert.That(combinedCode, Does.Not.Contain("case global::MyTest.AliasedEnum.AliasOfFirst:"));
    }

    [Test]
    public void AssemblyConverterFromReferencedAssemblyTest()
    {
        var referencedCode = """
using System;
using GenJson;

namespace ReferencedLib
{
    public struct CustomData
    {
        public int Value { get; set; }
    }

    [GenJsonConverter(typeof(CustomData))]
    public static class CustomDataConverter
    {
        public static int GetSize(CustomData value) => 5;
        public static void WriteJson(Span<char> span, ref int index, CustomData value) {}
        public static CustomData? FromJson(ReadOnlySpan<char> span, ref int index) => null;
        public static int GetSizeUtf8(CustomData value) => 5;
        public static void WriteJsonUtf8(Span<byte> span, ref int index, CustomData value) {}
        public static CustomData? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
    }
}
""";

        var refReferences = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("GenJson.Tests.dll"))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .Concat(new[] { MetadataReference.CreateFromFile(typeof(GenJsonAttribute).Assembly.Location) })
            .ToList();

        var refCompilation = CSharpCompilation.Create("ReferencedAssembly",
            new[] { CSharpSyntaxTree.ParseText(referencedCode) },
            refReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var ms = new MemoryStream();
        var emitResult = refCompilation.Emit(ms);
        if (!emitResult.Success)
        {
            foreach (var diag in emitResult.Diagnostics)
            {
                Console.WriteLine("EMIT DIAGNOSTIC: " + diag);
            }
        }
        Assert.That(emitResult.Success, Is.True);
        ms.Seek(0, SeekOrigin.Begin);
        var refMetadata = MetadataReference.CreateFromStream(ms);

        var code = """
using GenJson;
using ReferencedLib;

[assembly: GenJsonConverter(typeof(CustomDataConverter))]

namespace MyTest
{
    [GenJson]
    public partial class Model
    {
        public CustomData Data { get; set; }
    }
}
""";

        var generated = Generate(code, refMetadata);
        Assert.That(generated.diagnostics, Is.Empty);
        
        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("global::ReferencedLib.CustomDataConverter.WriteJson"));
    }

    [Test]
    public void CollectionDoubleIndentationTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class ListHolder
    {
        public List<int>? Values { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);
        
        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Not.Contain("                                var count0"));
        Assert.That(combinedCode, Does.Not.Contain("                                int count0"));
    }

    [Test]
    public void NullableValueTypeCollectionElement_NoDoubleNullCheckTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class NullableCollectionHolder
    {
        public List<int?>? Ints { get; set; }
        public Dictionary<string, int?>? IntDict { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        // Each of CalculateJsonSize, CalculateJsonSizeUtf8, WriteJson, WriteJsonUtf8 emits exactly one null check per item/value (4 total each).
        Assert.That(CountOccurrences(combinedCode, "if (item0 is null)"), Is.EqualTo(4));
        Assert.That(CountOccurrences(combinedCode, "if (kvp0.Value is null)"), Is.EqualTo(4));
    }

    [Test]
    public void VersionDictionaryUtf8UsesTryParseVersionSpanTest()
    {
        var code = """
using System;
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class VersionDictHolder
    {
        public Dictionary<Version, string> Versions { get; set; } = new();
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("global::GenJson.GenJsonParser.TryParseVersionSpan("));
        Assert.That(combinedCode, Does.Not.Contain("Version.TryParse(global::System.Text.Encoding.UTF8.GetString("));
    }

    private static int CountOccurrences(string source, string substring)
    {
        int count = 0;
        int index = 0;
        while ((index = source.IndexOf(substring, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += substring.Length;
        }
        return count;
    }

    [Test]
    public void StringEnumLengthSwitchTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJsonEnumAsText]
    public enum Color
    {
        Red,
        Blue,
        Gray,
        Green,
        Café
    }

    [GenJson]
    public partial class EnumLengthHolder
    {
        public Color Primary { get; set; }
        public Dictionary<Color, int>? Map { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("switch (enumSpan_"));
        Assert.That(combinedCode, Does.Contain("switch (enumStr_"));
        Assert.That(combinedCode, Does.Contain("switch (keyStr0.Length)"));
        // "Café" is 4 UTF-16 chars and 5 UTF-8 bytes
        Assert.That(combinedCode, Does.Contain("case 3:"));
        Assert.That(combinedCode, Does.Contain("case 4:"));
        Assert.That(combinedCode, Does.Contain("case 5:"));
    }

    [Test]
    public void NullablePropertyCachingTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class NullableHolder
    {
        public string? Name { get; set; }
        public int? Count { get; set; }
        public int[]? Numbers { get; set; }
        public List<int>? Items { get; set; }
        public Dictionary<string, int>? Map { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("var _prop = this.Name;"));
        Assert.That(combinedCode, Does.Contain("var _prop = this.Count;"));
        Assert.That(combinedCode, Does.Contain("var _prop = this.Numbers;"));
        Assert.That(combinedCode, Does.Contain("var _prop = this.Items;"));
        Assert.That(combinedCode, Does.Contain("var _prop = this.Map;"));
        Assert.That(combinedCode, Does.Contain("if (_prop is not null)"));
        Assert.That(combinedCode, Does.Contain("if (_prop != null) _count = _prop.Count;"));
    }

    [Test]
    public void BoolAndCharDictionaryKeysAvoidToStringTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJson]
    public partial class BoolCharDictHolder
    {
        public Dictionary<bool, string>? BoolMap { get; set; }
        public Dictionary<char, int>? CharMap { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Not.Contain(".Key.ToString()"));
        Assert.That(combinedCode, Does.Contain("global::GenJson.GenJsonWriter.WriteChar(span, ref index, kvp0.Key);"));
    }

    [Test]
    public void UnsupportedRootTypeIsRejectedTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    public class UnsupportedClass
    {
        public int Value { get; set; }
    }

    public struct UnsupportedStruct
    {
        public int Value { get; set; }
    }

    [GenJsonSerializable(typeof(UnsupportedClass))]
    public static partial class UnsupportedClassSerializer { }

    [GenJsonSerializable(typeof(UnsupportedStruct?))]
    public static partial class UnsupportedNullableSerializer { }

    [GenJsonSerializable(typeof(List<UnsupportedClass>))]
    public static partial class UnsupportedListSerializer { }

    [GenJsonSerializable(typeof(Dictionary<string, UnsupportedClass>))]
    public static partial class UnsupportedDictValueSerializer { }

    [GenJsonSerializable(typeof(Dictionary<UnsupportedClass, int>))]
    public static partial class UnsupportedDictKeySerializer { }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Not.Contain("UnsupportedClassSerializer"));
        Assert.That(combinedCode, Does.Not.Contain("UnsupportedNullableSerializer"));
        Assert.That(combinedCode, Does.Not.Contain("UnsupportedListSerializer"));
        Assert.That(combinedCode, Does.Not.Contain("UnsupportedDictValueSerializer"));
        Assert.That(combinedCode, Does.Not.Contain("UnsupportedDictKeySerializer"));
        Assert.That(combinedCode, Does.Not.Contain("TryParseInt"));
    }

    [Test]
    public void UnsupportedPropertyTypeIsSkippedTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    public class UnsupportedClass
    {
        public int Value { get; set; }
    }

    public struct UnsupportedStruct
    {
        public int Value { get; set; }
    }

    [GenJson]
    public partial class Container
    {
        public string Good { get; set; } = "";
        public UnsupportedClass? BadClass { get; set; }
        public UnsupportedStruct? BadNullable { get; set; }
        public List<UnsupportedClass>? BadList { get; set; }
        public Dictionary<string, UnsupportedClass>? BadDict { get; set; }
        public Dictionary<UnsupportedClass, string>? BadKeyDict { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("Good"));
        Assert.That(combinedCode, Does.Not.Contain("BadClass"));
        Assert.That(combinedCode, Does.Not.Contain("BadNullable"));
        Assert.That(combinedCode, Does.Not.Contain("BadList"));
        Assert.That(combinedCode, Does.Not.Contain("BadDict"));
        Assert.That(combinedCode, Does.Not.Contain("BadKeyDict"));
        Assert.That(combinedCode, Does.Not.Contain("TryParseInt"));
    }

    [Test]
    public void RootNestedGlobalConverterResolvedDirectlyTest()
    {
        var code = """
using System;
using GenJson;

namespace MyTest
{
    public sealed class NestedCustomRef
    {
        public int Id { get; }
        public NestedCustomRef(int id) => Id = id;
    }

    public readonly struct NestedCustomId
    {
        public int Id { get; }
        public NestedCustomId(int id) => Id = id;
    }

    public static class ConverterHost
    {
        [GenJsonConverter(typeof(NestedCustomRef))]
        public static class NestedCustomRefConverter
        {
            public static int GetSize(NestedCustomRef value) => 5;
            public static void WriteJson(Span<char> span, ref int index, NestedCustomRef value) {}
            public static NestedCustomRef? FromJson(ReadOnlySpan<char> span, ref int index) => null;
            public static int GetSizeUtf8(NestedCustomRef value) => 5;
            public static void WriteJsonUtf8(Span<byte> span, ref int index, NestedCustomRef value) {}
            public static NestedCustomRef? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
        }

        [GenJsonConverter(typeof(NestedCustomId))]
        public static class NestedCustomIdConverter
        {
            public static int GetSize(NestedCustomId value) => 5;
            public static void WriteJson(Span<char> span, ref int index, NestedCustomId value) {}
            public static NestedCustomId? FromJson(ReadOnlySpan<char> span, ref int index) => null;
            public static int GetSizeUtf8(NestedCustomId value) => 5;
            public static void WriteJsonUtf8(Span<byte> span, ref int index, NestedCustomId value) {}
            public static NestedCustomId? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index) => null;
        }
    }

    [GenJsonSerializable(typeof(NestedCustomRef))]
    public static partial class NestedCustomRefSerializer { }

    [GenJson]
    public partial class NestedStructHolder
    {
        public NestedCustomId Id { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("NestedCustomRefSerializer"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.ConverterHost.NestedCustomRefConverter.WriteJson"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.ConverterHost.NestedCustomRefConverter.FromJson"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.ConverterHost.NestedCustomIdConverter.WriteJson"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.ConverterHost.NestedCustomIdConverter.FromJson"));
    }

    [Test]
    public void RootSupportedTypesGenerateTest()
    {
        var code = """
using System.Collections.Generic;
using GenJson;

namespace MyTest
{
    [GenJsonEnumAsText]
    public enum RootColor
    {
        Red,
        Green
    }

    [GenJsonSerializable(typeof(List<int>))]
    public static partial class IntListRootSerializer { }

    [GenJsonSerializable(typeof(Dictionary<string, RootColor>))]
    public static partial class EnumDictRootSerializer { }

    [GenJsonSerializable(typeof(RootColor))]
    public static partial class EnumRootSerializer { }

    [GenJson]
    public partial class NullableHolder
    {
        public int? MaybeInt { get; set; }
    }
}
""";

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("IntListRootSerializer"));
        Assert.That(combinedCode, Does.Contain("EnumDictRootSerializer"));
        Assert.That(combinedCode, Does.Contain("EnumRootSerializer"));
        Assert.That(combinedCode, Does.Contain("NullableHolder"));
        Assert.That(combinedCode, Does.Contain("MaybeInt"));
        Assert.That(combinedCode, Does.Contain("\"Red\""));
        Assert.That(combinedCode, Does.Contain("\"Green\""));
    }

    [Test]
    public void NestedTypeFilenameCollisionTest()
    {
        var code = """
            using GenJson;

            namespace MyTest
            {
                public partial class OuterA
                {
                    [GenJson]
                    public partial class Item
                    {
                        public int Id { get; set; }
                    }
                }

                public partial class OuterB
                {
                    [GenJson]
                    public partial class Item
                    {
                        public string? Name { get; set; }
                    }
                }
            }
            """;

        var generated = Generate(code);
        var files = generated.code.ToList();

        Assert.That(generated.diagnostics, Is.Empty);
        Assert.That(files.Count, Is.EqualTo(3)); // 1 assembly initializer + 2 nested types

        var combinedCode = string.Join("\n", files);
        Assert.That(combinedCode, Does.Contain("partial class OuterA"));
        Assert.That(combinedCode, Does.Contain("partial class OuterB"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.OuterA.Item"));
        Assert.That(combinedCode, Does.Contain("global::MyTest.OuterB.Item"));
    }

    [Test]
    public void NestedTypeInGlobalNamespaceTest()
    {
        var code = """
            using GenJson;

            public partial class Outer
            {
                public partial class Middle
                {
                    [GenJson]
                    public partial class Inner
                    {
                        public int Value { get; set; }
                    }
                }
            }
            """;

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty);

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("global::Outer.Middle.Inner"));
    }

    [Test]
    public void NestedTypeInVariousContainingKindsTest()
    {
        var code = """
            using GenJson;

            namespace MyTest
            {
                public partial struct OuterStruct
                {
                    [GenJson]
                    public partial class InnerFromStruct
                    {
                        public int Value { get; set; }
                    }
                }

                public partial record OuterRecord
                {
                    [GenJson]
                    public partial class InnerFromRecord
                    {
                        public int Value { get; set; }
                    }
                }

                public partial record struct OuterRecordStruct
                {
                    [GenJson]
                    public partial class InnerFromRecordStruct
                    {
                        public int Value { get; set; }
                    }
                }

                public static partial class OuterStatic
                {
                    [GenJson]
                    public partial class InnerFromStatic
                    {
                        public int Value { get; set; }
                    }
                }

                public partial interface IOuterInterface
                {
                    [GenJson]
                    public partial class InnerFromInterface
                    {
                        public int Value { get; set; }
                    }
                }
            }
            """;

        var generated = Generate(code);
        Assert.That(generated.diagnostics, Is.Empty,
            string.Join("\n", generated.diagnostics.Select(d => $"{d.Id}: {d.GetMessage()}")));

        var combinedCode = string.Join("\n", generated.code);
        Assert.That(combinedCode, Does.Contain("partial struct OuterStruct"));
        Assert.That(combinedCode, Does.Contain("partial record OuterRecord"));
        Assert.That(combinedCode, Does.Contain("partial record struct OuterRecordStruct"));
        Assert.That(combinedCode, Does.Contain("partial class OuterStatic"));
        Assert.That(combinedCode, Does.Contain("partial interface IOuterInterface"));
    }

    [Test]
    public void GenericAndNestedInGenericTypes_AreSkippedByGenerator()
    {
        var code = """
            using GenJson;

            namespace MyTest
            {
                [GenJson]
                public partial class GenericBox<T>
                {
                    public T? Value { get; set; }
                }

                public partial class GenericOuter<T>
                {
                    [GenJson]
                    public partial class NestedInsideGeneric
                    {
                        public int Value { get; set; }
                    }
                }
            }
            """;

        var generated = Generate(code);
        var files = generated.code.ToList();

        Assert.That(generated.diagnostics, Is.Empty,
            string.Join("\n", generated.diagnostics.Select(d => $"{d.Id}: {d.GetMessage()}")));
        Assert.That(files.Count, Is.EqualTo(1)); // Only assembly initializer; both types skipped
        Assert.That(files[0], Does.Not.Contain("GenericBox"));
        Assert.That(files[0], Does.Not.Contain("NestedInsideGeneric"));
    }

    private static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(string code, params MetadataReference[] extraReferences)
    {
        List<MetadataReference> references = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("GenJson.Tests.dll"))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();

        references.Add(MetadataReference.CreateFromFile(typeof(GenJsonAttribute).Assembly.Location));
        references.AddRange(extraReferences);

        var compilation = CSharpCompilation.Create("AssemblyName",
            [CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8), new CSharpParseOptions(LanguageVersion.Latest))],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        var driver = CSharpGeneratorDriver.Create(new GenJsonSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);

        var generatedTrees = outputCompilation.SyntaxTrees.ToList();

        var generatedCode = generatedTrees.Skip(1).Select(x => x.ToString());
        return (code: generatedCode, diagnostics: outputCompilation.GetDiagnostics());
    }
}
using System;
using System.Text;
using NUnit.Framework;

namespace GenJson.Tests;

public partial class NestedOuter
{
    [GenJson]
    public partial class NestedClass
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
    }

    [GenJson]
    public partial struct NestedStruct
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    [GenJson]
    public partial record NestedRecord(string Label, int Value);

    public partial class NestedMiddle
    {
        [GenJson]
        public partial class DeepInner
        {
            public string Message { get; set; } = "";
        }
    }
}

public partial class NestedCollisionA
{
    [GenJson]
    public partial class Item
    {
        public int Id { get; set; }
    }
}

public partial class NestedCollisionB
{
    [GenJson]
    public partial class Item
    {
        public string Title { get; set; } = "";
    }
}

[TestFixture]
public class TestNestedTypes
{
    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        GenJson_GenJson_Tests_AssemblyInitializer.Initialize();
    }

    [Test]
    public void NestedClass_RoundTrip_Utf16AndUtf8()
    {
        var obj = new NestedOuter.NestedClass { Name = "Alpha", Count = 7 };
        const string expected = """{"Name":"Alpha","Count":7}""";

        var json = obj.ToJson();
        Assert.That(json, Is.EqualTo(expected));
        Assert.That(obj.CalculateJsonSize(), Is.EqualTo(expected.Length));

        var parsed = NestedOuter.NestedClass.FromJson(json);
        Assert.That(parsed, Is.Not.Null);
        Assert.That(parsed!.Name, Is.EqualTo("Alpha"));
        Assert.That(parsed.Count, Is.EqualTo(7));

        Assert.That(NestedOuter.NestedClass.TryFromJson(json.AsSpan(), false, out var tryParsed), Is.True);
        Assert.That(tryParsed, Is.Not.Null);
        Assert.That(tryParsed!.Name, Is.EqualTo("Alpha"));

        var expectedUtf8 = Encoding.UTF8.GetBytes(expected);
        var utf8 = obj.ToJsonUtf8();
        Assert.That(utf8, Is.EqualTo(expectedUtf8));
        Assert.That(obj.CalculateJsonSizeUtf8(), Is.EqualTo(expectedUtf8.Length));

        var parsedUtf8 = NestedOuter.NestedClass.FromJsonUtf8(utf8);
        Assert.That(parsedUtf8, Is.Not.Null);
        Assert.That(parsedUtf8!.Name, Is.EqualTo("Alpha"));
        Assert.That(parsedUtf8.Count, Is.EqualTo(7));

        Assert.That(NestedOuter.NestedClass.TryFromJsonUtf8(utf8.AsSpan(), false, out var tryParsedUtf8), Is.True);
        Assert.That(tryParsedUtf8, Is.Not.Null);
        Assert.That(tryParsedUtf8!.Count, Is.EqualTo(7));
    }

    [Test]
    public void NestedStruct_RoundTrip_Utf16AndUtf8()
    {
        var obj = new NestedOuter.NestedStruct { X = 10, Y = -20 };
        const string expected = """{"X":10,"Y":-20}""";

        var json = obj.ToJson();
        Assert.That(json, Is.EqualTo(expected));
        Assert.That(obj.CalculateJsonSize(), Is.EqualTo(expected.Length));

        var parsed = NestedOuter.NestedStruct.FromJson(json);
        Assert.That(parsed.HasValue, Is.True);
        Assert.That(parsed!.Value.X, Is.EqualTo(10));
        Assert.That(parsed.Value.Y, Is.EqualTo(-20));

        var expectedUtf8 = Encoding.UTF8.GetBytes(expected);
        var utf8 = obj.ToJsonUtf8();
        Assert.That(utf8, Is.EqualTo(expectedUtf8));
        Assert.That(obj.CalculateJsonSizeUtf8(), Is.EqualTo(expectedUtf8.Length));

        var parsedUtf8 = NestedOuter.NestedStruct.FromJsonUtf8(utf8);
        Assert.That(parsedUtf8.HasValue, Is.True);
        Assert.That(parsedUtf8!.Value.X, Is.EqualTo(10));
        Assert.That(parsedUtf8.Value.Y, Is.EqualTo(-20));
    }

    [Test]
    public void NestedRecord_RoundTrip_Utf16AndUtf8()
    {
        var obj = new NestedOuter.NestedRecord("Test", 42);
        const string expected = """{"Label":"Test","Value":42}""";

        var json = obj.ToJson();
        Assert.That(json, Is.EqualTo(expected));
        Assert.That(obj.CalculateJsonSize(), Is.EqualTo(expected.Length));

        var parsed = NestedOuter.NestedRecord.FromJson(json);
        Assert.That(parsed, Is.EqualTo(obj));

        var expectedUtf8 = Encoding.UTF8.GetBytes(expected);
        var utf8 = obj.ToJsonUtf8();
        Assert.That(utf8, Is.EqualTo(expectedUtf8));
        Assert.That(obj.CalculateJsonSizeUtf8(), Is.EqualTo(expectedUtf8.Length));

        var parsedUtf8 = NestedOuter.NestedRecord.FromJsonUtf8(utf8);
        Assert.That(parsedUtf8, Is.EqualTo(obj));
    }

    [Test]
    public void MultiLevelNested_RoundTrip_AndGenericRegistry()
    {
        var obj = new NestedOuter.NestedMiddle.DeepInner { Message = "hello" };
        const string expected = """{"Message":"hello"}""";

        // Direct UTF-16 & UTF-8 round-trips
        var json = obj.ToJson();
        Assert.That(json, Is.EqualTo(expected));
        Assert.That(obj.CalculateJsonSize(), Is.EqualTo(expected.Length));
        Assert.That(NestedOuter.NestedMiddle.DeepInner.FromJson(json)?.Message, Is.EqualTo("hello"));

        var expectedUtf8 = Encoding.UTF8.GetBytes(expected);
        var utf8 = obj.ToJsonUtf8();
        Assert.That(utf8, Is.EqualTo(expectedUtf8));
        Assert.That(obj.CalculateJsonSizeUtf8(), Is.EqualTo(expectedUtf8.Length));
        Assert.That(NestedOuter.NestedMiddle.DeepInner.FromJsonUtf8(utf8)?.Message, Is.EqualTo("hello"));

        // GenericRegistry UTF-16 & UTF-8 round-trips
        var regJson = GenJsonGenericRegistry.ToJson(obj);
        Assert.That(regJson, Is.EqualTo(expected));
        Assert.That(GenJsonGenericRegistry.TryFromJson<NestedOuter.NestedMiddle.DeepInner>(regJson, out var regParsed), Is.True);
        Assert.That(regParsed, Is.Not.Null);
        Assert.That(regParsed!.Message, Is.EqualTo("hello"));

        var regUtf8 = GenJsonGenericRegistry.ToJsonUtf8(obj);
        Assert.That(regUtf8, Is.EqualTo(expectedUtf8));
        Assert.That(GenJsonGenericRegistry.TryFromJsonUtf8<NestedOuter.NestedMiddle.DeepInner>(regUtf8, out var regParsedUtf8), Is.True);
        Assert.That(regParsedUtf8, Is.Not.Null);
        Assert.That(regParsedUtf8!.Message, Is.EqualTo("hello"));
    }

    [Test]
    public void IdenticallyNamedNestedTypes_DoNotCollide()
    {
        var a = new NestedCollisionA.Item { Id = 99 };
        var b = new NestedCollisionB.Item { Title = "Book" };

        const string expectedA = """{"Id":99}""";
        const string expectedB = """{"Title":"Book"}""";

        Assert.That(a.ToJson(), Is.EqualTo(expectedA));
        Assert.That(NestedCollisionA.Item.FromJson(expectedA)?.Id, Is.EqualTo(99));
        Assert.That(a.ToJsonUtf8(), Is.EqualTo(Encoding.UTF8.GetBytes(expectedA)));
        Assert.That(NestedCollisionA.Item.FromJsonUtf8(Encoding.UTF8.GetBytes(expectedA))?.Id, Is.EqualTo(99));

        Assert.That(b.ToJson(), Is.EqualTo(expectedB));
        Assert.That(NestedCollisionB.Item.FromJson(expectedB)?.Title, Is.EqualTo("Book"));
        Assert.That(b.ToJsonUtf8(), Is.EqualTo(Encoding.UTF8.GetBytes(expectedB)));
        Assert.That(NestedCollisionB.Item.FromJsonUtf8(Encoding.UTF8.GetBytes(expectedB))?.Title, Is.EqualTo("Book"));
    }
}

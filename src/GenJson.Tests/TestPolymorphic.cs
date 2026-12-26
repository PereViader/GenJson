using System.Collections.Generic;
using NUnit.Framework;

namespace GenJson.Tests;

[GenJson]
[GenJsonDerivedType(typeof(PolymorphicStringNoAbstractRecord), 1)]
public partial record PolymorphicBaseNoAbstractRecord(int Base);

[GenJson]
public partial record PolymorphicStringNoAbstractRecord(string Value, int Base) : PolymorphicBaseNoAbstractRecord(Base);

[GenJson]
[GenJsonDerivedType(typeof(PolymorphicStringRecord), 1)]
[GenJsonDerivedType(typeof(PolymorphicIntRecord), 2)]
public abstract partial record PolymorphicBaseRecord(int Base);

[GenJson]
public partial record PolymorphicStringRecord(string Value, int Base) : PolymorphicBaseRecord(Base);

[GenJson]
public partial record PolymorphicIntRecord(int Base, int Value) : PolymorphicBaseRecord(Base);

[GenJson]
[GenJsonPolymorphic("$base-type")]
[GenJsonDerivedType(typeof(PolymorphicDerivedClass), "derived")]
public abstract partial class PolymorphicBaseClass
{
    public int Base { get; set; }
}

[GenJson]
public partial class PolymorphicDerivedClass : PolymorphicBaseClass
{
    public int Derived { get; set; }
}

[GenJson]
public partial record PolymorphicContainerRecord(List<PolymorphicBaseRecord> Records);

public class TestPolymorphic
{
    [Test]
    public void TestPolymorphicStringNoAbstractRecord()
    {
        var obj = new PolymorphicStringNoAbstractRecord("test", 1);
        var expected = """{"Base":1,"Value":"test"}""";
        Assert.That(obj.ToJson(), Is.EqualTo(expected));

        var obj2 = PolymorphicStringNoAbstractRecord.FromJson(expected)!;
        var obj2Json = obj2.ToJson();
        Assert.That(obj2Json, Is.EqualTo(expected));

        var baseObj = (PolymorphicBaseNoAbstractRecord)obj2;
        var baseObjJson = baseObj.ToJson();
        var baseExpected = """{"$type":1,"Base":1,"Value":"test"}""";
        Assert.That(baseObjJson, Is.EqualTo(baseExpected));

        var baseObj2 = PolymorphicBaseNoAbstractRecord.FromJson(baseExpected)!;
        var baseObj2Json = baseObj2.ToJson();
        Assert.That(baseObj2Json, Is.EqualTo(baseExpected));

        var utf8BaseExpected = System.Text.Encoding.UTF8.GetBytes(baseExpected);
        var utf8BaseObj2 = PolymorphicBaseNoAbstractRecord.FromJsonUtf8(utf8BaseExpected)!;
        var utf8BaseObj2Json = utf8BaseObj2.ToJsonUtf8();
        Assert.That(utf8BaseObj2Json, Is.EqualTo(utf8BaseExpected));
    }

    [Test]
    public void TestPolymorphicBaseNoAbstractRecord()
    {
        var obj = new PolymorphicBaseNoAbstractRecord(1);
        var expected = """{"Base":1}""";
        Assert.That(obj.ToJson(), Is.EqualTo(expected));

        var obj2 = PolymorphicBaseNoAbstractRecord.FromJson(expected)!;
        var obj2Json = obj2.ToJson();
        Assert.That(obj2Json, Is.EqualTo(expected));

        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        var utf8Obj2 = PolymorphicBaseNoAbstractRecord.FromJsonUtf8(utf8Expected)!;
        var utf8Obj2Json = utf8Obj2.ToJsonUtf8();
        Assert.That(utf8Obj2Json, Is.EqualTo(utf8Expected));
    }

    [Test]
    public void TestPolymorphicStringRecord()
    {
        var obj = new PolymorphicStringRecord("test", 1);
        var expected = """{"Base":1,"Value":"test"}""";
        Assert.That(obj.ToJson(), Is.EqualTo(expected));

        var obj2 = PolymorphicStringRecord.FromJson(expected)!;
        var obj2Json = obj2.ToJson();
        Assert.That(obj2Json, Is.EqualTo(expected));

        var baseObj = (PolymorphicBaseRecord)obj2;
        var baseObjJson = baseObj.ToJson();
        var baseExpected = """{"$type":1,"Base":1,"Value":"test"}""";
        Assert.That(baseObjJson, Is.EqualTo(baseExpected));

        var baseObj2 = PolymorphicBaseRecord.FromJson(baseExpected)!;
        var baseObj2Json = baseObj2.ToJson();
        Assert.That(baseObj2Json, Is.EqualTo(baseExpected));

        var utf8BaseExpected = System.Text.Encoding.UTF8.GetBytes(baseExpected);
        var utf8BaseObj2 = PolymorphicBaseRecord.FromJsonUtf8(utf8BaseExpected)!;
        var utf8BaseObj2Json = utf8BaseObj2.ToJsonUtf8();
        Assert.That(utf8BaseObj2Json, Is.EqualTo(utf8BaseExpected));
    }

    [Test]
    public void TestPolymorphicIntRecord()
    {
        var obj = new PolymorphicIntRecord(1, 2);
        var expected = """{"Base":1,"Value":2}""";
        Assert.That(obj.ToJson(), Is.EqualTo(expected));

        var obj2 = PolymorphicIntRecord.FromJson(expected)!;
        var obj2Json = obj2.ToJson();
        Assert.That(obj2Json, Is.EqualTo(expected));

        var baseObj = (PolymorphicBaseRecord)obj2;
        var baseObjJson = baseObj.ToJson();
        var baseExpected = """{"$type":2,"Base":1,"Value":2}""";
        Assert.That(baseObjJson, Is.EqualTo(baseExpected));

        var baseObj2 = PolymorphicBaseRecord.FromJson(baseExpected)!;
        var baseObj2Json = baseObj2.ToJson();
        Assert.That(baseObj2Json, Is.EqualTo(baseExpected));

        var utf8BaseExpected = System.Text.Encoding.UTF8.GetBytes(baseExpected);
        var utf8BaseObj2 = PolymorphicBaseRecord.FromJsonUtf8(utf8BaseExpected)!;
        var utf8BaseObj2Json = utf8BaseObj2.ToJsonUtf8();
        Assert.That(utf8BaseObj2Json, Is.EqualTo(utf8BaseExpected));
    }

    [Test]
    public void TestPolymorphicDerivedClass()
    {
        var obj = new PolymorphicDerivedClass { Base = 1, Derived = 2 };
        var expected = """{"Base":1,"Derived":2}""";
        Assert.That(obj.ToJson(), Is.EqualTo(expected));

        var obj2 = PolymorphicDerivedClass.FromJson(expected)!;
        var obj2Json = obj2.ToJson();
        Assert.That(obj2Json, Is.EqualTo(expected));

        var baseObj = (PolymorphicBaseClass)obj2;
        var baseObjJson = baseObj.ToJson();
        var baseExpected = """{"$base-type":"derived","Base":1,"Derived":2}""";
        Assert.That(baseObjJson, Is.EqualTo(baseExpected));

        var baseObj2 = PolymorphicBaseClass.FromJson(baseExpected)!;
        var baseObj2Json = baseObj2.ToJson();
        Assert.That(baseObj2Json, Is.EqualTo(baseExpected));

        var utf8BaseExpected = System.Text.Encoding.UTF8.GetBytes(baseExpected);
        var utf8BaseObj2 = PolymorphicBaseClass.FromJsonUtf8(utf8BaseExpected)!;
        var utf8BaseObj2Json = utf8BaseObj2.ToJsonUtf8();
        Assert.That(utf8BaseObj2Json, Is.EqualTo(utf8BaseExpected));
    }

    [Test]
    public void TestPolymorphicContainerRecord()
    {
        var obj = new PolymorphicContainerRecord(new List<PolymorphicBaseRecord> { new PolymorphicStringRecord("test", 1), new PolymorphicIntRecord(1, 2) });
        var expected = """{"$Records":2,"Records":[{"$type":1,"Base":1,"Value":"test"},{"$type":2,"Base":1,"Value":2}]}""";
        Assert.That(obj.ToJson(useCountOptimization: true), Is.EqualTo(expected));

        var obj2 = PolymorphicContainerRecord.FromJson(expected, useCountOptimization: true)!;
        var obj2Json = obj2.ToJson(useCountOptimization: true);
        Assert.That(obj2Json, Is.EqualTo(expected));

        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        var utf8Obj2 = PolymorphicContainerRecord.FromJsonUtf8(utf8Expected, useCountOptimization: true)!;
        var utf8Obj2Json = utf8Obj2.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Obj2Json, Is.EqualTo(utf8Expected));
    }

    [Test]
    public void TestEscapedPolymorphicNames()
    {
        var cases = new (EscapedPolymorphicBase Obj, string Expected)[]
        {
            (
                new EscapedPolymorphicSpecialDerived(42),
                """{"$type\"\\\n\t\u0001\u0000\uffff":"der\"\\v\b\f\n\r\t\u0001\u0000\uffffé","Value":42}"""
            ),
            (
                new EscapedPolymorphicQuotedDerived(7),
                """{"$type\"\\\n\t\u0001\u0000\uffff":"\"quoted\"","Value":7}"""
            ),
            (
                new EscapedPolymorphicEmptyDerived(9),
                """{"$type\"\\\n\t\u0001\u0000\uffff":"","Value":9}"""
            ),
        };

        foreach (var (obj, expected) in cases)
        {
            var json = obj.ToJson();
            Assert.That(obj.CalculateJsonSize(), Is.EqualTo(json.Length));
            Assert.That(json, Is.EqualTo(expected));

            var parsed = EscapedPolymorphicBase.FromJson(json)!;
            Assert.That(parsed, Is.Not.Null);
            Assert.That(parsed.GetType(), Is.EqualTo(obj.GetType()));
            Assert.That(parsed.ToJson(), Is.EqualTo(expected));

            var utf8 = obj.ToJsonUtf8();
            Assert.That(obj.CalculateJsonSizeUtf8(), Is.EqualTo(utf8.Length));
            Assert.That(utf8, Is.EqualTo(System.Text.Encoding.UTF8.GetBytes(expected)));

            var parsedUtf8 = EscapedPolymorphicBase.FromJsonUtf8(utf8)!;
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8.GetType(), Is.EqualTo(obj.GetType()));
            Assert.That(parsedUtf8.ToJsonUtf8(), Is.EqualTo(utf8));
        }

        // Also verify escaped discriminator key + value when discriminator is NOT the first property
        var reordered = """{"Value":42,"$type\"\\\n\t\u0001\u0000\uffff":"\"quoted\""}""";
        var parsedReordered = EscapedPolymorphicBase.FromJson(reordered) as EscapedPolymorphicQuotedDerived;
        Assert.That(parsedReordered, Is.Not.Null);
        Assert.That(parsedReordered!.Value, Is.EqualTo(42));

        var parsedReorderedUtf8 = EscapedPolymorphicBase.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(reordered)) as EscapedPolymorphicQuotedDerived;
        Assert.That(parsedReorderedUtf8, Is.Not.Null);
        Assert.That(parsedReorderedUtf8!.Value, Is.EqualTo(42));
    }
}

[GenJson]
[GenJsonPolymorphic("$type\"\\\n\t\u0001\0\uffff")]
[GenJsonDerivedType(typeof(EscapedPolymorphicSpecialDerived), "der\"\\v\b\f\n\r\t\u0001\0\uffffé")]
[GenJsonDerivedType(typeof(EscapedPolymorphicQuotedDerived), "\"quoted\"")]
[GenJsonDerivedType(typeof(EscapedPolymorphicEmptyDerived), "")]
public abstract partial record EscapedPolymorphicBase;

[GenJson]
public partial record EscapedPolymorphicSpecialDerived(int Value) : EscapedPolymorphicBase;

[GenJson]
public partial record EscapedPolymorphicQuotedDerived(int Value) : EscapedPolymorphicBase;

[GenJson]
public partial record EscapedPolymorphicEmptyDerived(int Value) : EscapedPolymorphicBase;
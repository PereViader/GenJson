using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GenJson.Tests;

public class TestRuntime
{
    [Test]
    public void TestParentNullableDisableClass()
    {
        var obj = new ParentNullableDisableClass(
            Present: new ChildNullableDisableClass(1),
            Null: null
        );

        var json = obj.ToJson();
        var expected = """{"Present":{"Value":1}}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ParentNullableDisableClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ParentNullableDisableClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        var obj3 = StringNullableDisableClass.FromJson("{}")!;
        Assert.That(obj3, Is.Not.Null);
        Assert.That(obj3.Present, Is.Null);
        Assert.That(obj3.Null, Is.Null);
    }

    [Test]
    public void TestStringNullableDisableClass()
    {
        var obj = new StringNullableDisableClass()
        {
            Present = "1",
            Null = null,
        };

        var json = obj.ToJson();
        var expected = """{"Present":"1"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = StringNullableDisableClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = StringNullableDisableClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        var obj3 = StringNullableDisableClass.FromJson("{}")!;
        Assert.That(obj3, Is.Not.Null);
        Assert.That(obj3.Present, Is.Null);
        Assert.That(obj3.Null, Is.Null);
    }

    [Test]
    public void TestDateTimeNullableDisableClass()
    {
        var obj = new DateTimeNullableDisableClass()
        {
            Present = new DateTime(2000, 1, 1),
            NullablePresent = new DateTime(2000, 1, 2),
            NullableNull = null
        };

        var json = obj.ToJson();
        var expected = """{"Present":"2000-01-01T00:00:00.0000000","NullablePresent":"2000-01-02T00:00:00.0000000"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DateTimeNullableDisableClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DateTimeNullableDisableClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        var obj3 = DateTimeNullableDisableClass.FromJson("{}")!;
        Assert.That(obj3, Is.Not.Null);
        Assert.That(obj3.Present, Is.EqualTo(default(DateTime)));
        Assert.That(obj3.NullablePresent.HasValue, Is.False);
        Assert.That(obj3.NullableNull.HasValue, Is.False);
    }

    [Test]
    public void TestByteNullableDisableClass()
    {
        var obj = new ByteNullableDisableClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };

        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ByteNullableDisableClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ByteNullableDisableClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        var obj3 = ByteNullableDisableClass.FromJson("{}")!;
        Assert.That(obj3, Is.Not.Null);
        Assert.That(obj3.Present, Is.EqualTo(0));
        Assert.That(obj3.NullablePresent.HasValue, Is.False);
        Assert.That(obj3.NullableNull.HasValue, Is.False);
    }

    [Test]
    public void TestStringClass()
    {
        var obj = new StringClass()
        {
            Present = "1",
            NullablePresent = "2",
            NullableNull = null
        };

        var json = obj.ToJson();
        var expected = """{"Present":"1","NullablePresent":"2"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = StringClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = StringClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(StringClass.FromJson("{}"), Is.Null);
        Assert.That(StringClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestIntClass()
    {
        var obj = new IntClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = IntClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = IntClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(IntClass.FromJson("{}"), Is.Null);
        Assert.That(IntClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestIntEnumClass()
    {
        var obj = new IntEnumClass()
        {
            PresentNumber = IntEnum.One,
            PresentText = IntEnum.One,
            NullablePresentNumber = IntEnum.Two,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"PresentNumber":1,"PresentText":"One","NullablePresentNumber":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = IntEnumClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = IntEnumClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(IntEnumClass.FromJson("{}"), Is.Null);
        Assert.That(IntEnumClass.FromJsonUtf8("{}"u8), Is.Null);
    }


    [Test]
    public void TestUIntClass()
    {
        var obj = new UIntClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = UIntClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = UIntClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(UIntClass.FromJson("{}"), Is.Null);
        Assert.That(UIntClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestULongClass()
    {
        var obj = new ULongClass()
        {
            Present = 1UL,
            NullablePresent = 2UL,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ULongClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ULongClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(ULongClass.FromJson("{}"), Is.Null);
        Assert.That(ULongClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestBoolClass()
    {
        var obj = new BoolClass()
        {
            Present = true,
            NullablePresent = false,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":true,"NullablePresent":false}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = BoolClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = BoolClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(BoolClass.FromJson("{}"), Is.Null);
        Assert.That(BoolClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestCharClass()
    {
        var obj = new CharClass()
        {
            Present = 'a',
            NullablePresent = 'b',
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"a","NullablePresent":"b"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = CharClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = CharClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(CharClass.FromJson("{}"), Is.Null);
        Assert.That(CharClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestFloatClass()
    {
        var obj = new FloatClass()
        {
            Present = 1.1f,
            NullablePresent = 2.2f,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1.1,"NullablePresent":2.2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = FloatClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = FloatClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(FloatClass.FromJson("{}"), Is.Null);
        Assert.That(FloatClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestDoubleClass()
    {
        var obj = new DoubleClass()
        {
            Present = 1.1,
            NullablePresent = 2.2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1.1,"NullablePresent":2.2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DoubleClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DoubleClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(DoubleClass.FromJson("{}"), Is.Null);
        Assert.That(DoubleClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestDecimalClass()
    {
        var obj = new DecimalClass()
        {
            Present = 1.1m,
            NullablePresent = 2.2m,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1.1,"NullablePresent":2.2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DecimalClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DecimalClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(DecimalClass.FromJson("{}"), Is.Null);
        Assert.That(DecimalClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestDateTimeClass()
    {
        var obj = new DateTimeClass()
        {
            Present = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc),
            NullablePresent = new DateTime(2001, 1, 1, 12, 0, 0, DateTimeKind.Utc),
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"2000-01-01T12:00:00.0000000Z","NullablePresent":"2001-01-01T12:00:00.0000000Z"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DateTimeClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DateTimeClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(DateTimeClass.FromJson("{}"), Is.Null);
        Assert.That(DateTimeClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestByteClass()
    {
        var obj = new ByteClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ByteClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ByteClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(ByteClass.FromJson("{}"), Is.Null);
        Assert.That(ByteClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestSByteClass()
    {
        var obj = new SByteClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = SByteClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = SByteClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(SByteClass.FromJson("{}"), Is.Null);
        Assert.That(SByteClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestShortClass()
    {
        var obj = new ShortClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ShortClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ShortClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(ShortClass.FromJson("{}"), Is.Null);
        Assert.That(ShortClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestUShortClass()
    {
        var obj = new UShortClass()
        {
            Present = 1,
            NullablePresent = 2,
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":1,"NullablePresent":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = UShortClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = UShortClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(UShortClass.FromJson("{}"), Is.Null);
        Assert.That(UShortClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestDateTimeOffsetClass()
    {
        var obj = new DateTimeOffsetClass()
        {
            Present = new DateTimeOffset(2000, 1, 1, 12, 0, 0, TimeSpan.Zero),
            NullablePresent = new DateTimeOffset(2001, 1, 1, 12, 0, 0, TimeSpan.Zero),
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"2000-01-01T12:00:00.0000000+00:00","NullablePresent":"2001-01-01T12:00:00.0000000+00:00"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DateTimeOffsetClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DateTimeOffsetClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(DateTimeClass.FromJson("{}"), Is.Null);
        Assert.That(DateTimeClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestTimeSpanClass()
    {
        var obj = new TimeSpanClass()
        {
            Present = new TimeSpan(1, 2, 3),
            NullablePresent = new TimeSpan(4, 5, 6),
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"01:02:03","NullablePresent":"04:05:06"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = TimeSpanClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = TimeSpanClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(TimeSpanClass.FromJson("{}"), Is.Null);
        Assert.That(TimeSpanClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestGuidClass()
    {
        var obj = new GuidClass()
        {
            Present = Guid.Parse("d7f8a9a0-1234-5678-9abc-def012345678"),
            NullablePresent = Guid.Parse("d7f8a9a0-1234-5678-9abc-def012345679"),
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"d7f8a9a0-1234-5678-9abc-def012345678","NullablePresent":"d7f8a9a0-1234-5678-9abc-def012345679"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = GuidClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = GuidClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(GuidClass.FromJson("{}"), Is.Null);
        Assert.That(GuidClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestVersionClass()
    {
        var obj = new VersionClass()
        {
            Present = new Version(1, 2, 3),
            NullablePresent = new Version(4, 5, 6),
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"1.2.3","NullablePresent":"4.5.6"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = VersionClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = VersionClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(VersionClass.FromJson("{}"), Is.Null);
        Assert.That(VersionClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestUriClass()
    {
        var obj = new UriClass()
        {
            Present = new Uri("https://example.com/path?q=1"),
            NullablePresent = new Uri("http://sub.example.org"),
            NullableNull = null
        };
        var json = obj.ToJson();
        var expected = """{"Present":"https://example.com/path?q=1","NullablePresent":"http://sub.example.org"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = UriClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));

        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = UriClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(UriClass.FromJson("{}"), Is.Null);
        Assert.That(UriClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestByteEnumClass()
    {
        var obj = new ByteEnumClass()
        {
            Present = ByteEnum.One
        };
        var json = obj.ToJson();
        var expected = """{"Present":1}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ByteEnumClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ByteEnumClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(ByteEnumClass.FromJson("{}"), Is.Null);
        Assert.That(ByteEnumClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestEmptyClass()
    {
        var obj = new EmptyClass();
        var json = obj.ToJson();
        var expected = """{}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = EmptyClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = EmptyClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));
    }


    [Test]
    public void TestParentClass()
    {
        var obj = new ParentClass()
        {
            Present = new EmptyClass()
            {
                Value = 1
            },
            NullablePresent = new EmptyClass()
        };
        var json = obj.ToJson();
        var expected = """{"Present":{"Value":1},"NullablePresent":{}}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ParentClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ParentClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(ParentClass.FromJson("{}"), Is.Null);
        Assert.That(ParentClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestEnumerableIntClass()
    {
        var obj = new EnumerableIntClass()
        {
            EnumerablePresent = [1, 2],
            ArrayPresent = [3],
            ListPresent = [4],
            NullableEnumerablePresent = [5],
            NullableArrayPresent = [6],
            NullableListPresent = [7],
            NullableEnumerableNull = null,
            NullableArrayNull = null,
            NullableListNull = null,
        };
        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$EnumerablePresent":2,"EnumerablePresent":[1,2],"$ArrayPresent":1,"ArrayPresent":[3],"$ListPresent":1,"ListPresent":[4],"$NullableEnumerablePresent":1,"NullableEnumerablePresent":[5],"$NullableArrayPresent":1,"NullableArrayPresent":[6],"$NullableListPresent":1,"NullableListPresent":[7]}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = EnumerableIntClass.FromJson(json, useCountOptimization: true)!;
        var json2 = obj2.ToJson(useCountOptimization: true);
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = EnumerableIntClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(EnumerableIntClass.FromJson("{}"), Is.Null);
        Assert.That(EnumerableIntClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestEnumerableStringClass()
    {
        var obj = new EnumerableStringClass()
        {
            EnumerablePresent = ["1", "2"],
            ArrayPresent = ["3"],
            ListPresent = ["4"],
            NullableEnumerablePresent = ["5"],
            NullableArrayPresent = ["6"],
            NullableListPresent = ["7"],
            NullableEnumerableNull = null,
            NullableArrayNull = null,
            NullableListNull = null,
        };
        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$EnumerablePresent":2,"EnumerablePresent":["1","2"],"$ArrayPresent":1,"ArrayPresent":["3"],"$ListPresent":1,"ListPresent":["4"],"$NullableEnumerablePresent":1,"NullableEnumerablePresent":["5"],"$NullableArrayPresent":1,"NullableArrayPresent":["6"],"$NullableListPresent":1,"NullableListPresent":["7"]}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = EnumerableStringClass.FromJson(json, useCountOptimization: true)!;
        var json2 = obj2.ToJson(useCountOptimization: true);
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = EnumerableStringClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(EnumerableIntClass.FromJson("{}"), Is.Null);
        Assert.That(EnumerableIntClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestEnumerableParentClass()
    {
        var obj = new EnumerableParentClass()
        {
            EnumerablePresent = [new EmptyClass() { Value = 1 }, new EmptyClass() { Value = 2 }],
            ArrayPresent = [new EmptyClass()],
            ListPresent = [new EmptyClass()],
            NullableEnumerablePresent = [new EmptyClass()],
            NullableArrayPresent = [new EmptyClass()],
            NullableListPresent = [new EmptyClass()],
            NullableEnumerableNull = null,
            NullableArrayNull = null,
            NullableListNull = null,
        };
        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$EnumerablePresent":2,"EnumerablePresent":[{"Value":1},{"Value":2}],"$ArrayPresent":1,"ArrayPresent":[{}],"$ListPresent":1,"ListPresent":[{}],"$NullableEnumerablePresent":1,"NullableEnumerablePresent":[{}],"$NullableArrayPresent":1,"NullableArrayPresent":[{}],"$NullableListPresent":1,"NullableListPresent":[{}]}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = EnumerableParentClass.FromJson(json, useCountOptimization: true)!;
        var json2 = obj2.ToJson(useCountOptimization: true);
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = EnumerableParentClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(EnumerableParentClass.FromJson("{}"), Is.Null);
        Assert.That(EnumerableParentClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestNestedEnumerableClass()
    {
        var obj = new NestedEnumerableClass()
        {
            EnumerablePresent = [[new EmptyClass() { Value = 1 }, new EmptyClass()], [new EmptyClass(), new EmptyClass() { Value = 2 }]],
        };
        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$EnumerablePresent":2,"EnumerablePresent":[[{"Value":1},{}],[{},{"Value":2}]]}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = NestedEnumerableClass.FromJson(json, useCountOptimization: true)!;
        var json2 = obj2.ToJson(useCountOptimization: true);
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = NestedEnumerableClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(NestedEnumerableClass.FromJson("{}"), Is.Null);
        Assert.That(NestedEnumerableClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestDictionaryClass()
    {
        var obj = new DictionaryClass()
        {
            PresentIntInt = new Dictionary<int, int>() { { 1, 2 }, { 3, 4 } },
            PresentIntString = new Dictionary<int, string>() { { 5, "6" } },
            PresentStringInt = new Dictionary<string, int>() { { "7", 8 } },
            PresentIntEnumerableInt = new Dictionary<int, ICollection<int>>() { { 9, [10] } },
            PresentDictionaryIntEmptyClasses = new Dictionary<int, EmptyClass>() { { 11, new EmptyClass() { Value = 12 } } },
            NullableDictionaryIntIntNull = null
        };

        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$PresentIntInt":2,"PresentIntInt":{"1":2,"3":4},"$PresentIntString":1,"PresentIntString":{"5":"6"},"$PresentStringInt":1,"PresentStringInt":{"7":8},"$PresentIntEnumerableInt":1,"PresentIntEnumerableInt":{"9":[10]},"$PresentDictionaryIntEmptyClasses":1,"PresentDictionaryIntEmptyClasses":{"11":{"Value":12}}}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DictionaryClass.FromJson(json, useCountOptimization: true)!;
        var json2 = obj2.ToJson(useCountOptimization: true);
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DictionaryClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(DictionaryClass.FromJson("{}"), Is.Null);
        Assert.That(DictionaryClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestNestedDictionaryClass()
    {
        var obj = new NestedDictionaryClass()
        {
            Present = new Dictionary<int, IDictionary<int, EmptyClass>>() { { 1, new Dictionary<int, EmptyClass>() { { 2, new EmptyClass() { Value = 3 } }, { 4, new EmptyClass() } } } },
        };
        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$Present":1,"Present":{"1":{"2":{"Value":3},"4":{}}}}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = NestedDictionaryClass.FromJson(json, useCountOptimization: true)!;
        var json2 = obj2.ToJson(useCountOptimization: true);
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = NestedDictionaryClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8(useCountOptimization: true);
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(NestedDictionaryClass.FromJson("{}"), Is.Null);
        Assert.That(NestedDictionaryClass.FromJsonUtf8("{}"u8), Is.Null);
    }


    [Test]
    public void TestParentRecordClass()
    {
        var obj = new ParentRecordClass(new EmptyClass() { Value = 1 });
        var json = obj.ToJson();
        var expected = """{"Child":{"Value":1}}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ParentRecordClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = ParentRecordClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(ParentRecordClass.FromJson("{}"), Is.Null);
        Assert.That(ParentRecordClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestFallbackEnumClass()
    {
        var obj = new FallbackEnumClass()
        {
            Value = FallbackEnum.One,
            NullableValue = FallbackEnum.Two
        };
        var json = obj.ToJson();
        var expected = """{"Value":1,"NullableValue":2}""";
        Assert.That(json, Is.EqualTo(expected));

        var obj2 = FallbackEnumClass.FromJson(json)!;
        Assert.That(obj2.Value, Is.EqualTo(FallbackEnum.One));
        Assert.That(obj2.NullableValue, Is.EqualTo(FallbackEnum.Two));

        // Test fallback for invalid number
        // 99 is not defined in FallbackEnum
        var jsonInvalidNumber = """{"Value":99,"NullableValue":99}""";
        var obj3 = FallbackEnumClass.FromJson(jsonInvalidNumber)!;
        Assert.That(obj3.Value, Is.EqualTo(FallbackEnum.Unknown));
        Assert.That(obj3.NullableValue, Is.EqualTo(FallbackEnum.Unknown));

        // Test fallback for invalid type (string instead of int)
        var jsonInvalidType = """{"Value":"NotANumber","NullableValue":"NotANumber"}""";
        var obj4 = FallbackEnumClass.FromJson(jsonInvalidType)!;
        Assert.That(obj4.Value, Is.EqualTo(FallbackEnum.Unknown));
        Assert.That(obj4.NullableValue, Is.EqualTo(FallbackEnum.Unknown));
    }

    [Test]
    public void TestParentRecordStruct()
    {
        var obj = new ParentRecordStruct(new EmptyClass() { Value = 1 });
        var json = obj.ToJson();
        var expected = """{"Child":{"Value":1}}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = ParentRecordStruct.FromJson(json)!.Value;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));

        Assert.That(ParentRecordStruct.FromJson("{}"), Is.Null);
        Assert.That(ParentRecordStruct.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestExtraPropertiesAndSpecialCharacters()
    {
        var json = """{"Present":"1","NullablePresent":"2","Extra":{},"Special Characters":"\n \"\r\t \u0041 \u0000 { {\"","Potato":["hello","Hi","Banana"],"Apple":[1,"2",33333333," "],"Empty_Values":{"null_val":null,"empty_str":"","empty_arr":[],"empty_obj":{}},"Numbers_Stress":{"large_int":9223372036854775807,"negative":-123.456,"scientific":1.23e+10,"small_decimal":0.0000000000001,"zero":0},"Nesting_Depth":[[[[["Deep"]]]]],"Booleans":{"t":true,"f":false},"Unicode_and_Emojis":"🚀 🍟 中文 日本語","Whitespace_Chaos":"trailing space check","Trailing_Comma_Test":"Some parsers fail if the last item has a comma","Dictionary":{"SpecialChars":"{\n  \"key\": \"value\"\n}"}}""";

        var obj = StringClass.FromJson(json)!;
        var result = obj.ToJson();
        var expected = """{"Present":"1","NullablePresent":"2"}""";
        Assert.That(result, Is.EqualTo(expected));
    }
    [Test]
    public void TestStrictClass()
    {
        var jsonFull = """{"Required":"needed","Optional":"maybe"}""";
        var objFull = StrictClass.FromJson(jsonFull);
        Assert.That(objFull, Is.Not.Null);
        Assert.That(objFull!.Required, Is.EqualTo("needed"));
        Assert.That(objFull!.Optional, Is.EqualTo("maybe"));

        var jsonMissingOptional = """{"Required":"needed"}""";
        var objMissingOptional = StrictClass.FromJson(jsonMissingOptional);
        Assert.That(objMissingOptional, Is.Not.Null);
        Assert.That(objMissingOptional!.Required, Is.EqualTo("needed"));
        Assert.That(objMissingOptional!.Optional, Is.Null);

        var jsonMissingRequired = """{"Optional":"maybe"}""";
        var objMissingRequired = StrictClass.FromJson(jsonMissingRequired);
        Assert.That(objMissingRequired, Is.Null, "Should return null when required property is missing in nullable context");
    }

    [Test]
    public void TestStrictRecordReference()
    {
        var jsonFull = """{"Required":"needed","Optional":"maybe"}""";
        var objFull = StrictRecordReference.FromJson(jsonFull);
        Assert.That(objFull, Is.Not.Null);
        Assert.That(objFull!.Required, Is.EqualTo("needed"));
        Assert.That(objFull!.Optional, Is.EqualTo("maybe"));

        var jsonMissingRequired = """{"Optional":"maybe"}""";
        var objMissingRequired = StrictRecordReference.FromJson(jsonMissingRequired);
        Assert.That(objMissingRequired, Is.Null, "Should return null when required constructor parameter is missing");
    }

    [Test]
    public void TestStrictRecordValue()
    {
        var jsonFull = """{"Required":1,"Optional":2}""";
        var objFull = StrictRecordValue.FromJson(jsonFull);
        Assert.That(objFull, Is.Not.Null);
        Assert.That(objFull!.Required, Is.EqualTo(1));
        Assert.That(objFull!.Optional, Is.EqualTo(2));

        var jsonMissingRequired = """{}""";
        var objMissingRequired = StrictRecordValue.FromJson(jsonMissingRequired);
        Assert.That(objMissingRequired, Is.Null, "Should return null when required constructor parameter is missing");
    }

    [Test]
    public void TestCustomCollections()
    {
        var obj = new CustomCollectionClass()
        {
            CustomDict = new CustomDictionary<string, int>() { { "a", 1 }, { "b", 2 } },
            CustomColl = new CustomCollection<int>() { 3, 4 }
        };

        var json = obj.ToJson(useCountOptimization: true);
        var expected = """{"$CustomDict":2,"CustomDict":{"a":1,"b":2},"$CustomColl":2,"CustomColl":[3,4]}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize(useCountOptimization: true);
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = CustomCollectionClass.FromJson(json, useCountOptimization: true)!;
        Assert.That(obj2.CustomDict["a"], Is.EqualTo(1));
        Assert.That(obj2.CustomDict["b"], Is.EqualTo(2));
        Assert.That(obj2.CustomColl, Is.EquivalentTo(new int[] { 3, 4 }));

        var utf8Json = obj.ToJsonUtf8(useCountOptimization: true);
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8(useCountOptimization: true);
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = CustomCollectionClass.FromJsonUtf8(utf8Json, useCountOptimization: true)!;
        Assert.That(utf8Obj.CustomDict["a"], Is.EqualTo(1));
        Assert.That(utf8Obj.CustomDict["b"], Is.EqualTo(2));
        Assert.That(utf8Obj.CustomColl, Is.EquivalentTo(new int[] { 3, 4 }));
    }

    [Test]
    public void IncorrectJson()
    {
        void AssertInvalid<T>(System.Func<T> parseFunc)
        {
            var result = parseFunc();
            Assert.That(result, Is.Null, "Expected null for malformed JSON.");
        }

        AssertInvalid(() => IntClass.FromJson(""));
        AssertInvalid(() => IntClass.FromJson("{"));
        AssertInvalid(() => IntClass.FromJson("}"));
        AssertInvalid(() => IntClass.FromJson("""{"Present":1"""));
        AssertInvalid(() => IntClass.FromJson("""{"Present":1,"NullablePresent":true}"""));
        AssertInvalid(() => StringClass.FromJson("""{"Present":"val","""));
    }

    [Test]
    public void TestFieldClass()
    {
        var obj = new FieldClass()
        {
            Present = "1",
            NullablePresent = "2",
            NullableNull = null
        };

        var json = obj.ToJson();
        var expected = """{"Present":"1","NullablePresent":"2"}""";
        Assert.That(json, Is.EqualTo(expected));

        var obj2 = FieldClass.FromJson(json)!;
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));
        
        Assert.That(obj2.IgnoredReadonlyField, Is.EqualTo(42));
        
        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Obj = FieldClass.FromJsonUtf8(utf8Json)!;
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));

        Assert.That(FieldClass.FromJson("{}"), Is.Null);
        Assert.That(FieldClass.FromJsonUtf8("{}"u8), Is.Null);
    }

    [Test]
    public void TestCtorFieldClass()
    {
        var obj = new CtorFieldClass("Pere", "Developer");

        var json = obj.ToJson();
        var expected = """{"Name":"Pere","Role":"Developer"}""";
        Assert.That(json, Is.EqualTo(expected));

        var obj2 = CtorFieldClass.FromJson(json)!;
        Assert.That(obj2.Name, Is.EqualTo("Pere"));
        Assert.That(obj2.Role, Is.EqualTo("Developer"));
        
        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));

        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Obj = CtorFieldClass.FromJsonUtf8(utf8Json)!;
        Assert.That(utf8Obj.Name, Is.EqualTo("Pere"));
        Assert.That(utf8Obj.Role, Is.EqualTo("Developer"));
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));
    }

    [Test]
    public void TestDecoratedFieldClass()
    {
        var obj = new DecoratedFieldClass()
        {
            PlainField = "value",
            IgnoredField = "ignored"
        };

        var json = obj.ToJson();
        var expected = """{"custom_name":"value"}""";
        Assert.That(json, Is.EqualTo(expected));

        var size = obj.CalculateJsonSize();
        Assert.That(size, Is.EqualTo(expected.Length));

        var obj2 = DecoratedFieldClass.FromJson(json)!;
        Assert.That(obj2.PlainField, Is.EqualTo("value"));
        Assert.That(obj2.IgnoredField, Is.Null);

        var json2 = obj2.ToJson();
        Assert.That(json, Is.EqualTo(json2));

        var utf8Json = obj.ToJsonUtf8();
        var utf8Expected = System.Text.Encoding.UTF8.GetBytes(expected);
        Assert.That(utf8Json, Is.EqualTo(utf8Expected));

        var utf8Size = obj.CalculateJsonSizeUtf8();
        Assert.That(utf8Size, Is.EqualTo(utf8Expected.Length));

        var utf8Obj = DecoratedFieldClass.FromJsonUtf8(utf8Json)!;
        Assert.That(utf8Obj.PlainField, Is.EqualTo("value"));
        Assert.That(utf8Obj.IgnoredField, Is.Null);
        var utf8Json2 = utf8Obj.ToJsonUtf8();
        Assert.That(utf8Json, Is.EqualTo(utf8Json2));
    }

    [Test]
    public void TestBoolAndCharDictionaryRoundTrip()
    {
        var model = new BoolCharDictModel
        {
            BoolDict = new Dictionary<bool, string>
            {
                { true, "yes" },
                { false, "no" }
            },
            CharDict = new Dictionary<char, int>
            {
                { 'a', 1 },
                { '"', 2 },
                { '\\', 3 },
                { '\n', 4 },
                { 'é', 5 }
            }
        };

        // UTF-16
        var json = model.ToJson();
        Assert.That(model.CalculateJsonSize(), Is.EqualTo(json.Length));
        Assert.That(json, Does.Contain("""{"true":"yes","false":"no"}"""));
        var rt = BoolCharDictModel.FromJson(json)!;
        Assert.That(rt.BoolDict, Is.EqualTo(model.BoolDict));
        Assert.That(rt.CharDict, Is.EqualTo(model.CharDict));

        // UTF-8
        var utf8 = model.ToJsonUtf8();
        Assert.That(model.CalculateJsonSizeUtf8(), Is.EqualTo(utf8.Length));
        var rtUtf8 = BoolCharDictModel.FromJsonUtf8(utf8)!;
        Assert.That(rtUtf8.BoolDict, Is.EqualTo(model.BoolDict));
        Assert.That(rtUtf8.CharDict, Is.EqualTo(model.CharDict));
    }

    [Test]
    public void TestMultiByteLengthSwitchedEnumRoundTrip()
    {
        var model = new MultiByteEnumModel
        {
            Value = MultiByteTextEnum.Café,
            Counts = new Dictionary<MultiByteTextEnum, int>
            {
                { MultiByteTextEnum.Red, 1 },
                { MultiByteTextEnum.Blue, 2 },
                { MultiByteTextEnum.Gray, 3 },
                { MultiByteTextEnum.Green, 4 },
                { MultiByteTextEnum.Café, 5 }
            }
        };

        // UTF-16
        var json = model.ToJson();
        Assert.That(model.CalculateJsonSize(), Is.EqualTo(json.Length));
        var rt = MultiByteEnumModel.FromJson(json)!;
        Assert.That(rt.Value, Is.EqualTo(MultiByteTextEnum.Café));
        Assert.That(rt.Counts, Is.EqualTo(model.Counts));

        // Escaped string enum fallback (UTF-16 & UTF-8)
        var escapedJson = """{"Value":"Caf\u00e9"}""";
        Assert.That(MultiByteEnumModel.FromJson(escapedJson)!.Value, Is.EqualTo(MultiByteTextEnum.Café));
        Assert.That(MultiByteEnumModel.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(escapedJson))!.Value, Is.EqualTo(MultiByteTextEnum.Café));

        // UTF-8
        var utf8 = model.ToJsonUtf8();
        Assert.That(model.CalculateJsonSizeUtf8(), Is.EqualTo(utf8.Length));
        var rtUtf8 = MultiByteEnumModel.FromJsonUtf8(utf8)!;
        Assert.That(rtUtf8.Value, Is.EqualTo(MultiByteTextEnum.Café));
        Assert.That(rtUtf8.Counts, Is.EqualTo(model.Counts));
    }

    [Test]
    public void TestNullablePropertyGettersCalledOncePerPass()
    {
        var model = new GetterCountingModel
        {
            Text = "hello",
            Number = 42,
            Items = new List<int> { 1, 2, 3 },
            Array = new[] { 4, 5 },
            Map = new Dictionary<string, int> { { "k", 9 } }
        };

        model.ResetCounts();
        _ = model.CalculateJsonSize(useCountOptimization: true);
        Assert.That(model.TextGets, Is.EqualTo(1));
        Assert.That(model.NumberGets, Is.EqualTo(1));
        Assert.That(model.ItemsGets, Is.EqualTo(1));
        Assert.That(model.ArrayGets, Is.EqualTo(1));
        Assert.That(model.MapGets, Is.EqualTo(1));

        model.ResetCounts();
        _ = model.ToJson(useCountOptimization: true);
        // 1 call in CalculateJsonSize + 1 call in WriteJsonContent = 2 total
        Assert.That(model.TextGets, Is.EqualTo(2));
        Assert.That(model.NumberGets, Is.EqualTo(2));
        Assert.That(model.ItemsGets, Is.EqualTo(2));
        Assert.That(model.ArrayGets, Is.EqualTo(2));
        Assert.That(model.MapGets, Is.EqualTo(2));

        model.ResetCounts();
        _ = model.ToJsonUtf8(useCountOptimization: true);
        Assert.That(model.TextGets, Is.EqualTo(2));
        Assert.That(model.NumberGets, Is.EqualTo(2));
        Assert.That(model.ItemsGets, Is.EqualTo(2));
        Assert.That(model.ArrayGets, Is.EqualTo(2));
        Assert.That(model.MapGets, Is.EqualTo(2));
    }
}

[GenJson]
public partial class BoolCharDictModel
{
    public Dictionary<bool, string>? BoolDict { get; set; }
    public Dictionary<char, int>? CharDict { get; set; }
}

[GenJsonEnumAsText]
public enum MultiByteTextEnum
{
    Red,
    Blue,
    Gray,
    Green,
    Café
}

[GenJson]
public partial class MultiByteEnumModel
{
    public MultiByteTextEnum Value { get; set; }
    public Dictionary<MultiByteTextEnum, int>? Counts { get; set; }
}

[GenJson]
public partial class GetterCountingModel
{
    private string? _text;
    private int? _number;
    private List<int>? _items;
    private int[]? _array;
    private Dictionary<string, int>? _map;

    [GenJsonIgnore] public int TextGets { get; set; }
    [GenJsonIgnore] public int NumberGets { get; set; }
    [GenJsonIgnore] public int ItemsGets { get; set; }
    [GenJsonIgnore] public int ArrayGets { get; set; }
    [GenJsonIgnore] public int MapGets { get; set; }

    public string? Text { get { TextGets++; return _text; } set { _text = value; } }
    public int? Number { get { NumberGets++; return _number; } set { _number = value; } }
    public List<int>? Items { get { ItemsGets++; return _items; } set { _items = value; } }
    public int[]? Array { get { ArrayGets++; return _array; } set { _array = value; } }
    public Dictionary<string, int>? Map { get { MapGets++; return _map; } set { _map = value; } }

    public void ResetCounts()
    {
        TextGets = 0;
        NumberGets = 0;
        ItemsGets = 0;
        ArrayGets = 0;
        MapGets = 0;
    }
}


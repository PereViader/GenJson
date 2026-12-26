using System;
using System.Text.Json;
using NUnit.Framework;
using GenJson;
using GenJson.SystemTextJson;

[assembly: GenJsonConverter(typeof(GenJson.SystemTextJson.Tests.StjExternalStructConverter))]


namespace GenJson.SystemTextJson.Tests
{
    // Test Models
    
    [GenJson]
    public partial class SimpleTestModel
    {
        public string Name { get; set; } = "";
        
        [GenJsonPropertyName("custom_age")]
        public int Age { get; set; }
        
        [GenJsonIgnore]
        public string IgnoredField { get; set; } = "should not exist";
    }

    [GenJsonEnumAsText]
    public enum TextEnum
    {
        First,
        Second
    }

    public enum NumberEnum
    {
        Value1 = 10,
        Value2 = 20
    }

    [GenJson]
    public partial class EnumTestModel
    {
        public TextEnum TextVal { get; set; }
        public NumberEnum NumberVal { get; set; }
        
        [GenJsonEnumAsText]
        public NumberEnum NumberValAsText { get; set; }
        
        [GenJsonEnumAsNumber]
        public TextEnum TextValAsNumber { get; set; }
    }

    [GenJson]
    [GenJsonPolymorphic("$type_test")]
    [GenJsonDerivedType(typeof(DerivedDog), "dog")]
    [GenJsonDerivedType(typeof(DerivedCat), "cat")]
    public abstract partial class BaseAnimal
    {
        public string Name { get; set; } = "";
    }

    [GenJson]
    public partial class DerivedDog : BaseAnimal
    {
        public string Breed { get; set; } = "";
    }

    [GenJson]
    public partial class DerivedCat : BaseAnimal
    {
        public bool Lazy { get; set; }
    }

    public static class TestCustomIntConverter
    {
        public static int GetSize(int value) => value.ToString().Length + 4;
        public static void WriteJson(Span<char> span, ref int index, int value)
        {
            span[index++] = '"';
            span[index++] = 'C';
            value.TryFormat(span.Slice(index), out var written);
            index += written;
            span[index++] = 'C';
            span[index++] = '"';
        }
        public static int? FromJson(ReadOnlySpan<char> span, ref int index)
        {
            if (span[index] != '"') return null;
            index++;
            if (span[index] != 'C') return null;
            index++;
            int start = index;
            while (char.IsDigit(span[index])) index++;
            if (!int.TryParse(span.Slice(start, index - start), out int val)) return null;
            if (span[index] != 'C') return null;
            index++;
            if (span[index] != '"') return null;
            index++;
            return val;
        }

        public static int GetSizeUtf8(int value) => GetSize(value);
        public static void WriteJsonUtf8(Span<byte> span, ref int index, int value)
        {
            span[index++] = (byte)'"';
            span[index++] = (byte)'C';
            System.Buffers.Text.Utf8Formatter.TryFormat(value, span.Slice(index), out var written);
            index += written;
            span[index++] = (byte)'C';
            span[index++] = (byte)'"';
        }
        public static int? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index)
        {
            if (span[index] != (byte)'"') return null;
            index++;
            if (span[index] != (byte)'C') return null;
            index++;
            int start = index;
            while (span[index] >= (byte)'0' && span[index] <= (byte)'9') index++;
            if (!System.Buffers.Text.Utf8Parser.TryParse(span.Slice(start, index - start), out int val, out var _)) return null;
            if (span[index] != (byte)'C') return null;
            index++;
            if (span[index] != (byte)'"') return null;
            index++;
            return val;
        }
    }

    [GenJson]
    public partial class CustomConverterModel
    {
        [GenJsonConverter(typeof(TestCustomIntConverter))]
        public int ConvertedValue { get; set; }
    }

    public struct StjExternalStruct
    {
        public int Value { get; set; }
    }

    [GenJsonConverter(typeof(StjExternalStruct))]
    public static class StjExternalStructConverter
    {
        public static int GetSize(StjExternalStruct value) => 5;
        public static void WriteJson(Span<char> span, ref int index, StjExternalStruct value)
        {
            span[index++] = '"';
            span[index++] = 'S';
            span[index++] = (char)('0' + value.Value);
            span[index++] = 'S';
            span[index++] = '"';
        }
        public static StjExternalStruct? FromJson(ReadOnlySpan<char> span, ref int index)
        {
            if (span[index] != '"' || span[index + 1] != 'S') return null;
            index += 2;
            int val = span[index++] - '0';
            if (span[index] != 'S' || span[index + 1] != '"') return null;
            index += 2;
            return new StjExternalStruct { Value = val };
        }

        public static int GetSizeUtf8(StjExternalStruct value) => 5;
        public static void WriteJsonUtf8(Span<byte> span, ref int index, StjExternalStruct value)
        {
            span[index++] = (byte)'"';
            span[index++] = (byte)'S';
            span[index++] = (byte)('0' + value.Value);
            span[index++] = (byte)'S';
            span[index++] = (byte)'"';
        }
        public static StjExternalStruct? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index)
        {
            if (span[index] != (byte)'"' || span[index + 1] != (byte)'S') return null;
            index += 2;
            int val = span[index++] - '0';
            if (span[index] != (byte)'S' || span[index + 1] != (byte)'"') return null;
            index += 2;
            return new StjExternalStruct { Value = val };
        }
    }

    [GenJson]
    public partial class StjAssemblyConverterModel
    {
        public StjExternalStruct Val { get; set; }
    }

    [GenJson]
    public partial class NullTestModel
    {
        public string? NullableString { get; set; }
        public string RegularString { get; set; } = "hello";
    }

    [GenJson]
    public partial class FloatTestModel
    {
        public double DoubleNaN { get; set; }
        public double DoubleInfinity { get; set; }
    }

    [GenJson]
    public partial class StjIndividualPrivateModel
    {
        [GenJsonIncludePrivateMember]
        private string _privateField = "default_f";

        [GenJsonIncludePrivateMember]
        private int PrivateProp { get; set; } = 10;

        private string _ignoredField = "ignored";

        public void SetPrivateField(string val) => _privateField = val;
        public string GetPrivateField() => _privateField;
        public void SetPrivateProp(int val) => PrivateProp = val;
        public int GetPrivateProp() => PrivateProp;
        public string GetIgnoredField() => _ignoredField;
    }

    [GenJson]
    [GenJsonIncludePrivateMember]
    public partial class StjAllPrivateModel
    {
        private string _f1 = "f1";
        private int _f2 = 20;

        public void SetF1(string val) => _f1 = val;
        public string GetF1() => _f1;
        public void SetF2(int val) => _f2 = val;
        public int GetF2() => _f2;
    }

    [GenJson]
    [GenJsonIncludePrivateMember]
    public partial class StjPrivateReadonlyModel
    {
        private readonly int _readonlyField;

        public StjPrivateReadonlyModel(int _readonlyField)
        {
            this._readonlyField = _readonlyField;
        }

        public int GetReadonlyField() => _readonlyField;
    }

    [GenJson]
    public partial class StjPublicFieldModel
    {
        public string PublicField = "default_pub";
    }

    [GenJson(NamingPolicy = GenJsonNamingPolicy.CamelCase)]
    public partial class StjNamingPolicyModel
    {
        public string FirstName { get; set; } = "";
        
        [GenJsonPropertyName("custom_last_name")]
        public string LastName { get; set; } = "";
    }

    [TestFixture]
    public class BridgeTests
    {
        private readonly JsonSerializerOptions _options = GenJsonStjOptions.CreateOptions();

        [Test]
        public void TestSimplePropertiesAndIgnore()
        {
            var model = new SimpleTestModel
            {
                Name = "Alice",
                Age = 30,
                IgnoredField = "ignored"
            };

            // Serialize with STJ
            string json = JsonSerializer.Serialize(model, _options);

            // Verify json formatting exactly
            Assert.That(json, Is.EqualTo("{\"Name\":\"Alice\",\"custom_age\":30}"));
            
            // Deserialize with GenJson
            var deserialized = SimpleTestModel.FromJson(json)!;
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized.Name, Is.EqualTo("Alice"));
            Assert.That(deserialized.Age, Is.EqualTo(30));
            Assert.That(deserialized.IgnoredField, Is.EqualTo("should not exist")); // default value
        }

        [Test]
        public void TestEnumSerialization()
        {
            var model = new EnumTestModel
            {
                TextVal = TextEnum.Second,
                NumberVal = NumberEnum.Value2,
                NumberValAsText = NumberEnum.Value1,
                TextValAsNumber = TextEnum.First
            };

            string json = JsonSerializer.Serialize(model, _options);

            // Verify json formatting exactly
            Assert.That(json, Is.EqualTo("{\"TextVal\":\"Second\",\"NumberVal\":20,\"NumberValAsText\":\"Value1\",\"TextValAsNumber\":0}"));

            // Deserialize with GenJson
            var deserialized = EnumTestModel.FromJson(json)!;
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized.TextVal, Is.EqualTo(TextEnum.Second));
            Assert.That(deserialized.NumberVal, Is.EqualTo(NumberEnum.Value2));
            Assert.That(deserialized.NumberValAsText, Is.EqualTo(NumberEnum.Value1));
            Assert.That(deserialized.TextValAsNumber, Is.EqualTo(TextEnum.First));
        }

        [Test]
        public void TestPolymorphicSerialization()
        {
            BaseAnimal dog = new DerivedDog { Name = "Fido", Breed = "Labrador" };
            BaseAnimal cat = new DerivedCat { Name = "Whiskers", Lazy = true };

            string dogJson = JsonSerializer.Serialize(dog, _options);
            string catJson = JsonSerializer.Serialize(cat, _options);

            // Verify json formatting exactly (derived class properties are serialized first, then base class properties)
            Assert.That(dogJson, Is.EqualTo("{\"$type_test\":\"dog\",\"Breed\":\"Labrador\",\"Name\":\"Fido\"}"));
            Assert.That(catJson, Is.EqualTo("{\"$type_test\":\"cat\",\"Lazy\":true,\"Name\":\"Whiskers\"}"));

            // Deserialize with GenJson
            var deserializedDog = BaseAnimal.FromJson(dogJson);
            var deserializedCat = BaseAnimal.FromJson(catJson);

            Assert.That(deserializedDog, Is.InstanceOf<DerivedDog>());
            Assert.That(((DerivedDog)deserializedDog!).Breed, Is.EqualTo("Labrador"));
            Assert.That(deserializedDog.Name, Is.EqualTo("Fido"));

            Assert.That(deserializedCat, Is.InstanceOf<DerivedCat>());
            Assert.That(((DerivedCat)deserializedCat!).Lazy, Is.True);
            Assert.That(deserializedCat.Name, Is.EqualTo("Whiskers"));
        }

        [Test]
        public void TestCustomConverterBridging()
        {
            var model = new CustomConverterModel { ConvertedValue = 99 };

            string json = JsonSerializer.Serialize(model, _options);

            // Verify Custom converter output exactly
            Assert.That(json, Is.EqualTo("{\"ConvertedValue\":\"C99C\"}"));

            // Deserialize with GenJson
            var deserialized = CustomConverterModel.FromJson(json)!;
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized.ConvertedValue, Is.EqualTo(99));
        }

        [Test]
        public void TestCustomConverterBridgingFailure()
        {
            // Invalid custom converter format (missing C prefix/suffix)
            var invalidJson = "{\"ConvertedValue\":\"99\"}";

            // Deserialize using System.Text.Json with GenJson bridge options
            var deserialized = JsonSerializer.Deserialize<CustomConverterModel>(invalidJson, _options)!;
            Assert.That(deserialized, Is.Not.Null);
            // Since ConvertedValue is a non-nullable value type (int), the converter returns null on failure,
            // which the bridge unboxes/maps to default(int) (0)
            Assert.That(deserialized.ConvertedValue, Is.EqualTo(0));
        }

        [Test]
        public void TestAssemblyConverterBridging()
        {
            var model = new StjAssemblyConverterModel { Val = new StjExternalStruct { Value = 5 } };

            string json = JsonSerializer.Serialize(model, _options);

            // Verify Custom converter output exactly
            Assert.That(json, Is.EqualTo("{\"Val\":\"S5S\"}"));

            // Deserialize with GenJson
            var deserialized = StjAssemblyConverterModel.FromJson(json)!;
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized.Val.Value, Is.EqualTo(5));
        }

        [Test]
        public void TestNullPropertyOmission()
        {
            var model = new NullTestModel
            {
                NullableString = null,
                RegularString = "hello"
            };

            string json = JsonSerializer.Serialize(model, _options);

            // Verify null property is completely omitted exactly
            Assert.That(json, Is.EqualTo("{\"RegularString\":\"hello\"}"));

            // Deserialize with GenJson
            var deserialized = NullTestModel.FromJson(json)!;
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized.NullableString, Is.Null);
            Assert.That(deserialized.RegularString, Is.EqualTo("hello"));
        }

        [Test]
        public void TestSpecialFloats()
        {
            var model = new FloatTestModel
            {
                DoubleNaN = double.NaN,
                DoubleInfinity = double.PositiveInfinity
            };

            string json = JsonSerializer.Serialize(model, _options);

            // Verify they are written as strings exactly
            Assert.That(json, Is.EqualTo("{\"DoubleNaN\":\"NaN\",\"DoubleInfinity\":\"Infinity\"}"));

            // Deserialize with GenJson
            var deserialized = FloatTestModel.FromJson(json)!;
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized.DoubleNaN, Is.NaN);
            Assert.That(deserialized.DoubleInfinity, Is.EqualTo(double.PositiveInfinity));
        }

        [Test]
        public void TestStjIndividualPrivateMembers()
        {
            var model = new StjIndividualPrivateModel();
            model.SetPrivateField("hello");
            model.SetPrivateProp(42);

            string json = JsonSerializer.Serialize(model, _options);
            Assert.That(json, Is.EqualTo("{\"PrivateProp\":42,\"_privateField\":\"hello\"}"));

            var deserialized = JsonSerializer.Deserialize<StjIndividualPrivateModel>(json, _options)!;
            Assert.That(deserialized.GetPrivateField(), Is.EqualTo("hello"));
            Assert.That(deserialized.GetPrivateProp(), Is.EqualTo(42));
            Assert.That(deserialized.GetIgnoredField(), Is.EqualTo("ignored"));
        }

        [Test]
        public void TestStjAllPrivateMembers()
        {
            var model = new StjAllPrivateModel();
            model.SetF1("test");
            model.SetF2(100);

            string json = JsonSerializer.Serialize(model, _options);
            Assert.That(json, Is.EqualTo("{\"_f1\":\"test\",\"_f2\":100}"));

            var deserialized = JsonSerializer.Deserialize<StjAllPrivateModel>(json, _options)!;
            Assert.That(deserialized.GetF1(), Is.EqualTo("test"));
            Assert.That(deserialized.GetF2(), Is.EqualTo(100));
        }

        [Test]
        public void TestStjPrivateReadonlyMembers()
        {
            var model = new StjPrivateReadonlyModel(500);

            string json = JsonSerializer.Serialize(model, _options);
            Assert.That(json, Is.EqualTo("{\"_readonlyField\":500}"));

            var deserialized = JsonSerializer.Deserialize<StjPrivateReadonlyModel>(json, _options)!;
            Assert.That(deserialized.GetReadonlyField(), Is.EqualTo(500));
        }

        [Test]
        public void TestStjPublicFields()
        {
            var model = new StjPublicFieldModel { PublicField = "hello" };

            string json = JsonSerializer.Serialize(model, _options);
            Assert.That(json, Is.EqualTo("{\"PublicField\":\"hello\"}"));

            var deserialized = JsonSerializer.Deserialize<StjPublicFieldModel>(json, _options)!;
            Assert.That(deserialized.PublicField, Is.EqualTo("hello"));
        }

        [Test]
        public void TestNamingPolicyBridging()
        {
            var model = new StjNamingPolicyModel { FirstName = "Bob", LastName = "Smith" };
            string json = JsonSerializer.Serialize(model, _options);
            Assert.That(json, Is.EqualTo("{\"firstName\":\"Bob\",\"custom_last_name\":\"Smith\"}"));

            var deserialized = JsonSerializer.Deserialize<StjNamingPolicyModel>(json, _options)!;
            Assert.That(deserialized.FirstName, Is.EqualTo("Bob"));
            Assert.That(deserialized.LastName, Is.EqualTo("Smith"));
        }

        [Test]
        public void TestSharedEnumConverterInstanceReused()
        {
            var typeInfo = _options.GetTypeInfo(typeof(EnumTestModel));
            var textValProp = typeInfo.Properties[0];
            var numberAsTextProp = typeInfo.Properties[2];

            Assert.That(textValProp.CustomConverter, Is.Not.Null);
            Assert.That(numberAsTextProp.CustomConverter, Is.Not.Null);
            Assert.That(ReferenceEquals(textValProp.CustomConverter, numberAsTextProp.CustomConverter), Is.True);
        }

        [Test]
        public void TestValueTypeBridgeTokenKinds()
        {
            // Number token (zero-alloc ValueSpan fast path)
            var numJson = """{"Num":42}""";
            var numModel = JsonSerializer.Deserialize<StjTokenKindModel>(numJson, _options)!;
            Assert.That(numModel.Num.Value, Is.EqualTo(42));
            Assert.That(JsonSerializer.Serialize(numModel, _options), Does.Contain("\"Num\":42"));

            // String token with escapes & large (>256 byte) pooled path
            var longText = new string('a', 300);
            var strJson = $$$"""{"Str":"{{{longText}}}"}""";
            var strModel = JsonSerializer.Deserialize<StjTokenKindModel>(strJson, _options)!;
            Assert.That(strModel.Str.Text, Is.EqualTo(longText));
            Assert.That(JsonSerializer.Serialize(strModel, _options), Does.Contain($$$""" "Str":"{{{longText}}}" """.Trim()));

            // Escaped string token
            var escapedJson = """{"Str":"hi\"there"}""";
            var escapedModel = JsonSerializer.Deserialize<StjTokenKindModel>(escapedJson, _options)!;
            Assert.That(escapedModel.Str.Text, Is.EqualTo("hi\\\"there"));

            // Object token (JsonDocument + pooled Utf8JsonWriter path)
            var objJson = """{"Obj":{"x":7,"y":9}}""";
            var objModel = JsonSerializer.Deserialize<StjTokenKindModel>(objJson, _options)!;
            Assert.That(objModel.Obj.X, Is.EqualTo(7));
            Assert.That(objModel.Obj.Y, Is.EqualTo(9));
            Assert.That(JsonSerializer.Serialize(objModel, _options), Does.Contain(""" "Obj":{"x":7,"y":9} """.Trim()));

            // Char-only converter fallback (short + large >256 chars)
            var charShortJson = """{"CharOnly":"hello"}""";
            var charShort = JsonSerializer.Deserialize<StjTokenKindModel>(charShortJson, _options)!;
            Assert.That(charShort.CharOnly.Text, Is.EqualTo("hello"));
            Assert.That(JsonSerializer.Serialize(charShort, _options), Does.Contain(""" "CharOnly":"hello" """.Trim()));

            var charLong = new string('z', 300);
            var charLongJson = $$$"""{"CharOnly":"{{{charLong}}}"}""";
            var charLongModel = JsonSerializer.Deserialize<StjTokenKindModel>(charLongJson, _options)!;
            Assert.That(charLongModel.CharOnly.Text, Is.EqualTo(charLong));

            // Null token maps to default
            var nullJson = """{"Num":null,"Str":null,"Obj":null,"CharOnly":null}""";
            var nullModel = JsonSerializer.Deserialize<StjTokenKindModel>(nullJson, _options)!;
            Assert.That(nullModel.Num.Value, Is.EqualTo(0));
            Assert.That(nullModel.Str.Text, Is.Null);
            Assert.That(nullModel.Obj.X, Is.EqualTo(0));
            Assert.That(nullModel.CharOnly.Text, Is.Null);
        }
    }

    public struct RawNumberStruct
    {
        public int Value { get; set; }
    }

    public static class RawNumberStructConverter
    {
        public static int GetSizeUtf8(RawNumberStruct v) => v.Value.ToString().Length;
        public static void WriteJsonUtf8(Span<byte> span, ref int index, RawNumberStruct v)
        {
            System.Buffers.Text.Utf8Formatter.TryFormat(v.Value, span.Slice(index), out int written);
            index += written;
        }
        public static RawNumberStruct? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index)
        {
            if (!System.Buffers.Text.Utf8Parser.TryParse(span.Slice(index), out int val, out int consumed)) return null;
            index += consumed;
            return new RawNumberStruct { Value = val };
        }
    }

    public struct RawStringStruct
    {
        public string? Text { get; set; }
    }

    public static class RawStringStructConverter
    {
        public static int GetSizeUtf8(RawStringStruct v) => (v.Text?.Length ?? 0) + 2;
        public static void WriteJsonUtf8(Span<byte> span, ref int index, RawStringStruct v)
        {
            span[index++] = (byte)'"';
            if (v.Text != null)
            {
                index += System.Text.Encoding.UTF8.GetBytes(v.Text.AsSpan(), span.Slice(index));
            }
            span[index++] = (byte)'"';
        }
        public static RawStringStruct? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index)
        {
            if (span.Length < 2 || span[0] != (byte)'"' || span[span.Length - 1] != (byte)'"') return null;
            index = span.Length;
            return new RawStringStruct { Text = System.Text.Encoding.UTF8.GetString(span.Slice(1, span.Length - 2)) };
        }
    }

    public struct RawObjectStruct
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public static class RawObjectStructConverter
    {
        public static int GetSizeUtf8(RawObjectStruct v) => 11 + v.X.ToString().Length + v.Y.ToString().Length;
        public static void WriteJsonUtf8(Span<byte> span, ref int index, RawObjectStruct v)
        {
            var s = System.Text.Encoding.UTF8.GetBytes($$$"""{"x":{{{v.X}}},"y":{{{v.Y}}}}""");
            s.CopyTo(span.Slice(index));
            index += s.Length;
        }
        public static RawObjectStruct? FromJsonUtf8(ReadOnlySpan<byte> span, ref int index)
        {
            using var doc = JsonDocument.Parse(span.ToArray());
            index = span.Length;
            return new RawObjectStruct
            {
                X = doc.RootElement.GetProperty("x").GetInt32(),
                Y = doc.RootElement.GetProperty("y").GetInt32()
            };
        }
    }

    public struct CharOnlyStruct
    {
        public string? Text { get; set; }
    }

    public static class CharOnlyStructConverter
    {
        public static int GetSize(CharOnlyStruct v) => (v.Text?.Length ?? 0) + 2;
        public static void WriteJson(Span<char> span, ref int index, CharOnlyStruct v)
        {
            span[index++] = '"';
            if (v.Text != null)
            {
                v.Text.AsSpan().CopyTo(span.Slice(index));
                index += v.Text.Length;
            }
            span[index++] = '"';
        }
        public static CharOnlyStruct? FromJson(ReadOnlySpan<char> span, ref int index)
        {
            if (span.Length < 2 || span[0] != '"' || span[span.Length - 1] != '"') return null;
            index = span.Length;
            return new CharOnlyStruct { Text = new string(span.Slice(1, span.Length - 2)) };
        }
    }

    public class StjTokenKindModel
    {
        [GenJsonConverter(typeof(RawNumberStructConverter))]
        public RawNumberStruct Num { get; set; }

        [GenJsonConverter(typeof(RawStringStructConverter))]
        public RawStringStruct Str { get; set; }

        [GenJsonConverter(typeof(RawObjectStructConverter))]
        public RawObjectStruct Obj { get; set; }

        [GenJsonConverter(typeof(CharOnlyStructConverter))]
        public CharOnlyStruct CharOnly { get; set; }
    }
}

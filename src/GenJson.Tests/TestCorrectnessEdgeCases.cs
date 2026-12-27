using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace GenJson.Tests
{
    [TestFixture]
    public class TestCorrectnessEdgeCases
    {
        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            GenJson_GenJson_Tests_AssemblyInitializer.Initialize();
        }

        [Test]
        public void TestExplicitNullProperties_DeserializeSuccessfully()
        {
            var json = """{"NullableString":null,"NullableUri":null,"NullableVersion":null,"NullableChild":null,"NullableList":null,"NullableDict":null,"NullableInt":null}""";

            var model = NullableEdgeModel.FromJson(json);
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.NullableString, Is.Null);
            Assert.That(model.NullableUri, Is.Null);
            Assert.That(model.NullableVersion, Is.Null);
            Assert.That(model.NullableChild, Is.Null);
            Assert.That(model.NullableList, Is.Null);
            Assert.That(model.NullableDict, Is.Null);
            Assert.That(model.NullableInt, Is.Null);

            var utf8Json = Encoding.UTF8.GetBytes(json);
            var utf8Model = NullableEdgeModel.FromJsonUtf8(utf8Json);
            Assert.That(utf8Model, Is.Not.Null);
            Assert.That(utf8Model!.NullableString, Is.Null);
            Assert.That(utf8Model.NullableUri, Is.Null);
            Assert.That(utf8Model.NullableVersion, Is.Null);
            Assert.That(utf8Model.NullableChild, Is.Null);
            Assert.That(utf8Model.NullableList, Is.Null);
            Assert.That(utf8Model.NullableDict, Is.Null);
            Assert.That(utf8Model.NullableInt, Is.Null);
        }

        [Test]
        public void TestNullElementsInCollectionsAndDictionaries()
        {
            var json = """{"NullableList":["hello",null,"world"],"NullableDict":{"key1":"value1","key2":null}}""";

            var model = NullableEdgeModel.FromJson(json);
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.NullableList, Is.Not.Null);
            Assert.That(model.NullableList!.Count, Is.EqualTo(3));
            Assert.That(model.NullableList[0], Is.EqualTo("hello"));
            Assert.That(model.NullableList[1], Is.Null);
            Assert.That(model.NullableList[2], Is.EqualTo("world"));

            Assert.That(model.NullableDict, Is.Not.Null);
            Assert.That(model.NullableDict!.Count, Is.EqualTo(2));
            Assert.That(model.NullableDict["key1"], Is.EqualTo("value1"));
            Assert.That(model.NullableDict["key2"], Is.Null);

            var utf8Json = Encoding.UTF8.GetBytes(json);
            var utf8Model = NullableEdgeModel.FromJsonUtf8(utf8Json);
            Assert.That(utf8Model, Is.Not.Null);
            Assert.That(utf8Model!.NullableList, Is.Not.Null);
            Assert.That(utf8Model.NullableList!.Count, Is.EqualTo(3));
            Assert.That(utf8Model.NullableList[1], Is.Null);
            Assert.That(utf8Model.NullableDict!["key2"], Is.Null);
        }

        [Test]
        public void TestDictionaryKeyTypes_RoundTrip()
        {
            var ver = new Version(2, 3, 4);
            var guid = Guid.NewGuid();
            var dt = new DateTime(2026, 8, 30, 23, 50, 0, DateTimeKind.Utc);
            var ts = TimeSpan.FromMinutes(45);

            var model = new DictionaryKeyTypesModel();
            model.VersionDict[ver] = "version-value";
            model.GuidDict[guid] = 999;
            model.DateTimeDict[dt] = "datetime-value";
            model.TimeSpanDict[ts] = 123;
            model.DoubleDict[3.14159] = "pi";

            // Char roundtrip
            var json = model.ToJson();
            var deserialized = DictionaryKeyTypesModel.FromJson(json);
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized!.VersionDict.ContainsKey(ver), Is.True);
            Assert.That(deserialized.VersionDict[ver], Is.EqualTo("version-value"));
            Assert.That(deserialized.GuidDict.ContainsKey(guid), Is.True);
            Assert.That(deserialized.GuidDict[guid], Is.EqualTo(999));
            Assert.That(deserialized.DateTimeDict.ContainsKey(dt), Is.True);
            Assert.That(deserialized.DateTimeDict[dt], Is.EqualTo("datetime-value"));
            Assert.That(deserialized.TimeSpanDict.ContainsKey(ts), Is.True);
            Assert.That(deserialized.TimeSpanDict[ts], Is.EqualTo(123));
            Assert.That(deserialized.DoubleDict.ContainsKey(3.14159), Is.True);
            Assert.That(deserialized.DoubleDict[3.14159], Is.EqualTo("pi"));

            // UTF-8 roundtrip
            var utf8 = model.ToJsonUtf8();
            var deserializedUtf8 = DictionaryKeyTypesModel.FromJsonUtf8(utf8);
            Assert.That(deserializedUtf8, Is.Not.Null);
            Assert.That(deserializedUtf8!.VersionDict.ContainsKey(ver), Is.True);
            Assert.That(deserializedUtf8.VersionDict[ver], Is.EqualTo("version-value"));
            Assert.That(deserializedUtf8.GuidDict.ContainsKey(guid), Is.True);
            Assert.That(deserializedUtf8.GuidDict[guid], Is.EqualTo(999));
            Assert.That(deserializedUtf8.DateTimeDict.ContainsKey(dt), Is.True);
            Assert.That(deserializedUtf8.TimeSpanDict.ContainsKey(ts), Is.True);
            Assert.That(deserializedUtf8.DoubleDict.ContainsKey(3.14159), Is.True);
        }

        [Test]
        public void TestEmptyAndNullPolymorphicDerivedClasses_NoTrailingCommas()
        {
            // 1. Empty derived class (0 properties)
            PolyBaseWithEmptyDerived emptyObj = new EmptyDerivedClass();
            var emptyJson = emptyObj.ToJson();
            Assert.That(emptyJson, Is.EqualTo("""{"$type":"empty"}"""));
            Assert.That(emptyObj.CalculateJsonSize(), Is.EqualTo(emptyJson.Length));

            var emptyUtf8 = emptyObj.ToJsonUtf8();
            Assert.That(Encoding.UTF8.GetString(emptyUtf8), Is.EqualTo("""{"$type":"empty"}"""));
            Assert.That(emptyObj.CalculateJsonSizeUtf8(), Is.EqualTo(emptyUtf8.Length));

            var parsedEmpty = PolyBaseWithEmptyDerived.FromJson(emptyJson);
            Assert.That(parsedEmpty, Is.InstanceOf<EmptyDerivedClass>());
            var parsedEmptyUtf8 = PolyBaseWithEmptyDerived.FromJsonUtf8(emptyUtf8);
            Assert.That(parsedEmptyUtf8, Is.InstanceOf<EmptyDerivedClass>());

            // 2. Derived class with all null properties
            PolyBaseWithEmptyDerived nullPropsObj = new NullPropsDerivedClass { NullProp = null };
            var nullPropsJson = nullPropsObj.ToJson();
            Assert.That(nullPropsJson, Is.EqualTo("""{"$type":"nullProps"}"""));
            Assert.That(nullPropsObj.CalculateJsonSize(), Is.EqualTo(nullPropsJson.Length));

            var nullPropsUtf8 = nullPropsObj.ToJsonUtf8();
            Assert.That(Encoding.UTF8.GetString(nullPropsUtf8), Is.EqualTo("""{"$type":"nullProps"}"""));
            Assert.That(nullPropsObj.CalculateJsonSizeUtf8(), Is.EqualTo(nullPropsUtf8.Length));

            var parsedNullProps = PolyBaseWithEmptyDerived.FromJson(nullPropsJson);
            Assert.That(parsedNullProps, Is.InstanceOf<NullPropsDerivedClass>());
            Assert.That(((NullPropsDerivedClass)parsedNullProps!).NullProp, Is.Null);

            // 3. Derived class with non-null property
            PolyBaseWithEmptyDerived nonNullPropsObj = new NullPropsDerivedClass { NullProp = "hello" };
            var nonNullJson = nonNullPropsObj.ToJson();
            Assert.That(nonNullJson, Is.EqualTo("""{"$type":"nullProps","NullProp":"hello"}"""));
            Assert.That(nonNullPropsObj.CalculateJsonSize(), Is.EqualTo(nonNullJson.Length));

            var nonNullUtf8 = nonNullPropsObj.ToJsonUtf8();
            Assert.That(Encoding.UTF8.GetString(nonNullUtf8), Is.EqualTo("""{"$type":"nullProps","NullProp":"hello"}"""));
            Assert.That(nonNullPropsObj.CalculateJsonSizeUtf8(), Is.EqualTo(nonNullUtf8.Length));

            var parsedNonNull = PolyBaseWithEmptyDerived.FromJson(nonNullJson);
            Assert.That(parsedNonNull, Is.InstanceOf<NullPropsDerivedClass>());
            Assert.That(((NullPropsDerivedClass)parsedNonNull!).NullProp, Is.EqualTo("hello"));
        }

        [Test]
        public void TestCharMaxValue_Utf8BufferSizeAndRoundTrip()
        {
            char maxChar = char.MaxValue; // '\uffff'
            string strWithMaxChar = "start\uffffend";

            // Char helper vs Utf8 helper size
            int sizeChar = GenJsonSizeHelper.GetSize(maxChar);
            int sizeUtf8 = GenJsonSizeHelper.GetSizeUtf8(maxChar);
            Assert.That(sizeChar, Is.EqualTo(8)); // "\uffff"
            Assert.That(sizeUtf8, Is.EqualTo(8)); // "\uffff" in UTF-8 bytes

            int strSizeChar = GenJsonSizeHelper.GetSize(strWithMaxChar);
            int strSizeUtf8 = GenJsonSizeHelper.GetSizeUtf8(strWithMaxChar);
            Assert.That(strSizeChar, Is.EqualTo(strSizeUtf8));

            var obj = new StringClass { Present = strWithMaxChar };
            var utf8Bytes = obj.ToJsonUtf8();
            Assert.That(utf8Bytes.Length, Is.EqualTo(obj.CalculateJsonSizeUtf8()));

            var parsedUtf8 = StringClass.FromJsonUtf8(utf8Bytes);
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8!.Present, Is.EqualTo(strWithMaxChar));
        }

        [Test]
        public void TestGenericRegistry_NullReferenceType_ReturnsNullJson()
        {
            StringClass? nullObj = null;
            var json = GenJsonGenericRegistry.ToJson(nullObj);
            Assert.That(json, Is.EqualTo("null"));

            var utf8 = GenJsonGenericRegistry.ToJsonUtf8(nullObj);
            Assert.That(Encoding.UTF8.GetString(utf8), Is.EqualTo("null"));
        }

        [Test]
        public void TestCustomConverter_NullableProperty_WithNullJson()
        {
            var json = """{"NullableCustomVal":null,"NullableCustomStr":null}""";
            var model = CustomConverterNullableModel.FromJson(json);
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.NullableCustomVal, Is.Null);
            Assert.That(model.NullableCustomStr, Is.Null);

            var utf8Json = Encoding.UTF8.GetBytes(json);
            var utf8Model = CustomConverterNullableModel.FromJsonUtf8(utf8Json);
            Assert.That(utf8Model, Is.Not.Null);
            Assert.That(utf8Model!.NullableCustomVal, Is.Null);
            Assert.That(utf8Model.NullableCustomStr, Is.Null);
        }

        [Test]
        public void TestControlCharSizing_NoTrailingNullBytes()
        {
            // Test \u007F (DEL, ASCII 127) and \u0085 (NEL, Next Line, U+0085)
            // They are char.IsControl == true, but are NOT < 32 ASCII controls, so they do NOT get \uXXXX escaped in standard JSON
            Assert.That(GenJsonSizeHelper.GetSize('\u007F'), Is.EqualTo(3)); // '"' + char + '"'
            Assert.That(GenJsonSizeHelper.GetSizeUtf8('\u007F'), Is.EqualTo(3)); // '"' + 1 byte + '"'
            Assert.That(GenJsonSizeHelper.GetSize('\u0085'), Is.EqualTo(3)); // '"' + char + '"'
            Assert.That(GenJsonSizeHelper.GetSizeUtf8('\u0085'), Is.EqualTo(4)); // '"' + 2 UTF-8 bytes + '"'

            Assert.That(GenJsonSizeHelper.GetSize("\u007F".AsSpan()), Is.EqualTo(3));
            Assert.That(GenJsonSizeHelper.GetSizeUtf8("\u007F".AsSpan()), Is.EqualTo(3));
            Assert.That(GenJsonSizeHelper.GetSize("\u0085".AsSpan()), Is.EqualTo(3));
            Assert.That(GenJsonSizeHelper.GetSizeUtf8("\u0085".AsSpan()), Is.EqualTo(4));

            var obj = new StringClass { Present = "hello\u007Fworld\u0085!" };

            var json = obj.ToJson();
            Assert.That(obj.CalculateJsonSize(), Is.EqualTo(json.Length));
            Assert.That(json.Contains('\0'), Is.False);

            var utf8 = obj.ToJsonUtf8();
            Assert.That(obj.CalculateJsonSizeUtf8(), Is.EqualTo(utf8.Length));
            Assert.That(utf8, Does.Not.Contain((byte)0));

            var parsed = StringClass.FromJson(json);
            Assert.That(parsed, Is.Not.Null);
            Assert.That(parsed!.Present, Is.EqualTo("hello\u007Fworld\u0085!"));

            var parsedUtf8 = StringClass.FromJsonUtf8(utf8);
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8!.Present, Is.EqualTo("hello\u007Fworld\u0085!"));
        }

        [Test]
        public void TestDoubleDictionary_SpecialKeys_ExactSizing_NoTrailingNullBytes()
        {
            var model = new DictionaryKeyTypesModel();
            model.DoubleDict[double.NaN] = "nan_val";
            model.DoubleDict[double.PositiveInfinity] = "pos_inf_val";
            model.DoubleDict[double.NegativeInfinity] = "neg_inf_val";

            var json = model.ToJson();
            Assert.That(model.CalculateJsonSize(), Is.EqualTo(json.Length));
            Assert.That(json.Contains('\0'), Is.False);

            var utf8 = model.ToJsonUtf8();
            Assert.That(model.CalculateJsonSizeUtf8(), Is.EqualTo(utf8.Length));
            Assert.That(utf8, Does.Not.Contain((byte)0));

            var parsed = DictionaryKeyTypesModel.FromJson(json);
            Assert.That(parsed, Is.Not.Null);
            Assert.That(parsed!.DoubleDict.Any(kvp => double.IsNaN(kvp.Key) && kvp.Value == "nan_val"), Is.True);
            Assert.That(parsed.DoubleDict[double.PositiveInfinity], Is.EqualTo("pos_inf_val"));
            Assert.That(parsed.DoubleDict[double.NegativeInfinity], Is.EqualTo("neg_inf_val"));

            var parsedUtf8 = DictionaryKeyTypesModel.FromJsonUtf8(utf8);
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8!.DoubleDict.Any(kvp => double.IsNaN(kvp.Key) && kvp.Value == "nan_val"), Is.True);
            Assert.That(parsedUtf8.DoubleDict[double.PositiveInfinity], Is.EqualTo("pos_inf_val"));
            Assert.That(parsedUtf8.DoubleDict[double.NegativeInfinity], Is.EqualTo("neg_inf_val"));
        }

        [Test]
        public void TestCharSerialization_ZeroHeapAllocations()
        {


            Span<byte> bSpan = stackalloc byte[10];
            int bIndex = 0;
            for (int i = 0; i < 10000; i++)
            {
                bIndex = 0;
                GenJsonWriter.WriteChar(bSpan, ref bIndex, 'A');
            }
            long a = GC.GetAllocatedBytesForCurrentThread();
            long b = GC.GetAllocatedBytesForCurrentThread();
            long c = GC.GetAllocatedBytesForCurrentThread();
            long d = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(d - c, Is.EqualTo(0), $"b-a={b - a}, c-b={c - b}, d-c={d - c}");

            var obj = new CharAllocTestModel { Value = 'X' };
            int charSize = obj.CalculateJsonSize();
            Span<char> charSpan = stackalloc char[charSize];
            int idx = 0;
            for (int i = 0; i < 10000; i++)
            {
                idx = 0;
                obj.WriteJson(charSpan, ref idx);
            }

            long minAlloc = long.MaxValue;
            for (int retry = 0; retry < 10; retry++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                idx = 0;
                obj.WriteJson(charSpan, ref idx);
                long after = GC.GetAllocatedBytesForCurrentThread();
                long diff = after - before;
                if (diff < minAlloc) minAlloc = diff;
            }
            Assert.That(minAlloc, Is.EqualTo(0));

            int utf8Size = obj.CalculateJsonSizeUtf8();
            Span<byte> byteSpan = stackalloc byte[utf8Size];
            int bIdx = 0;
            for (int i = 0; i < 10000; i++)
            {
                bIdx = 0;
                obj.WriteJsonUtf8(byteSpan, ref bIdx);
            }

            long bMinAlloc = long.MaxValue;
            for (int retry = 0; retry < 10; retry++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                bIdx = 0;
                obj.WriteJsonUtf8(byteSpan, ref bIdx);
                long after = GC.GetAllocatedBytesForCurrentThread();
                long diff = after - before;
                if (diff < bMinAlloc) bMinAlloc = diff;
            }
            Assert.That(bMinAlloc, Is.EqualTo(0));
        }

        [Test]
        public void TestUriDictionary_Utf8EscapedSlashes()
        {
            var json = """{"UriDict":{"https:\/\/example.com\/api\/v1":42,"\/relative\/test":99}}""";
            var utf8Bytes = Encoding.UTF8.GetBytes(json);

            var modelUtf8 = UriDictionaryModel.FromJsonUtf8(utf8Bytes);
            Assert.That(modelUtf8, Is.Not.Null);
            var uri1 = new Uri("https://example.com/api/v1");
            var uri2 = new Uri("/relative/test", UriKind.Relative);
            Assert.That(modelUtf8!.UriDict.ContainsKey(uri1), Is.True);
            Assert.That(modelUtf8.UriDict[uri1], Is.EqualTo(42));
            Assert.That(modelUtf8.UriDict.ContainsKey(uri2), Is.True);
            Assert.That(modelUtf8.UriDict[uri2], Is.EqualTo(99));

            var modelChar = UriDictionaryModel.FromJson(json);
            Assert.That(modelChar, Is.Not.Null);
            Assert.That(modelChar!.UriDict.ContainsKey(uri1), Is.True);
            Assert.That(modelChar.UriDict[uri1], Is.EqualTo(42));
            Assert.That(modelChar.UriDict.ContainsKey(uri2), Is.True);
            Assert.That(modelChar.UriDict[uri2], Is.EqualTo(99));
        }

        [Test]
        public void TestQuotedNumberParsing_CharParser()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseLong("\"12345678901234\"", ref index, out long l), Is.True);
            Assert.That(l, Is.EqualTo(12345678901234L));
            Assert.That(index, Is.EqualTo(16));

            index = 0;
            Assert.That(GenJsonParser.TryParseLong("\"-9876543210\"", ref index, out long? nl), Is.True);
            Assert.That(nl, Is.EqualTo(-9876543210L));
            Assert.That(index, Is.EqualTo(13));

            index = 0;
            Assert.That(GenJsonParser.TryParseULong("\"18446744073709551615\"", ref index, out ulong ul), Is.True);
            Assert.That(ul, Is.EqualTo(ulong.MaxValue));
            Assert.That(index, Is.EqualTo(22));

            index = 0;
            Assert.That(GenJsonParser.TryParseULong("\"12345\"", ref index, out ulong? nul), Is.True);
            Assert.That(nul, Is.EqualTo(12345UL));

            index = 0;
            Assert.That(GenJsonParser.TryParseSByte("\"127\"", ref index, out sbyte sb), Is.True);
            Assert.That(sb, Is.EqualTo((sbyte)127));

            index = 0;
            Assert.That(GenJsonParser.TryParseSByte("\"-128\"", ref index, out sbyte? nsb), Is.True);
            Assert.That(nsb, Is.EqualTo((sbyte)-128));

            // Negative tests
            index = 0;
            Assert.That(GenJsonParser.TryParseLong("\"abc\"", ref index, out long _), Is.False);
            Assert.That(index, Is.EqualTo(0));

            index = 0;
            Assert.That(GenJsonParser.TryParseULong("\"-1\"", ref index, out ulong _), Is.False);
            Assert.That(index, Is.EqualTo(0));

            index = 0;
            Assert.That(GenJsonParser.TryParseSByte("\"200\"", ref index, out sbyte _), Is.False);
            Assert.That(index, Is.EqualTo(0));
        }

        [Test]
        public void TestUtf8TextEnum_SequenceEqual_ZeroArrayAllocations()
        {
            var json = """{"Value":"Two"}""";
            var utf8Bytes = Encoding.UTF8.GetBytes(json);

            // Warmup
            _ = DefaultAsText.FromJsonUtf8(utf8Bytes);

            long before = GC.GetAllocatedBytesForCurrentThread();
            var result = DefaultAsText.FromJsonUtf8(utf8Bytes);
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Value, Is.EqualTo(DefaultAsTextEnum.Two));
            // Only the DefaultAsText class instance itself is allocated (~24 bytes on 64-bit runtime).
            // No byte[] arrays are allocated for SequenceEqual.
            long allocated = after - before;
            Assert.That(allocated, Is.LessThanOrEqualTo(32));
        }

        [Test]
        public void TestNullElementsInCollectionsAndDictionaries_SerializeRoundTrip()
        {
            var model = new NullCollectionElementsModel
            {
                Strings = new List<string?> { "hello", null, "world" },
                Children = new NullCollectionChild?[]
                {
                    new NullCollectionChild { Name = "first" },
                    null,
                    new NullCollectionChild { Name = "third" }
                },
                ChildDict = new Dictionary<string, NullCollectionChild?>
                {
                    ["a"] = new NullCollectionChild { Name = "alpha" },
                    ["b"] = null
                },
                NullableInts = new List<int?> { 1, null, 3 }
            };

            const string expectedJson = """{"Strings":["hello",null,"world"],"Children":[{"Name":"first"},null,{"Name":"third"}],"ChildDict":{"a":{"Name":"alpha"},"b":null},"NullableInts":[1,null,3]}""";

            // UTF-16
            var json = model.ToJson();
            Assert.That(model.CalculateJsonSize(), Is.EqualTo(json.Length));
            Assert.That(json, Is.EqualTo(expectedJson));
            Assert.That(json, Does.Not.Contain('\0'));

            var parsed = NullCollectionElementsModel.FromJson(json);
            Assert.That(parsed, Is.Not.Null);
            Assert.That(parsed!.Strings, Is.EqualTo(new string?[] { "hello", null, "world" }));
            Assert.That(parsed.Children, Is.Not.Null);
            Assert.That(parsed.Children!.Length, Is.EqualTo(3));
            Assert.That(parsed.Children[0]?.Name, Is.EqualTo("first"));
            Assert.That(parsed.Children[1], Is.Null);
            Assert.That(parsed.Children[2]?.Name, Is.EqualTo("third"));
            Assert.That(parsed.ChildDict, Is.Not.Null);
            Assert.That(parsed.ChildDict!.Count, Is.EqualTo(2));
            Assert.That(parsed.ChildDict["a"]?.Name, Is.EqualTo("alpha"));
            Assert.That(parsed.ChildDict["b"], Is.Null);
            Assert.That(parsed.NullableInts, Is.EqualTo(new int?[] { 1, null, 3 }));

            // UTF-8
            var utf8 = model.ToJsonUtf8();
            Assert.That(model.CalculateJsonSizeUtf8(), Is.EqualTo(utf8.Length));
            Assert.That(Encoding.UTF8.GetString(utf8), Is.EqualTo(expectedJson));
            Assert.That(utf8, Does.Not.Contain((byte)0));

            var parsedUtf8 = NullCollectionElementsModel.FromJsonUtf8(utf8);
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8!.Strings, Is.EqualTo(new string?[] { "hello", null, "world" }));
            Assert.That(parsedUtf8.Children, Is.Not.Null);
            Assert.That(parsedUtf8.Children!.Length, Is.EqualTo(3));
            Assert.That(parsedUtf8.Children[0]?.Name, Is.EqualTo("first"));
            Assert.That(parsedUtf8.Children[1], Is.Null);
            Assert.That(parsedUtf8.Children[2]?.Name, Is.EqualTo("third"));
            Assert.That(parsedUtf8.ChildDict, Is.Not.Null);
            Assert.That(parsedUtf8.ChildDict!.Count, Is.EqualTo(2));
            Assert.That(parsedUtf8.ChildDict["a"]?.Name, Is.EqualTo("alpha"));
            Assert.That(parsedUtf8.ChildDict["b"], Is.Null);
            Assert.That(parsedUtf8.NullableInts, Is.EqualTo(new int?[] { 1, null, 3 }));
        }

        [TestCase("""{"Child":{"Name":"ok","Value":"not_an_int"}}""")]
        [TestCase("""{"Child":{"Name":"ok"}}""")]
        [TestCase("""{"Child":{"Value":1}}""")]
        [TestCase("""{"Child":123}""")]
        [TestCase("""{"Child":null}""")]
        [TestCase("""{"Child":{"Name":"ok","Value":1""")]
        public void TestNestedNonNullableObject_Malformed_ReturnsNull(string json)
        {
            Assert.That(NestedRequiredChildModel.FromJson(json), Is.Null);
            Assert.That(NestedRequiredChildModel.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
            Assert.That(NestedRequiredChildModel.TryFromJson(json, false, out var parsed), Is.False);
            Assert.That(parsed, Is.Null);
            Assert.That(NestedRequiredChildModel.TryFromJsonUtf8(Encoding.UTF8.GetBytes(json), false, out var parsedUtf8), Is.False);
            Assert.That(parsedUtf8, Is.Null);
        }

        [TestCase("""{"NullableChild":{"Name":"ok","Value":"not_an_int"}}""")]
        [TestCase("""{"NullableChild":{"Name":"ok"}}""")]
        [TestCase("""{"NullableChild":{"Value":1}}""")]
        [TestCase("""{"NullableChild":123}""")]
        [TestCase("""{"NullableChild":{"Name":"ok","Value":1""")]
        public void TestNestedNullableObject_Malformed_ReturnsNull(string json)
        {
            Assert.That(NestedOptionalMembersModel.FromJson(json), Is.Null);
            Assert.That(NestedOptionalMembersModel.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [TestCase("""{"Children":[{"Name":"ok","Value":"bad"}]}""")]
        [TestCase("""{"Children":[{"Name":"ok","Value":1},{"Value":2}]}""")]
        [TestCase("""{"Children":[123]}""")]
        [TestCase("""{"NullableChildren":[{"Name":"ok","Value":"bad"}]}""")]
        [TestCase("""{"NullableChildren":[null,{"Value":2}]}""")]
        [TestCase("""{"NullableChildren":[123]}""")]
        public void TestNestedObjectListElement_Malformed_ReturnsNull(string json)
        {
            Assert.That(NestedOptionalMembersModel.FromJson(json), Is.Null);
            Assert.That(NestedOptionalMembersModel.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [TestCase("""{"ChildDict":{"a":{"Name":"ok","Value":"bad"}}}""")]
        [TestCase("""{"ChildDict":{"a":{"Name":"ok","Value":1},"b":{"Value":2}}}""")]
        [TestCase("""{"ChildDict":{"a":123}}""")]
        [TestCase("""{"NullableChildDict":{"a":{"Name":"ok","Value":"bad"}}}""")]
        [TestCase("""{"NullableChildDict":{"a":null,"b":{"Value":2}}}""")]
        [TestCase("""{"NullableChildDict":{"a":123}}""")]
        public void TestNestedObjectDictionaryValue_Malformed_ReturnsNull(string json)
        {
            Assert.That(NestedOptionalMembersModel.FromJson(json), Is.Null);
            Assert.That(NestedOptionalMembersModel.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [Test]
        public void TestNestedNullableObjects_ExplicitNullAndValid_Succeed()
        {
            var json = """{"NullableChild":null,"Children":[{"Name":"a","Value":1}],"NullableChildren":[{"Name":"b","Value":2},null],"ChildDict":{"k1":{"Name":"c","Value":3}},"NullableChildDict":{"k2":{"Name":"d","Value":4},"k3":null}}""";

            var model = NestedOptionalMembersModel.FromJson(json);
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.NullableChild, Is.Null);
            Assert.That(model.Children, Is.Not.Null);
            Assert.That(model.Children!.Count, Is.EqualTo(1));
            Assert.That(model.Children[0].Name, Is.EqualTo("a"));
            Assert.That(model.Children[0].Value, Is.EqualTo(1));
            Assert.That(model.NullableChildren, Is.Not.Null);
            Assert.That(model.NullableChildren!.Count, Is.EqualTo(2));
            Assert.That(model.NullableChildren[0]!.Name, Is.EqualTo("b"));
            Assert.That(model.NullableChildren[1], Is.Null);
            Assert.That(model.ChildDict, Is.Not.Null);
            Assert.That(model.ChildDict!["k1"].Value, Is.EqualTo(3));
            Assert.That(model.NullableChildDict, Is.Not.Null);
            Assert.That(model.NullableChildDict!["k2"]!.Value, Is.EqualTo(4));
            Assert.That(model.NullableChildDict["k3"], Is.Null);

            var utf8Model = NestedOptionalMembersModel.FromJsonUtf8(Encoding.UTF8.GetBytes(json));
            Assert.That(utf8Model, Is.Not.Null);
            Assert.That(utf8Model!.NullableChild, Is.Null);
            Assert.That(utf8Model.Children, Is.Not.Null);
            Assert.That(utf8Model.Children!.Count, Is.EqualTo(1));
            Assert.That(utf8Model.Children[0].Name, Is.EqualTo("a"));
            Assert.That(utf8Model.Children[0].Value, Is.EqualTo(1));
            Assert.That(utf8Model.NullableChildren, Is.Not.Null);
            Assert.That(utf8Model.NullableChildren!.Count, Is.EqualTo(2));
            Assert.That(utf8Model.NullableChildren[0]!.Name, Is.EqualTo("b"));
            Assert.That(utf8Model.NullableChildren[1], Is.Null);
            Assert.That(utf8Model.ChildDict, Is.Not.Null);
            Assert.That(utf8Model.ChildDict!["k1"].Value, Is.EqualTo(3));
            Assert.That(utf8Model.NullableChildDict, Is.Not.Null);
            Assert.That(utf8Model.NullableChildDict!["k2"]!.Value, Is.EqualTo(4));
            Assert.That(utf8Model.NullableChildDict["k3"], Is.Null);
        }

        [Test]
        public void TestNestedNonNullableObject_Valid_Succeeds()
        {
            var json = """{"Child":{"Name":"ok","Value":42}}""";

            var model = NestedRequiredChildModel.FromJson(json);
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.Child.Name, Is.EqualTo("ok"));
            Assert.That(model.Child.Value, Is.EqualTo(42));

            var utf8Model = NestedRequiredChildModel.FromJsonUtf8(Encoding.UTF8.GetBytes(json));
            Assert.That(utf8Model, Is.Not.Null);
            Assert.That(utf8Model!.Child.Name, Is.EqualTo("ok"));
            Assert.That(utf8Model.Child.Value, Is.EqualTo(42));
        }

        [TestCase("[")]
        [TestCase("[1")]
        [TestCase("[1,")]
        [TestCase("[1,2")]
        public void TestTruncatedRootList_ReturnsNull(string json)
        {
            Assert.That(RootIntListSerializer.FromJson(json), Is.Null);
            Assert.That(RootIntListSerializer.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [TestCase("[")]
        [TestCase("""[{"Id":1,"Name":"A"}""")]
        [TestCase("""[{"Id":1,"Name":"A"},""")]
        public void TestTruncatedRootArray_ReturnsNull(string json)
        {
            Assert.That(RootArraySerializer.FromJson(json), Is.Null);
            Assert.That(RootArraySerializer.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [TestCase("{")]
        [TestCase("""{"a":1""")]
        [TestCase("""{"a":1,""")]
        public void TestTruncatedRootDictionary_ReturnsNull(string json)
        {
            Assert.That(RootStringIntDictionarySerializer.FromJson(json), Is.Null);
            Assert.That(RootStringIntDictionarySerializer.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [TestCase("""{"List":[1,2""")]
        [TestCase("""{"List":[1,2],"Array":[3,4""")]
        [TestCase("""{"List":[1,2],"Array":[3,4],"Dictionary":{"5":6""")]
        [TestCase("""{"List":[1,2],"Array":[3,4,],"Dictionary":{"5":6}}""")]
        public void TestTruncatedOrMalformedNestedCollections_ReturnsNull(string json)
        {
            Assert.That(SkipOptimizationClass.FromJson(json), Is.Null);
            Assert.That(SkipOptimizationClass.FromJsonUtf8(Encoding.UTF8.GetBytes(json)), Is.Null);
        }

        [TestCase("""{"$List":2,"List":[1,2],"$Array":1,"Array":[3,4],"$Dictionary":1,"Dictionary":{"5":6}}""")]
        [TestCase("""{"$List":0,"List":[],"$Array":0,"Array":[1],"$Dictionary":0,"Dictionary":{}}""")]
        public void TestArrayCountTooSmall_ReturnsNull(string json)
        {
            Assert.That(SkipOptimizationClass.FromJson(json, useCountOptimization: true), Is.Null);
            Assert.That(SkipOptimizationClass.FromJsonUtf8(Encoding.UTF8.GetBytes(json), useCountOptimization: true), Is.Null);
        }

        [TestCase("""{"$List":2,"List":[1,2],"$Array":3,"Array":[3,4],"$Dictionary":1,"Dictionary":{"5":6}}""")]
        [TestCase("""{"$List":0,"List":[],"$Array":2,"Array":[],"$Dictionary":0,"Dictionary":{}}""")]
        public void TestArrayCountTooLarge_ReturnsNull(string json)
        {
            Assert.That(SkipOptimizationClass.FromJson(json, useCountOptimization: true), Is.Null);
            Assert.That(SkipOptimizationClass.FromJsonUtf8(Encoding.UTF8.GetBytes(json), useCountOptimization: true), Is.Null);
        }

        [Test]
        public void TestArrayCountZeroEmpty_DeserializesSuccessfully()
        {
            var json = """{"$List":0,"List":[],"$Array":0,"Array":[],"$Dictionary":0,"Dictionary":{}}""";

            var obj = SkipOptimizationClass.FromJson(json, useCountOptimization: true);
            Assert.That(obj, Is.Not.Null);
            Assert.That(obj!.List, Is.Empty);
            Assert.That(obj.Array, Is.Empty);
            Assert.That(obj.Dictionary, Is.Empty);

            var utf8Obj = SkipOptimizationClass.FromJsonUtf8(Encoding.UTF8.GetBytes(json), useCountOptimization: true);
            Assert.That(utf8Obj, Is.Not.Null);
            Assert.That(utf8Obj!.List, Is.Empty);
            Assert.That(utf8Obj.Array, Is.Empty);
            Assert.That(utf8Obj.Dictionary, Is.Empty);
        }

        [Test]
        public void TestVersionDictionary_Utf8_NoExtraKeyStringAllocation()
        {
            var json = """{"VersionDict":{"1.2.3.4":"v1","10.20.30.40":"v2"},"GuidDict":{},"DateTimeDict":{},"TimeSpanDict":{},"DoubleDict":{}}""";
            var utf8Bytes = Encoding.UTF8.GetBytes(json);

            // Warm-up
            for (int i = 0; i < 64; i++)
            {
                _ = DictionaryKeyTypesModel.FromJson(json);
                _ = DictionaryKeyTypesModel.FromJsonUtf8(utf8Bytes);
            }

            long beforeChar = GC.GetAllocatedBytesForCurrentThread();
            var charModel = DictionaryKeyTypesModel.FromJson(json);
            long charAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeChar;

            long beforeUtf8 = GC.GetAllocatedBytesForCurrentThread();
            var utf8Model = DictionaryKeyTypesModel.FromJsonUtf8(utf8Bytes);
            long utf8Alloc = GC.GetAllocatedBytesForCurrentThread() - beforeUtf8;

            Assert.That(charModel, Is.Not.Null);
            Assert.That(utf8Model, Is.Not.Null);
            Assert.That(utf8Model!.VersionDict[new Version(1, 2, 3, 4)], Is.EqualTo("v1"));
            Assert.That(utf8Model.VersionDict[new Version(10, 20, 30, 40)], Is.EqualTo("v2"));
            Assert.That(utf8Alloc, Is.EqualTo(charAlloc));
        }
    }
}


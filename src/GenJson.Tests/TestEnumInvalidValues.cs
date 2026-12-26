
using GenJson;
using NUnit.Framework;

namespace GenJson.Tests
{
    [GenJsonEnumAsNumber]
    public enum NumberEnum
    {
        First = 1,
        Second = 2
    }

    [GenJsonEnumAsText]
    public enum TextEnum
    {
        First = 1,
        Second = 2
    }

    [GenJson]
    public partial class NumberEnumClass
    {
        public NumberEnum Value { get; set; }
    }

    [GenJson]
    public partial class TextEnumClass
    {
        public TextEnum Value { get; set; }
    }

    [GenJsonEnumAsText]
    [GenJsonEnumFallback(Unknown)]
    public enum InvalidFallbackEnum
    {
        Unknown = -1,
        One = 1,
        Two = 2,
    }

    [GenJson]
    public partial class InvalidFallbackEnumClass
    {
        public InvalidFallbackEnum Value { get; set; }
    }

    [GenJsonEnumAsNumber]
    public enum AliasedNumberEnum
    {
        First = 1,
        AliasOfFirst = 1,
        Second = 2
    }

    [GenJson]
    public partial class AliasedNumberEnumClass
    {
        public AliasedNumberEnum Value { get; set; }
    }

    [GenJson]
    public partial class AliasedNumberEnumDictClass
    {
        public System.Collections.Generic.Dictionary<AliasedNumberEnum, int>? Value { get; set; }
    }

    [GenJsonEnumAsNumber]
    public enum EmptyNumberEnum
    {
    }

    [GenJson]
    public partial class EmptyNumberEnumClass
    {
        public EmptyNumberEnum Value { get; set; }
    }

    [GenJson]
    public partial class EmptyNumberEnumDictClass
    {
        public System.Collections.Generic.Dictionary<EmptyNumberEnum, int>? Value { get; set; }
    }

    [GenJsonEnumAsNumber]
    [GenJsonEnumFallback((EmptyNumberFallbackEnum)0)]
    public enum EmptyNumberFallbackEnum
    {
    }

    [GenJson]
    public partial class EmptyNumberFallbackEnumClass
    {
        public EmptyNumberFallbackEnum Value { get; set; }
    }

    [GenJson]
    public partial class EmptyNumberFallbackEnumDictClass
    {
        public System.Collections.Generic.Dictionary<EmptyNumberFallbackEnum, int>? Value { get; set; }
    }

    [GenJsonEnumAsNumber]
    [GenJsonEnumFallback(Unknown)]
    public enum InvalidFallbackNumberEnum
    {
        Unknown = -1,
        One = 1,
        Two = 2
    }

    [GenJson]
    public partial class InvalidFallbackNumberEnumClass
    {
        public InvalidFallbackNumberEnum Value { get; set; }
    }

    [GenJson]
    public partial class NoFallbackDictionaryNumberEnumClass
    {
        public System.Collections.Generic.Dictionary<NumberEnum, int>? Value { get; set; }
    }

    public class TestEnumInvalidValues
    {
        [Test]
        public void TestInvalidEnumValue_AsNumber()
        {
            var json = """{"Value":3}""";
            Assert.That(NumberEnumClass.FromJson(json), Is.Null, "Should return null for undefined enum value 3");
            var utf8Json = System.Text.Encoding.UTF8.GetBytes(json);
            Assert.That(NumberEnumClass.FromJsonUtf8(utf8Json), Is.Null, "Should return null for undefined enum value 3");
        }

        [Test]
        public void TestInvalidEnumValue_AsText()
        {
            var json = """{"Value":"Third"}""";
            Assert.That(TextEnumClass.FromJson(json), Is.Null, "Should return null for undefined enum value 'Third'");
            var utf8Json = System.Text.Encoding.UTF8.GetBytes(json);
            Assert.That(TextEnumClass.FromJsonUtf8(utf8Json), Is.Null, "Should return null for undefined enum value 'Third'");
        }

        [Test]
        public void TestInvalidEnumValue_AsText_NumericString()
        {
            // "3" matches the underlying int type but is not defined in TextEnum
            // Enum.TryParse("3", ...) returns true, so IsDefined is needed to reject it.
            var json = """{"Value":"3"}""";
            Assert.That(TextEnumClass.FromJson(json), Is.Null, "Should return null for undefined enum value '3' in text mode");
            var utf8Json = System.Text.Encoding.UTF8.GetBytes(json);
            Assert.That(TextEnumClass.FromJsonUtf8(utf8Json), Is.Null, "Should return null for undefined enum value '3' in text mode");
        }

        [Test]
        public void TestInvalidEnumValue_AsTextFallback()
        {
            var json = """{"Value":"3"}""";
            var result = InvalidFallbackEnumClass.FromJson(json);

            Assert.That(result!.Value, Is.EqualTo(InvalidFallbackEnum.Unknown));

            var utf8Json = System.Text.Encoding.UTF8.GetBytes(json);
            var resultUtf8 = InvalidFallbackEnumClass.FromJsonUtf8(utf8Json);
            Assert.That(resultUtf8!.Value, Is.EqualTo(InvalidFallbackEnum.Unknown));
        }

        [Test]
        public void TestAliasedEnum_AsNumber_RoundTripsAndRejectsInvalid()
        {
            var validJson = """{"Value":1}""";
            var parsed = AliasedNumberEnumClass.FromJson(validJson);
            Assert.That(parsed, Is.Not.Null);
            Assert.That(parsed!.Value, Is.EqualTo(AliasedNumberEnum.First));
            Assert.That(parsed.ToJson(), Is.EqualTo(validJson));

            var validUtf8 = System.Text.Encoding.UTF8.GetBytes(validJson);
            var parsedUtf8 = AliasedNumberEnumClass.FromJsonUtf8(validUtf8);
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8!.Value, Is.EqualTo(AliasedNumberEnum.First));
            Assert.That(parsedUtf8.ToJsonUtf8(), Is.EqualTo(validUtf8));

            var validSecondJson = """{"Value":2}""";
            Assert.That(AliasedNumberEnumClass.FromJson(validSecondJson)!.Value, Is.EqualTo(AliasedNumberEnum.Second));
            Assert.That(AliasedNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(validSecondJson))!.Value, Is.EqualTo(AliasedNumberEnum.Second));

            var invalidJson = """{"Value":3}""";
            Assert.That(AliasedNumberEnumClass.FromJson(invalidJson), Is.Null);
            Assert.That(AliasedNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(invalidJson)), Is.Null);
        }

        [Test]
        public void TestAliasedEnum_DictionaryKeys_RoundTripsAndRejectsInvalid()
        {
            var validJson = """{"Value":{"1":10,"2":20}}""";
            var parsed = AliasedNumberEnumDictClass.FromJson(validJson);
            Assert.That(parsed, Is.Not.Null);
            Assert.That(parsed!.Value, Has.Count.EqualTo(2));
            Assert.That(parsed.Value![AliasedNumberEnum.First], Is.EqualTo(10));
            Assert.That(parsed.Value[AliasedNumberEnum.Second], Is.EqualTo(20));

            var validUtf8 = System.Text.Encoding.UTF8.GetBytes(validJson);
            var parsedUtf8 = AliasedNumberEnumDictClass.FromJsonUtf8(validUtf8);
            Assert.That(parsedUtf8, Is.Not.Null);
            Assert.That(parsedUtf8!.Value, Has.Count.EqualTo(2));
            Assert.That(parsedUtf8.Value![AliasedNumberEnum.First], Is.EqualTo(10));
            Assert.That(parsedUtf8.Value[AliasedNumberEnum.Second], Is.EqualTo(20));

            var invalidJson = """{"Value":{"1":10,"99":20}}""";
            Assert.That(AliasedNumberEnumDictClass.FromJson(invalidJson), Is.Null);
            Assert.That(AliasedNumberEnumDictClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(invalidJson)), Is.Null);
        }

        [Test]
        public void TestEmptyEnum_AsNumber_WithoutFallback()
        {
            var json = """{"Value":0}""";
            Assert.That(EmptyNumberEnumClass.FromJson(json), Is.Null);
            Assert.That(EmptyNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(json)), Is.Null);

            var emptyDictJson = """{"Value":{}}""";
            var emptyDict = EmptyNumberEnumDictClass.FromJson(emptyDictJson);
            Assert.That(emptyDict, Is.Not.Null);
            Assert.That(emptyDict!.Value, Is.Empty);

            var emptyDictUtf8 = EmptyNumberEnumDictClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(emptyDictJson));
            Assert.That(emptyDictUtf8, Is.Not.Null);
            Assert.That(emptyDictUtf8!.Value, Is.Empty);

            var nonEmptyDictJson = """{"Value":{"0":1}}""";
            Assert.That(EmptyNumberEnumDictClass.FromJson(nonEmptyDictJson), Is.Null);
            Assert.That(EmptyNumberEnumDictClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(nonEmptyDictJson)), Is.Null);
        }

        [Test]
        public void TestEmptyEnum_AsNumber_WithFallback()
        {
            var json = """{"Value":42}""";
            var result = EmptyNumberFallbackEnumClass.FromJson(json);
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Value, Is.EqualTo((EmptyNumberFallbackEnum)0));

            var resultUtf8 = EmptyNumberFallbackEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.That(resultUtf8, Is.Not.Null);
            Assert.That(resultUtf8!.Value, Is.EqualTo((EmptyNumberFallbackEnum)0));

            var dictJson = """{"Value":{"0":1,"42":2}}""";
            var dictResult = EmptyNumberFallbackEnumDictClass.FromJson(dictJson);
            Assert.That(dictResult, Is.Not.Null);
            Assert.That(dictResult!.Value, Is.Empty);

            var dictResultUtf8 = EmptyNumberFallbackEnumDictClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(dictJson));
            Assert.That(dictResultUtf8, Is.Not.Null);
            Assert.That(dictResultUtf8!.Value, Is.Empty);
        }

        [Test]
        public void TestInvalidEnumValue_AsNumberFallback()
        {
            var json = """{"Value":99}""";
            var result = InvalidFallbackNumberEnumClass.FromJson(json);
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Value, Is.EqualTo(InvalidFallbackNumberEnum.Unknown));

            var resultUtf8 = InvalidFallbackNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.That(resultUtf8, Is.Not.Null);
            Assert.That(resultUtf8!.Value, Is.EqualTo(InvalidFallbackNumberEnum.Unknown));

            var validNegativeJson = """{"Value":-1}""";
            Assert.That(InvalidFallbackNumberEnumClass.FromJson(validNegativeJson)!.Value, Is.EqualTo(InvalidFallbackNumberEnum.Unknown));
            Assert.That(InvalidFallbackNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(validNegativeJson))!.Value, Is.EqualTo(InvalidFallbackNumberEnum.Unknown));
        }

        [Test]
        public void TestNumericEnumOnDictionary_NoFallback_ValidAndInvalid()
        {
            var validJson = """{"Value":{"1":10,"2":20}}""";
            var obj = NoFallbackDictionaryNumberEnumClass.FromJson(validJson);
            Assert.That(obj, Is.Not.Null);
            Assert.That(obj!.Value, Has.Count.EqualTo(2));
            Assert.That(obj.Value![NumberEnum.First], Is.EqualTo(10));
            Assert.That(obj.Value[NumberEnum.Second], Is.EqualTo(20));

            var objUtf8 = NoFallbackDictionaryNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(validJson));
            Assert.That(objUtf8, Is.Not.Null);
            Assert.That(objUtf8!.Value, Has.Count.EqualTo(2));
            Assert.That(objUtf8.Value![NumberEnum.First], Is.EqualTo(10));
            Assert.That(objUtf8.Value[NumberEnum.Second], Is.EqualTo(20));

            var invalidJson = """{"Value":{"1":10,"99":20}}""";
            Assert.That(NoFallbackDictionaryNumberEnumClass.FromJson(invalidJson), Is.Null);
            Assert.That(NoFallbackDictionaryNumberEnumClass.FromJsonUtf8(System.Text.Encoding.UTF8.GetBytes(invalidJson)), Is.Null);
        }
    }
}

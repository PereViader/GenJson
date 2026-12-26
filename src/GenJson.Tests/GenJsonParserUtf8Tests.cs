using NUnit.Framework;
using System;
using System.Text;

namespace GenJson.Tests
{
    [TestFixture]
    public class GenJsonParserUtf8Tests
    {
        private static ReadOnlySpan<byte> Utf8(string s) => Encoding.UTF8.GetBytes(s);

        [Test]
        public void TryParseNumerics_Utf8_Valid()
        {
            var json = Utf8("123");
            int index = 0;

            index = 0;
            Assert.That(GenJsonParser.TryParseInt(json, ref index, out int i), Is.True);
            Assert.That(i, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseUInt(json, ref index, out uint ui), Is.True);
            Assert.That(ui, Is.EqualTo(123u));

            index = 0;
            Assert.That(GenJsonParser.TryParseShort(json, ref index, out short s), Is.True);
            Assert.That(s, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseUShort(json, ref index, out ushort us), Is.True);
            Assert.That(us, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseByte(json, ref index, out byte b), Is.True);
            Assert.That(b, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseSByte(json, ref index, out sbyte sb), Is.True);
            Assert.That(sb, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseLong(json, ref index, out long l), Is.True);
            Assert.That(l, Is.EqualTo(123L));

            index = 0;
            Assert.That(GenJsonParser.TryParseULong(json, ref index, out ulong ul), Is.True);
            Assert.That(ul, Is.EqualTo(123ul));

            index = 0;
            Assert.That(GenJsonParser.TryParseDouble(json, ref index, out double d), Is.True);
            Assert.That(d, Is.EqualTo(123.0));

            index = 0;
            Assert.That(GenJsonParser.TryParseFloat(json, ref index, out float f), Is.True);
            Assert.That(f, Is.EqualTo(123.0f));

            index = 0;
            Assert.That(GenJsonParser.TryParseDecimal(json, ref index, out decimal dec), Is.True);
            Assert.That(dec, Is.EqualTo(123.0m));
        }

        [Test]
        public void TryParseNumerics_Utf8_Nullable_Valid()
        {
            var json = Utf8("123");
            int index = 0;

            index = 0;
            Assert.That(GenJsonParser.TryParseInt(json, ref index, out int? i), Is.True);
            Assert.That(i, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseUInt(json, ref index, out uint? ui), Is.True);
            Assert.That(ui, Is.EqualTo(123u));

            index = 0;
            Assert.That(GenJsonParser.TryParseShort(json, ref index, out short? s), Is.True);
            Assert.That(s, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseUShort(json, ref index, out ushort? us), Is.True);
            Assert.That(us, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseByte(json, ref index, out byte? b), Is.True);
            Assert.That(b, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseSByte(json, ref index, out sbyte? sb), Is.True);
            Assert.That(sb, Is.EqualTo(123));

            index = 0;
            Assert.That(GenJsonParser.TryParseLong(json, ref index, out long? l), Is.True);
            Assert.That(l, Is.EqualTo(123L));

            index = 0;
            Assert.That(GenJsonParser.TryParseULong(json, ref index, out ulong? ul), Is.True);
            Assert.That(ul, Is.EqualTo(123ul));

            index = 0;
            Assert.That(GenJsonParser.TryParseDouble(json, ref index, out double? d), Is.True);
            Assert.That(d, Is.EqualTo(123.0));

            index = 0;
            Assert.That(GenJsonParser.TryParseFloat(json, ref index, out float? f), Is.True);
            Assert.That(f, Is.EqualTo(123.0f));

            index = 0;
            Assert.That(GenJsonParser.TryParseDecimal(json, ref index, out decimal? dec), Is.True);
            Assert.That(dec, Is.EqualTo(123.0m));
        }

        [Test]
        public void TryParseNumerics_Utf8_Invalid()
        {
            var json = Utf8("abc");
            int index = 0;

            Assert.That(GenJsonParser.TryParseInt(json, ref index, out int i), Is.False);
            Assert.That(i, Is.EqualTo(0));
            Assert.That(GenJsonParser.TryParseInt(json, ref index, out int? ni), Is.False);
            Assert.That(ni, Is.Null);

            Assert.That(GenJsonParser.TryParseUInt(json, ref index, out uint ui), Is.False);
            Assert.That(GenJsonParser.TryParseUInt(json, ref index, out uint? nui), Is.False);

            Assert.That(GenJsonParser.TryParseShort(json, ref index, out short s), Is.False);
            Assert.That(GenJsonParser.TryParseShort(json, ref index, out short? ns), Is.False);

            Assert.That(GenJsonParser.TryParseUShort(json, ref index, out ushort us), Is.False);
            Assert.That(GenJsonParser.TryParseUShort(json, ref index, out ushort? nus), Is.False);

            Assert.That(GenJsonParser.TryParseByte(json, ref index, out byte b), Is.False);
            Assert.That(GenJsonParser.TryParseByte(json, ref index, out byte? nb), Is.False);

            Assert.That(GenJsonParser.TryParseSByte(json, ref index, out sbyte sb), Is.False);
            Assert.That(GenJsonParser.TryParseSByte(json, ref index, out sbyte? nsb), Is.False);

            Assert.That(GenJsonParser.TryParseLong(json, ref index, out long l), Is.False);
            Assert.That(GenJsonParser.TryParseLong(json, ref index, out long? nl), Is.False);

            Assert.That(GenJsonParser.TryParseULong(json, ref index, out ulong ul), Is.False);
            Assert.That(GenJsonParser.TryParseULong(json, ref index, out ulong? nul), Is.False);

            Assert.That(GenJsonParser.TryParseDouble(json, ref index, out double d), Is.False);
            Assert.That(GenJsonParser.TryParseDouble(json, ref index, out double? nd), Is.False);

            Assert.That(GenJsonParser.TryParseFloat(json, ref index, out float f), Is.False);
            Assert.That(GenJsonParser.TryParseFloat(json, ref index, out float? nf), Is.False);

            Assert.That(GenJsonParser.TryParseDecimal(json, ref index, out decimal dec), Is.False);
            Assert.That(GenJsonParser.TryParseDecimal(json, ref index, out decimal? ndec), Is.False);
        }
        [Test]
        public void TryParseString_Utf8_And_Unescape()
        {
            var json = Utf8("\"hello\\nworld\\\"\\b\\f\\r\\t\\u0031\"");
            int index = 0;
            Assert.That(GenJsonParser.TryParseString(json, ref index, out string? str), Is.True);
            Assert.That(str, Is.EqualTo("hello\nworld\"\b\f\r\t1"));

            var unescapedFast = GenJsonParser.UnescapeStringUtf8(Utf8("fast"));
            Assert.That(unescapedFast, Is.EqualTo("fast"));

            var unescapedSlow = GenJsonParser.UnescapeStringUtf8(Utf8("slow\\nslow"));
            Assert.That(unescapedSlow, Is.EqualTo("slow\nslow"));

            var unescapedAll = GenJsonParser.UnescapeStringUtf8(Utf8("a\\\"\\\\\\/\\b\\f\\n\\r\\t\\u0031z"));
            Assert.That(unescapedAll, Is.EqualTo("a\"\\/\b\f\n\r\t1z"));
        }

        [Test]
        public void TryParseString_Utf8_EscapedStringPreservesNonAscii()
        {
            var json = Utf8("\"é\\n\"");
            int index = 0;

            Assert.That(GenJsonParser.TryParseString(json, ref index, out string? str), Is.True);
            Assert.That(str, Is.EqualTo("é\n"));
            Assert.That(index, Is.EqualTo(json.Length));
        }

        [Test]
        public void TryParseString_Utf8_InvalidJsonEscape_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseString(Utf8("\"\\x\""), ref index, out _), Is.False);
        }

        [Test]
        public void TryParseString_Utf8_MalformedUnicodeWithNonHexDigits_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseString(Utf8("\"\\u00ZZ\""), ref index, out _), Is.False);
        }

        [Test]
        public void TryParseString_Utf8_RawControlCharacter_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseString(Utf8("\"hello\nworld\""), ref index, out _), Is.False);
        }

        [Test]
        public void TryParseBoolean_Utf8_ValidAndInvalid()
        {
            var json = Utf8("true,false,tru,fals,truex,falsey");
            int index = 0;

            Assert.That(GenJsonParser.TryParseBoolean(json, ref index, out bool b), Is.True);
            Assert.That(b, Is.True);
            index++; // skip ,

            Assert.That(GenJsonParser.TryParseBoolean(json, ref index, out bool? nb), Is.True);
            Assert.That(nb, Is.False);
            index++; // skip ,

            var tempIndex = index;
            Assert.That(GenJsonParser.TryParseBoolean(json, ref tempIndex, out b), Is.False); // tru
            tempIndex += 4; // skip tru,
            Assert.That(GenJsonParser.TryParseBoolean(json, ref tempIndex, out nb), Is.False); // fals
            tempIndex += 5; // skip fals,
            Assert.That(GenJsonParser.TryParseBoolean(json, ref tempIndex, out b), Is.False); // truex
            tempIndex += 6; // skip truex,
            Assert.That(GenJsonParser.TryParseBoolean(json, ref tempIndex, out nb), Is.False); // falsey

            // EOF valid
            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean(Utf8("true"), ref index, out b), Is.True);
            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean(Utf8("true"), ref index, out nb), Is.True);
            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean(Utf8("false"), ref index, out b), Is.True);
            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean(Utf8("false"), ref index, out nb), Is.True);
        }

        [Test]
        public void TryParseChar_Utf8_ValidAndInvalid()
        {
            var json = Utf8("\"A\",\"AB\",\"\"");
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar(json, ref index, out char c), Is.True);
            Assert.That(c, Is.EqualTo('A'));
            index++;

            Assert.That(GenJsonParser.TryParseChar(json, ref index, out char? nc), Is.False);
            index += 4; // Skip ,"AB"

            Assert.That(GenJsonParser.TryParseChar(json, ref index, out c), Is.False);
        }

        [Test]
        public void TryParseChar_Utf8_InvalidJsonEscape_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar(Utf8("\"\\x\""), ref index, out char c), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseChar(Utf8("\"\\x\""), ref index, out char? nc), Is.False);
        }

        [Test]
        public void TryParseChar_Utf8_MalformedUnicodeWithNonHexDigits_ReturnsFalse()
        {
            int index = 0;

            Assert.DoesNotThrow(() =>
            {
                Assert.That(GenJsonParser.TryParseChar(Utf8("\"\\u00ZZ\""), ref index, out char c), Is.False);
            });

            index = 0;
            Assert.DoesNotThrow(() =>
            {
                Assert.That(GenJsonParser.TryParseChar(Utf8("\"\\u00ZZ\""), ref index, out char? nc), Is.False);
            });
        }

        [Test]
        public void TryParseChar_Utf8_RawControlCharacter_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar(Utf8("\"\n\""), ref index, out char c), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseChar(Utf8("\"\n\""), ref index, out char? nc), Is.False);
        }

        [Test]
        public void TryParseChar_Utf8_InvalidLength_DoesNotConsumeToken()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar(Utf8("\"AB\","), ref index, out char c), Is.False);
            Assert.That(index, Is.EqualTo(0));

            index = 0;
            Assert.That(GenJsonParser.TryParseChar(Utf8("\"\","), ref index, out char? nc), Is.False);
            Assert.That(index, Is.EqualTo(0));
        }

        [Test]
        public void TryParseNull_Utf8()
        {
            var json = Utf8("null,nul,nullx");
            int index = 0;
            Assert.That(GenJsonParser.TryParseNull(json, ref index), Is.True);
            index++;
            Assert.That(GenJsonParser.TryParseNull(json, ref index), Is.False);
        }

        [Test]
        public void TrySkipString_Utf8()
        {
            var json = Utf8("\"simple\",\"esc\\\"aped\"");
            int index = 0;
            Assert.That(GenJsonParser.TrySkipString(json, ref index), Is.True);
            index++;
            Assert.That(GenJsonParser.TrySkipString(json, ref index), Is.True);
        }

        [Test]
        public void TrySkipValue_Utf8()
        {
            var json = Utf8("{\"a\":[1,true,false,null,\"s\"]}");
            int index = 0;
            Assert.That(GenJsonParser.TrySkipValue(json, ref index), Is.True);

            // Incomplete
            index = 0;
            Assert.That(GenJsonParser.TrySkipValue(Utf8("{"), ref index), Is.False);
            index = 0;
            Assert.That(GenJsonParser.TrySkipValue(Utf8("["), ref index), Is.False);
        }

        [Test]
        public void CountItems_Utf8()
        {
            Assert.That(GenJsonParser.CountListItems(Utf8("[1,2,3]"), 1), Is.EqualTo(3));
            Assert.That(GenJsonParser.CountListItems(Utf8("[]"), 1), Is.EqualTo(0));
            Assert.That(GenJsonParser.CountListItems(Utf8("[1,"), 1), Is.EqualTo(1));

            Assert.That(GenJsonParser.CountDictionaryItems(Utf8("{\"a\":1,\"b\":2}"), 1), Is.EqualTo(2));
            Assert.That(GenJsonParser.CountDictionaryItems(Utf8("{}"), 1), Is.EqualTo(0));
            Assert.That(GenJsonParser.CountDictionaryItems(Utf8("{\"a\":1,"), 1), Is.EqualTo(1));
        }

        [Test]
        public void MatchesKey_ByteSpan_Utf8Multibyte()
        {
            var json = Utf8("\"á🚀\\n\":1");
            var expectedUtf8 = Utf8("á🚀\n");
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "á🚀\n", expectedUtf8), Is.True);
        }

        [Test]
        public void MatchesKey_Utf8()
        {
            var json = Utf8("{\"key\":1,\"esc\\\"key\":2,\"all\\\"\\\\\\/\\b\\f\\n\\r\\t\\u0031z\":3}");
            int index = 1; // skip {
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key"), Is.True);
            index += 3; // skip :1,
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "esc\"key"), Is.True);
            index += 3; // skip :2,
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "all\"\\/\b\f\n\r\t1z"), Is.True);

            index = 1;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "wrong"), Is.False);

            index = 10; // Point to "esc...
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "wrong\\n_esc"), Is.False);
        }

        [Test]
        public void TryFindProperty_Utf8()
        {
            var json = Utf8("{\"a\":1,\"b\":2}");
            Assert.That(GenJsonParser.TryFindProperty(json, 0, "b", out int valIndex), Is.True);
            Assert.That(valIndex, Is.GreaterThan(0));

            Assert.That(GenJsonParser.TryFindProperty(json, 0, "c", out _), Is.False);
        }

        [Test]
        public void TryParseNumerics_Utf8_OverflowAndRestoration()
        {
            // int overflow
            int idx = 0;
            Assert.That(GenJsonParser.TryParseInt(Utf8("2147483648next"), ref idx, out int _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // uint overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt(Utf8("4294967296next"), ref idx, out uint _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // short overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseShort(Utf8("32768next"), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            idx = 0;
            Assert.That(GenJsonParser.TryParseShort(Utf8("-32769next"), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // ushort overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort(Utf8("65536next"), ref idx, out ushort _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // byte overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseByte(Utf8("256next"), ref idx, out byte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // sbyte overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte(Utf8("128next"), ref idx, out sbyte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte(Utf8("-129next"), ref idx, out sbyte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // long overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseLong(Utf8("9223372036854775808next"), ref idx, out long _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // ulong overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseULong(Utf8("18446744073709551616next"), ref idx, out ulong _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // decimal overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseDecimal(Utf8("79228162514264337593543950336next"), ref idx, out decimal _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }

        [Test]
        public void TryParseNumerics_Utf8_NullableRestorationOnFailure()
        {
            int idx = 0;
            Assert.That(GenJsonParser.TryParseInt(Utf8("abc"), ref idx, out int? intRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(intRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt(Utf8("abc"), ref idx, out uint? uintRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(uintRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort(Utf8("abc"), ref idx, out short? shortRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(shortRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort(Utf8("abc"), ref idx, out ushort? ushortRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(ushortRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte(Utf8("abc"), ref idx, out byte? byteRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(byteRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte(Utf8("abc"), ref idx, out sbyte? sbyteRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(sbyteRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseLong(Utf8("abc"), ref idx, out long? longRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(longRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseULong(Utf8("abc"), ref idx, out ulong? ulongRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(ulongRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(Utf8("abc"), ref idx, out float? floatRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(floatRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(Utf8("abc"), ref idx, out double? doubleRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(doubleRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseDecimal(Utf8("abc"), ref idx, out decimal? decimalRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(decimalRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseBoolean(Utf8("abc"), ref idx, out bool? boolRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(boolRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseChar(Utf8("abc"), ref idx, out char? charRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(charRes, Is.Null);
        }

        [Test]
        public void TryParse_Utf8_WhitespaceBehavior()
        {
            // Confirm that the source parser does not skip whitespace and returns false when leading whitespace is present
            int idx = 0;
            Assert.That(GenJsonParser.TryParseInt(Utf8(" 123"), ref idx, out int _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(Utf8(" 1.23"), ref idx, out double _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseBoolean(Utf8(" true"), ref idx, out bool _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseNull(Utf8(" null"), ref idx), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryExpect(Utf8(" ["), ref idx, (byte)'['), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }

        [Test]
        public void TryParse_Utf8_SpanParserHelpers_Correctness()
        {
            // Guid
            var guid = Guid.NewGuid();
            var jsonGuid = Utf8($"\"{guid}\"");
            int idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(jsonGuid, ref idx, out Guid parsedGuid), Is.True);
            Assert.That(parsedGuid, Is.EqualTo(guid));
            Assert.That(idx, Is.EqualTo(jsonGuid.Length));

            // Nullable Guid
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(jsonGuid, ref idx, out Guid? parsedGuidNullable), Is.True);
            Assert.That(parsedGuidNullable, Is.EqualTo(guid));

            // Escaped Guid
            var escapedGuid = Utf8($"\"\\u007b{guid}\\u007d\""); // '{' and '}' escaped around the guid
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(escapedGuid, ref idx, out Guid parsedEscapedGuid), Is.True);
            Assert.That(parsedEscapedGuid, Is.EqualTo(Guid.Parse($"{{{guid}}}")));

            // DateTime
            var dt = new DateTime(2025, 5, 30, 22, 0, 0, DateTimeKind.Utc);
            var jsonDt = Utf8($"\"{dt:O}\"");
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(jsonDt, ref idx, out DateTime parsedDt), Is.True);
            Assert.That(parsedDt, Is.EqualTo(dt));

            // DateTimeOffset
            var dto = new DateTimeOffset(2025, 5, 30, 22, 0, 0, TimeSpan.FromHours(2));
            var jsonDto = Utf8($"\"{dto:O}\"");
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(jsonDto, ref idx, out DateTimeOffset parsedDto), Is.True);
            Assert.That(parsedDto, Is.EqualTo(dto));

            // TimeSpan
            var ts = TimeSpan.FromMinutes(123);
            var jsonTs = Utf8($"\"{ts:c}\"");
            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(jsonTs, ref idx, out TimeSpan parsedTs), Is.True);
            Assert.That(parsedTs, Is.EqualTo(ts));

            // Version
            var ver = new Version(1, 2, 3, 4);
            var jsonVer = Utf8($"\"{ver}\"");
            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(jsonVer, ref idx, out Version? parsedVer), Is.True);
            Assert.That(parsedVer, Is.EqualTo(ver));

            // Uri
            var uri = new Uri("https://example.com/api?param=1");
            var jsonUri = Utf8($"\"{uri}\"");
            idx = 0;
            Assert.That(GenJsonParser.TryParseUri(jsonUri, ref idx, out Uri? parsedUri), Is.True);
            Assert.That(parsedUri, Is.EqualTo(uri));
        }

        [Test]
        public void TryParseDoubleAndFloat_Utf8_NamedLiterals_AndInvalid()
        {
            var plusInf = Utf8("""
                "+Infinity"
                """);
            var inf = Utf8("""
                "Infinity"
                """);
            var minusInf = Utf8("""
                "-Infinity"
                """);
            var nan = Utf8("""
                "NaN"
                """);
            var plusNaN = Utf8("""
                "+NaN"
                """);
            var minusNaN = Utf8("""
                "-NaN"
                """);
            var unquotedPlus = Utf8("+123");

            // Double - valid named literals
            int idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(plusInf, ref idx, out double d), Is.True);
            Assert.That(double.IsPositiveInfinity(d), Is.True);
            Assert.That(idx, Is.EqualTo(plusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(inf, ref idx, out d), Is.True);
            Assert.That(double.IsPositiveInfinity(d), Is.True);
            Assert.That(idx, Is.EqualTo(inf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(minusInf, ref idx, out d), Is.True);
            Assert.That(double.IsNegativeInfinity(d), Is.True);
            Assert.That(idx, Is.EqualTo(minusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(nan, ref idx, out d), Is.True);
            Assert.That(double.IsNaN(d), Is.True);
            Assert.That(idx, Is.EqualTo(nan.Length));

            // Double - rejected literals
            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(plusNaN, ref idx, out d), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(minusNaN, ref idx, out d), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(unquotedPlus, ref idx, out d), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // Float - valid named literals
            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(plusInf, ref idx, out float f), Is.True);
            Assert.That(float.IsPositiveInfinity(f), Is.True);
            Assert.That(idx, Is.EqualTo(plusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(inf, ref idx, out f), Is.True);
            Assert.That(float.IsPositiveInfinity(f), Is.True);
            Assert.That(idx, Is.EqualTo(inf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(minusInf, ref idx, out f), Is.True);
            Assert.That(float.IsNegativeInfinity(f), Is.True);
            Assert.That(idx, Is.EqualTo(minusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(nan, ref idx, out f), Is.True);
            Assert.That(float.IsNaN(f), Is.True);
            Assert.That(idx, Is.EqualTo(nan.Length));

            // Float - rejected literals
            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(plusNaN, ref idx, out f), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(minusNaN, ref idx, out f), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(unquotedPlus, ref idx, out f), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }
    }
}

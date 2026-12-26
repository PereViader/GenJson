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

        [TestCase(""" "a" """, 'a')]
        [TestCase(""" "\"" """, '"')]
        [TestCase(""" "\\" """, '\\')]
        [TestCase(""" "\/" """, '/')]
        [TestCase(""" "\b" """, '\b')]
        [TestCase(""" "\f" """, '\f')]
        [TestCase(""" "\n" """, '\n')]
        [TestCase(""" "\r" """, '\r')]
        [TestCase(""" "\t" """, '\t')]
        [TestCase(""" "\u0000" """, '\0')]
        [TestCase(""" "\u0041" """, 'A')]
        [TestCase(""" "\u00e9" """, 'é')]
        [TestCase(""" "\u00E9" """, 'é')]
        [TestCase(""" "\u4E2D" """, '中')]
        [TestCase(""" "é" """, 'é')]
        [TestCase(""" "中" """, '中')]
        public void TryParseChar_Utf8_ValidCharsAndEscapes_Succeeds(string paddedJson, char expected)
        {
            var json = Utf8(paddedJson.Trim());
            int index = 0;
            Assert.That(GenJsonParser.TryParseChar(json, ref index, out char c), Is.True);
            Assert.That(c, Is.EqualTo(expected));
            Assert.That(index, Is.EqualTo(json.Length));

            var paddedBytes = Utf8(paddedJson);
            index = 1;
            Assert.That(GenJsonParser.TryParseChar(paddedBytes, ref index, out char? nc), Is.True);
            Assert.That(nc, Is.EqualTo(expected));
            Assert.That(index, Is.EqualTo(1 + json.Length));
        }

        [TestCase(new byte[] { (byte)'"', 0xC2, 0x80, (byte)'"' }, '\u0080')]
        [TestCase(new byte[] { (byte)'"', 0xC3, 0xA9, (byte)'"' }, 'é')]
        [TestCase(new byte[] { (byte)'"', 0xDF, 0xBF, (byte)'"' }, '\u07FF')]
        [TestCase(new byte[] { (byte)'"', 0xE0, 0xA0, 0x80, (byte)'"' }, '\u0800')]
        [TestCase(new byte[] { (byte)'"', 0xE4, 0xB8, 0xAD, (byte)'"' }, '中')]
        [TestCase(new byte[] { (byte)'"', 0xED, 0x9F, 0xBF, (byte)'"' }, '\uD7FF')]
        [TestCase(new byte[] { (byte)'"', 0xEE, 0x80, 0x80, (byte)'"' }, '\uE000')]
        [TestCase(new byte[] { (byte)'"', 0xEF, 0xBF, 0xBF, (byte)'"' }, '\uFFFF')]
        public void TryParseChar_Utf8_BmpBoundaryBytes_Succeeds(byte[] json, char expected)
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseChar(json, ref index, out char c), Is.True);
            Assert.That(c, Is.EqualTo(expected));
            Assert.That(index, Is.EqualTo(json.Length));

            index = 0;
            Assert.That(GenJsonParser.TryParseChar(json, ref index, out char? nc), Is.True);
            Assert.That(nc, Is.EqualTo(expected));
            Assert.That(index, Is.EqualTo(json.Length));
        }

        [TestCase(""" "" """)]
        [TestCase(""" "ab" """)]
        [TestCase(""" "aé" """)]
        [TestCase(""" "éa" """)]
        [TestCase(""" "\na" """)]
        [TestCase(""" "\u0041a" """)]
        [TestCase(""" "\u0041\u0042" """)]
        [TestCase(""" "😀" """)]
        [TestCase(""" "\uD83D\uDE00" """)]
        [TestCase(""" "\x" """)]
        [TestCase(""" "\u00ZZ" """)]
        [TestCase(""" "unterminated """)]
        public void TryParseChar_Utf8_InvalidInputs_ReturnsFalseAndRestoresIndexAndResult(string paddedJson)
        {
            var bytes = Utf8(paddedJson);
            const int startIndex = 1;

            int index = startIndex;
            char c = 'Z';
            Assert.That(GenJsonParser.TryParseChar(bytes, ref index, out c), Is.False);
            Assert.That(c, Is.EqualTo(default(char)));
            Assert.That(index, Is.EqualTo(startIndex));

            index = startIndex;
            char? nc = 'Z';
            Assert.That(GenJsonParser.TryParseChar(bytes, ref index, out nc), Is.False);
            Assert.That(nc, Is.Null);
            Assert.That(index, Is.EqualTo(startIndex));
        }

        [TestCase(new byte[] { (byte)' ', (byte)'"', 0x80, (byte)'"' })] // lone continuation byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xFF, (byte)'"' })] // invalid single byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xC0, 0xAF, (byte)'"' })] // overlong 2-byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xC1, 0xBF, (byte)'"' })] // overlong 2-byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xC3, 0x41, (byte)'"' })] // invalid 2nd byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xE0, 0x9F, 0xBF, (byte)'"' })] // overlong 3-byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xED, 0xA0, 0x80, (byte)'"' })] // UTF-8 surrogate U+D800
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xED, 0xBF, 0xBF, (byte)'"' })] // UTF-8 surrogate U+DFFF
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xE4, 0x41, 0xAD, (byte)'"' })] // invalid 2nd byte in 3-byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xE4, 0xB8, 0x41, (byte)'"' })] // invalid 3rd byte in 3-byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xF0, 0x9F, 0x98, (byte)'"' })] // truncated 4-byte
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xF0, 0x9F, 0x98, 0x80, (byte)'"' })] // 4-byte emoji
        [TestCase(new byte[] { (byte)' ', (byte)'"', 0xC3, 0xA9, (byte)'a', (byte)'"' })] // valid 2-byte + ASCII
        public void TryParseChar_Utf8_InvalidOrNonBmpSequences_ReturnsFalseAndRestoresIndex(byte[] bytes)
        {
            const int startIndex = 1;

            int index = startIndex;
            char c = 'Z';
            Assert.That(GenJsonParser.TryParseChar(bytes, ref index, out c), Is.False);
            Assert.That(c, Is.EqualTo(default(char)));
            Assert.That(index, Is.EqualTo(startIndex));

            index = startIndex;
            char? nc = 'Z';
            Assert.That(GenJsonParser.TryParseChar(bytes, ref index, out nc), Is.False);
            Assert.That(nc, Is.Null);
            Assert.That(index, Is.EqualTo(startIndex));
        }

        [TestCase(""" "a" """)]
        [TestCase(""" "\n" """)]
        [TestCase(""" "\u4E2D" """)]
        [TestCase(""" "é" """)]
        [TestCase(""" "中" """)]
        [TestCase(""" "😀" """)]
        [TestCase(""" "ab" """)]
        public void TryParseChar_Utf8_DoesNotAllocate(string paddedJson)
        {
            ReadOnlySpan<byte> span = Utf8(paddedJson.Trim());

            for (int i = 0; i < 1000; i++)
            {
                int idx = 0;
                GenJsonParser.TryParseChar(span, ref idx, out char _);
                idx = 0;
                GenJsonParser.TryParseChar(span, ref idx, out char? _);
            }

            long minAlloc = long.MaxValue;
            for (int retry = 0; retry < 10; retry++)
            {
                int idx1 = 0;
                int idx2 = 0;
                long before = GC.GetAllocatedBytesForCurrentThread();
                GenJsonParser.TryParseChar(span, ref idx1, out char _);
                GenJsonParser.TryParseChar(span, ref idx2, out char? _);
                long diff = GC.GetAllocatedBytesForCurrentThread() - before;
                if (diff < minAlloc) minAlloc = diff;
            }

            Assert.That(minAlloc, Is.EqualTo(0));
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

        [Test]
        public void TryParseNumerics_Utf8_QuotedNumbers_ValidAndInvalid()
        {
            var json = Utf8("""{"i":"-42","ui":"42","s":"-32768","us":"65535","b":"255"}""");

            int idx = 5;
            Assert.That(GenJsonParser.TryParseInt(json, ref idx, out int i), Is.True);
            Assert.That(i, Is.EqualTo(-42));
            Assert.That(idx, Is.EqualTo(10));

            idx = 5;
            Assert.That(GenJsonParser.TryParseInt(json, ref idx, out int? ni), Is.True);
            Assert.That(ni, Is.EqualTo(-42));
            Assert.That(idx, Is.EqualTo(10));

            idx = 16;
            Assert.That(GenJsonParser.TryParseUInt(json, ref idx, out uint ui), Is.True);
            Assert.That(ui, Is.EqualTo(42u));
            Assert.That(idx, Is.EqualTo(20));

            idx = 16;
            Assert.That(GenJsonParser.TryParseUInt(json, ref idx, out uint? nui), Is.True);
            Assert.That(nui, Is.EqualTo(42u));
            Assert.That(idx, Is.EqualTo(20));

            idx = 25;
            Assert.That(GenJsonParser.TryParseShort(json, ref idx, out short s), Is.True);
            Assert.That(s, Is.EqualTo(short.MinValue));
            Assert.That(idx, Is.EqualTo(33));

            idx = 25;
            Assert.That(GenJsonParser.TryParseShort(json, ref idx, out short? ns), Is.True);
            Assert.That(ns, Is.EqualTo(short.MinValue));
            Assert.That(idx, Is.EqualTo(33));

            idx = 39;
            Assert.That(GenJsonParser.TryParseUShort(json, ref idx, out ushort us), Is.True);
            Assert.That(us, Is.EqualTo(ushort.MaxValue));
            Assert.That(idx, Is.EqualTo(46));

            idx = 39;
            Assert.That(GenJsonParser.TryParseUShort(json, ref idx, out ushort? nus), Is.True);
            Assert.That(nus, Is.EqualTo(ushort.MaxValue));
            Assert.That(idx, Is.EqualTo(46));

            idx = 51;
            Assert.That(GenJsonParser.TryParseByte(json, ref idx, out byte b), Is.True);
            Assert.That(b, Is.EqualTo(byte.MaxValue));
            Assert.That(idx, Is.EqualTo(56));

            idx = 51;
            Assert.That(GenJsonParser.TryParseByte(json, ref idx, out byte? nb), Is.True);
            Assert.That(nb, Is.EqualTo(byte.MaxValue));
            Assert.That(idx, Is.EqualTo(56));

            var invalidInputs = new[]
            {
                """
                "abc"
                """,
                """
                ""
                """,
                """
                "-"
                """,
                """
                "42a"
                """,
                """
                "42
                """
            };

            foreach (var raw in invalidInputs)
            {
                var input = Utf8(raw);
                idx = 0;
                Assert.That(GenJsonParser.TryParseInt(input, ref idx, out int badI), Is.False, raw);
                Assert.That(badI, Is.EqualTo(0));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseUInt(input, ref idx, out uint badUi), Is.False, raw);
                Assert.That(badUi, Is.EqualTo(0u));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseShort(input, ref idx, out short badS), Is.False, raw);
                Assert.That(badS, Is.EqualTo((short)0));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseUShort(input, ref idx, out ushort badUs), Is.False, raw);
                Assert.That(badUs, Is.EqualTo((ushort)0));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseByte(input, ref idx, out byte badB), Is.False, raw);
                Assert.That(badB, Is.EqualTo((byte)0));
                Assert.That(idx, Is.EqualTo(0));
            }

            // Signed negative rejected for unsigned types
            var neg = Utf8("""
                "-1"
                """);
            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt(neg, ref idx, out uint? negUi), Is.False);
            Assert.That(negUi, Is.Null);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort(neg, ref idx, out ushort? negUs), Is.False);
            Assert.That(negUs, Is.Null);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte(neg, ref idx, out byte? negB), Is.False);
            Assert.That(negB, Is.Null);
            Assert.That(idx, Is.EqualTo(0));

            // Overflow in quotes
            idx = 0;
            Assert.That(GenJsonParser.TryParseInt(Utf8("""
                "2147483648"
                """), ref idx, out int _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt(Utf8("""
                "4294967296"
                """), ref idx, out uint _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort(Utf8("""
                "32768"
                """), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort(Utf8("""
                "-32769"
                """), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort(Utf8("""
                "65536"
                """), ref idx, out ushort _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte(Utf8("""
                "256"
                """), ref idx, out byte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }

        [Test]
        public void TryParseSpanHelpers_Utf8_FailureRestoresIndex()
        {
            var longInvalidVersion = "{\"k\":\"" + new string('x', 80) + "\"}";
            var inputs = new[]
            {
                """{"k":"not-a-valid-value"}""",
                """{"k":"bad\nvalue"}""",
                """{"k":"unclosed""",
                """{"k":"bad\xesc"}""",
                longInvalidVersion
            };

            foreach (var raw in inputs)
            {
                var json = Utf8(raw);

                int idx = 5;
                Assert.That(GenJsonParser.TryParseGuid(json, ref idx, out Guid g), Is.False, raw);
                Assert.That(g, Is.EqualTo(default(Guid)));
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseGuid(json, ref idx, out Guid? ng), Is.False, raw);
                Assert.That(ng, Is.Null);
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTime(json, ref idx, out DateTime dt), Is.False, raw);
                Assert.That(dt, Is.EqualTo(default(DateTime)));
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTime(json, ref idx, out DateTime? ndt), Is.False, raw);
                Assert.That(ndt, Is.Null);
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTimeOffset(json, ref idx, out DateTimeOffset dto), Is.False, raw);
                Assert.That(dto, Is.EqualTo(default(DateTimeOffset)));
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTimeOffset(json, ref idx, out DateTimeOffset? ndto), Is.False, raw);
                Assert.That(ndto, Is.Null);
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseTimeSpan(json, ref idx, out TimeSpan ts), Is.False, raw);
                Assert.That(ts, Is.EqualTo(default(TimeSpan)));
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseTimeSpan(json, ref idx, out TimeSpan? nts), Is.False, raw);
                Assert.That(nts, Is.Null);
                Assert.That(idx, Is.EqualTo(5), raw);

                idx = 5;
                Assert.That(GenJsonParser.TryParseVersion(json, ref idx, out Version? v), Is.False, raw);
                Assert.That(v, Is.Null);
                Assert.That(idx, Is.EqualTo(5), raw);
            }

            var invalidUris = new[]
            {
                """{"k":"http://[::1"}""",
                """{"k":"http://[::1\n"}""",
                """{"k":"unclosed""",
                """{"k":"bad\xesc"}"""
            };

            foreach (var raw in invalidUris)
            {
                var json = Utf8(raw);
                int idx = 5;
                Assert.That(GenJsonParser.TryParseUri(json, ref idx, out Uri? u), Is.False, raw);
                Assert.That(u, Is.Null);
                Assert.That(idx, Is.EqualTo(5), raw);
            }
        }

        [Test]
        public void TryParseNull_Utf8_RequiresDelimiterOrEof()
        {
            foreach (var valid in new[] { "null", "null,", "null}", "null]" })
            {
                int idx = 0;
                Assert.That(GenJsonParser.TryParseNull(Utf8(valid), ref idx), Is.True, valid);
                Assert.That(idx, Is.EqualTo(4), valid);
            }

            foreach (var invalid in new[] { "nullx", "null1", "null ", "nul" })
            {
                int idx = 0;
                Assert.That(GenJsonParser.TryParseNull(Utf8(invalid), ref idx), Is.False, invalid);
                Assert.That(idx, Is.EqualTo(0), invalid);
            }

            int nonZero = 5;
            Assert.That(GenJsonParser.TryParseNull(Utf8("""{"a":nullx}"""), ref nonZero), Is.False);
            Assert.That(nonZero, Is.EqualTo(5));
        }

        [Test]
        public void TrySkipValue_Utf8_LiteralBoundsAndValidation()
        {
            var validCases = new[]
            {
                ("true", 4),
                ("true,", 4),
                ("false", 5),
                ("false}", 5),
                ("null", 4),
                ("null]", 4)
            };

            foreach (var (raw, expectedIndex) in validCases)
            {
                int idx = 0;
                Assert.That(GenJsonParser.TrySkipValue(Utf8(raw), ref idx), Is.True, raw);
                Assert.That(idx, Is.EqualTo(expectedIndex), raw);
            }

            var invalidCases = new[]
            {
                "t", "tr", "tru", "txyz", "truE", "truex", "true1",
                "f", "fa", "fal", "fals", "fxyz", "falsE", "falsey", "false1",
                "n", "nu", "nul", "nxyz", "nulL", "nullx", "null1"
            };

            foreach (var raw in invalidCases)
            {
                int idx = 0;
                Assert.That(GenJsonParser.TrySkipValue(Utf8(raw), ref idx), Is.False, raw);
                Assert.That(idx, Is.EqualTo(0), raw);
            }
        }

        [Test]
        public void MatchesKey_Utf8_InvalidEscape_ReturnsFalseAndRestoresIndex()
        {
            var cases = new[]
            {
                ("""{"a\xb":1}""", "axb"),
                ("""{"\q":1}""", "q"),
                ("""{"\a":1}""", "a"),
                ("""{"\'":1}""", "'")
            };

            foreach (var (raw, expected) in cases)
            {
                var json = Utf8(raw);
                var expectedUtf8 = Utf8(expected);

                int idx = 1;
                Assert.That(GenJsonParser.MatchesKey(json, ref idx, expected), Is.False, raw);
                Assert.That(idx, Is.EqualTo(1), raw);

                idx = 1;
                Assert.That(GenJsonParser.MatchesKey(json, ref idx, expected, expectedUtf8), Is.False, raw);
                Assert.That(idx, Is.EqualTo(1), raw);
            }
        }

        [Test]
        public void TryParse_Utf8_EscapedAndFallback_CorrectnessAndZeroStringAlloc()
        {
            var expectedGuid = Guid.Parse("12345678-1234-1234-1234-1234567890ab");
            var fallbackGuid = Utf8(""" "{12345678-1234-1234-1234-1234567890ab}" """.Trim());
            var escapedGuid = Utf8(""" "\u007b12345678-1234-1234-1234-1234567890ab\u007d" """.Trim());
            var longEscapedGuid = Utf8("\"" + new string(' ', 140) + """\u007b12345678-1234-1234-1234-1234567890ab\u007d""" + "\"");

            var expectedDt = new DateTime(2025, 5, 30, 22, 0, 0, DateTimeKind.Utc);
            var fallbackDt = Utf8(""" "2025-05-30 22:00:00Z" """.Trim());
            var escapedDt = Utf8(""" "2025-05-30T22\u003a00\u003a00.0000000Z" """.Trim());
            var longFallbackDt = Utf8("\"" + new string(' ', 140) + "2025-05-30 22:00:00Z\"");

            var expectedDto = new DateTimeOffset(2025, 5, 30, 22, 0, 0, TimeSpan.FromHours(2));
            var fallbackDto = Utf8(""" "2025-05-30 22:00:00+02:00" """.Trim());
            var escapedDto = Utf8(""" "2025-05-30T22\u003a00\u003a00.0000000+02\u003a00" """.Trim());
            var longFallbackDto = Utf8("\"" + new string(' ', 140) + "2025-05-30 22:00:00+02:00\"");

            var expectedTs = new TimeSpan(1, 2, 3, 4);
            var fallbackTs = Utf8(""" " 1.02:03:04 " """.Trim());
            var escapedTs = Utf8(""" "1.02\u003a03\u003a04" """.Trim());
            var longFallbackTs = Utf8("\"" + new string(' ', 140) + "1.02:03:04\"");

            var expectedVer = new Version(1, 2, 3, 4);
            var verJson = Utf8(""" "1.2.3.4" """.Trim());
            var escapedVer = Utf8(""" "1\u002e2\u002e3\u002e4" """.Trim());
            var longVerJson = Utf8("\"" + new string(' ', 140) + "1.2.3.4\"");
            var verSpan = Utf8("1.2.3.4");
            var longVerSpan = Utf8(new string(' ', 140) + "1.2.3.4");
            var invalidVerSpan = Utf8("not-a-version");
            var longInvalidVerSpan = Utf8(new string(' ', 140) + "not-a-version");

            // Correctness
            int idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(fallbackGuid, ref idx, out Guid g), Is.True);
            Assert.That(g, Is.EqualTo(expectedGuid));
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(escapedGuid, ref idx, out g), Is.True);
            Assert.That(g, Is.EqualTo(expectedGuid));
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(longEscapedGuid, ref idx, out g), Is.True);
            Assert.That(g, Is.EqualTo(expectedGuid));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(fallbackDt, ref idx, out DateTime dt), Is.True);
            Assert.That(dt, Is.EqualTo(expectedDt));
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(escapedDt, ref idx, out dt), Is.True);
            Assert.That(dt, Is.EqualTo(expectedDt));
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(longFallbackDt, ref idx, out dt), Is.True);
            Assert.That(dt, Is.EqualTo(expectedDt));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(fallbackDto, ref idx, out DateTimeOffset dto), Is.True);
            Assert.That(dto, Is.EqualTo(expectedDto));
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(escapedDto, ref idx, out dto), Is.True);
            Assert.That(dto, Is.EqualTo(expectedDto));
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(longFallbackDto, ref idx, out dto), Is.True);
            Assert.That(dto, Is.EqualTo(expectedDto));

            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(fallbackTs, ref idx, out TimeSpan ts), Is.True);
            Assert.That(ts, Is.EqualTo(expectedTs));
            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(escapedTs, ref idx, out ts), Is.True);
            Assert.That(ts, Is.EqualTo(expectedTs));
            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(longFallbackTs, ref idx, out ts), Is.True);
            Assert.That(ts, Is.EqualTo(expectedTs));

            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(escapedVer, ref idx, out Version? v), Is.True);
            Assert.That(v, Is.EqualTo(expectedVer));
            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(longVerJson, ref idx, out v), Is.True);
            Assert.That(v, Is.EqualTo(expectedVer));
            Assert.That(GenJsonParser.TryParseVersionSpan(verSpan, out v), Is.True);
            Assert.That(v, Is.EqualTo(expectedVer));
            Assert.That(GenJsonParser.TryParseVersionSpan(longVerSpan, out v), Is.True);
            Assert.That(v, Is.EqualTo(expectedVer));
            Assert.That(GenJsonParser.TryParseVersionSpan(invalidVerSpan, out v), Is.False);
            Assert.That(GenJsonParser.TryParseVersionSpan(longInvalidVerSpan, out v), Is.False);

            // Warm-up (also primes ArrayPool<char>.Shared)
            for (int i = 0; i < 64; i++)
            {
                idx = 0; GenJsonParser.TryParseGuid(fallbackGuid, ref idx, out g);
                idx = 0; GenJsonParser.TryParseGuid(escapedGuid, ref idx, out g);
                idx = 0; GenJsonParser.TryParseGuid(longEscapedGuid, ref idx, out g);
                idx = 0; GenJsonParser.TryParseDateTime(fallbackDt, ref idx, out dt);
                idx = 0; GenJsonParser.TryParseDateTime(escapedDt, ref idx, out dt);
                idx = 0; GenJsonParser.TryParseDateTime(longFallbackDt, ref idx, out dt);
                idx = 0; GenJsonParser.TryParseDateTimeOffset(fallbackDto, ref idx, out dto);
                idx = 0; GenJsonParser.TryParseDateTimeOffset(escapedDto, ref idx, out dto);
                idx = 0; GenJsonParser.TryParseDateTimeOffset(longFallbackDto, ref idx, out dto);
                idx = 0; GenJsonParser.TryParseTimeSpan(fallbackTs, ref idx, out ts);
                idx = 0; GenJsonParser.TryParseTimeSpan(escapedTs, ref idx, out ts);
                idx = 0; GenJsonParser.TryParseTimeSpan(longFallbackTs, ref idx, out ts);
                GenJsonParser.TryParseVersionSpan(invalidVerSpan, out v);
                GenJsonParser.TryParseVersionSpan(longInvalidVerSpan, out v);
                idx = 0; GenJsonParser.TryParseVersion(verJson, ref idx, out v);
                idx = 0; GenJsonParser.TryParseVersion(escapedVer, ref idx, out v);
                idx = 0; GenJsonParser.TryParseVersion(longVerJson, ref idx, out v);
                GenJsonParser.TryParseVersionSpan(verSpan, out v);
                GenJsonParser.TryParseVersionSpan(longVerSpan, out v);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseGuid(fallbackGuid, ref idx, out g);
            idx = 0; GenJsonParser.TryParseGuid(escapedGuid, ref idx, out g);
            idx = 0; GenJsonParser.TryParseGuid(longEscapedGuid, ref idx, out g);
            idx = 0; GenJsonParser.TryParseDateTime(fallbackDt, ref idx, out dt);
            idx = 0; GenJsonParser.TryParseDateTime(escapedDt, ref idx, out dt);
            idx = 0; GenJsonParser.TryParseDateTime(longFallbackDt, ref idx, out dt);
            idx = 0; GenJsonParser.TryParseDateTimeOffset(fallbackDto, ref idx, out dto);
            idx = 0; GenJsonParser.TryParseDateTimeOffset(escapedDto, ref idx, out dto);
            idx = 0; GenJsonParser.TryParseDateTimeOffset(longFallbackDto, ref idx, out dto);
            idx = 0; GenJsonParser.TryParseTimeSpan(fallbackTs, ref idx, out ts);
            idx = 0; GenJsonParser.TryParseTimeSpan(escapedTs, ref idx, out ts);
            idx = 0; GenJsonParser.TryParseTimeSpan(longFallbackTs, ref idx, out ts);
            GenJsonParser.TryParseVersionSpan(invalidVerSpan, out v);
            GenJsonParser.TryParseVersionSpan(longInvalidVerSpan, out v);
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(after - before, Is.EqualTo(0));

            // Valid Version allocates the Version object only (no intermediate string)
            long beforeBase = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseVersion(verJson, ref idx, out v);
            long baseAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeBase;

            long beforeEscaped = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseVersion(escapedVer, ref idx, out v);
            long escapedAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeEscaped;
            Assert.That(escapedAlloc, Is.EqualTo(baseAlloc));

            long beforeLong = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseVersion(longVerJson, ref idx, out v);
            long longAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeLong;
            Assert.That(longAlloc, Is.EqualTo(baseAlloc));

            long beforeSpan = GC.GetAllocatedBytesForCurrentThread();
            GenJsonParser.TryParseVersionSpan(verSpan, out v);
            long spanAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeSpan;
            Assert.That(spanAlloc, Is.EqualTo(baseAlloc));

            long beforeLongSpan = GC.GetAllocatedBytesForCurrentThread();
            GenJsonParser.TryParseVersionSpan(longVerSpan, out v);
            long longSpanAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeLongSpan;
            Assert.That(longSpanAlloc, Is.EqualTo(baseAlloc));
        }
    }
}

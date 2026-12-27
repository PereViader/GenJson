using NUnit.Framework;
using System;

namespace GenJson.Tests
{
    [TestFixture]
    public class GenJsonParserTests
    {
        [Test]
        public void TryParseString_ParsesSimpleString()
        {
            var json = "\"hello\"".AsSpan();
            int index = 0;
            var success = GenJsonParser.TryParseString(json, ref index, out var result);
            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo("hello"));
            Assert.That(index, Is.EqualTo(json.Length));
        }

        [Test]
        public void TryParseString_ParsesEscapedString()
        {
            var json = "\"hello \\\"world\\\"\"".AsSpan();
            int index = 0;
            var success = GenJsonParser.TryParseString(json, ref index, out var result);
            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo("hello \"world\""));
        }

        [Test]
        public void TryParseString_ParsesAllEscapes()
        {
            var json = "\"hello\\n\\r\\t\\b\\f\\/\\\\\\u0031world\"".AsSpan();
            int index = 0;
            var success = GenJsonParser.TryParseString(json, ref index, out var result);
            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo("hello\n\r\t\b\f/\\1world"));

            // UnescapeString directly for long string fallback (>128 chars)
            var longStrObj = new System.Text.StringBuilder("\"");
            var expectedStr = new System.Text.StringBuilder();
            for (int i = 0; i < 200; i++)
            {
                longStrObj.Append("\\n");
                expectedStr.Append("\n");
            }
            longStrObj.Append("\"");
            index = 0;
            Assert.That(GenJsonParser.TryParseString(longStrObj.ToString().AsSpan(), ref index, out var longRes), Is.True);
            Assert.That(longRes, Is.EqualTo(expectedStr.ToString()));
        }

        [Test]
        public void TryParseString_ParsesSingleUnicodeEscape()
        {
            var json = "\"\\u0041\"".AsSpan(); // 'A'
            int index = 0;
            var success = GenJsonParser.TryParseString(json, ref index, out var result);
            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo("A"));
        }

        [Test]
        public void TryParseString_ParsesSurrogatePair()
        {
            var json = "\"potato\\uD83D\\uDE01banana\"".AsSpan();
            int index = 0;
            var success = GenJsonParser.TryParseString(json, ref index, out var result);
            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo("potato😁banana"));
        }

        [Test]
        public void TryParseString_HandlesEscapedQuotesMidString()
        {
            // The JSON literal: "The cat said \"Meow\" and ran away"
            var json = "\"The cat said \\\"Meow\\\" and ran away\"".AsSpan();
            int index = 0;

            var success = GenJsonParser.TryParseString(json, ref index, out var result);

            // The original code would fail this by returning "The cat said "
            // and leaving index at the first \"
            Assert.That(success, Is.True, "Parser should succeed");
            Assert.That(result, Is.EqualTo("The cat said \"Meow\" and ran away"), "Result should contain the full unescaped string");
            Assert.That(index, Is.EqualTo(json.Length), "Index should be at the end of the JSON string");
        }

        [Test]
        public void TryParseString_MalformedUnicode_ReturnsFalse()
        {
            // The escape is missing digits and the closing quote
            var json = "\"test \\u00".AsSpan();
            int index = 0;

            // This should NOT throw ArgumentOutOfRangeException
            bool success = GenJsonParser.TryParseString(json, ref index, out var result);

            Assert.That(success, Is.False, "Parser should return false for truncated escapes.");
        }

        [Test]
        public void TryParseString_HandlesEscapesAtEnd()
        {
            // JSON: "Standard escape: \\"
            // The backslash is escaped by another backslash.
            var json = "\"Standard escape: \\\\\"".AsSpan();
            int index = 0;

            var success = GenJsonParser.TryParseString(json, ref index, out var result);

            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo("Standard escape: \\"));
            Assert.That(index, Is.EqualTo(json.Length), "Should consume the entire JSON string");
        }

        [Test]
        public void TryParseString_InvalidEscapes_ReturnsFalse()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseString("\"hello \\".AsSpan(), ref index, out _), Is.False); // Incomplete escape at end

            index = 0;
            // Unescaped control characters < 32 inside strings are technically invalid per JSON spec,
            // but parser allows parsing them anyway. However, it fails if it starts with quote and ends randomly.
            Assert.That(GenJsonParser.TryParseString("\"hello \n".AsSpan(), ref index, out _), Is.False);
        }

        [Test]
        public void TryParseString_InvalidJsonEscape_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseString("\"\\x\"".AsSpan(), ref index, out _), Is.False);
        }

        [Test]
        public void TryParseString_MalformedUnicodeWithNonHexDigits_ReturnsFalse()
        {
            int index = 0;

            Assert.DoesNotThrow(() =>
            {
                Assert.That(GenJsonParser.TryParseString("\"\\u00ZZ\"".AsSpan(), ref index, out _), Is.False);
            });
        }

        [Test]
        public void TryParseString_RawControlCharacter_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseString("\"hello\nworld\"".AsSpan(), ref index, out _), Is.False);
        }

        [Test]
        public void TryParseInt_ParsesIntegers()
        {
            var cases = new[] { ("123", 123), ("-123", -123), ("0", 0), ("2147483647", int.MaxValue), ("-2147483648", int.MinValue) };
            foreach (var (input, expected) in cases)
            {
                int index = 0;
                var success = GenJsonParser.TryParseInt(input.AsSpan(), ref index, out int result);
                Assert.That(success, Is.True);
                Assert.That(result, Is.EqualTo(expected));
            }
        }

        [Test]
        public void TryParseNumerics_Nullable_Invalid()
        {
            var json = "abc".AsSpan();
            int index = 0;

            Assert.That(GenJsonParser.TryParseUInt(json, ref index, out uint? ui), Is.False);
            Assert.That(GenJsonParser.TryParseShort(json, ref index, out short? s), Is.False);
            Assert.That(GenJsonParser.TryParseUShort(json, ref index, out ushort? us), Is.False);
            Assert.That(GenJsonParser.TryParseByte(json, ref index, out byte? b), Is.False);
            Assert.That(GenJsonParser.TryParseSByte(json, ref index, out sbyte? sb), Is.False);
            Assert.That(GenJsonParser.TryParseULong(json, ref index, out ulong? ul), Is.False);
            Assert.That(GenJsonParser.TryParseDouble(json, ref index, out double? d), Is.False);
            Assert.That(GenJsonParser.TryParseFloat(json, ref index, out float? f), Is.False);
            Assert.That(GenJsonParser.TryParseDecimal(json, ref index, out decimal? dec), Is.False);
        }

        [Test]
        public void TryParseBoolean_ParsesBooleans()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("true".AsSpan(), ref index, out bool t), Is.True);
            Assert.That(t, Is.True);

            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("false".AsSpan(), ref index, out bool f), Is.True);
            Assert.That(f, Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("true".AsSpan(), ref index, out bool? nt), Is.True);
            Assert.That(nt, Is.True);

            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("false".AsSpan(), ref index, out bool? nf), Is.True);
            Assert.That(nf, Is.False);
        }

        [Test]
        public void MatchesKey_MatchesCorrectKey()
        {
            var json = "\"key\":123".AsSpan();
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key"), Is.True);
            Assert.That(json[index], Is.EqualTo(':'));
        }

        [Test]
        public void MatchesKey_DoesNotMatchWrongKey()
        {
            var json = "\"other\":123".AsSpan();
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key"), Is.False);
            Assert.That(index, Is.EqualTo(0)); // Should reset index
        }

        [Test]
        public void MatchesKey_HandlesEscapedKey()
        {
            var json = "\"k\\u0065y\":123".AsSpan(); // "key"
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key"), Is.True);
        }

        [Test]
        public void MatchesKey_HandlesAllEscapedKey()
        {
            var json = "\"all\\n\\r\\t\\b\\f\\/\\\\\\u0031world\":123".AsSpan();
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "all\n\r\t\b\f/\\1world"), Is.True);
        }

        [Test]
        public void MatchesKey_ByteSpan_MatchesCorrectKey()
        {
            var json = System.Text.Encoding.UTF8.GetBytes("\"key\":123").AsSpan();
            var expectedUtf8 = System.Text.Encoding.UTF8.GetBytes("key").AsSpan();
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key", expectedUtf8), Is.True);
            Assert.That(json[index], Is.EqualTo((byte)':'));
        }

        [Test]
        public void MatchesKey_ByteSpan_DoesNotMatchWrongKey()
        {
            var json = System.Text.Encoding.UTF8.GetBytes("\"other\":123").AsSpan();
            var expectedUtf8 = System.Text.Encoding.UTF8.GetBytes("key").AsSpan();
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key", expectedUtf8), Is.False);
            Assert.That(index, Is.EqualTo(0)); // Should reset index
        }

        [Test]
        public void MatchesKey_ByteSpan_HandlesEscapedKeyFallback()
        {
            // The JSON contains the escaped unicode character for 'e' in "key"
            var json = System.Text.Encoding.UTF8.GetBytes("\"k\\u0065y\":123").AsSpan();
            var expectedUtf8 = System.Text.Encoding.UTF8.GetBytes("key").AsSpan();
            int index = 0;

            // This tests that the fast-path SequenceEqual fails and the slow-path
            // correctly decodes the escaped value!
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "key", expectedUtf8), Is.True);
        }

        [Test]
        public void MatchesKey_ByteSpan_HandlesQuoteEscapedKeyFallback()
        {
            // The JSON contains: "my\"key":123
            var json = System.Text.Encoding.UTF8.GetBytes("\"my\\\"key\":123").AsSpan();
            var expectedUtf8 = System.Text.Encoding.UTF8.GetBytes("my\"key").AsSpan();
            int index = 0;

            // This tests that the fast path avoids incorrectly jumping ahead due to early quotes
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "my\"key", expectedUtf8), Is.True);
        }

        [Test]
        public void MatchesKey_ByteSpan_HandlesSurrogatePairKeyFallback()
        {
            // The JSON contains the escaped unicode character for an emoji surrogate pair 😁
            var json = System.Text.Encoding.UTF8.GetBytes("\"m\\uD83D\\uDE01y\":123").AsSpan();
            var expectedUtf8 = System.Text.Encoding.UTF8.GetBytes("m😁y").AsSpan();
            int index = 0;

            // This tests that the fallback correctly handles 4-byte surrogate characters
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "m😁y", expectedUtf8), Is.True);
            Assert.That(index, Is.GreaterThan(0));
            Assert.That(json[index], Is.EqualTo((byte)':'));
        }

        [Test]
        public void MatchesKey_ByteSpan_HandlesAllEscapedKey()
        {
            var json = System.Text.Encoding.UTF8.GetBytes("\"all\\n\\r\\t\\b\\f\\/\\\\\\u0031world\":123").AsSpan();
            var expectedUtf8 = System.Text.Encoding.UTF8.GetBytes("all\n\r\t\b\f/\\1world").AsSpan();
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey(json, ref index, "all\n\r\t\b\f/\\1world", expectedUtf8), Is.True);

            var jsonErr = System.Text.Encoding.UTF8.GetBytes("\"all\\n\\u003Z\":123").AsSpan();
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(jsonErr, ref index, "all\n1", System.Text.Encoding.UTF8.GetBytes("all\n1").AsSpan()), Is.False); // invalid hex

            var jsonErr2 = System.Text.Encoding.UTF8.GetBytes("\"all\\u00").AsSpan();
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(jsonErr2, ref index, "all1", System.Text.Encoding.UTF8.GetBytes("all1").AsSpan()), Is.False); // truncated hex

            // Expected length mismatch in utf8 codepoint
            var validMultibyte = System.Text.Encoding.UTF8.GetBytes("\"all\\n🚀\u00A9á\":123").AsSpan();
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(validMultibyte, ref index, "all\n🚀\u00A9", System.Text.Encoding.UTF8.GetBytes("all\n🚀\u00A9").AsSpan()), Is.False);

            // Invalid utf8 continuation bytes
            // 0xC0 requires 1 extra byte
            var invalidUtf8_1 = new byte[] { (byte)'"', (byte)'a', (byte)'\\', (byte)'n', 0xC0, (byte)'"', (byte)':', (byte)'1' };
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(invalidUtf8_1.AsSpan(), ref index, "a\n\u0000", System.Text.Encoding.UTF8.GetBytes("a\n\u0000").AsSpan()), Is.False);

            // 0xE0 requires 2 extra bytes, give it valid string but cut early
            var invalidUtf8_2 = new byte[] { (byte)'"', (byte)'a', (byte)'\\', (byte)'n', 0xE0, 0x80, (byte)'"', (byte)':', (byte)'1' };
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(invalidUtf8_2.AsSpan(), ref index, "a\n\u0000", System.Text.Encoding.UTF8.GetBytes("a\n\u0000").AsSpan()), Is.False);

            // 0xF0 requires 3 extra bytes, give it 2 invalid continuations
            var invalidUtf8_3 = new byte[] { (byte)'"', (byte)'a', (byte)'\\', (byte)'n', 0xF0, 0x80, 0x00, (byte)'"', (byte)':', (byte)'1' };
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(invalidUtf8_3.AsSpan(), ref index, "a\n\u0000", System.Text.Encoding.UTF8.GetBytes("a\n\u0000").AsSpan()), Is.False);

            // Completely invalid start byte > 128 but not matching any pattern
            var invalidUtf8_4 = new byte[] { (byte)'"', (byte)'a', (byte)'\\', (byte)'n', 0xFF, (byte)'"', (byte)':', (byte)'1' };
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(invalidUtf8_4.AsSpan(), ref index, "a\n\u0000", System.Text.Encoding.UTF8.GetBytes("a\n\u0000").AsSpan()), Is.False);

            // Give it a valid byte start 0xE0 (3 bytes valid prefix), but instead of a valid continuation 0x80..0xBF, give it something else.
            var invalidUtf8_5 = new byte[] { (byte)'"', (byte)'a', (byte)'\\', (byte)'n', 0xE0, 0xFF, 0x80, (byte)'"', (byte)':', (byte)'1' };
            index = 0;
            Assert.That(GenJsonParser.MatchesKey(invalidUtf8_5.AsSpan(), ref index, "a\n\u0000", System.Text.Encoding.UTF8.GetBytes("a\n\u0000").AsSpan()), Is.False);
        }

        [Test]
        public void TryParseStringSpan_InvalidStart_ReturnsFalse()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan("hello".AsSpan(), ref index, out _, out _), Is.False);
            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan(System.Text.Encoding.UTF8.GetBytes("hello").AsSpan(), ref index, out _, out _), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan("\"hello\\".AsSpan(), ref index, out _, out _), Is.False);
            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan(System.Text.Encoding.UTF8.GetBytes("\"hello\\").AsSpan(), ref index, out _, out _), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan("\"hello\\u0000".AsSpan(), ref index, out _, out _), Is.False); // missing end quote
            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan(System.Text.Encoding.UTF8.GetBytes("\"hello\\u0000").AsSpan(), ref index, out _, out _), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan("\"hello\\n".AsSpan(), ref index, out _, out _), Is.False); // missing end quote normal escape
            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan(System.Text.Encoding.UTF8.GetBytes("\"hello\\n").AsSpan(), ref index, out _, out _), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan("\"hello\\u0000\"".AsSpan(), ref index, out _, out _), Is.True); // valid match
            index = 0;
            Assert.That(GenJsonParser.TryParseStringSpan(System.Text.Encoding.UTF8.GetBytes("\"hello\\u0000\"").AsSpan(), ref index, out _, out _), Is.True);
        }

        [Test]
        public void TrySkipValue_SkipsObject()
        {
            var json = "{\"a\":1,\"b\":[2,3]}next".AsSpan();
            int index = 0;
            var success = GenJsonParser.TrySkipValue(json, ref index);
            Assert.That(success, Is.True);

            // Should be at "next"
            Assert.That(json[index], Is.EqualTo('n'));
        }

        [Test]
        public void TrySkipValue_SkipsArray()
        {
            var json = "[1,{\"a\":2},[3]]next".AsSpan();
            int index = 0;
            var success = GenJsonParser.TrySkipValue(json, ref index);
            Assert.That(success, Is.True);
            Assert.That(json[index], Is.EqualTo('n'));
        }

        [Test]
        public void TryParseDouble_ParsesExponents()
        {
            var cases = new[] { ("1e2", 100.0), ("1E2", 100.0), ("1.5e2", 150.0), ("1e-1", 0.1) };
            foreach (var (input, expected) in cases)
            {
                int index = 0;
                var success = GenJsonParser.TryParseDouble(input.AsSpan(), ref index, out double result);
                Assert.That(success, Is.True);
                Assert.That(result, Is.EqualTo(expected).Within(0.000001));
            }
        }

        [Test]
        public void TryParseBoolean_ReturnsFalseOnInvalid()
        {
            var cases = new[] { "truee", "tru", "TRUE", "False" };
            foreach (var input in cases)
            {
                int index = 0;
                Assert.That(GenJsonParser.TryParseBoolean(input.AsSpan(), ref index, out bool _), Is.False, $"Should return false for {input}");
            }
        }

        [Test]
        public void TryParseNull_ParsesNull()
        {
            int index = 0;
            var success = GenJsonParser.TryParseNull("null".AsSpan(), ref index);
            Assert.That(success, Is.True);
            Assert.That(index, Is.EqualTo(4));
        }

        [Test]
        public void TryParseNull_ReturnsFalseOnInvalid()
        {
            var cases = new[] { "nul", "NULL", "none" };
            foreach (var input in cases)
            {
                int index = 0;
                Assert.That(GenJsonParser.TryParseNull(input.AsSpan(), ref index), Is.False);
            }
        }
        [Test]
        public void TryParseDecimal_ParsesValidDecimals()
        {
            var cases = new[]
            {
                ("0", 0m),
                ("123", 123m),
                ("-123", -123m),
                ("0.0", 0.0m),
                ("123.456", 123.456m),
                ("-123.456", -123.456m),
                ("0.0000001", 0.0000001m),
                ("79228162514264337593543950335", decimal.MaxValue),
                ("-79228162514264337593543950335", decimal.MinValue)
            };

            foreach (var (input, expected) in cases)
            {
                int index = 0;
                var success = GenJsonParser.TryParseDecimal(input.AsSpan(), ref index, out decimal result);
                Assert.That(success, Is.True, $"Failed to parse {input}");
                Assert.That(result, Is.EqualTo(expected), $"Incorrect value for {input}");
            }
        }

        [Test]
        public void TryParseDecimal_ParsesScientificNotation()
        {
            var cases = new[]
            {
                ("1e2", 100m),
                ("1E2", 100m),
                ("1.5e2", 150m),
                ("1e-2", 0.01m),
                ("-1e2", -100m),
                ("1.2345e+3", 1234.5m)
            };

            foreach (var (input, expected) in cases)
            {
                int index = 0;
                var success = GenJsonParser.TryParseDecimal(input.AsSpan(), ref index, out decimal result);
                Assert.That(success, Is.True, $"Failed to parse {input}");
                Assert.That(result, Is.EqualTo(expected), $"Incorrect value for {input}");
            }
        }

        [Test]
        public void TryParseDecimal_Edges()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseDecimal("+123".AsSpan(), ref index, out decimal res), Is.True);
            Assert.That(res, Is.EqualTo(123m));

            index = 0;
            Assert.That(GenJsonParser.TryParseDecimal(".5".AsSpan(), ref index, out res), Is.True);
            Assert.That(res, Is.EqualTo(0.5m));
        }

        [Test]
        public void TryParseDecimal_ReturnsFalseOnInvalid()
        {
            var cases = new[]
            {
                "1.2.3",
                "1-2",
                "e5",
                "abc",
                ""
            };

            foreach (var input in cases)
            {
                int index = 0;
                bool result = GenJsonParser.TryParseDecimal(input.AsSpan(), ref index, out decimal _);
                Assert.That(result, Is.False, $"Should fail for {input}");
            }
        }
        [Test]
        public void TryParseLong_ParsesValidAndInvalid()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseLong("12345678901234", ref index, out long l), Is.True);
            Assert.That(l, Is.EqualTo(12345678901234));

            index = 0;
            Assert.That(GenJsonParser.TryParseLong("-123", ref index, out long? nl), Is.True);
            Assert.That(nl, Is.EqualTo(-123));

            index = 0;
            Assert.That(GenJsonParser.TryParseLong("abc", ref index, out l), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseLong("abc", ref index, out nl), Is.False);
        }

        [Test]
        public void TryParseChar_InvalidLength_ReturnsFalse()
        {
            int index = 0;
            Assert.That(GenJsonParser.TryParseChar("\"abc\"", ref index, out char c), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseChar("\"\"", ref index, out char? nc), Is.False);
        }

        [Test]
        public void TryParseChar_InvalidJsonEscape_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar("\"\\x\"", ref index, out char c), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseChar("\"\\x\"", ref index, out char? nc), Is.False);
        }

        [Test]
        public void TryParseChar_MalformedUnicodeWithNonHexDigits_ReturnsFalse()
        {
            int index = 0;

            Assert.DoesNotThrow(() =>
            {
                Assert.That(GenJsonParser.TryParseChar("\"\\u00ZZ\"", ref index, out char c), Is.False);
            });

            index = 0;
            Assert.DoesNotThrow(() =>
            {
                Assert.That(GenJsonParser.TryParseChar("\"\\u00ZZ\"", ref index, out char? nc), Is.False);
            });
        }

        [Test]
        public void TryParseChar_RawControlCharacter_ReturnsFalse()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar("\"\n\"", ref index, out char c), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseChar("\"\n\"", ref index, out char? nc), Is.False);
        }

        [Test]
        public void TryParseChar_InvalidLength_DoesNotConsumeToken()
        {
            int index = 0;

            Assert.That(GenJsonParser.TryParseChar("\"AB\",", ref index, out char c), Is.False);
            Assert.That(index, Is.EqualTo(0));

            index = 0;
            Assert.That(GenJsonParser.TryParseChar("\"\",", ref index, out char? nc), Is.False);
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
        public void TryParseChar_ValidCharsAndEscapes_Succeeds(string paddedJson, char expected)
        {
            var json = paddedJson.Trim();
            int index = 0;
            Assert.That(GenJsonParser.TryParseChar(json, ref index, out char c), Is.True);
            Assert.That(c, Is.EqualTo(expected));
            Assert.That(index, Is.EqualTo(json.Length));

            index = 1;
            Assert.That(GenJsonParser.TryParseChar(paddedJson, ref index, out char? nc), Is.True);
            Assert.That(nc, Is.EqualTo(expected));
            Assert.That(index, Is.EqualTo(1 + json.Length));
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
        public void TryParseChar_InvalidInputs_ReturnsFalseAndRestoresIndexAndResult(string paddedJson)
        {
            const int startIndex = 1;

            int index = startIndex;
            char c = 'Z';
            Assert.That(GenJsonParser.TryParseChar(paddedJson, ref index, out c), Is.False);
            Assert.That(c, Is.EqualTo(default(char)));
            Assert.That(index, Is.EqualTo(startIndex));

            index = startIndex;
            char? nc = 'Z';
            Assert.That(GenJsonParser.TryParseChar(paddedJson, ref index, out nc), Is.False);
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
        public void TryParseChar_DoesNotAllocate(string paddedJson)
        {
            var json = paddedJson.Trim();
            ReadOnlySpan<char> span = json.AsSpan();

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
        public void TryParseBoolean_TrailingChars_ReturnsFalse()
        {
            int index = 0;
            // "truex" is invalid because 'x' is not a delimiter
            Assert.That(GenJsonParser.TryParseBoolean("truex", ref index, out bool b), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("falsey", ref index, out bool? nb), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("tru", ref index, out b), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TryParseBoolean("fals", ref index, out nb), Is.False);
        }

        [Test]
        public void TrySkipValue_IncompleteJson_ReturnsFalse()
        {
            int index = 0;
            Assert.That(GenJsonParser.TrySkipValue("{", ref index), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("[", ref index), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("\"incomplete", ref index), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("\"incomplete\\", ref index), Is.False);

            // Incomplete object keys/values
            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("{\"a\"", ref index), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("{\"a\":", ref index), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("{\"a\":1,", ref index), Is.False);

            // Incomplete arrays
            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("[1,", ref index), Is.False);
        }

        [Test]
        public void Utils_MalformedJson_HandlesCorrectly()
        {
            Assert.That(GenJsonParser.CountListItems("[1,", 0), Is.EqualTo(1));
            Assert.That(GenJsonParser.CountListItems("[\"incomplete\"", 0), Is.EqualTo(1));

            Assert.That(GenJsonParser.CountDictionaryItems("{\"a\":1,", 0), Is.EqualTo(1));
            Assert.That(GenJsonParser.CountDictionaryItems("{\"a", 0), Is.EqualTo(1));
            Assert.That(GenJsonParser.CountDictionaryItems("{\"a\":", 0), Is.EqualTo(1));

            Assert.That(GenJsonParser.TryFindProperty("{\"a", 0, "a", out int _), Is.False);
            Assert.That(GenJsonParser.TryFindProperty("{\"a\":", 0, "b", out int _), Is.False);
            Assert.That(GenJsonParser.TryFindProperty("{\"a\":1,", 0, "b", out int _), Is.False);
        }

        [Test]
        public void MatchesKey_CharSpan_HandlesFallbacks()
        {
            // Branch: expected sequence ends before parsed sequence
            int index = 0;
            Assert.That(GenJsonParser.MatchesKey("\"abc\"".AsSpan(), ref index, "ab"), Is.False);

            // Branch: expected sequence contains mismatch after escape
            index = 0;
            Assert.That(GenJsonParser.MatchesKey("\"a\\\"b\"".AsSpan(), ref index, "a\"c"), Is.False);

            // Branch: invalid escape character is rejected and restores index
            index = 0;
            Assert.That(GenJsonParser.MatchesKey("""
                "a\xb"
                """.AsSpan(), ref index, "axb"), Is.False);
            Assert.That(index, Is.EqualTo(0));

            // Branch: EOF mid-escape
            index = 0;
            Assert.That(GenJsonParser.MatchesKey("\"a\\".AsSpan(), ref index, "a"), Is.False);
        }
        // ── Bug #1 / #2: TrySkipValue dead else branch & dead index >= Length check ───────────────

        [Test]
        public void TrySkipValue_InvalidLeadChar_ReturnsFalse()
        {
            // Characters that are not valid JSON value starters should return false.
            // The dead else-branch would advance index and return true for non-delimiter chars.
            int index = 0;
            Assert.That(GenJsonParser.TrySkipValue("@123".AsSpan(), ref index), Is.False);
            Assert.That(index, Is.EqualTo(0), "index must not be advanced on failure");

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue(";".AsSpan(), ref index), Is.False);
        }

        [Test]
        public void TrySkipValue_DelimiterAtStart_ReturnsFalse()
        {
            // A comma or closing bracket/brace is not a value; the dead else-branch
            // returned false for these but only by coincidence via IsDelimiter — verify.
            int index = 0;
            Assert.That(GenJsonParser.TrySkipValue(",".AsSpan(), ref index), Is.False);
            Assert.That(index, Is.EqualTo(0));

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("}".AsSpan(), ref index), Is.False);

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue("]".AsSpan(), ref index), Is.False);
        }

        // ── Bug #1 / #2: byte variant ────────────────────────────────────────────────────────────

        [Test]
        public void TrySkipValue_Utf8_InvalidLeadChar_ReturnsFalse()
        {
            int index = 0;
            Assert.That(GenJsonParser.TrySkipValue(System.Text.Encoding.UTF8.GetBytes("@123").AsSpan(), ref index), Is.False);
            Assert.That(index, Is.EqualTo(0));

            index = 0;
            Assert.That(GenJsonParser.TrySkipValue(System.Text.Encoding.UTF8.GetBytes(",").AsSpan(), ref index), Is.False);
            Assert.That(index, Is.EqualTo(0));
        }

        // ── Bug #3: TryParseStringSpan / TryParseString — \uXXXX advances index past end ────────

        [Test]
        public void TryParseStringSpan_TruncatedUnicodeEscape_IndexNotPastEnd()
        {
            // "\u00" — only 2 hex digits, closed without digits
            var json = "\"a\\u00\"".AsSpan(); // 7 chars; \u sequence has only 2 hex digits
            int index = 0;
            bool success = GenJsonParser.TryParseStringSpan(json, ref index, out _, out _);
            // May succeed or fail depending on implementation, but index must be <= json.Length
            Assert.That(index, Is.LessThanOrEqualTo(json.Length), "index must not exceed span length after truncated \\uXXXX");
        }

        [Test]
        public void TryParseString_TruncatedUnicodeEscape_IndexNotPastEnd()
        {
            // Raw truncated escape — no closing quote after the two hex digits
            var json = "\"test\\u00".AsSpan();
            int index = 0;
            bool success = GenJsonParser.TryParseString(json, ref index, out _);
            Assert.That(success, Is.False, "Should fail on truncated \\uXXXX");
            Assert.That(index, Is.LessThanOrEqualTo(json.Length), "index must not exceed span length");
        }

        [Test]
        public void TryParseString_TruncatedUnicodeEscape_Utf8_IndexNotPastEnd()
        {
            var json = System.Text.Encoding.UTF8.GetBytes("\"test\\u00").AsSpan();
            int index = 0;
            bool success = GenJsonParser.TryParseString(json, ref index, out _);
            Assert.That(success, Is.False);
            Assert.That(index, Is.LessThanOrEqualTo(json.Length));
        }

        // ── Bug #7: char numeric parsers advance index on failure ────────────────────────────────

        [Test]
        public void TryParseInt_Overflow_IndexNotAdvanced()
        {
            // int.MaxValue + 1 = 2147483648, which overflows int — TryParse should fail.
            // After failure, index must be restored to its initial position.
            var json = "2147483648next".AsSpan();
            int index = 0;
            bool success = GenJsonParser.TryParseInt(json, ref index, out int _);
            Assert.That(success, Is.False, "Should fail on overflow");
            // BUG: currently index is advanced to 10. After fixing it should be 0.
            Assert.That(index, Is.EqualTo(0), "index must be restored to 0 on failure (Bug #7)");
        }

        [Test]
        public void TryParseLong_Overflow_IndexNotAdvanced()
        {
            // ulong max value overflows long
            var json = "18446744073709551616next".AsSpan(); // > long.MaxValue
            int index = 0;
            bool success = GenJsonParser.TryParseLong(json, ref index, out long _);
            Assert.That(success, Is.False);
            Assert.That(index, Is.EqualTo(0), "index must be restored on failure (Bug #7)");
        }

        [Test]
        public void TryParseDouble_InvalidInput_IndexNotAdvanced()
        {
            // A string completely invalid for floating point
            var json = "abc".AsSpan();
            int index = 0;
            bool success = GenJsonParser.TryParseDouble(json, ref index, out double _);
            Assert.That(success, Is.False);
            Assert.That(index, Is.EqualTo(0), "index must not be advanced on failure (Bug #7)");
        }

        [Test]
        public void TryParseInt_ValidValueFollowedByJunk_IndexAtEndOfNumber()
        {
            // Sanity check: successful parse must still correctly position index
            var json = "42,next".AsSpan();
            int index = 0;
            bool success = GenJsonParser.TryParseInt(json, ref index, out int result);
            Assert.That(success, Is.True);
            Assert.That(result, Is.EqualTo(42));
            Assert.That(index, Is.EqualTo(2)); // positioned at ','
        }

        // ── Bug #8: MatchesKey (char) doesn't restore index on EOF mid-escape ───────────────────

        [Test]
        public void MatchesKey_EofMidEscape_IndexRestored()
        {
            // JSON ends right after the backslash — EOF mid-escape
            var json = "\"a\\".AsSpan();
            int index = 0;
            bool result = GenJsonParser.MatchesKey(json, ref index, "a");
            Assert.That(result, Is.False);
            // BUG: currently index is NOT restored. After fixing it must be 0.
            Assert.That(index, Is.EqualTo(0), "index must be restored to originalIndex on EOF mid-escape (Bug #8)");
        }

        [Test]
        public void MatchesKey_Utf8_EofMidEscape_IndexRestored()
        {
            var json = System.Text.Encoding.UTF8.GetBytes("\"a\\").AsSpan();
            int index = 0;
            bool result = GenJsonParser.MatchesKey(json, ref index, "a");
            Assert.That(result, Is.False);
            Assert.That(index, Is.EqualTo(0), "index must be restored on EOF mid-escape (byte variant)");
        }

        [Test]
        public void MatchesKey_Char_MalformedUnicodeEscape_ReturnsFalse()
        {
            int index = 0;
            // Truncated \u
            var jsonTruncated = "\"a\\u00\"".AsSpan();
            bool result1 = GenJsonParser.MatchesKey(jsonTruncated, ref index, "a");
            Assert.That(result1, Is.False);
            Assert.That(index, Is.EqualTo(0));

            // Invalid hex digits after \u
            index = 0;
            var jsonInvalidHex = "\"a\\u00ZZ\"".AsSpan();
            bool result2 = GenJsonParser.MatchesKey(jsonInvalidHex, ref index, "a");
            Assert.That(result2, Is.False);
            Assert.That(index, Is.EqualTo(0));
        }

        [Test]
        public void MatchesKey_Byte_MalformedUnicodeEscape_ReturnsFalse()
        {
            int index = 0;
            // Truncated \u
            var jsonTruncated = System.Text.Encoding.UTF8.GetBytes("\"a\\u00\"").AsSpan();
            bool result1 = GenJsonParser.MatchesKey(jsonTruncated, ref index, "a");
            Assert.That(result1, Is.False);
            Assert.That(index, Is.EqualTo(0));

            // Invalid hex digits after \u
            index = 0;
            var jsonInvalidHex = System.Text.Encoding.UTF8.GetBytes("\"a\\u00ZZ\"").AsSpan();
            bool result2 = GenJsonParser.MatchesKey(jsonInvalidHex, ref index, "a");
            Assert.That(result2, Is.False);
            Assert.That(index, Is.EqualTo(0));
        }

        // ── Bug #9: TryFindProperty — dead index >= Length check (behavior sanity) ────────────


        [Test]
        public void TryFindProperty_EmptyObject_ReturnsFalse()
        {
            // An empty object should not find any key
            Assert.That(GenJsonParser.TryFindProperty("{}".AsSpan(), 0, "key", out _), Is.False);
        }

        [Test]
        public void TryFindProperty_LastProperty_ReturnsCorrectIndex()
        {
            var json = "{\"a\":1,\"b\":42}".AsSpan();
            Assert.That(GenJsonParser.TryFindProperty(json, 0, "b", out int vi), Is.True);
            Assert.That(json[vi], Is.EqualTo('4'));
        }

        [Test]
        public void TryFindProperty_Utf8_EmptyObject_ReturnsFalse()
        {
            Assert.That(GenJsonParser.TryFindProperty(System.Text.Encoding.UTF8.GetBytes("{}").AsSpan(), 0, "key", out _), Is.False);
        }

        // ── Bug #15: TrySkipString doesn't skip hex digits after \u ──────────────────────────────

        [Test]
        public void TrySkipString_UnicodeEscape_SkipsCorrectly()
        {
            // String with \uXXXX escape — skip must land AFTER the full escape
            var json = "\"\\u0041next\"after".AsSpan(); // \u0041 = 'A'
            int index = 0;
            bool success = GenJsonParser.TrySkipString(json, ref index);
            Assert.That(success, Is.True);
            // After skipping "\"\\u0041next\"", index should be at 'a' of "after"
            Assert.That(json[index], Is.EqualTo('a'), "TrySkipString must skip past \\uXXXX hex digits (Bug #15)");
        }

        [Test]
        public void TrySkipString_Utf8_UnicodeEscape_SkipsCorrectly()
        {
            var json = System.Text.Encoding.UTF8.GetBytes("\"\\u0041next\"after").AsSpan();
            int index = 0;
            bool success = GenJsonParser.TrySkipString(json, ref index);
            Assert.That(success, Is.True);
            Assert.That(json[index], Is.EqualTo((byte)'a'), "byte TrySkipString must skip past \\uXXXX hex digits (Bug #15)");
        }

        [Test]
        public void TrySkipString_MultipleUnicodeEscapes_SkipsCorrectly()
        {
            // Multiple consecutive \uXXXX escapes
            var json = "\"\\u0041\\u0042\\u0043end\"X".AsSpan(); // ABC
            int index = 0;
            bool success = GenJsonParser.TrySkipString(json, ref index);
            Assert.That(success, Is.True);
            Assert.That(json[index], Is.EqualTo('X'));
        }

        [Test]
        public void TryParseNumerics_CharSpan_OverflowAndRestoration()
        {
            // uint overflow
            int idx = 0;
            Assert.That(GenJsonParser.TryParseUInt("4294967296next".AsSpan(), ref idx, out uint _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // short overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseShort("32768next".AsSpan(), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            idx = 0;
            Assert.That(GenJsonParser.TryParseShort("-32769next".AsSpan(), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // ushort overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort("65536next".AsSpan(), ref idx, out ushort _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // byte overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseByte("256next".AsSpan(), ref idx, out byte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // sbyte overflow
            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte("128next".AsSpan(), ref idx, out sbyte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte("-129next".AsSpan(), ref idx, out sbyte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // decimal overflow (decimal.MaxValue = 79228162514264337593543950335)
            idx = 0;
            Assert.That(GenJsonParser.TryParseDecimal("79228162514264337593543950336next".AsSpan(), ref idx, out decimal _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }

        [Test]
        public void TryParseNumerics_CharSpan_NullableRestorationOnFailure()
        {
            int idx = 0;
            Assert.That(GenJsonParser.TryParseInt("abc".AsSpan(), ref idx, out int? intRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(intRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt("abc".AsSpan(), ref idx, out uint? uintRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(uintRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort("abc".AsSpan(), ref idx, out short? shortRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(shortRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort("abc".AsSpan(), ref idx, out ushort? ushortRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(ushortRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte("abc".AsSpan(), ref idx, out byte? byteRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(byteRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte("abc".AsSpan(), ref idx, out sbyte? sbyteRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(sbyteRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseLong("abc".AsSpan(), ref idx, out long? longRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(longRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseULong("abc".AsSpan(), ref idx, out ulong? ulongRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(ulongRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat("abc".AsSpan(), ref idx, out float? floatRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(floatRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble("abc".AsSpan(), ref idx, out double? doubleRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(doubleRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseDecimal("abc".AsSpan(), ref idx, out decimal? decimalRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(decimalRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseBoolean("abc".AsSpan(), ref idx, out bool? boolRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(boolRes, Is.Null);

            idx = 0;
            Assert.That(GenJsonParser.TryParseChar("abc".AsSpan(), ref idx, out char? charRes), Is.False);
            Assert.That(idx, Is.EqualTo(0));
            Assert.That(charRes, Is.Null);
        }

        [Test]
        public void TryParse_CharSpan_WhitespaceBehavior()
        {
            // Confirm that the source parser does not skip whitespace and returns false when leading whitespace is present
            int idx = 0;
            Assert.That(GenJsonParser.TryParseInt(" 123".AsSpan(), ref idx, out int _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(" 1.23".AsSpan(), ref idx, out double _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseBoolean(" true".AsSpan(), ref idx, out bool _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseNull(" null".AsSpan(), ref idx), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryExpect(" [".AsSpan(), ref idx, '['), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }
        [Test]
        public void TryParseDouble_QuotedInvalidFloat_FailsCorrectly()
        {
            var jsonBytes = System.Text.Encoding.UTF8.GetBytes("\"123.4.5\"");
            int index = 0;
            Assert.That(GenJsonParser.TryParseDouble(jsonBytes, ref index, out double _), Is.False);
            
            index = 0;
            Assert.That(GenJsonParser.TryParseFloat(jsonBytes, ref index, out float _), Is.False);
            
            index = 0;
            Assert.That(GenJsonParser.TryParseDecimal(jsonBytes, ref index, out decimal _), Is.False);
            
            jsonBytes = System.Text.Encoding.UTF8.GetBytes("\"123.4 \"");
            index = 0;
            Assert.That(GenJsonParser.TryParseDouble(jsonBytes, ref index, out double _), Is.False);
        }

        [Test]
        public void TryParseDoubleByte_NaN_Infinity_DoesNotAllocate()
        {
            var jsonBytes = System.Text.Encoding.UTF8.GetBytes("\"NaN\"");
            int index = 0;
            Assert.That(GenJsonParser.TryParseDouble(jsonBytes, ref index, out double d), Is.True);
            Assert.That(double.IsNaN(d), Is.True);
            
            jsonBytes = System.Text.Encoding.UTF8.GetBytes("\"Infinity\"");
            index = 0;
            Assert.That(GenJsonParser.TryParseDouble(jsonBytes, ref index, out d), Is.True);
            Assert.That(double.IsPositiveInfinity(d), Is.True);
            
            jsonBytes = System.Text.Encoding.UTF8.GetBytes("\"-Infinity\"");
            index = 0;
            Assert.That(GenJsonParser.TryParseDouble(jsonBytes, ref index, out d), Is.True);
            Assert.That(double.IsNegativeInfinity(d), Is.True);
        }

        [Test]
        public void TryParseDoubleAndFloat_CharSpan_NamedLiterals_AndInvalid()
        {
            const string plusInf = """
                "+Infinity"
                """;
            const string inf = """
                "Infinity"
                """;
            const string minusInf = """
                "-Infinity"
                """;
            const string nan = """
                "NaN"
                """;
            const string plusNaN = """
                "+NaN"
                """;
            const string minusNaN = """
                "-NaN"
                """;
            const string unquotedPlus = "+123";

            // Double - valid named literals
            int idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(plusInf.AsSpan(), ref idx, out double d), Is.True);
            Assert.That(double.IsPositiveInfinity(d), Is.True);
            Assert.That(idx, Is.EqualTo(plusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(inf.AsSpan(), ref idx, out d), Is.True);
            Assert.That(double.IsPositiveInfinity(d), Is.True);
            Assert.That(idx, Is.EqualTo(inf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(minusInf.AsSpan(), ref idx, out d), Is.True);
            Assert.That(double.IsNegativeInfinity(d), Is.True);
            Assert.That(idx, Is.EqualTo(minusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(nan.AsSpan(), ref idx, out d), Is.True);
            Assert.That(double.IsNaN(d), Is.True);
            Assert.That(idx, Is.EqualTo(nan.Length));

            // Double - rejected literals
            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(plusNaN.AsSpan(), ref idx, out d), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(minusNaN.AsSpan(), ref idx, out d), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(unquotedPlus.AsSpan(), ref idx, out d), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            // Float - valid named literals
            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(plusInf.AsSpan(), ref idx, out float f), Is.True);
            Assert.That(float.IsPositiveInfinity(f), Is.True);
            Assert.That(idx, Is.EqualTo(plusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(inf.AsSpan(), ref idx, out f), Is.True);
            Assert.That(float.IsPositiveInfinity(f), Is.True);
            Assert.That(idx, Is.EqualTo(inf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(minusInf.AsSpan(), ref idx, out f), Is.True);
            Assert.That(float.IsNegativeInfinity(f), Is.True);
            Assert.That(idx, Is.EqualTo(minusInf.Length));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(nan.AsSpan(), ref idx, out f), Is.True);
            Assert.That(float.IsNaN(f), Is.True);
            Assert.That(idx, Is.EqualTo(nan.Length));

            // Float - rejected literals
            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(plusNaN.AsSpan(), ref idx, out f), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(minusNaN.AsSpan(), ref idx, out f), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(unquotedPlus.AsSpan(), ref idx, out f), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }

        [Test]
        public void TryParse_SpanParserHelpers_Correctness()
        {
            // Guid
            var guid = Guid.NewGuid();
            var jsonGuid = $"\"{guid}\"";
            int idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(jsonGuid.AsSpan(), ref idx, out Guid parsedGuid), Is.True);
            Assert.That(parsedGuid, Is.EqualTo(guid));
            Assert.That(idx, Is.EqualTo(jsonGuid.Length));

            // Nullable Guid
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(jsonGuid.AsSpan(), ref idx, out Guid? parsedGuidNullable), Is.True);
            Assert.That(parsedGuidNullable, Is.EqualTo(guid));

            // Escaped Guid
            var escapedGuid = $"\"\\u007b{guid}\\u007d\""; // '{' and '}' escaped around the guid
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(escapedGuid.AsSpan(), ref idx, out Guid parsedEscapedGuid), Is.True);
            Assert.That(parsedEscapedGuid, Is.EqualTo(Guid.Parse($"{{{guid}}}")));

            // DateTime
            var dt = new DateTime(2025, 5, 30, 22, 0, 0, DateTimeKind.Utc);
            var jsonDt = $"\"{dt:O}\"";
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(jsonDt.AsSpan(), ref idx, out DateTime parsedDt), Is.True);
            Assert.That(parsedDt, Is.EqualTo(dt));

            // DateTimeOffset
            var dto = new DateTimeOffset(2025, 5, 30, 22, 0, 0, TimeSpan.FromHours(2));
            var jsonDto = $"\"{dto:O}\"";
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(jsonDto.AsSpan(), ref idx, out DateTimeOffset parsedDto), Is.True);
            Assert.That(parsedDto, Is.EqualTo(dto));

            // TimeSpan
            var ts = TimeSpan.FromMinutes(123);
            var jsonTs = $"\"{ts:c}\"";
            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(jsonTs.AsSpan(), ref idx, out TimeSpan parsedTs), Is.True);
            Assert.That(parsedTs, Is.EqualTo(ts));

            // Version
            var ver = new Version(1, 2, 3, 4);
            var jsonVer = $"\"{ver}\"";
            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(jsonVer.AsSpan(), ref idx, out Version? parsedVer), Is.True);
            Assert.That(parsedVer, Is.EqualTo(ver));

            // Uri
            var uri = new Uri("https://example.com/api?param=1");
            var jsonUri = $"\"{uri}\"";
            idx = 0;
            Assert.That(GenJsonParser.TryParseUri(jsonUri.AsSpan(), ref idx, out Uri? parsedUri), Is.True);
            Assert.That(parsedUri, Is.EqualTo(uri));
        }

        [Test]
        public void TryParseNumerics_CharSpan_QuotedNumbers_ValidAndInvalid()
        {
            var json = """{"i":"-42","ui":"42","s":"-32768","us":"65535","b":"255"}""";

            int idx = 5;
            Assert.That(GenJsonParser.TryParseInt(json.AsSpan(), ref idx, out int i), Is.True);
            Assert.That(i, Is.EqualTo(-42));
            Assert.That(idx, Is.EqualTo(10));

            idx = 5;
            Assert.That(GenJsonParser.TryParseInt(json.AsSpan(), ref idx, out int? ni), Is.True);
            Assert.That(ni, Is.EqualTo(-42));
            Assert.That(idx, Is.EqualTo(10));

            idx = 16;
            Assert.That(GenJsonParser.TryParseUInt(json.AsSpan(), ref idx, out uint ui), Is.True);
            Assert.That(ui, Is.EqualTo(42u));
            Assert.That(idx, Is.EqualTo(20));

            idx = 16;
            Assert.That(GenJsonParser.TryParseUInt(json.AsSpan(), ref idx, out uint? nui), Is.True);
            Assert.That(nui, Is.EqualTo(42u));
            Assert.That(idx, Is.EqualTo(20));

            idx = 25;
            Assert.That(GenJsonParser.TryParseShort(json.AsSpan(), ref idx, out short s), Is.True);
            Assert.That(s, Is.EqualTo(short.MinValue));
            Assert.That(idx, Is.EqualTo(33));

            idx = 25;
            Assert.That(GenJsonParser.TryParseShort(json.AsSpan(), ref idx, out short? ns), Is.True);
            Assert.That(ns, Is.EqualTo(short.MinValue));
            Assert.That(idx, Is.EqualTo(33));

            idx = 39;
            Assert.That(GenJsonParser.TryParseUShort(json.AsSpan(), ref idx, out ushort us), Is.True);
            Assert.That(us, Is.EqualTo(ushort.MaxValue));
            Assert.That(idx, Is.EqualTo(46));

            idx = 39;
            Assert.That(GenJsonParser.TryParseUShort(json.AsSpan(), ref idx, out ushort? nus), Is.True);
            Assert.That(nus, Is.EqualTo(ushort.MaxValue));
            Assert.That(idx, Is.EqualTo(46));

            idx = 51;
            Assert.That(GenJsonParser.TryParseByte(json.AsSpan(), ref idx, out byte b), Is.True);
            Assert.That(b, Is.EqualTo(byte.MaxValue));
            Assert.That(idx, Is.EqualTo(56));

            idx = 51;
            Assert.That(GenJsonParser.TryParseByte(json.AsSpan(), ref idx, out byte? nb), Is.True);
            Assert.That(nb, Is.EqualTo(byte.MaxValue));
            Assert.That(idx, Is.EqualTo(56));

            // Invalid quoted inputs restore index and return default/null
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

            foreach (var input in invalidInputs)
            {
                idx = 0;
                Assert.That(GenJsonParser.TryParseInt(input.AsSpan(), ref idx, out int badI), Is.False, input);
                Assert.That(badI, Is.EqualTo(0));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseUInt(input.AsSpan(), ref idx, out uint badUi), Is.False, input);
                Assert.That(badUi, Is.EqualTo(0u));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseShort(input.AsSpan(), ref idx, out short badS), Is.False, input);
                Assert.That(badS, Is.EqualTo((short)0));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseUShort(input.AsSpan(), ref idx, out ushort badUs), Is.False, input);
                Assert.That(badUs, Is.EqualTo((ushort)0));
                Assert.That(idx, Is.EqualTo(0));

                Assert.That(GenJsonParser.TryParseByte(input.AsSpan(), ref idx, out byte badB), Is.False, input);
                Assert.That(badB, Is.EqualTo((byte)0));
                Assert.That(idx, Is.EqualTo(0));
            }

            // Signed negative rejected for unsigned types
            var neg = """
                "-1"
                """;
            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt(neg.AsSpan(), ref idx, out uint? negUi), Is.False);
            Assert.That(negUi, Is.Null);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort(neg.AsSpan(), ref idx, out ushort? negUs), Is.False);
            Assert.That(negUs, Is.Null);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte(neg.AsSpan(), ref idx, out byte? negB), Is.False);
            Assert.That(negB, Is.Null);
            Assert.That(idx, Is.EqualTo(0));

            // Overflow in quotes
            idx = 0;
            Assert.That(GenJsonParser.TryParseInt("""
                "2147483648"
                """.AsSpan(), ref idx, out int _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt("""
                "4294967296"
                """.AsSpan(), ref idx, out uint _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort("""
                "32768"
                """.AsSpan(), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort("""
                "-32769"
                """.AsSpan(), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort("""
                "65536"
                """.AsSpan(), ref idx, out ushort _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte("""
                "256"
                """.AsSpan(), ref idx, out byte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }

        [Test]
        public void TryParseSpanHelpers_CharSpan_FailureRestoresIndex()
        {
            var inputs = new[]
            {
                """{"k":"not-a-valid-value"}""",
                """{"k":"bad\nvalue"}""",
                """{"k":"unclosed""",
                """{"k":"bad\xesc"}"""
            };

            foreach (var json in inputs)
            {
                int idx = 5;
                Assert.That(GenJsonParser.TryParseGuid(json.AsSpan(), ref idx, out Guid g), Is.False, json);
                Assert.That(g, Is.EqualTo(default(Guid)));
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseGuid(json.AsSpan(), ref idx, out Guid? ng), Is.False, json);
                Assert.That(ng, Is.Null);
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTime(json.AsSpan(), ref idx, out DateTime dt), Is.False, json);
                Assert.That(dt, Is.EqualTo(default(DateTime)));
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTime(json.AsSpan(), ref idx, out DateTime? ndt), Is.False, json);
                Assert.That(ndt, Is.Null);
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTimeOffset(json.AsSpan(), ref idx, out DateTimeOffset dto), Is.False, json);
                Assert.That(dto, Is.EqualTo(default(DateTimeOffset)));
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseDateTimeOffset(json.AsSpan(), ref idx, out DateTimeOffset? ndto), Is.False, json);
                Assert.That(ndto, Is.Null);
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseTimeSpan(json.AsSpan(), ref idx, out TimeSpan ts), Is.False, json);
                Assert.That(ts, Is.EqualTo(default(TimeSpan)));
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseTimeSpan(json.AsSpan(), ref idx, out TimeSpan? nts), Is.False, json);
                Assert.That(nts, Is.Null);
                Assert.That(idx, Is.EqualTo(5), json);

                idx = 5;
                Assert.That(GenJsonParser.TryParseVersion(json.AsSpan(), ref idx, out Version? v), Is.False, json);
                Assert.That(v, Is.Null);
                Assert.That(idx, Is.EqualTo(5), json);
            }

            // Uri inner failure and escaped inner failure
            var invalidUris = new[]
            {
                """{"k":"http://[::1"}""",
                """{"k":"http://[::1\n"}""",
                """{"k":"unclosed""",
                """{"k":"bad\xesc"}"""
            };

            foreach (var json in invalidUris)
            {
                int idx = 5;
                Assert.That(GenJsonParser.TryParseUri(json.AsSpan(), ref idx, out Uri? u), Is.False, json);
                Assert.That(u, Is.Null);
                Assert.That(idx, Is.EqualTo(5), json);
            }
        }

        [Test]
        public void TryParseNull_CharSpan_RequiresDelimiterOrEof()
        {
            foreach (var valid in new[] { "null", "null,", "null}", "null]" })
            {
                int idx = 0;
                Assert.That(GenJsonParser.TryParseNull(valid.AsSpan(), ref idx), Is.True, valid);
                Assert.That(idx, Is.EqualTo(4), valid);
            }

            foreach (var invalid in new[] { "nullx", "null1", "null ", "nul" })
            {
                int idx = 0;
                Assert.That(GenJsonParser.TryParseNull(invalid.AsSpan(), ref idx), Is.False, invalid);
                Assert.That(idx, Is.EqualTo(0), invalid);
            }

            int nonZero = 5;
            Assert.That(GenJsonParser.TryParseNull("""{"a":nullx}""".AsSpan(), ref nonZero), Is.False);
            Assert.That(nonZero, Is.EqualTo(5));
        }

        [Test]
        public void TrySkipValue_CharSpan_LiteralBoundsAndValidation()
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

            foreach (var (json, expectedIndex) in validCases)
            {
                int idx = 0;
                Assert.That(GenJsonParser.TrySkipValue(json.AsSpan(), ref idx), Is.True, json);
                Assert.That(idx, Is.EqualTo(expectedIndex), json);
            }

            var invalidCases = new[]
            {
                "t", "tr", "tru", "txyz", "truE", "truex", "true1",
                "f", "fa", "fal", "fals", "fxyz", "falsE", "falsey", "false1",
                "n", "nu", "nul", "nxyz", "nulL", "nullx", "null1"
            };

            foreach (var json in invalidCases)
            {
                int idx = 0;
                Assert.That(GenJsonParser.TrySkipValue(json.AsSpan(), ref idx), Is.False, json);
                Assert.That(idx, Is.EqualTo(0), json);
            }
        }

        [Test]
        public void MatchesKey_CharSpan_InvalidEscape_ReturnsFalseAndRestoresIndex()
        {
            var cases = new[]
            {
                ("""{"a\xb":1}""", "axb"),
                ("""{"\q":1}""", "q"),
                ("""{"\a":1}""", "a"),
                ("""{"\'":1}""", "'")
            };

            foreach (var (json, expected) in cases)
            {
                int idx = 1;
                Assert.That(GenJsonParser.MatchesKey(json.AsSpan(), ref idx, expected), Is.False, json);
                Assert.That(idx, Is.EqualTo(1), json);
            }
        }

        [Test]
        public void TryParse_EscapedValueTypes_CorrectnessAndZeroStringAlloc()
        {
            var expectedGuid = Guid.Parse("12345678-1234-1234-1234-1234567890ab");
            var escapedGuid = """ "\u007b12345678-1234-1234-1234-1234567890ab\u007d" """.Trim();
            var longEscapedGuid = "\"" + new string(' ', 140) + """\u007b12345678-1234-1234-1234-1234567890ab\u007d""" + "\"";

            var expectedDt = new DateTime(2025, 5, 30, 22, 0, 0, DateTimeKind.Utc);
            var escapedDt = """ "2025-05-30T22\u003a00\u003a00.0000000Z" """.Trim();
            var longEscapedDt = "\"" + new string(' ', 140) + """2025-05-30T22\u003a00\u003a00.0000000Z""" + "\"";

            var expectedDto = new DateTimeOffset(2025, 5, 30, 22, 0, 0, TimeSpan.FromHours(2));
            var escapedDto = """ "2025-05-30T22\u003a00\u003a00.0000000+02\u003a00" """.Trim();
            var longEscapedDto = "\"" + new string(' ', 140) + """2025-05-30T22\u003a00\u003a00.0000000+02\u003a00""" + "\"";

            var expectedTs = new TimeSpan(0, 2, 3, 0);
            var escapedTs = """ "02\u003a03\u003a00" """.Trim();
            var longEscapedTs = "\"" + new string(' ', 140) + """02\u003a03\u003a00""" + "\"";

            var expectedVer = new Version(1, 2, 3, 4);
            var escapedVer = """ "1\u002e2\u002e3\u002e4" """.Trim();
            var longEscapedVer = "\"" + new string(' ', 140) + """1\u002e2\u002e3\u002e4""" + "\"";
            var invalidEscapedVer = """ "not\u002da\u002dversion" """.Trim();
            var longInvalidEscapedVer = "\"" + new string(' ', 140) + """not\u002da\u002dversion""" + "\"";

            // Correctness (stackalloc <= 128 and ArrayPool > 128)
            int idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(escapedGuid.AsSpan(), ref idx, out Guid g), Is.True);
            Assert.That(g, Is.EqualTo(expectedGuid));
            idx = 0;
            Assert.That(GenJsonParser.TryParseGuid(longEscapedGuid.AsSpan(), ref idx, out g), Is.True);
            Assert.That(g, Is.EqualTo(expectedGuid));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(escapedDt.AsSpan(), ref idx, out DateTime dt), Is.True);
            Assert.That(dt, Is.EqualTo(expectedDt));
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTime(longEscapedDt.AsSpan(), ref idx, out dt), Is.True);
            Assert.That(dt, Is.EqualTo(expectedDt));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(escapedDto.AsSpan(), ref idx, out DateTimeOffset dto), Is.True);
            Assert.That(dto, Is.EqualTo(expectedDto));
            idx = 0;
            Assert.That(GenJsonParser.TryParseDateTimeOffset(longEscapedDto.AsSpan(), ref idx, out dto), Is.True);
            Assert.That(dto, Is.EqualTo(expectedDto));

            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(escapedTs.AsSpan(), ref idx, out TimeSpan ts), Is.True);
            Assert.That(ts, Is.EqualTo(expectedTs));
            idx = 0;
            Assert.That(GenJsonParser.TryParseTimeSpan(longEscapedTs.AsSpan(), ref idx, out ts), Is.True);
            Assert.That(ts, Is.EqualTo(expectedTs));

            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(escapedVer.AsSpan(), ref idx, out Version? v), Is.True);
            Assert.That(v, Is.EqualTo(expectedVer));
            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(longEscapedVer.AsSpan(), ref idx, out v), Is.True);
            Assert.That(v, Is.EqualTo(expectedVer));
            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(invalidEscapedVer.AsSpan(), ref idx, out v), Is.False);
            idx = 0;
            Assert.That(GenJsonParser.TryParseVersion(longInvalidEscapedVer.AsSpan(), ref idx, out v), Is.False);

            // Warm-up (also primes ArrayPool<char>.Shared)
            for (int i = 0; i < 64; i++)
            {
                idx = 0; GenJsonParser.TryParseGuid(escapedGuid.AsSpan(), ref idx, out g);
                idx = 0; GenJsonParser.TryParseGuid(longEscapedGuid.AsSpan(), ref idx, out g);
                idx = 0; GenJsonParser.TryParseDateTime(escapedDt.AsSpan(), ref idx, out dt);
                idx = 0; GenJsonParser.TryParseDateTime(longEscapedDt.AsSpan(), ref idx, out dt);
                idx = 0; GenJsonParser.TryParseDateTimeOffset(escapedDto.AsSpan(), ref idx, out dto);
                idx = 0; GenJsonParser.TryParseDateTimeOffset(longEscapedDto.AsSpan(), ref idx, out dto);
                idx = 0; GenJsonParser.TryParseTimeSpan(escapedTs.AsSpan(), ref idx, out ts);
                idx = 0; GenJsonParser.TryParseTimeSpan(longEscapedTs.AsSpan(), ref idx, out ts);
                idx = 0; GenJsonParser.TryParseVersion(invalidEscapedVer.AsSpan(), ref idx, out v);
                idx = 0; GenJsonParser.TryParseVersion(longInvalidEscapedVer.AsSpan(), ref idx, out v);
                idx = 0; GenJsonParser.TryParseVersion(escapedVer.AsSpan(), ref idx, out v);
            }

            long before, after;

            before = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseGuid(escapedGuid.AsSpan(), ref idx, out g);
            idx = 0; GenJsonParser.TryParseGuid(longEscapedGuid.AsSpan(), ref idx, out g);
            idx = 0; GenJsonParser.TryParseDateTime(escapedDt.AsSpan(), ref idx, out dt);
            idx = 0; GenJsonParser.TryParseDateTime(longEscapedDt.AsSpan(), ref idx, out dt);
            idx = 0; GenJsonParser.TryParseDateTimeOffset(escapedDto.AsSpan(), ref idx, out dto);
            idx = 0; GenJsonParser.TryParseDateTimeOffset(longEscapedDto.AsSpan(), ref idx, out dto);
            idx = 0; GenJsonParser.TryParseTimeSpan(escapedTs.AsSpan(), ref idx, out ts);
            idx = 0; GenJsonParser.TryParseTimeSpan(longEscapedTs.AsSpan(), ref idx, out ts);
            idx = 0; GenJsonParser.TryParseVersion(invalidEscapedVer.AsSpan(), ref idx, out v);
            idx = 0; GenJsonParser.TryParseVersion(longInvalidEscapedVer.AsSpan(), ref idx, out v);
            after = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(after - before, Is.EqualTo(0));

            // Valid Version allocates the Version object only (no intermediate string)
            var unescapedVer = """ "1.2.3.4" """.Trim();
            idx = 0; GenJsonParser.TryParseVersion(unescapedVer.AsSpan(), ref idx, out v);
            long beforeUnescaped = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseVersion(unescapedVer.AsSpan(), ref idx, out v);
            long unescapedAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeUnescaped;

            long beforeEscaped = GC.GetAllocatedBytesForCurrentThread();
            idx = 0; GenJsonParser.TryParseVersion(escapedVer.AsSpan(), ref idx, out v);
            long escapedAlloc = GC.GetAllocatedBytesForCurrentThread() - beforeEscaped;
            Assert.That(escapedAlloc, Is.EqualTo(unescapedAlloc));
        }

        [TestCase("\u0661")] // Arabic-Indic digit one
        [TestCase("\u0968")] // Devanagari digit two
        [TestCase("\uFF13")] // Fullwidth digit three
        public void NonAsciiDigits_AreRejected(string nonAsciiDigit)
        {
            int idx = 0;
            Assert.That(GenJsonParser.TryParseInt(nonAsciiDigit.AsSpan(), ref idx, out int _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUInt(nonAsciiDigit.AsSpan(), ref idx, out uint _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseShort(nonAsciiDigit.AsSpan(), ref idx, out short _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseUShort(nonAsciiDigit.AsSpan(), ref idx, out ushort _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseByte(nonAsciiDigit.AsSpan(), ref idx, out byte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseSByte(nonAsciiDigit.AsSpan(), ref idx, out sbyte _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseLong(nonAsciiDigit.AsSpan(), ref idx, out long _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseULong(nonAsciiDigit.AsSpan(), ref idx, out ulong _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(nonAsciiDigit.AsSpan(), ref idx, out double _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseFloat(nonAsciiDigit.AsSpan(), ref idx, out float _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            idx = 0;
            Assert.That(GenJsonParser.TryParseDecimal(nonAsciiDigit.AsSpan(), ref idx, out decimal _), Is.False);
            Assert.That(idx, Is.EqualTo(0));

            var quoted = $"\"{nonAsciiDigit}\"";
            idx = 0;
            Assert.That(GenJsonParser.TryParseLong(quoted.AsSpan(), ref idx, out long _), Is.False);
            idx = 0;
            Assert.That(GenJsonParser.TryParseDouble(quoted.AsSpan(), ref idx, out double _), Is.False);

            // Trailing non-ASCII digit stops ASCII scan instead of consuming it
            var mixed = $"12{nonAsciiDigit},";
            idx = 0;
            Assert.That(GenJsonParser.TryParseInt(mixed.AsSpan(), ref idx, out int mixedVal), Is.True);
            Assert.That(mixedVal, Is.EqualTo(12));
            Assert.That(idx, Is.EqualTo(2));

            idx = 0;
            Assert.That(GenJsonParser.TrySkipValue(nonAsciiDigit.AsSpan(), ref idx), Is.False);
            Assert.That(idx, Is.EqualTo(0));
        }
    }
}

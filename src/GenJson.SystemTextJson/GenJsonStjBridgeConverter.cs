using System;
using System.Buffers;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GenJson.SystemTextJson
{
    public class GenJsonStjBridgeConverter<T> : JsonConverter<T>
    {
        private delegate void WriteUtf8Delegate(Span<byte> span, ref int index, T value);
        private delegate T ReadUtf8Delegate(ReadOnlySpan<byte> span, ref int index);
        private delegate int GetSizeUtf8Delegate(T value);

        private delegate void WriteCharDelegate(Span<char> span, ref int index, T value);
        private delegate T ReadCharDelegate(ReadOnlySpan<char> span, ref int index);
        private delegate int GetSizeCharDelegate(T value);

        private readonly WriteUtf8Delegate? _writeUtf8;
        private readonly ReadUtf8Delegate? _readUtf8;
        private readonly GetSizeUtf8Delegate? _getSizeUtf8;

        private readonly WriteCharDelegate? _writeChar;
        private readonly ReadCharDelegate? _readChar;
        private readonly GetSizeCharDelegate? _getSizeChar;

        private readonly IValueTypeReader<T>? _valueTypeReader;
        private readonly bool _hasReadUtf8Method;
        private readonly bool _hasReadCharMethod;

        [ThreadStatic]
        private static ArrayBufferWriter<byte>? t_bufferWriter;

        [ThreadStatic]
        private static Utf8JsonWriter? t_jsonWriter;

        private const int MaxCachedBufferCapacity = 65536;

        public GenJsonStjBridgeConverter(Type staticConverterType)
        {
            MethodInfo? readUtf8MethodInfo = null;
            MethodInfo? readCharMethodInfo = null;

            // 1. Try to bind UTF-8 methods
            var writeUtf8Method = staticConverterType.GetMethod("WriteJsonUtf8", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Span<byte>), typeof(int).MakeByRefType(), typeof(T) }, null);
            if (writeUtf8Method != null)
            {
                _writeUtf8 = (WriteUtf8Delegate)writeUtf8Method.CreateDelegate(typeof(WriteUtf8Delegate));
            }

            var readUtf8Method = staticConverterType.GetMethod("FromJsonUtf8", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(ReadOnlySpan<byte>), typeof(int).MakeByRefType() }, null);
            if (readUtf8Method != null)
            {
                if (readUtf8Method.ReturnType == typeof(T))
                {
                    _readUtf8 = (ReadUtf8Delegate)readUtf8Method.CreateDelegate(typeof(ReadUtf8Delegate));
                }
                else if (typeof(T).IsValueType && readUtf8Method.ReturnType == typeof(Nullable<>).MakeGenericType(typeof(T)))
                {
                    readUtf8MethodInfo = readUtf8Method;
                    _hasReadUtf8Method = true;
                }
            }

            var getSizeUtf8Method = staticConverterType.GetMethod("GetSizeUtf8", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(T) }, null);
            if (getSizeUtf8Method != null)
            {
                _getSizeUtf8 = (GetSizeUtf8Delegate)getSizeUtf8Method.CreateDelegate(typeof(GetSizeUtf8Delegate));
            }

            // 2. Try to bind Char methods as fallback
            var writeCharMethod = staticConverterType.GetMethod("WriteJson", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Span<char>), typeof(int).MakeByRefType(), typeof(T) }, null);
            if (writeCharMethod != null)
            {
                _writeChar = (WriteCharDelegate)writeCharMethod.CreateDelegate(typeof(WriteCharDelegate));
            }

            var readCharMethod = staticConverterType.GetMethod("FromJson", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(ReadOnlySpan<char>), typeof(int).MakeByRefType() }, null);
            if (readCharMethod != null)
            {
                if (readCharMethod.ReturnType == typeof(T))
                {
                    _readChar = (ReadCharDelegate)readCharMethod.CreateDelegate(typeof(ReadCharDelegate));
                }
                else if (typeof(T).IsValueType && readCharMethod.ReturnType == typeof(Nullable<>).MakeGenericType(typeof(T)))
                {
                    readCharMethodInfo = readCharMethod;
                    _hasReadCharMethod = true;
                }
            }

            if (_hasReadUtf8Method || _hasReadCharMethod)
            {
                var helperType = typeof(ValueTypeReaderHelper<>).MakeGenericType(typeof(T));
                _valueTypeReader = (IValueTypeReader<T>)Activator.CreateInstance(helperType, readUtf8MethodInfo, readCharMethodInfo)!;
            }

            var getSizeCharMethod = staticConverterType.GetMethod("GetSize", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(T) }, null);
            if (getSizeCharMethod != null)
            {
                _getSizeChar = (GetSizeCharDelegate)getSizeCharMethod.CreateDelegate(typeof(GetSizeCharDelegate));
            }

            if (_writeUtf8 == null && _writeChar == null)
            {
                ThrowHelper.ThrowInvalidConverterWrite(staticConverterType);
            }
            if (_readUtf8 == null && _readChar == null && _valueTypeReader == null)
            {
                ThrowHelper.ThrowInvalidConverterRead(staticConverterType);
            }
        }

        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.Null:
                    return default;

                case JsonTokenType.String:
                    return ReadStringToken(ref reader);

                case JsonTokenType.Number:
                case JsonTokenType.True:
                case JsonTokenType.False:
                    return ReadRawToken(ref reader);

                default:
                {
                    using (var doc = JsonDocument.ParseValue(ref reader))
                    {
                        var buffer = t_bufferWriter;
                        var writer = t_jsonWriter;
                        t_bufferWriter = null;
                        t_jsonWriter = null;

                        if (buffer == null)
                        {
                            buffer = new ArrayBufferWriter<byte>();
                        }
                        else
                        {
                            buffer.Clear();
                        }

                        if (writer == null)
                        {
                            writer = new Utf8JsonWriter(buffer);
                        }
                        else
                        {
                            writer.Reset(buffer);
                        }

                        try
                        {
                            doc.RootElement.WriteTo(writer);
                            writer.Flush();
                            return ReadFromUtf8(buffer.WrittenSpan);
                        }
                        finally
                        {
                            if (buffer.Capacity <= MaxCachedBufferCapacity)
                            {
                                buffer.Clear();
                                writer.Reset(buffer);
                                t_bufferWriter = buffer;
                                t_jsonWriter = writer;
                            }
                            else
                            {
                                writer.Dispose();
                            }
                        }
                    }
                }
            }
        }

        private T? ReadStringToken(ref Utf8JsonReader reader)
        {
            int rawLength = reader.HasValueSequence ? checked((int)reader.ValueSequence.Length) : reader.ValueSpan.Length;
            int totalLength = rawLength + 2;

            if (totalLength <= 256)
            {
                Span<byte> buffer = stackalloc byte[totalLength];
                buffer[0] = (byte)'"';
                if (reader.HasValueSequence)
                {
                    reader.ValueSequence.CopyTo(buffer.Slice(1, rawLength));
                }
                else
                {
                    reader.ValueSpan.CopyTo(buffer.Slice(1, rawLength));
                }
                buffer[totalLength - 1] = (byte)'"';
                return ReadFromUtf8(buffer);
            }

            byte[] rented = ArrayPool<byte>.Shared.Rent(totalLength);
            try
            {
                rented[0] = (byte)'"';
                if (reader.HasValueSequence)
                {
                    reader.ValueSequence.CopyTo(rented.AsSpan(1, rawLength));
                }
                else
                {
                    reader.ValueSpan.CopyTo(rented.AsSpan(1, rawLength));
                }
                rented[totalLength - 1] = (byte)'"';
                return ReadFromUtf8(rented.AsSpan(0, totalLength));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }

        private T? ReadRawToken(ref Utf8JsonReader reader)
        {
            if (!reader.HasValueSequence)
            {
                return ReadFromUtf8(reader.ValueSpan);
            }

            int rawLength = checked((int)reader.ValueSequence.Length);
            if (rawLength <= 256)
            {
                Span<byte> buffer = stackalloc byte[rawLength];
                reader.ValueSequence.CopyTo(buffer);
                return ReadFromUtf8(buffer);
            }

            byte[] rented = ArrayPool<byte>.Shared.Rent(rawLength);
            try
            {
                reader.ValueSequence.CopyTo(rented.AsSpan(0, rawLength));
                return ReadFromUtf8(rented.AsSpan(0, rawLength));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }

        private T? ReadFromUtf8(ReadOnlySpan<byte> utf8Bytes)
        {
            if (_readUtf8 != null)
            {
                int index = 0;
                return _readUtf8(utf8Bytes, ref index);
            }
            if (_valueTypeReader != null && _hasReadUtf8Method)
            {
                int index = 0;
                return _valueTypeReader.ReadUtf8(utf8Bytes, ref index);
            }
            if (_readChar != null || (_valueTypeReader != null && _hasReadCharMethod))
            {
                int maxCharCount = System.Text.Encoding.UTF8.GetMaxCharCount(utf8Bytes.Length);
                if (maxCharCount <= 256)
                {
                    Span<char> charBuffer = stackalloc char[maxCharCount];
                    int written = System.Text.Encoding.UTF8.GetChars(utf8Bytes, charBuffer);
                    return ReadFromChars(charBuffer.Slice(0, written));
                }

                char[] rentedChars = ArrayPool<char>.Shared.Rent(maxCharCount);
                try
                {
                    int written = System.Text.Encoding.UTF8.GetChars(utf8Bytes, rentedChars);
                    return ReadFromChars(rentedChars.AsSpan(0, written));
                }
                finally
                {
                    ArrayPool<char>.Shared.Return(rentedChars);
                }
            }

            ThrowHelper.ThrowDeserializationNotSupported();
            return default;
        }

        private T? ReadFromChars(ReadOnlySpan<char> chars)
        {
            int index = 0;
            if (_readChar != null)
            {
                return _readChar(chars, ref index);
            }
            return _valueTypeReader!.ReadChar(chars, ref index);
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNullValue();
                return;
            }

            if (_writeUtf8 != null && _getSizeUtf8 != null)
            {
                int size = _getSizeUtf8(value);
                byte[] buffer = ArrayPool<byte>.Shared.Rent(size);
                try
                {
                    int index = 0;
                    _writeUtf8(buffer, ref index, value);
                    writer.WriteRawValue(buffer.AsSpan(0, index));
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            }
            else if (_writeChar != null && _getSizeChar != null)
            {
                int size = _getSizeChar(value);
                char[] buffer = ArrayPool<char>.Shared.Rent(size);
                try
                {
                    int index = 0;
                    _writeChar(buffer, ref index, value);
                    
                    ReadOnlySpan<char> jsonChars = buffer.AsSpan(0, index);
                    int byteCount = System.Text.Encoding.UTF8.GetByteCount(jsonChars);
                    byte[] byteBuffer = ArrayPool<byte>.Shared.Rent(byteCount);
                    try
                    {
                        int written = System.Text.Encoding.UTF8.GetBytes(jsonChars, byteBuffer);
                        writer.WriteRawValue(byteBuffer.AsSpan(0, written));
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(byteBuffer);
                    }
                }
                finally
                {
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }
            else
            {
                ThrowHelper.ThrowSerializationNotSupported();
            }
        }
    }

    internal interface IValueTypeReader<T>
    {
        T ReadUtf8(ReadOnlySpan<byte> span, ref int index);
        T ReadChar(ReadOnlySpan<char> span, ref int index);
    }

    internal sealed class ValueTypeReaderHelper<TVal> : IValueTypeReader<TVal> where TVal : struct
    {
        private delegate TVal? ReadUtf8NullableDelegate(ReadOnlySpan<byte> span, ref int index);
        private delegate TVal? ReadCharNullableDelegate(ReadOnlySpan<char> span, ref int index);

        private readonly ReadUtf8NullableDelegate? _utf8Delegate;
        private readonly ReadCharNullableDelegate? _charDelegate;

        public ValueTypeReaderHelper(MethodInfo? utf8Method, MethodInfo? charMethod)
        {
            if (utf8Method != null)
            {
                _utf8Delegate = (ReadUtf8NullableDelegate)utf8Method.CreateDelegate(typeof(ReadUtf8NullableDelegate));
            }
            if (charMethod != null)
            {
                _charDelegate = (ReadCharNullableDelegate)charMethod.CreateDelegate(typeof(ReadCharNullableDelegate));
            }
        }

        public TVal ReadUtf8(ReadOnlySpan<byte> span, ref int index)
        {
            return _utf8Delegate!(span, ref index).GetValueOrDefault();
        }

        public TVal ReadChar(ReadOnlySpan<char> span, ref int index)
        {
            return _charDelegate!(span, ref index).GetValueOrDefault();
        }
    }
}

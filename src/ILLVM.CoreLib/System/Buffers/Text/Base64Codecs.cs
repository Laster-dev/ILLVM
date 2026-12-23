#nullable enable

using System;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace System.Buffers.Text
{
    public static class Base64
    {
        private const byte PaddingByte = (byte)'=';
        private const char PaddingChar = '=';
        private const int MaximumEncodeLength = (int.MaxValue / 4) * 3;

        private static ReadOnlySpan<byte> EncodingMap =>
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/"u8;

        private static readonly sbyte[] DecodingMap = new sbyte[]
        {
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, 62, -1, -1, -1, 63,
            52, 53, 54, 55, 56, 57, 58, 59, 60, 61, -1, -1, -1, -1, -1, -1,
            -1,  0,  1,  2,  3,  4,  5,  6,  7,  8,  9, 10, 11, 12, 13, 14,
            15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, -1, -1, -1, -1, -1,
            -1, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40,
            41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetEncodedLength(int bytesLength)
        {
            if ((uint)bytesLength > MaximumEncodeLength)
            {
                ThrowArgumentOutOfRange(nameof(bytesLength));
            }

            return ((bytesLength + 2) / 3) * 4;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetMaxEncodedToUtf8Length(int length) => GetEncodedLength(length);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetMaxDecodedLength(int base64Length)
        {
            if (base64Length < 0)
            {
                ThrowArgumentOutOfRange(nameof(base64Length));
            }

            return (base64Length >> 2) * 3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetMaxDecodedFromUtf8Length(int length)
        {
            if (length < 0)
            {
                ThrowArgumentOutOfRange(nameof(length));
            }

            return (length >> 2) * 3;
        }

        public static OperationStatus EncodeToUtf8(
            ReadOnlySpan<byte> bytes,
            Span<byte> utf8,
            out int bytesConsumed,
            out int bytesWritten,
            bool isFinalBlock = true)
        {
            ReadOnlySpan<byte> map = EncodingMap;
            int srcLen = bytes.Length;
            int dstLen = utf8.Length;
            int srcIndex = 0;
            int dstIndex = 0;

            int maxSrc = srcLen - 2;
            while (srcIndex < maxSrc)
            {
                if (dstIndex + 4 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = bytes[srcIndex];
                int b1 = bytes[srcIndex + 1];
                int b2 = bytes[srcIndex + 2];

                utf8[dstIndex] = map[b0 >> 2];
                utf8[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                utf8[dstIndex + 2] = map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                utf8[dstIndex + 3] = map[b2 & 0x3F];

                srcIndex += 3;
                dstIndex += 4;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (dstIndex + 4 > dstLen)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.DestinationTooSmall;
            }

            if (remaining == 1)
            {
                int b0 = bytes[srcIndex];
                utf8[dstIndex] = map[b0 >> 2];
                utf8[dstIndex + 1] = map[(b0 & 0x03) << 4];
                utf8[dstIndex + 2] = PaddingByte;
                utf8[dstIndex + 3] = PaddingByte;
                srcIndex += 1;
                dstIndex += 4;
            }
            else
            {
                int b0 = bytes[srcIndex];
                int b1 = bytes[srcIndex + 1];
                utf8[dstIndex] = map[b0 >> 2];
                utf8[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                utf8[dstIndex + 2] = map[(b1 & 0x0F) << 2];
                utf8[dstIndex + 3] = PaddingByte;
                srcIndex += 2;
                dstIndex += 4;
            }

            bytesConsumed = srcIndex;
            bytesWritten = dstIndex;
            return OperationStatus.Done;
        }

        public static OperationStatus EncodeToUtf8InPlace(
            Span<byte> buffer,
            int dataLength,
            out int bytesWritten)
        {
            if (dataLength < 0 || dataLength > buffer.Length)
            {
                bytesWritten = 0;
                return OperationStatus.DestinationTooSmall;
            }

            if (dataLength > MaximumEncodeLength)
            {
                bytesWritten = 0;
                return OperationStatus.DestinationTooSmall;
            }

            int encodedLength = ((dataLength + 2) / 3) * 4;
            if (encodedLength > buffer.Length)
            {
                bytesWritten = 0;
                return OperationStatus.DestinationTooSmall;
            }

            ReadOnlySpan<byte> map = EncodingMap;
            int remainder = dataLength % 3;
            int srcIndex = dataLength - remainder;
            int dstIndex = encodedLength;

            if (remainder == 1)
            {
                dstIndex -= 4;
                int b0 = buffer[srcIndex];
                buffer[dstIndex] = map[b0 >> 2];
                buffer[dstIndex + 1] = map[(b0 & 0x03) << 4];
                buffer[dstIndex + 2] = PaddingByte;
                buffer[dstIndex + 3] = PaddingByte;
            }
            else if (remainder == 2)
            {
                dstIndex -= 4;
                int b0 = buffer[srcIndex];
                int b1 = buffer[srcIndex + 1];
                buffer[dstIndex] = map[b0 >> 2];
                buffer[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                buffer[dstIndex + 2] = map[(b1 & 0x0F) << 2];
                buffer[dstIndex + 3] = PaddingByte;
            }

            while (srcIndex > 0)
            {
                srcIndex -= 3;
                dstIndex -= 4;

                int b0 = buffer[srcIndex];
                int b1 = buffer[srcIndex + 1];
                int b2 = buffer[srcIndex + 2];

                buffer[dstIndex] = map[b0 >> 2];
                buffer[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                buffer[dstIndex + 2] = map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                buffer[dstIndex + 3] = map[b2 & 0x3F];
            }

            bytesWritten = encodedLength;
            return OperationStatus.Done;
        }

        public static OperationStatus DecodeFromUtf8(
            ReadOnlySpan<byte> utf8,
            Span<byte> bytes,
            out int bytesConsumed,
            out int bytesWritten,
            bool isFinalBlock = true)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int srcLen = utf8.Length;
            int dstLen = bytes.Length;
            int srcIndex = 0;
            int dstIndex = 0;

            if (srcLen == 0)
            {
                bytesConsumed = 0;
                bytesWritten = 0;
                return OperationStatus.Done;
            }

            int fullQuadLimit = (srcLen & ~3) - (isFinalBlock ? 4 : 0);
            while (srcIndex < fullQuadLimit)
            {
                int i0 = map[utf8[srcIndex]];
                int i1 = map[utf8[srcIndex + 1]];
                int i2 = map[utf8[srcIndex + 2]];
                int i3 = map[utf8[srcIndex + 3]];

                if ((i0 | i1 | i2 | i3) < 0)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.InvalidData;
                }

                if (dstIndex + 3 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                bytes[dstIndex] = (byte)((i0 << 2) | (i1 >> 4));
                bytes[dstIndex + 1] = (byte)(((i1 & 0x0F) << 4) | (i2 >> 2));
                bytes[dstIndex + 2] = (byte)(((i2 & 0x03) << 6) | i3);

                srcIndex += 4;
                dstIndex += 3;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return srcIndex == srcLen ? OperationStatus.Done : OperationStatus.NeedMoreData;
            }

            if ((srcLen & 3) != 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            byte c0 = utf8[srcIndex];
            byte c1 = utf8[srcIndex + 1];
            byte c2 = utf8[srcIndex + 2];
            byte c3 = utf8[srcIndex + 3];

            int d0 = map[c0];
            int d1 = map[c1];
            if ((d0 | d1) < 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            if (c3 == PaddingByte)
            {
                if (c2 == PaddingByte)
                {
                    if (dstIndex + 1 > dstLen)
                    {
                        bytesConsumed = srcIndex;
                        bytesWritten = dstIndex;
                        return OperationStatus.DestinationTooSmall;
                    }

                    bytes[dstIndex] = (byte)((d0 << 2) | (d1 >> 4));
                    bytesConsumed = srcIndex + 4;
                    bytesWritten = dstIndex + 1;
                    return OperationStatus.Done;
                }

                int d2 = map[c2];
                if (d2 < 0)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.InvalidData;
                }

                if (dstIndex + 2 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                bytes[dstIndex] = (byte)((d0 << 2) | (d1 >> 4));
                bytes[dstIndex + 1] = (byte)(((d1 & 0x0F) << 4) | (d2 >> 2));
                bytesConsumed = srcIndex + 4;
                bytesWritten = dstIndex + 2;
                return OperationStatus.Done;
            }
            else
            {
                int d2 = map[c2];
                int d3 = map[c3];
                if ((d2 | d3) < 0)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.InvalidData;
                }

                if (dstIndex + 3 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                bytes[dstIndex] = (byte)((d0 << 2) | (d1 >> 4));
                bytes[dstIndex + 1] = (byte)(((d1 & 0x0F) << 4) | (d2 >> 2));
                bytes[dstIndex + 2] = (byte)(((d2 & 0x03) << 6) | d3);
                bytesConsumed = srcIndex + 4;
                bytesWritten = dstIndex + 3;
                return OperationStatus.Done;
            }
        }

        public static OperationStatus DecodeFromUtf8InPlace(
            Span<byte> buffer,
            out int bytesWritten)
        {
            return DecodeFromUtf8(buffer, buffer, out _, out bytesWritten, isFinalBlock: true);
        }

        public static int EncodeToChars(ReadOnlySpan<byte> bytes, Span<char> chars)
        {
            if (!TryEncodeToChars(bytes, chars, out int charsWritten))
            {
                ThrowArgumentException("Destination span is too small.", nameof(chars));
            }

            return charsWritten;
        }

        public static bool TryEncodeToChars(ReadOnlySpan<byte> bytes, Span<char> chars, out int charsWritten)
        {
            int srcLen = bytes.Length;
            if (srcLen > MaximumEncodeLength)
            {
                charsWritten = 0;
                return false;
            }

            int encodedLen = ((srcLen + 2) / 3) * 4;
            if (chars.Length < encodedLen)
            {
                charsWritten = 0;
                return false;
            }

            ReadOnlySpan<byte> map = EncodingMap;
            int srcIndex = 0;
            int dstIndex = 0;
            int maxSrc = srcLen - 2;

            while (srcIndex < maxSrc)
            {
                int b0 = bytes[srcIndex];
                int b1 = bytes[srcIndex + 1];
                int b2 = bytes[srcIndex + 2];

                chars[dstIndex] = (char)map[b0 >> 2];
                chars[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                chars[dstIndex + 2] = (char)map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                chars[dstIndex + 3] = (char)map[b2 & 0x3F];

                srcIndex += 3;
                dstIndex += 4;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 1)
            {
                int b0 = bytes[srcIndex];
                chars[dstIndex] = (char)map[b0 >> 2];
                chars[dstIndex + 1] = (char)map[(b0 & 0x03) << 4];
                chars[dstIndex + 2] = PaddingChar;
                chars[dstIndex + 3] = PaddingChar;
            }
            else if (remaining == 2)
            {
                int b0 = bytes[srcIndex];
                int b1 = bytes[srcIndex + 1];
                chars[dstIndex] = (char)map[b0 >> 2];
                chars[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                chars[dstIndex + 2] = (char)map[(b1 & 0x0F) << 2];
                chars[dstIndex + 3] = PaddingChar;
            }

            charsWritten = encodedLen;
            return true;
        }

        public static string EncodeToString(ReadOnlySpan<byte> bytes)
        {
            if (bytes.IsEmpty)
            {
                return string.Empty;
            }

            int encodedLen = GetMaxEncodedToUtf8Length(bytes.Length);
            char[] buffer = encodedLen <= 256 ? new char[encodedLen] : ArrayPool<char>.Shared.Rent(encodedLen);
            try
            {
                EncodeToChars(bytes, buffer.AsSpan(0, encodedLen));
                return new string(buffer, 0, encodedLen);
            }
            finally
            {
                if (encodedLen > 256)
                {
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }
        }

        public static OperationStatus EncodeToChars(ReadOnlySpan<byte> source, Span<char> destination,
            out int bytesConsumed, out int charsWritten, bool isFinalBlock = true)
        {
            ReadOnlySpan<byte> map = EncodingMap;
            int srcLen = source.Length;
            int dstLen = destination.Length;
            int srcIndex = 0;
            int dstIndex = 0;

            int maxSrc = srcLen - 2;
            while (srcIndex < maxSrc)
            {
                if (dstIndex + 4 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    charsWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                int b2 = source[srcIndex + 2];

                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = (char)map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                destination[dstIndex + 3] = (char)map[b2 & 0x3F];

                srcIndex += 3;
                dstIndex += 4;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 0)
            {
                bytesConsumed = srcIndex;
                charsWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = srcIndex;
                charsWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (dstIndex + 4 > dstLen)
            {
                bytesConsumed = srcIndex;
                charsWritten = dstIndex;
                return OperationStatus.DestinationTooSmall;
            }

            if (remaining == 1)
            {
                int b0 = source[srcIndex];
                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[(b0 & 0x03) << 4];
                destination[dstIndex + 2] = PaddingChar;
                destination[dstIndex + 3] = PaddingChar;
            }
            else
            {
                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = (char)map[(b1 & 0x0F) << 2];
                destination[dstIndex + 3] = PaddingChar;
            }

            bytesConsumed = srcLen;
            charsWritten = dstIndex + 4;
            return OperationStatus.Done;
        }

        public static char[] EncodeToChars(ReadOnlySpan<byte> source)
        {
            char[] destination = new char[GetEncodedLength(source.Length)];
            EncodeToChars(source, destination);
            return destination;
        }

        public static int EncodeToUtf8(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            OperationStatus status = EncodeToUtf8(source, destination, out _, out int bytesWritten);
            if (status == OperationStatus.Done)
            {
                return bytesWritten;
            }

            ThrowArgumentException("Destination span is too small.", nameof(destination));
            return 0;
        }

        public static byte[] EncodeToUtf8(ReadOnlySpan<byte> source)
        {
            byte[] destination = new byte[GetEncodedLength(source.Length)];
            EncodeToUtf8(source, destination);
            return destination;
        }

        public static bool TryEncodeToUtf8(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = EncodeToUtf8(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public static bool TryEncodeToUtf8InPlace(Span<byte> buffer, int dataLength, out int bytesWritten)
        {
            OperationStatus status = EncodeToUtf8InPlace(buffer, dataLength, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public static OperationStatus DecodeFromChars(ReadOnlySpan<char> source, Span<byte> destination,
            out int charsConsumed, out int bytesWritten, bool isFinalBlock = true)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = source.Length;
            int dstLen = destination.Length;
            int i = 0;
            int dstIndex = 0;
            int q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            int qCount = 0;
            int padCount = 0;
            bool paddingSeen = false;
            int quadStart = 0;

            while (i < len)
            {
                char ch = source[i];
                if (IsWhiteSpace(ch))
                {
                    i++;
                    continue;
                }

                if (qCount == 0) quadStart = i;

                if (ch == PaddingChar)
                {
                    if (qCount < 2 || padCount >= 2)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    paddingSeen = true;
                    padCount++;
                    qCount++;
                }
                else
                {
                    if (paddingSeen || ch > 127)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    int val = map[ch];
                    if (val < 0)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    switch (qCount)
                    {
                        case 0: q0 = val; break;
                        case 1: q1 = val; break;
                        case 2: q2 = val; break;
                        case 3: q3 = val; break;
                    }
                    qCount++;
                }

                if (qCount == 4)
                {
                    int needed = padCount == 0 ? 3 : (padCount == 1 ? 2 : 1);
                    if (dstIndex + needed > dstLen)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.DestinationTooSmall;
                    }

                    destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                    if (needed >= 2) destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                    if (needed >= 3) destination[dstIndex + 2] = (byte)(((q2 & 0x03) << 6) | q3);
                    dstIndex += needed;
                    qCount = 0;
                    padCount = 0;
                    i++;
                    continue;
                }

                i++;
            }

            if (qCount == 0)
            {
                charsConsumed = i;
                bytesWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                charsConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            charsConsumed = quadStart;
            bytesWritten = dstIndex;
            return OperationStatus.InvalidData;
        }

        public static int DecodeFromUtf8(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            OperationStatus status = DecodeFromUtf8(source, destination, out _, out int bytesWritten);
            if (status == OperationStatus.Done)
            {
                return bytesWritten;
            }

            if (status == OperationStatus.DestinationTooSmall)
            {
                ThrowArgumentException("Destination span is too small.", nameof(destination));
            }

            ThrowFormatException("The input is not a valid Base-64 string.");
            return 0;
        }

        public static byte[] DecodeFromUtf8(ReadOnlySpan<byte> source)
        {
            if (source.IsEmpty)
            {
                return [];
            }

            byte[] buffer = new byte[GetMaxDecodedLength(source.Length)];
            OperationStatus status = DecodeFromUtf8(source, buffer, out _, out int bytesWritten);
            if (status != OperationStatus.Done)
            {
                ThrowFormatException("The input is not a valid Base-64 string.");
            }

            if (bytesWritten == buffer.Length)
            {
                return buffer;
            }

            byte[] result = new byte[bytesWritten];
            for (int i = 0; i < bytesWritten; i++) result[i] = buffer[i];
            return result;
        }

        public static bool TryDecodeFromUtf8(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = DecodeFromUtf8(source, destination, out _, out bytesWritten);
            if (status == OperationStatus.InvalidData)
            {
                ThrowFormatException("The input is not a valid Base-64 string.");
            }

            return status == OperationStatus.Done;
        }

        public static int DecodeFromChars(ReadOnlySpan<char> chars, Span<byte> bytes)
        {
            OperationStatus status = DecodeFromCharsCore(chars, bytes, out int bytesWritten);
            if (status == OperationStatus.DestinationTooSmall)
            {
                ThrowArgumentException("Destination span is too small.", nameof(bytes));
            }
            if (status == OperationStatus.InvalidData)
            {
                ThrowFormatException("The input is not a valid Base-64 string.");
            }

            return bytesWritten;
        }

        public static bool TryDecodeFromChars(ReadOnlySpan<char> chars, Span<byte> bytes, out int bytesWritten)
        {
            OperationStatus status = DecodeFromCharsCore(chars, bytes, out bytesWritten);
            if (status != OperationStatus.Done)
            {
                bytesWritten = 0;
                return false;
            }

            return true;
        }

        public static byte[] DecodeFromChars(ReadOnlySpan<char> chars)
        {
            if (chars.IsEmpty)
            {
                return [];
            }

            if (!IsValid(chars, out int decodedLength))
            {
                ThrowFormatException("The input is not a valid Base-64 string.");
            }

            if (decodedLength == 0)
            {
                return [];
            }

            byte[] result = new byte[decodedLength];
            OperationStatus status = DecodeFromCharsCore(chars, result, out _);
            if (status != OperationStatus.Done)
            {
                ThrowFormatException("The input is not a valid Base-64 string.");
            }

            return result;
        }

        public static bool IsValid(ReadOnlySpan<char> base64Text)
        {
            return IsValid(base64Text, out _);
        }

        public static bool IsValid(ReadOnlySpan<char> base64Text, out int decodedLength)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = base64Text.Length;
            int nonWhiteSpaceCount = 0;
            int paddingCount = 0;
            bool paddingSeen = false;

            for (int i = 0; i < len; i++)
            {
                char ch = base64Text[i];
                if (IsWhiteSpace(ch))
                {
                    continue;
                }

                if (ch == PaddingChar)
                {
                    paddingSeen = true;
                    paddingCount++;
                    if (paddingCount > 2)
                    {
                        decodedLength = 0;
                        return false;
                    }
                    nonWhiteSpaceCount++;
                }
                else
                {
                    if (paddingSeen || ch > 127 || map[ch] < 0)
                    {
                        decodedLength = 0;
                        return false;
                    }
                    nonWhiteSpaceCount++;
                }
            }

            if (nonWhiteSpaceCount == 0)
            {
                decodedLength = 0;
                return true;
            }

            if ((nonWhiteSpaceCount & 3) != 0)
            {
                decodedLength = 0;
                return false;
            }

            decodedLength = ((nonWhiteSpaceCount >> 2) * 3) - paddingCount;
            return true;
        }

        public static bool IsValid(ReadOnlySpan<byte> base64TextUtf8)
        {
            return IsValid(base64TextUtf8, out _);
        }

        public static bool IsValid(ReadOnlySpan<byte> base64TextUtf8, out int decodedLength)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = base64TextUtf8.Length;
            int nonWhiteSpaceCount = 0;
            int paddingCount = 0;
            bool paddingSeen = false;

            for (int i = 0; i < len; i++)
            {
                byte b = base64TextUtf8[i];
                if (IsWhiteSpace(b))
                {
                    continue;
                }

                if (b == PaddingByte)
                {
                    paddingSeen = true;
                    paddingCount++;
                    if (paddingCount > 2)
                    {
                        decodedLength = 0;
                        return false;
                    }
                    nonWhiteSpaceCount++;
                }
                else
                {
                    if (paddingSeen || map[b] < 0)
                    {
                        decodedLength = 0;
                        return false;
                    }
                    nonWhiteSpaceCount++;
                }
            }

            if (nonWhiteSpaceCount == 0)
            {
                decodedLength = 0;
                return true;
            }

            if ((nonWhiteSpaceCount & 3) != 0)
            {
                decodedLength = 0;
                return false;
            }

            decodedLength = ((nonWhiteSpaceCount >> 2) * 3) - paddingCount;
            return true;
        }

        private static OperationStatus DecodeFromCharsCore(ReadOnlySpan<char> chars, Span<byte> bytes, out int bytesWritten)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = chars.Length;
            int dstLen = bytes.Length;
            int dstIndex = 0;

            int q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            int qCount = 0;
            int padCount = 0;
            bool paddingSeen = false;

            for (int i = 0; i < len; i++)
            {
                char ch = chars[i];
                if (IsWhiteSpace(ch))
                {
                    continue;
                }

                if (ch == PaddingChar)
                {
                    if (qCount < 2 || padCount >= 2)
                    {
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    paddingSeen = true;
                    padCount++;
                    qCount++;
                }
                else
                {
                    if (paddingSeen || ch > 127)
                    {
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    int val = map[ch];
                    if (val < 0)
                    {
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    switch (qCount)
                    {
                        case 0: q0 = val; break;
                        case 1: q1 = val; break;
                        case 2: q2 = val; break;
                        case 3: q3 = val; break;
                    }

                    qCount++;
                }

                if (qCount == 4)
                {
                    if (padCount == 0)
                    {
                        if (dstIndex + 3 > dstLen)
                        {
                            bytesWritten = dstIndex;
                            return OperationStatus.DestinationTooSmall;
                        }

                        bytes[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                        bytes[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                        bytes[dstIndex + 2] = (byte)(((q2 & 0x03) << 6) | q3);
                        dstIndex += 3;
                    }
                    else if (padCount == 1)
                    {
                        if (dstIndex + 2 > dstLen)
                        {
                            bytesWritten = dstIndex;
                            return OperationStatus.DestinationTooSmall;
                        }

                        bytes[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                        bytes[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                        dstIndex += 2;
                    }
                    else
                    {
                        if (dstIndex + 1 > dstLen)
                        {
                            bytesWritten = dstIndex;
                            return OperationStatus.DestinationTooSmall;
                        }

                        bytes[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                        dstIndex += 1;
                    }

                    qCount = 0;
                }
            }

            if (qCount != 0)
            {
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            bytesWritten = dstIndex;
            return OperationStatus.Done;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsWhiteSpace(int ch) =>
            ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n';

        private static void ThrowArgumentOutOfRange(string paramName) =>
            throw new ArgumentOutOfRangeException(paramName);

        private static void ThrowArgumentException(string message, string paramName) =>
            throw new ArgumentException(message, paramName);

        private static void ThrowFormatException(string message) =>
            throw new FormatException(message);
    }

    public static class Base64Url
    {
        private const int MaximumEncodeLength = (int.MaxValue / 4) * 3;
        private const byte PaddingByte = (byte)'=';
        private const char PaddingChar = '=';

        private static ReadOnlySpan<byte> EncodingMap =>
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_"u8;

        private static readonly sbyte[] DecodingMap = new sbyte[]
        {
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, 62, -1, -1,
            52, 53, 54, 55, 56, 57, 58, 59, 60, 61, -1, -1, -1, -1, -1, -1,
            -1,  0,  1,  2,  3,  4,  5,  6,  7,  8,  9, 10, 11, 12, 13, 14,
            15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, -1, -1, -1, -1, 63,
            -1, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40,
            41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetEncodedLength(int bytesLength)
        {
            if ((uint)bytesLength > MaximumEncodeLength)
            {
                ThrowArgumentOutOfRange(nameof(bytesLength));
            }

            int fullGroups = bytesLength / 3;
            int remainder = bytesLength % 3;
            return (fullGroups * 4) + (remainder == 0 ? 0 : remainder + 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetMaxDecodedLength(int base64Length)
        {
            if (base64Length < 0)
            {
                ThrowArgumentOutOfRange(nameof(base64Length));
            }

            int fullGroups = base64Length >> 2;
            int remainder = base64Length & 3;
            return (fullGroups * 3) + (remainder == 0 ? 0 : remainder - 1);
        }

        public static OperationStatus EncodeToUtf8(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesConsumed,
            out int bytesWritten,
            bool isFinalBlock = true)
        {
            ReadOnlySpan<byte> map = EncodingMap;
            int srcLen = source.Length;
            int dstLen = destination.Length;
            int srcIndex = 0;
            int dstIndex = 0;

            int maxSrc = srcLen - 2;
            while (srcIndex < maxSrc)
            {
                if (dstIndex + 4 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                int b2 = source[srcIndex + 2];

                destination[dstIndex] = map[b0 >> 2];
                destination[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                destination[dstIndex + 3] = map[b2 & 0x3F];

                srcIndex += 3;
                dstIndex += 4;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (remaining == 1)
            {
                if (dstIndex + 2 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                destination[dstIndex] = map[b0 >> 2];
                destination[dstIndex + 1] = map[(b0 & 0x03) << 4];
                srcIndex += 1;
                dstIndex += 2;
            }
            else
            {
                if (dstIndex + 3 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                destination[dstIndex] = map[b0 >> 2];
                destination[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = map[(b1 & 0x0F) << 2];
                srcIndex += 2;
                dstIndex += 3;
            }

            bytesConsumed = srcIndex;
            bytesWritten = dstIndex;
            return OperationStatus.Done;
        }

        public static byte[] EncodeToUtf8(ReadOnlySpan<byte> source)
        {
            if (source.IsEmpty)
            {
                return [];
            }

            int encodedLen = GetEncodedLength(source.Length);
            byte[] result = new byte[encodedLen];
            EncodeToUtf8(source, result, out _, out _, isFinalBlock: true);
            return result;
        }

        public static OperationStatus EncodeToUtf8InPlace(
            Span<byte> buffer,
            int dataLength,
            out int bytesWritten)
        {
            if (dataLength < 0 || dataLength > buffer.Length || dataLength > MaximumEncodeLength)
            {
                bytesWritten = 0;
                return OperationStatus.DestinationTooSmall;
            }

            int encodedLength = GetEncodedLength(dataLength);
            if (encodedLength > buffer.Length)
            {
                bytesWritten = 0;
                return OperationStatus.DestinationTooSmall;
            }

            ReadOnlySpan<byte> map = EncodingMap;
            int remainder = dataLength % 3;
            int srcIndex = dataLength - remainder;
            int dstIndex = encodedLength;

            if (remainder == 1)
            {
                dstIndex -= 2;
                int b0 = buffer[srcIndex];
                buffer[dstIndex] = map[b0 >> 2];
                buffer[dstIndex + 1] = map[(b0 & 0x03) << 4];
            }
            else if (remainder == 2)
            {
                dstIndex -= 3;
                int b0 = buffer[srcIndex];
                int b1 = buffer[srcIndex + 1];
                buffer[dstIndex] = map[b0 >> 2];
                buffer[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                buffer[dstIndex + 2] = map[(b1 & 0x0F) << 2];
            }

            while (srcIndex > 0)
            {
                srcIndex -= 3;
                dstIndex -= 4;

                int b0 = buffer[srcIndex];
                int b1 = buffer[srcIndex + 1];
                int b2 = buffer[srcIndex + 2];

                buffer[dstIndex] = map[b0 >> 2];
                buffer[dstIndex + 1] = map[((b0 & 0x03) << 4) | (b1 >> 4)];
                buffer[dstIndex + 2] = map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                buffer[dstIndex + 3] = map[b2 & 0x3F];
            }

            bytesWritten = encodedLength;
            return OperationStatus.Done;
        }

        public static OperationStatus DecodeFromUtf8(
            ReadOnlySpan<byte> source,
            Span<byte> destination,
            out int bytesConsumed,
            out int bytesWritten,
            bool isFinalBlock = true)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int srcLen = source.Length;
            int dstLen = destination.Length;
            int srcIndex = 0;
            int dstIndex = 0;

            int fullQuadLimit = srcLen & ~3;
            while (srcIndex < fullQuadLimit)
            {
                int i0 = map[source[srcIndex]];
                int i1 = map[source[srcIndex + 1]];
                int i2 = map[source[srcIndex + 2]];
                int i3 = map[source[srcIndex + 3]];

                if ((i0 | i1 | i2 | i3) < 0)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.InvalidData;
                }

                if (dstIndex + 3 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                destination[dstIndex] = (byte)((i0 << 2) | (i1 >> 4));
                destination[dstIndex + 1] = (byte)(((i1 & 0x0F) << 4) | (i2 >> 2));
                destination[dstIndex + 2] = (byte)(((i2 & 0x03) << 6) | i3);

                srcIndex += 4;
                dstIndex += 3;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (remaining == 1)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            int d0 = map[source[srcIndex]];
            int d1 = map[source[srcIndex + 1]];
            if ((d0 | d1) < 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            if (remaining == 2)
            {
                if (dstIndex + 1 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                destination[dstIndex] = (byte)((d0 << 2) | (d1 >> 4));
                bytesConsumed = srcIndex + 2;
                bytesWritten = dstIndex + 1;
                return OperationStatus.Done;
            }

            int d2 = map[source[srcIndex + 2]];
            if (d2 < 0)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            if (dstIndex + 2 > dstLen)
            {
                bytesConsumed = srcIndex;
                bytesWritten = dstIndex;
                return OperationStatus.DestinationTooSmall;
            }

            destination[dstIndex] = (byte)((d0 << 2) | (d1 >> 4));
            destination[dstIndex + 1] = (byte)(((d1 & 0x0F) << 4) | (d2 >> 2));
            bytesConsumed = srcIndex + 3;
            bytesWritten = dstIndex + 2;
            return OperationStatus.Done;
        }

        public static byte[] DecodeFromUtf8(ReadOnlySpan<byte> source)
        {
            if (source.IsEmpty)
            {
                return [];
            }

            if (!IsValid(source, out int decodedLength))
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            byte[] result = new byte[decodedLength];
            OperationStatus status = DecodeFromUtf8(source, result, out _, out _, isFinalBlock: true);
            if (status != OperationStatus.Done)
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            return result;
        }

        public static OperationStatus DecodeFromUtf8InPlace(
            Span<byte> buffer,
            out int bytesWritten)
        {
            return DecodeFromUtf8(buffer, buffer, out _, out bytesWritten, isFinalBlock: true);
        }

        public static int EncodeToChars(ReadOnlySpan<byte> source, Span<char> destination)
        {
            if (!TryEncodeToChars(source, destination, out int charsWritten))
            {
                ThrowArgumentException("Destination span is too small.", nameof(destination));
            }

            return charsWritten;
        }

        public static bool TryEncodeToChars(ReadOnlySpan<byte> source, Span<char> destination, out int charsWritten)
        {
            int srcLen = source.Length;
            if (srcLen > MaximumEncodeLength)
            {
                charsWritten = 0;
                return false;
            }

            int encodedLen = GetEncodedLength(srcLen);
            if (destination.Length < encodedLen)
            {
                charsWritten = 0;
                return false;
            }

            ReadOnlySpan<byte> map = EncodingMap;
            int srcIndex = 0;
            int dstIndex = 0;
            int maxSrc = srcLen - 2;

            while (srcIndex < maxSrc)
            {
                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                int b2 = source[srcIndex + 2];

                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = (char)map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                destination[dstIndex + 3] = (char)map[b2 & 0x3F];

                srcIndex += 3;
                dstIndex += 4;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 1)
            {
                int b0 = source[srcIndex];
                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[(b0 & 0x03) << 4];
            }
            else if (remaining == 2)
            {
                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = (char)map[(b1 & 0x0F) << 2];
            }

            charsWritten = encodedLen;
            return true;
        }

        public static string EncodeToString(ReadOnlySpan<byte> source)
        {
            if (source.IsEmpty)
            {
                return string.Empty;
            }

            int encodedLen = GetEncodedLength(source.Length);
            char[] buffer = encodedLen <= 256 ? new char[encodedLen] : ArrayPool<char>.Shared.Rent(encodedLen);
            try
            {
                EncodeToChars(source, buffer.AsSpan(0, encodedLen));
                return new string(buffer, 0, encodedLen);
            }
            finally
            {
                if (encodedLen > 256)
                {
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }
        }

        public static int EncodeToUtf8(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            OperationStatus status = EncodeToUtf8(source, destination, out _, out int bytesWritten);
            if (status == OperationStatus.Done)
            {
                return bytesWritten;
            }

            ThrowArgumentException("Destination span is too small.", nameof(destination));
            return 0;
        }

        public static bool TryEncodeToUtf8(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = EncodeToUtf8(source, destination, out _, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public static bool TryEncodeToUtf8InPlace(Span<byte> buffer, int dataLength, out int bytesWritten)
        {
            OperationStatus status = EncodeToUtf8InPlace(buffer, dataLength, out bytesWritten);
            return status == OperationStatus.Done;
        }

        public static OperationStatus EncodeToChars(ReadOnlySpan<byte> source, Span<char> destination,
            out int bytesConsumed, out int charsWritten, bool isFinalBlock = true)
        {
            ReadOnlySpan<byte> map = EncodingMap;
            int srcLen = source.Length;
            int dstLen = destination.Length;
            int srcIndex = 0;
            int dstIndex = 0;

            int maxSrc = srcLen - 2;
            while (srcIndex < maxSrc)
            {
                if (dstIndex + 4 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    charsWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                int b2 = source[srcIndex + 2];

                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = (char)map[((b1 & 0x0F) << 2) | (b2 >> 6)];
                destination[dstIndex + 3] = (char)map[b2 & 0x3F];

                srcIndex += 3;
                dstIndex += 4;
            }

            int remaining = srcLen - srcIndex;
            if (remaining == 0)
            {
                bytesConsumed = srcIndex;
                charsWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = srcIndex;
                charsWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (remaining == 1)
            {
                if (dstIndex + 2 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    charsWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[(b0 & 0x03) << 4];
                srcIndex += 1;
                dstIndex += 2;
            }
            else
            {
                if (dstIndex + 3 > dstLen)
                {
                    bytesConsumed = srcIndex;
                    charsWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                int b0 = source[srcIndex];
                int b1 = source[srcIndex + 1];
                destination[dstIndex] = (char)map[b0 >> 2];
                destination[dstIndex + 1] = (char)map[((b0 & 0x03) << 4) | (b1 >> 4)];
                destination[dstIndex + 2] = (char)map[(b1 & 0x0F) << 2];
                srcIndex += 2;
                dstIndex += 3;
            }

            bytesConsumed = srcIndex;
            charsWritten = dstIndex;
            return OperationStatus.Done;
        }

        public static char[] EncodeToChars(ReadOnlySpan<byte> source)
        {
            char[] destination = new char[GetEncodedLength(source.Length)];
            EncodeToChars(source, destination);
            return destination;
        }

        public static OperationStatus DecodeFromChars(ReadOnlySpan<char> source, Span<byte> destination,
            out int charsConsumed, out int bytesWritten, bool isFinalBlock = true)
        {
            return DecodeUrlCharsCore(source, destination, out charsConsumed, out bytesWritten, isFinalBlock);
        }

        public static int DecodeFromUtf8(ReadOnlySpan<byte> source, Span<byte> destination)
        {
            OperationStatus status = DecodeUrlBytesCore(source, destination, out _, out int bytesWritten, true);
            if (status == OperationStatus.Done)
            {
                return bytesWritten;
            }

            if (status == OperationStatus.DestinationTooSmall)
            {
                ThrowArgumentException("Destination span is too small.", nameof(destination));
            }

            ThrowFormatException("The input is not a valid Base-64 URL string.");
            return 0;
        }

        public static bool TryDecodeFromUtf8(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = DecodeUrlBytesCore(source, destination, out _, out bytesWritten, true);
            if (status == OperationStatus.InvalidData)
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            return status == OperationStatus.Done;
        }

        public static int DecodeFromUtf8InPlace(Span<byte> buffer)
        {
            OperationStatus status = DecodeUrlBytesCore(buffer, buffer, out _, out int bytesWritten, true);
            if (status == OperationStatus.InvalidData)
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            return bytesWritten;
        }

        private static OperationStatus DecodeUrlBytesCore(ReadOnlySpan<byte> source, Span<byte> destination,
            out int bytesConsumed, out int bytesWritten, bool isFinalBlock)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = source.Length;
            int dstLen = destination.Length;
            int i = 0;
            int dstIndex = 0;
            int q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            int qCount = 0;
            int padCount = 0;
            bool paddingSeen = false;
            int quadStart = 0;

            while (i < len)
            {
                byte b = source[i];
                if (IsWhiteSpace(b))
                {
                    i++;
                    continue;
                }

                if (qCount == 0) quadStart = i;

                if (b == PaddingByte)
                {
                    if (qCount < 2 || padCount >= 2)
                    {
                        bytesConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    paddingSeen = true;
                    padCount++;
                    qCount++;
                }
                else
                {
                    if (paddingSeen)
                    {
                        bytesConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    int val = map[b];
                    if (val < 0)
                    {
                        bytesConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    switch (qCount)
                    {
                        case 0: q0 = val; break;
                        case 1: q1 = val; break;
                        case 2: q2 = val; break;
                        case 3: q3 = val; break;
                    }
                    qCount++;
                }

                if (qCount == 4)
                {
                    int needed = padCount == 0 ? 3 : (padCount == 1 ? 2 : 1);
                    if (dstIndex + needed > dstLen)
                    {
                        bytesConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.DestinationTooSmall;
                    }

                    destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                    if (needed >= 2) destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                    if (needed >= 3) destination[dstIndex + 2] = (byte)(((q2 & 0x03) << 6) | q3);
                    dstIndex += needed;
                    qCount = 0;
                    padCount = 0;
                    i++;
                    continue;
                }

                i++;
            }

            if (qCount == 0)
            {
                bytesConsumed = i;
                bytesWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                bytesConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (padCount != 0 || qCount == 1)
            {
                bytesConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            int finalNeeded = qCount == 2 ? 1 : 2;
            if (dstIndex + finalNeeded > dstLen)
            {
                bytesConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.DestinationTooSmall;
            }

            destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
            if (finalNeeded == 2) destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
            dstIndex += finalNeeded;
            bytesConsumed = i;
            bytesWritten = dstIndex;
            return OperationStatus.Done;
        }

        private static OperationStatus DecodeUrlCharsCore(ReadOnlySpan<char> source, Span<byte> destination,
            out int charsConsumed, out int bytesWritten, bool isFinalBlock)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = source.Length;
            int dstLen = destination.Length;
            int i = 0;
            int dstIndex = 0;
            int q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            int qCount = 0;
            int padCount = 0;
            bool paddingSeen = false;
            int quadStart = 0;

            while (i < len)
            {
                char ch = source[i];
                if (IsWhiteSpace(ch))
                {
                    i++;
                    continue;
                }

                if (qCount == 0) quadStart = i;

                if (ch == PaddingChar)
                {
                    if (qCount < 2 || padCount >= 2)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    paddingSeen = true;
                    padCount++;
                    qCount++;
                }
                else
                {
                    if (paddingSeen || ch > 127)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    int val = map[ch];
                    if (val < 0)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.InvalidData;
                    }

                    switch (qCount)
                    {
                        case 0: q0 = val; break;
                        case 1: q1 = val; break;
                        case 2: q2 = val; break;
                        case 3: q3 = val; break;
                    }
                    qCount++;
                }

                if (qCount == 4)
                {
                    int needed = padCount == 0 ? 3 : (padCount == 1 ? 2 : 1);
                    if (dstIndex + needed > dstLen)
                    {
                        charsConsumed = quadStart;
                        bytesWritten = dstIndex;
                        return OperationStatus.DestinationTooSmall;
                    }

                    destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                    if (needed >= 2) destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                    if (needed >= 3) destination[dstIndex + 2] = (byte)(((q2 & 0x03) << 6) | q3);
                    dstIndex += needed;
                    qCount = 0;
                    padCount = 0;
                    i++;
                    continue;
                }

                i++;
            }

            if (qCount == 0)
            {
                charsConsumed = i;
                bytesWritten = dstIndex;
                return OperationStatus.Done;
            }

            if (!isFinalBlock)
            {
                charsConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.NeedMoreData;
            }

            if (padCount != 0 || qCount == 1)
            {
                charsConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            int finalNeeded = qCount == 2 ? 1 : 2;
            if (dstIndex + finalNeeded > dstLen)
            {
                charsConsumed = quadStart;
                bytesWritten = dstIndex;
                return OperationStatus.DestinationTooSmall;
            }

            destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
            if (finalNeeded == 2) destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
            dstIndex += finalNeeded;
            charsConsumed = i;
            bytesWritten = dstIndex;
            return OperationStatus.Done;
        }

        public static int DecodeFromChars(ReadOnlySpan<char> source, Span<byte> destination)
        {
            OperationStatus status = DecodeFromCharsCore(source, destination, out int bytesWritten);
            if (status == OperationStatus.DestinationTooSmall)
            {
                ThrowArgumentException("Destination span is too small.", nameof(destination));
            }
            if (status == OperationStatus.InvalidData)
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            return bytesWritten;
        }

        public static bool TryDecodeFromChars(ReadOnlySpan<char> source, Span<byte> destination, out int bytesWritten)
        {
            OperationStatus status = DecodeFromCharsCore(source, destination, out bytesWritten);
            if (status != OperationStatus.Done)
            {
                bytesWritten = 0;
                return false;
            }

            return true;
        }

        public static byte[] DecodeFromChars(ReadOnlySpan<char> source)
        {
            if (source.IsEmpty)
            {
                return [];
            }

            if (!IsValid(source, out int decodedLength))
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            byte[] result = new byte[decodedLength];
            OperationStatus status = DecodeFromCharsCore(source, result, out _);
            if (status != OperationStatus.Done)
            {
                ThrowFormatException("The input is not a valid Base-64 URL string.");
            }

            return result;
        }

        public static bool IsValid(ReadOnlySpan<char> base64UrlText)
        {
            return IsValid(base64UrlText, out _);
        }

        public static bool IsValid(ReadOnlySpan<char> base64UrlText, out int decodedLength)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = base64UrlText.Length;
            int nonWhiteSpaceCount = 0;

            for (int i = 0; i < len; i++)
            {
                char ch = base64UrlText[i];
                if (IsWhiteSpace(ch))
                {
                    continue;
                }

                if (ch > 127 || map[ch] < 0)
                {
                    decodedLength = 0;
                    return false;
                }

                nonWhiteSpaceCount++;
            }

            if ((nonWhiteSpaceCount & 3) == 1)
            {
                decodedLength = 0;
                return false;
            }

            decodedLength = GetMaxDecodedLength(nonWhiteSpaceCount);
            return true;
        }

        public static bool IsValid(ReadOnlySpan<byte> base64UrlTextUtf8)
        {
            return IsValid(base64UrlTextUtf8, out _);
        }

        public static bool IsValid(ReadOnlySpan<byte> base64UrlTextUtf8, out int decodedLength)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = base64UrlTextUtf8.Length;
            int nonWhiteSpaceCount = 0;

            for (int i = 0; i < len; i++)
            {
                byte b = base64UrlTextUtf8[i];
                if (IsWhiteSpace(b))
                {
                    continue;
                }

                if (map[b] < 0)
                {
                    decodedLength = 0;
                    return false;
                }

                nonWhiteSpaceCount++;
            }

            if ((nonWhiteSpaceCount & 3) == 1)
            {
                decodedLength = 0;
                return false;
            }

            decodedLength = GetMaxDecodedLength(nonWhiteSpaceCount);
            return true;
        }

        private static OperationStatus DecodeFromCharsCore(ReadOnlySpan<char> source, Span<byte> destination, out int bytesWritten)
        {
            ReadOnlySpan<sbyte> map = DecodingMap;
            int len = source.Length;
            int dstLen = destination.Length;
            int dstIndex = 0;

            int q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            int qCount = 0;

            for (int i = 0; i < len; i++)
            {
                char ch = source[i];
                if (IsWhiteSpace(ch))
                {
                    continue;
                }

                if (ch > 127)
                {
                    bytesWritten = dstIndex;
                    return OperationStatus.InvalidData;
                }

                int val = map[ch];
                if (val < 0)
                {
                    bytesWritten = dstIndex;
                    return OperationStatus.InvalidData;
                }

                switch (qCount)
                {
                    case 0: q0 = val; break;
                    case 1: q1 = val; break;
                    case 2: q2 = val; break;
                    case 3: q3 = val; break;
                }

                qCount++;
                if (qCount == 4)
                {
                    if (dstIndex + 3 > dstLen)
                    {
                        bytesWritten = dstIndex;
                        return OperationStatus.DestinationTooSmall;
                    }

                    destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                    destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                    destination[dstIndex + 2] = (byte)(((q2 & 0x03) << 6) | q3);
                    dstIndex += 3;
                    qCount = 0;
                }
            }

            if (qCount == 1)
            {
                bytesWritten = dstIndex;
                return OperationStatus.InvalidData;
            }

            if (qCount == 2)
            {
                if (dstIndex + 1 > dstLen)
                {
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                dstIndex += 1;
            }
            else if (qCount == 3)
            {
                if (dstIndex + 2 > dstLen)
                {
                    bytesWritten = dstIndex;
                    return OperationStatus.DestinationTooSmall;
                }

                destination[dstIndex] = (byte)((q0 << 2) | (q1 >> 4));
                destination[dstIndex + 1] = (byte)(((q1 & 0x0F) << 4) | (q2 >> 2));
                dstIndex += 2;
            }

            bytesWritten = dstIndex;
            return OperationStatus.Done;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsWhiteSpace(int ch) =>
            ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n';

        private static void ThrowArgumentOutOfRange(string paramName) =>
            throw new ArgumentOutOfRangeException(paramName);

        private static void ThrowArgumentException(string message, string paramName) =>
            throw new ArgumentException(message, paramName);

        private static void ThrowFormatException(string message) =>
            throw new FormatException(message);
    }
}

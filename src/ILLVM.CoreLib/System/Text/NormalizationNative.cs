#nullable enable

using System.Runtime.InteropServices;

namespace System.Text
{
    internal static class NormalizationNative
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_is_normalized_string")]
        private static extern unsafe int NativeIsNormalizedString(char* src, int srcLen, int form);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_normalize_string")]
        private static extern unsafe int NativeNormalizeString(int form, char* src, int srcLen, char* dst, int dstLen);

        private static void ValidateForm(int normalizationForm)
        {
            if (normalizationForm != 1 && normalizationForm != 2 && normalizationForm != 5 && normalizationForm != 6)
            {
                throw new ArgumentException("Invalid normalization form.", nameof(normalizationForm));
            }
        }

        internal static unsafe bool IsNormalized(ReadOnlySpan<char> source, int normalizationForm)
        {
            ValidateForm(normalizationForm);
            if (source.Length == 0)
            {
                return true;
            }

            fixed (char* pSrc = source)
            {
                int rc = NativeIsNormalizedString(pSrc, source.Length, normalizationForm);
                if (rc < 0)
                {
                    throw new ArgumentException("Invalid Unicode code point found.", nameof(source));
                }
                return rc != 0;
            }
        }

        internal static unsafe string Normalize(string source, int normalizationForm)
        {
            ArgumentNullException.ThrowIfNull(source);
            ValidateForm(normalizationForm);
            if (source.Length == 0)
            {
                return source;
            }

            fixed (char* pSrc = source)
            {
                int isNorm = NativeIsNormalizedString(pSrc, source.Length, normalizationForm);
                if (isNorm > 0)
                {
                    return source;
                }
                if (isNorm < 0)
                {
                    throw new ArgumentException("Invalid Unicode code point found.", nameof(source));
                }

                int est = NativeNormalizeString(normalizationForm, pSrc, source.Length, null, 0);
                if (est < 0)
                {
                    throw new ArgumentException("Invalid Unicode code point found.", nameof(source));
                }
                if (est == 0)
                {
                    return string.Empty;
                }

                int cap = est;
                while (true)
                {
                    char[] buf = new char[cap];
                    fixed (char* pDst = buf)
                    {
                        int written = NativeNormalizeString(normalizationForm, pSrc, source.Length, pDst, cap);
                        if (written >= 0)
                        {
                            return new string(pDst, 0, written);
                        }
                        if (written == -1)
                        {
                            if (cap > int.MaxValue / 2)
                            {
                                throw new OutOfMemoryException();
                            }
                            cap *= 2;
                            continue;
                        }
                        throw new ArgumentException("Invalid Unicode code point found.", nameof(source));
                    }
                }
            }
        }

        internal static unsafe bool TryNormalize(ReadOnlySpan<char> source, Span<char> destination, out int charsWritten, int normalizationForm)
        {
            ValidateForm(normalizationForm);
            if (source.Length == 0)
            {
                charsWritten = 0;
                return true;
            }

            if (destination.Length == 0)
            {
                fixed (char* pSrc = source)
                {
                    int est = NativeNormalizeString(normalizationForm, pSrc, source.Length, null, 0);
                    if (est < 0)
                    {
                        throw new ArgumentException("Invalid Unicode code point found.", nameof(source));
                    }
                    charsWritten = 0;
                    return est == 0;
                }
            }

            fixed (char* pSrc = source)
            fixed (char* pDst = destination)
            {
                int written = NativeNormalizeString(normalizationForm, pSrc, source.Length, pDst, destination.Length);
                if (written >= 0)
                {
                    charsWritten = written;
                    return true;
                }
                if (written == -1)
                {
                    charsWritten = 0;
                    return false;
                }
                throw new ArgumentException("Invalid Unicode code point found.", nameof(source));
            }
        }

        internal static unsafe int GetNormalizedLength(ReadOnlySpan<char> source, int normalizationForm)
        {
            ValidateForm(normalizationForm);
            if (source.Length == 0)
            {
                return 0;
            }

            fixed (char* pSrc = source)
            {
                int est = NativeNormalizeString(normalizationForm, pSrc, source.Length, null, 0);
                if (est < 0)
                {
                    return -1;
                }
                if (est == 0)
                {
                    return 0;
                }

                if (est <= 256)
                {
                    char* stackBuf = stackalloc char[256];
                    int written = NativeNormalizeString(normalizationForm, pSrc, source.Length, stackBuf, 256);
                    if (written >= 0)
                    {
                        return written;
                    }
                    if (written != -1)
                    {
                        return -1;
                    }
                    est = 512;
                }

                int cap = est;
                while (true)
                {
                    char[] buf = new char[cap];
                    fixed (char* pDst = buf)
                    {
                        int written = NativeNormalizeString(normalizationForm, pSrc, source.Length, pDst, cap);
                        if (written >= 0)
                        {
                            return written;
                        }
                        if (written == -1)
                        {
                            if (cap > int.MaxValue / 2)
                            {
                                return -1;
                            }
                            cap *= 2;
                            continue;
                        }
                        return -1;
                    }
                }
            }
        }
    }
}

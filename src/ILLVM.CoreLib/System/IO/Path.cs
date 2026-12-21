using System;
using System.Collections.Generic;
using System.Text;

namespace System.IO
{
    /// <summary>纯 C# 实现的标准 .NET 11 路径字符串处理工具类（100% 对齐 System.IO.Path，零装箱、零 CRT）。</summary>
    public static class Path
    {
        public static readonly char DirectorySeparatorChar = '\\';
        public static readonly char AltDirectorySeparatorChar = '/';
        public static readonly char PathSeparator = ';';
        public static readonly char VolumeSeparatorChar = ':';

        [Obsolete("Please use GetInvalidPathChars or GetInvalidFileNameChars instead.")]
        public static readonly char[] InvalidPathChars = GetInvalidPathChars();

        private static bool IsSep(char c) => c == '\\' || c == '/';

        private static bool IsDriveChar(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

        public static char[] GetInvalidPathChars() => new char[]
        {
            '|', '\0',
            (char)1, (char)2, (char)3, (char)4, (char)5, (char)6, (char)7, (char)8, (char)9, (char)10,
            (char)11, (char)12, (char)13, (char)14, (char)15, (char)16, (char)17, (char)18, (char)19, (char)20,
            (char)21, (char)22, (char)23, (char)24, (char)25, (char)26, (char)27, (char)28, (char)29, (char)30,
            (char)31
        };

        public static char[] GetInvalidFileNameChars() => new char[]
        {
            '"', '<', '>', '|', '\0',
            (char)1, (char)2, (char)3, (char)4, (char)5, (char)6, (char)7, (char)8, (char)9, (char)10,
            (char)11, (char)12, (char)13, (char)14, (char)15, (char)16, (char)17, (char)18, (char)19, (char)20,
            (char)21, (char)22, (char)23, (char)24, (char)25, (char)26, (char)27, (char)28, (char)29, (char)30,
            (char)31, ':', '*', '?', '\\', '/'
        };

        // ── Combine ──────────────────────────────────────────────────────────────

        public static string Combine(string path1, string path2)
        {
            if (path1 == null) throw new ArgumentNullException("path1");
            if (path2 == null) throw new ArgumentNullException("path2");
            if (path2.Length == 0) return path1;
            if (path1.Length == 0) return path2;
            if (IsPathRooted(path2)) return path2;
            char last = path1[path1.Length - 1];
            if (IsSep(last) || last == VolumeSeparatorChar) return path1 + path2;
            return path1 + "\\" + path2;
        }

        public static string Combine(string path1, string path2, string path3)
            => Combine(Combine(path1, path2), path3);

        public static string Combine(string path1, string path2, string path3, string path4)
            => Combine(Combine(Combine(path1, path2), path3), path4);

        public static string Combine(params string[] paths)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            return Combine((ReadOnlySpan<string>)paths);
        }

        public static string Combine(params ReadOnlySpan<string> paths)
        {
            if (paths.Length == 0) return string.Empty;
            string result = string.Empty;
            for (int i = 0; i < paths.Length; i++)
            {
                string p = paths[i];
                if (p == null) throw new ArgumentNullException("paths");
                result = result.Length == 0 ? p : Combine(result, p);
            }
            return result;
        }

        // ── Join / TryJoin ───────────────────────────────────────────────────────

        public static string Join(ReadOnlySpan<char> path1, ReadOnlySpan<char> path2)
        {
            if (path1.Length == 0) return new string(path2);
            if (path2.Length == 0) return new string(path1);
            bool needSep = !IsSep(path1[path1.Length - 1]) && !IsSep(path2[0]);
            var sb = new StringBuilder(path1.Length + path2.Length + (needSep ? 1 : 0));
            sb.Append(path1);
            if (needSep) sb.Append(DirectorySeparatorChar);
            sb.Append(path2);
            return sb.ToString();
        }

        public static string Join(ReadOnlySpan<char> path1, ReadOnlySpan<char> path2, ReadOnlySpan<char> path3)
            => Join(Join(path1, path2).AsSpan(), path3);

        public static string Join(ReadOnlySpan<char> path1, ReadOnlySpan<char> path2, ReadOnlySpan<char> path3, ReadOnlySpan<char> path4)
            => Join(Join(path1, path2, path3).AsSpan(), path4);

        public static string Join(string path1, string path2)
            => Join(path1.AsSpan(), path2.AsSpan());

        public static string Join(string path1, string path2, string path3)
            => Join(path1.AsSpan(), path2.AsSpan(), path3.AsSpan());

        public static string Join(string path1, string path2, string path3, string path4)
            => Join(path1.AsSpan(), path2.AsSpan(), path3.AsSpan(), path4.AsSpan());

        public static string Join(params string[] paths)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            return Join((ReadOnlySpan<string>)paths);
        }

        public static string Join(params ReadOnlySpan<string> paths)
        {
            if (paths.Length == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < paths.Length; i++)
            {
                string p = paths[i];
                if (string.IsNullOrEmpty(p)) continue;
                if (sb.Length > 0 && !IsSep(sb[sb.Length - 1]) && !IsSep(p[0]))
                    sb.Append(DirectorySeparatorChar);
                sb.Append(p);
            }
            return sb.ToString();
        }

        public static bool TryJoin(ReadOnlySpan<char> path1, ReadOnlySpan<char> path2, Span<char> destination, out int charsWritten)
        {
            if (path1.Length == 0 && path2.Length == 0) { charsWritten = 0; return true; }
            if (path1.Length == 0)
            {
                if (destination.Length < path2.Length) { charsWritten = 0; return false; }
                path2.CopyTo(destination);
                charsWritten = path2.Length;
                return true;
            }
            if (path2.Length == 0)
            {
                if (destination.Length < path1.Length) { charsWritten = 0; return false; }
                path1.CopyTo(destination);
                charsWritten = path1.Length;
                return true;
            }
            bool needSep = !IsSep(path1[path1.Length - 1]) && !IsSep(path2[0]);
            int needed = path1.Length + path2.Length + (needSep ? 1 : 0);
            if (destination.Length < needed) { charsWritten = 0; return false; }
            path1.CopyTo(destination);
            int pos = path1.Length;
            if (needSep) destination[pos++] = DirectorySeparatorChar;
            path2.CopyTo(destination.Slice(pos));
            charsWritten = needed;
            return true;
        }

        public static bool TryJoin(ReadOnlySpan<char> path1, ReadOnlySpan<char> path2, ReadOnlySpan<char> path3, Span<char> destination, out int charsWritten)
        {
            if (!TryJoin(path1, path2, destination, out int firstLen))
            {
                charsWritten = 0;
                return false;
            }
            if (path3.Length == 0)
            {
                charsWritten = firstLen;
                return true;
            }
            if (firstLen == 0)
            {
                if (destination.Length < path3.Length) { charsWritten = 0; return false; }
                path3.CopyTo(destination);
                charsWritten = path3.Length;
                return true;
            }
            bool needSep = !IsSep(destination[firstLen - 1]) && !IsSep(path3[0]);
            int needed = firstLen + path3.Length + (needSep ? 1 : 0);
            if (destination.Length < needed) { charsWritten = 0; return false; }
            int pos = firstLen;
            if (needSep) destination[pos++] = DirectorySeparatorChar;
            path3.CopyTo(destination.Slice(pos));
            charsWritten = needed;
            return true;
        }

        // ── FileName / Extension / DirectoryName ─────────────────────────────────

        public static ReadOnlySpan<char> GetFileName(ReadOnlySpan<char> path)
        {
            int rootLen = GetRootLength(path);
            for (int i = path.Length - 1; i >= rootLen; i--)
            {
                if (IsSep(path[i]) || path[i] == VolumeSeparatorChar)
                    return path.Slice(i + 1);
            }
            return path.Slice(rootLen);
        }

        public static string GetFileName(string path)
        {
            if (path == null) return null;
            return new string(GetFileName(path.AsSpan()));
        }

        public static ReadOnlySpan<char> GetFileNameWithoutExtension(ReadOnlySpan<char> path)
        {
            ReadOnlySpan<char> name = GetFileName(path);
            int dot = -1;
            for (int i = name.Length - 1; i >= 0; i--)
            {
                if (name[i] == '.') { dot = i; break; }
            }
            return dot < 0 ? name : name.Slice(0, dot);
        }

        public static string GetFileNameWithoutExtension(string path)
        {
            if (path == null) return null;
            return new string(GetFileNameWithoutExtension(path.AsSpan()));
        }

        public static ReadOnlySpan<char> GetExtension(ReadOnlySpan<char> path)
        {
            int length = path.Length;
            for (int i = length - 1; i >= 0; i--)
            {
                char c = path[i];
                if (c == '.')
                {
                    if (i != length - 1) return path.Slice(i);
                    return ReadOnlySpan<char>.Empty;
                }
                if (IsSep(c) || c == VolumeSeparatorChar) break;
            }
            return ReadOnlySpan<char>.Empty;
        }

        public static string GetExtension(string path)
        {
            if (path == null) return null;
            return new string(GetExtension(path.AsSpan()));
        }

        public static bool HasExtension(ReadOnlySpan<char> path)
            => GetExtension(path).Length > 0;

        public static bool HasExtension(string path)
            => path != null && HasExtension(path.AsSpan());

        public static string ChangeExtension(string path, string extension)
        {
            if (path == null) return null;
            int subLen = path.Length;
            for (int i = path.Length - 1; i >= 0; i--)
            {
                char c = path[i];
                if (c == '.') { subLen = i; break; }
                if (IsSep(c) || c == VolumeSeparatorChar) break;
            }
            string prefix = path.Substring(0, subLen);
            if (extension == null) return prefix;
            if (extension.Length == 0) return prefix;
            if (extension[0] == '.') return prefix + extension;
            return prefix + "." + extension;
        }

        public static ReadOnlySpan<char> GetDirectoryName(ReadOnlySpan<char> path)
        {
            if (path.Length == 0) return ReadOnlySpan<char>.Empty;
            int rootLen = GetRootLength(path);
            if (path.Length <= rootLen) return ReadOnlySpan<char>.Empty;
            int end = path.Length - 1;
            while (end > rootLen && !IsSep(path[end])) end--;
            while (end > rootLen && IsSep(path[end - 1])) end--;
            if (end == 0 && rootLen == 0) return ReadOnlySpan<char>.Empty;
            return path.Slice(0, end);
        }

        public static string GetDirectoryName(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int rootLen = GetRootLength(path.AsSpan());
            if (path.Length <= rootLen) return null;
            return new string(GetDirectoryName(path.AsSpan()));
        }

        // ── Root / Separators ────────────────────────────────────────────────────

        private static int GetRootLength(ReadOnlySpan<char> path)
        {
            int len = path.Length;
            if (len == 0) return 0;
            if (IsSep(path[0]))
            {
                if (len >= 2 && IsSep(path[1]))
                {
                    // UNC: \\server\share
                    int i = 2;
                    while (i < len && !IsSep(path[i])) i++;
                    if (i < len) i++;
                    while (i < len && !IsSep(path[i])) i++;
                    return i;
                }
                return 1;
            }
            if (len >= 2 && IsDriveChar(path[0]) && path[1] == VolumeSeparatorChar)
            {
                return (len >= 3 && IsSep(path[2])) ? 3 : 2;
            }
            return 0;
        }

        public static ReadOnlySpan<char> GetPathRoot(ReadOnlySpan<char> path)
        {
            int rootLen = GetRootLength(path);
            return rootLen == 0 ? ReadOnlySpan<char>.Empty : path.Slice(0, rootLen);
        }

        public static string GetPathRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int rootLen = GetRootLength(path.AsSpan());
            return rootLen == 0 ? string.Empty : path.Substring(0, rootLen);
        }

        public static bool IsPathRooted(ReadOnlySpan<char> path)
            => GetRootLength(path) > 0;

        public static bool IsPathRooted(string path)
            => path != null && IsPathRooted(path.AsSpan());

        public static bool IsPathFullyQualified(ReadOnlySpan<char> path)
        {
            if (path.Length < 2) return false;
            if (IsSep(path[0]) && IsSep(path[1])) return true;
            return path.Length >= 3 && IsDriveChar(path[0]) && path[1] == VolumeSeparatorChar && IsSep(path[2]);
        }

        public static bool IsPathFullyQualified(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            return IsPathFullyQualified(path.AsSpan());
        }

        public static bool EndsInDirectorySeparator(ReadOnlySpan<char> path)
            => path.Length > 0 && IsSep(path[path.Length - 1]);

        public static bool EndsInDirectorySeparator(string path)
            => !string.IsNullOrEmpty(path) && IsSep(path[path.Length - 1]);

        public static ReadOnlySpan<char> TrimEndingDirectorySeparator(ReadOnlySpan<char> path)
        {
            if (path.Length == 0 || !EndsInDirectorySeparator(path)) return path;
            int rootLen = GetRootLength(path);
            if (path.Length <= rootLen) return path;
            return path.Slice(0, path.Length - 1);
        }

        public static string TrimEndingDirectorySeparator(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            ReadOnlySpan<char> trimmed = TrimEndingDirectorySeparator(path.AsSpan());
            return trimmed.Length == path.Length ? path : new string(trimmed);
        }

        // ── FullPath / RelativePath / Temp / Exists ──────────────────────────────

        public static string GetFullPath(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (path.Length == 0) throw new ArgumentException("The path is empty.");
            string combined = IsPathFullyQualified(path) ? path : Combine(Environment.CurrentDirectory, path);
            return NormalizePath(combined);
        }

        public static string GetFullPath(string path, string basePath)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (basePath == null) throw new ArgumentNullException("basePath");
            if (!IsPathFullyQualified(basePath)) throw new ArgumentException("Basepath argument is not fully qualified.");
            string combined = IsPathFullyQualified(path) ? path : Combine(basePath, path);
            return NormalizePath(combined);
        }

        private static string NormalizePath(string path)
        {
            int rootLen = GetRootLength(path.AsSpan());
            string root = path.Substring(0, rootLen).Replace('/', '\\');
            string rest = path.Substring(rootLen);
            var stack = new List<string>();
            int i = 0;
            while (i < rest.Length)
            {
                while (i < rest.Length && IsSep(rest[i])) i++;
                int start = i;
                while (i < rest.Length && !IsSep(rest[i])) i++;
                if (i == start) break;
                string seg = rest.Substring(start, i - start);
                if (seg == ".") continue;
                if (seg == "..")
                {
                    if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                }
                else
                {
                    stack.Add(seg);
                }
            }
            var sb = new StringBuilder(root);
            if (root.Length > 0 && !IsSep(root[root.Length - 1]) && stack.Count > 0)
                sb.Append('\\');
            for (int k = 0; k < stack.Count; k++)
            {
                if (k > 0) sb.Append('\\');
                sb.Append(stack[k]);
            }
            return sb.ToString();
        }

        public static string GetRelativePath(string relativeTo, string path)
        {
            if (relativeTo == null) throw new ArgumentNullException("relativeTo");
            if (path == null) throw new ArgumentNullException("path");
            string fullFrom = TrimEndingDirectorySeparator(GetFullPath(relativeTo));
            string fullTo = TrimEndingDirectorySeparator(GetFullPath(path));

            string rootFrom = GetPathRoot(fullFrom);
            string rootTo = GetPathRoot(fullTo);
            if (!string.Equals(rootFrom, rootTo, StringComparison.OrdinalIgnoreCase))
                return fullTo;

            string[] segFrom = fullFrom.Substring(rootFrom.Length).Split('\\', StringSplitOptions.RemoveEmptyEntries);
            string[] segTo = fullTo.Substring(rootTo.Length).Split('\\', StringSplitOptions.RemoveEmptyEntries);

            int common = 0;
            int minLen = segFrom.Length < segTo.Length ? segFrom.Length : segTo.Length;
            while (common < minLen && string.Equals(segFrom[common], segTo[common], StringComparison.OrdinalIgnoreCase))
                common++;

            if (common == segFrom.Length && common == segTo.Length)
                return ".";

            var sb = new StringBuilder();
            for (int i = common; i < segFrom.Length; i++)
            {
                if (sb.Length > 0) sb.Append('\\');
                sb.Append("..");
            }
            for (int i = common; i < segTo.Length; i++)
            {
                if (sb.Length > 0) sb.Append('\\');
                sb.Append(segTo[i]);
            }
            return sb.ToString();
        }

        public static string GetTempPath()
        {
            string tmp = Environment.GetEnvironmentVariable("TEMP")
                      ?? Environment.GetEnvironmentVariable("TMP")
                      ?? Environment.GetEnvironmentVariable("USERPROFILE")
                      ?? ".";
            if (!EndsInDirectorySeparator(tmp)) tmp += "\\";
            return tmp;
        }

        public static string GetRandomFileName()
        {
            const string alphabet = "abcdefghijklmnopqrstuvwxyz012345";
            char[] chars = new char[12];
            var rng = Random.Shared;
            for (int i = 0; i < 12; i++)
            {
                if (i == 8) chars[i] = '.';
                else chars[i] = alphabet[rng.Next(alphabet.Length)];
            }
            return new string(chars);
        }

        public static string GetTempFileName()
        {
            string dir = GetTempPath();
            for (int attempt = 0; attempt < 65536; attempt++)
            {
                string candidate = Combine(dir, "tmp" + GetRandomFileName());
                if (!File.Exists(candidate))
                {
                    File.WriteAllBytes(candidate, Array.Empty<byte>());
                    return candidate;
                }
            }
            throw new IOException("Unable to create a unique temporary file.");
        }

        public static bool Exists(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return File.Exists(path) || Directory.Exists(path);
        }
    }
}

using System;
using System.Collections.Generic;

namespace GarminMusicManager.Core
{
    public static class DevicePaths
    {
        public static string Normalize(string raw)
        {
            if (raw == null) return string.Empty;
            string s = raw.Trim().Trim('"');
            if (s.Length == 0) return string.Empty;
            s = s.Replace('/', '\\');
            int colon = s.IndexOf(':');
            if (colon > 0 && colon <= 3)
            {
                bool digitsOnly = true;
                for (int i = 0; i < colon; i++)
                {
                    if (!char.IsDigit(s[i])) { digitsOnly = false; break; }
                }
                if (digitsOnly) s = s.Substring(colon + 1);
            }
            if (s.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                Uri uri;
                if (!Uri.TryCreate(s, UriKind.Absolute, out uri))
                    throw new ArgumentException("Invalid file URI: " + raw);
                s = Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
            }
            while (s.StartsWith(".\\", StringComparison.Ordinal)) s = s.Substring(2);
            s = s.TrimStart('\\');
            string[] parts = s.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> stack = new List<string>();
            foreach (string part in parts)
            {
                if (part == ".") continue;
                if (part == "..")
                {
                    if (stack.Count == 0) throw new ArgumentException("Path escapes root: " + raw);
                    stack.RemoveAt(stack.Count - 1);
                }
                else stack.Add(part);
            }
            return string.Join("\\", stack.ToArray());
        }

        public static string NormalizeForWrite(string raw)
        {
            if (raw == null) throw new ArgumentException("Path is null");
            string s = raw.Trim();
            if (s.Length == 0) throw new ArgumentException("Path is empty");
            if (s.StartsWith("\\", StringComparison.Ordinal) || s.StartsWith("/", StringComparison.Ordinal))
                throw new ArgumentException("Absolute path refused: " + raw);
            if (s.IndexOf(':') >= 0) throw new ArgumentException("Drive/URI path refused: " + raw);
            if (s.IndexOf("..", StringComparison.Ordinal) >= 0) throw new ArgumentException("Parent segment refused: " + raw);
            return Normalize(s);
        }

        public static bool IsUnder(string path, string root)
        {
            string p = Normalize(path);
            string r = Normalize(root).TrimEnd('\\');
            if (r.Length == 0) return false;
            if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
            return p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase);
        }
    }

    public sealed class PathGuard
    {
        private readonly List<string> _roots = new List<string>();
        private readonly bool _strict;

        public PathGuard(IEnumerable<string> roots) : this(roots, false) { }

        public PathGuard(IEnumerable<string> roots, bool strict)
        {
            _strict = strict;
            foreach (string root in roots)
            {
                string r = DevicePaths.Normalize(root).TrimEnd('\\');
                if (r.Length > 0) _roots.Add(r);
            }
            if (_roots.Count == 0) throw new ArgumentException("No allowed roots");
        }

        public bool IsAllowed(string path)
        {
            string p;
            try { p = _strict ? DevicePaths.NormalizeForWrite(path) : DevicePaths.Normalize(path); }
            catch (ArgumentException) { return false; }
            foreach (string root in _roots)
            {
                if (string.Equals(p, root, StringComparison.OrdinalIgnoreCase)) return true;
                if (p.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public void ThrowIfNotAllowed(string path)
        {
            if (!IsAllowed(path)) throw new InvalidOperationException("Path outside allowed media roots: " + path);
        }
    }
}

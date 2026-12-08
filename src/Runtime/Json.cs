// A small JSON reader and writer for Works' readable files (mod.json, content packs, side files). Objects become
// Dictionary<string, object>, arrays List<object>, numbers double, plus string, bool and null.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnderRailWorks;

namespace UnderRailWorks.Internal
{

public static class Json
{
    // Strict JSON (RFC 8259), as docs/ContentPacks.md promises mods ("Plain JSON: no comments, no trailing commas"):
    // what this accepts, any JSON parser accepts, so files written against Works stay readable if the parser is ever
    // replaced. The one leniency: a UTF-8 byte order mark at the start. Object keys are compared ignoring case (the
    // last of two keys differing only in case wins). Errors are FormatExceptions naming the line and column.
    public const int MaxDepth = 200;

    public static object Parse(string text)
    {
        if (text == null) throw new ArgumentNullException("text");
        var r = new Reader { s = text, i = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0 };
        object v = r.Value(0);
        r.Space();
        if (r.i != text.Length) throw r.Error("unexpected " + r.Shown() + " after the JSON value");
        return v;
    }

    sealed class Reader
    {
        internal string s;
        internal int i;

        // "unexpected end of JSON at line 3, column 7" (lines and columns from 1).
        internal FormatException Error(string what)
        {
            int line = 1, col = 1;
            for (int k = 0; k < i && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
            return new FormatException(what + " at line " + line + ", column " + col);
        }
        internal string Shown()
        {
            if (i >= s.Length) return "end of JSON";
            char c = s[i];
            return c < ' ' ? "control character U+" + ((int)c).ToString("X4") : "'" + c + "'";
        }
        // JSON's whitespace only: space, tab, line feed, carriage return.
        internal void Space() { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++; }
        char Peek()
        {
            if (i >= s.Length) throw Error("unexpected end of JSON");
            return s[i];
        }
        void Expect(char c)
        {
            if (i >= s.Length) throw Error("unexpected end of JSON (expected '" + c + "')");
            if (s[i] != c) throw Error("expected '" + c + "', found " + Shown());
            i++;
        }

        internal object Value(int depth)
        {
            Space();
            char c = Peek();
            if (c == '{' || c == '[')
            {
                if (depth >= MaxDepth) throw Error("nested deeper than " + MaxDepth + " levels");
                i++; Space();
                if (c == '{')
                {
                    var o = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    if (Peek() == '}') { i++; return o; }
                    while (true)
                    {
                        Space();
                        if (Peek() != '"') throw Error("expected a key in quotes, found " + Shown());
                        string key = Str();
                        Space();
                        Expect(':');
                        o[key] = Value(depth + 1);
                        Space();
                        if (Peek() == ',') { i++; continue; }
                        Expect('}');
                        return o;
                    }
                }
                var a = new List<object>();
                if (Peek() == ']') { i++; return a; }
                while (true)
                {
                    a.Add(Value(depth + 1));
                    Space();
                    if (Peek() == ',') { i++; continue; }
                    Expect(']');
                    return a;
                }
            }
            if (c == '"') return Str();
            if (Word("true")) return true;
            if (Word("false")) return false;
            if (Word("null")) return null;
            if (c == '-' || (c >= '0' && c <= '9')) return Number();
            foreach (var w in new[] { "true", "false", "null" })
                if (s.Length - i < w.Length && string.CompareOrdinal(w, 0, s, i, s.Length - i) == 0) { i = s.Length; throw Error("unexpected end of JSON"); }
            throw Error("unexpected " + Shown());
        }

        bool Word(string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        static bool Digit(char c) { return c >= '0' && c <= '9'; }
        bool DigitAt(int k) { return k < s.Length && Digit(s[k]); }

        // -? (0 | [1-9][0-9]*) (. [0-9]+)? ([eE] [+-]? [0-9]+)?
        object Number()
        {
            int start = i;
            if (s[i] == '-') i++;
            if (!DigitAt(i)) throw Error("a number needs a digit here, found " + Shown());
            if (s[i] == '0') { i++; if (DigitAt(i)) throw Error("a number can't start with 0 (\"01\")"); }
            else while (DigitAt(i)) i++;
            if (i < s.Length && s[i] == '.')
            {
                i++;
                if (!DigitAt(i)) throw Error("a digit must follow the decimal point, found " + Shown());
                while (DigitAt(i)) i++;
            }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                if (!DigitAt(i)) throw Error("a digit must follow the exponent, found " + Shown());
                while (DigitAt(i)) i++;
            }
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        string Str()
        {
            Expect('"');
            var b = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw Error("unexpected end of JSON inside a string");
                char c = s[i];
                if (c == '"') { i++; return b.ToString(); }
                if (c < ' ') throw Error("a string can't hold a " + (c == '\n' || c == '\r' ? "line break" : "control character") + " (write \\n, \\t or \\u00XX)");
                i++;
                if (c != '\\') { b.Append(c); continue; }
                if (i >= s.Length) throw Error("unexpected end of JSON inside a string");
                char e = s[i];
                switch (e)
                {
                    case '"': b.Append('"'); break;
                    case '\\': b.Append('\\'); break;
                    case '/': b.Append('/'); break;
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        int code = 0;
                        for (int k = 1; k <= 4; k++)
                        {
                            int h = i + k < s.Length ? HexValue(s[i + k]) : -1;
                            if (h < 0) { i += k; throw Error("\\u needs four hex digits"); }
                            code = code * 16 + h;
                        }
                        b.Append((char)code); i += 4; break;
                    default: throw Error("\\" + e + " isn't a JSON escape (\\\" \\\\ \\/ \\b \\f \\n \\r \\t \\uXXXX)");
                }
                i++;
            }
        }
        static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }

    // Writes the same shapes back: dictionaries, lists/arrays, strings, numbers, bools, null.
    public static string Write(object value, bool indent = true)
    {
        var sb = new StringBuilder();
        Write(sb, value, indent ? 0 : -1);
        return sb.ToString();
    }

    static void Write(StringBuilder sb, object v, int depth)
    {
        string nl = depth < 0 ? "" : "\n" + new string(' ', (depth + 1) * 2), end = depth < 0 ? "" : "\n" + new string(' ', depth * 2);
        int next = depth < 0 ? -1 : depth + 1;
        if (v == null) sb.Append("null");
        else if (v is string) Quote(sb, (string)v);
        else if (v is bool) sb.Append((bool)v ? "true" : "false");
        else if (v is double || v is float || v is int || v is long || v is decimal || v is short || v is byte || v is uint || v is ulong)
        {
            double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            // JSON has no NaN or infinity: written as null, so the file always reads back.
            sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture));
        }
        else if (v is System.Collections.IDictionary)
        {
            var d = (System.Collections.IDictionary)v; bool first = true;
            sb.Append('{');
            foreach (System.Collections.DictionaryEntry e in d) { if (!first) sb.Append(','); first = false; sb.Append(nl); Quote(sb, Convert.ToString(e.Key, CultureInfo.InvariantCulture)); sb.Append(depth < 0 ? ":" : ": "); Write(sb, e.Value, next); }
            if (!first) sb.Append(end);
            sb.Append('}');
        }
        else if (v is System.Collections.IEnumerable)
        {
            bool first = true;
            sb.Append('[');
            foreach (var e in (System.Collections.IEnumerable)v) { if (!first) sb.Append(','); first = false; sb.Append(nl); Write(sb, e, next); }
            if (!first) sb.Append(end);
            sb.Append(']');
        }
        else Quote(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
    }

    static void Quote(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (var c in s)
        {
            if (c == '"') sb.Append("\\\""); else if (c == '\\') sb.Append("\\\\");
            else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t");
            else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
        }
        sb.Append('"');
    }
}
}

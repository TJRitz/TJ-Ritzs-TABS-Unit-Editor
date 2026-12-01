using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TABSUnitEditor.Services
{
    // Minimal JSON DOM that preserves object key order and unknown fields,
    // so edits touch only the leaves we target (critical for UC++ $type wrappers).
    public abstract class JVal
    {
        public static JVal Parse(string text)
        {
            // TABS sometimes NUL-pads .unit files to a fixed size (verified on real files:
            // 5 of 268 padded to 65536 bytes). Strip trailing NULs/whitespace before parsing.
            if (text != null) text = text.TrimEnd('\0', ' ', '\t', '\r', '\n');
            var p = new Parser(text);
            var v = p.ParseValue();
            p.SkipWs();
            if (!p.AtEnd) throw new FormatException("Trailing characters after JSON value.");
            return v;
        }
        public string ToJson(bool pretty)
        {
            var sb = new StringBuilder();
            Write(sb, pretty, 0);
            return sb.ToString();
        }
        internal abstract void Write(StringBuilder sb, bool pretty, int depth);
        internal static void Indent(StringBuilder sb, int depth) { for (int i = 0; i < depth; i++) sb.Append("    "); }
        internal static string Escape(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }

    public sealed class JObj : JVal
    {
        public readonly List<KeyValuePair<string, JVal>> Pairs = new List<KeyValuePair<string, JVal>>();
        public JVal Get(string key)
        {
            foreach (var kv in Pairs) if (kv.Key == key) return kv.Value;
            return null;
        }
        public bool Has(string key) { return Get(key) != null; }
        public void Set(string key, JVal value)
        {
            for (int i = 0; i < Pairs.Count; i++)
                if (Pairs[i].Key == key) { Pairs[i] = new KeyValuePair<string, JVal>(key, value); return; }
            Pairs.Add(new KeyValuePair<string, JVal>(key, value));
        }
        public double? GetNumber(string key)
        {
            var n = Get(key) as JNum;
            return n == null ? (double?)null : n.Value;
        }
        public bool? GetBool(string key)
        {
            var b = Get(key) as JBool;
            return b == null ? (bool?)null : b.Value;
        }
        public string GetString(string key)
        {
            var s = Get(key) as JStr;
            return s == null ? null : s.Value;
        }
        internal override void Write(StringBuilder sb, bool pretty, int depth)
        {
            if (Pairs.Count == 0) { sb.Append("{}"); return; }
            sb.Append('{');
            for (int i = 0; i < Pairs.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (pretty) { sb.Append('\n'); Indent(sb, depth + 1); }
                sb.Append('"').Append(Escape(Pairs[i].Key)).Append("\":");
                if (pretty) sb.Append(' ');
                Pairs[i].Value.Write(sb, pretty, depth + 1);
            }
            if (pretty) { sb.Append('\n'); Indent(sb, depth); }
            sb.Append('}');
        }
    }

    public sealed class JArr : JVal
    {
        public readonly List<JVal> Items = new List<JVal>();
        internal override void Write(StringBuilder sb, bool pretty, int depth)
        {
            if (Items.Count == 0) { sb.Append("[]"); return; }
            sb.Append('[');
            for (int i = 0; i < Items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (pretty) { sb.Append('\n'); Indent(sb, depth + 1); }
                Items[i].Write(sb, pretty, depth + 1);
            }
            if (pretty) { sb.Append('\n'); Indent(sb, depth); }
            sb.Append(']');
        }
    }

    public sealed class JStr : JVal
    {
        public string Value;
        public JStr(string v) { Value = v ?? ""; }
        internal override void Write(StringBuilder sb, bool pretty, int depth) { sb.Append('"').Append(Escape(Value)).Append('"'); }
    }

    public sealed class JNum : JVal
    {
        public double Value;
        public JNum(double v) { Value = v; }
        internal override void Write(StringBuilder sb, bool pretty, int depth)
        {
            if (double.IsNaN(Value) || double.IsInfinity(Value)) { sb.Append('0'); return; }
            if (Value == Math.Floor(Value) && Math.Abs(Value) < 1e15)
                sb.Append(((long)Value).ToString(CultureInfo.InvariantCulture));
            else
                sb.Append(Value.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    public sealed class JBool : JVal
    {
        public bool Value;
        public JBool(bool v) { Value = v; }
        internal override void Write(StringBuilder sb, bool pretty, int depth) { sb.Append(Value ? "true" : "false"); }
    }

    public sealed class JNull : JVal
    {
        internal override void Write(StringBuilder sb, bool pretty, int depth) { sb.Append("null"); }
    }

    internal sealed class Parser
    {
        readonly string _s; int _i;
        public Parser(string s) { _s = s ?? ""; }
        public bool AtEnd { get { return _i >= _s.Length; } }
        public void SkipWs() { while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r')) _i++; }
        char Peek() { SkipWs(); if (AtEnd) throw new FormatException("Unexpected end of JSON."); return _s[_i]; }
        public JVal ParseValue()
        {
            char c = Peek();
            switch (c)
            {
                case '{': return ParseObj();
                case '[': return ParseArr();
                case '"': return new JStr(ParseString());
                case 't': Expect("true"); return new JBool(true);
                case 'f': Expect("false"); return new JBool(false);
                case 'n': Expect("null"); return new JNull();
                default: return ParseNum();
            }
        }
        void Expect(string lit)
        {
            if (_i + lit.Length > _s.Length || _s.Substring(_i, lit.Length) != lit) throw new FormatException("Expected " + lit);
            _i += lit.Length;
        }
        JObj ParseObj()
        {
            _i++; var o = new JObj();
            if (Peek() == '}') { _i++; return o; }
            while (true)
            {
                string key = ParseString();
                if (Peek() != ':') throw new FormatException("Expected ':' in object.");
                _i++;
                o.Pairs.Add(new KeyValuePair<string, JVal>(key, ParseValue()));
                char c = Peek();
                if (c == ',') { _i++; continue; }
                if (c == '}') { _i++; return o; }
                throw new FormatException("Expected ',' or '}' in object.");
            }
        }
        JArr ParseArr()
        {
            _i++; var a = new JArr();
            if (Peek() == ']') { _i++; return a; }
            while (true)
            {
                a.Items.Add(ParseValue());
                char c = Peek();
                if (c == ',') { _i++; continue; }
                if (c == ']') { _i++; return a; }
                throw new FormatException("Expected ',' or ']' in array.");
            }
        }
        string ParseString()
        {
            if (Peek() != '"') throw new FormatException("Expected string.");
            _i++;
            var sb = new StringBuilder();
            while (_i < _s.Length)
            {
                char c = _s[_i++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    if (_i >= _s.Length) break;
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("Bad \\u escape.");
                            int code = int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            _i += 4;
                            if (code >= 0xD800 && code <= 0xDBFF && _i + 6 <= _s.Length && _s[_i] == '\\' && _s[_i + 1] == 'u')
                            {
                                int lo = int.Parse(_s.Substring(_i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                                if (lo >= 0xDC00 && lo <= 0xDFFF) { _i += 6; sb.Append(char.ConvertFromUtf32(0x10000 + ((code - 0xD800) << 10) + (lo - 0xDC00))); break; }
                            }
                            sb.Append((char)code);
                            break;
                        default: throw new FormatException("Bad escape \\" + e);
                    }
                }
                else sb.Append(c);
            }
            throw new FormatException("Unterminated string.");
        }
        JNum ParseNum()
        {
            int start = _i;
            while (_i < _s.Length && "-+0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
            if (start == _i) throw new FormatException("Unexpected character at position " + _i + ".");
            double v;
            if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                throw new FormatException("Bad number.");
            return new JNum(v);
        }
    }
}

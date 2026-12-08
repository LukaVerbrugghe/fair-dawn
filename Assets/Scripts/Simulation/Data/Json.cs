using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FairDawn.Simulation.Data
{
    /// <summary>
    /// A small JSON reader for the campaign's data files (missions, orders, rules). The simulation
    /// has no engine references and Unity ships no JSON library usable here, so this reads plain
    /// JSON into dictionaries, lists, strings, doubles, booleans and null. Errors name the line.
    /// </summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var reader = new Reader(text);
            reader.SkipSpace();
            var value = reader.Value();
            reader.SkipSpace();
            if (!reader.AtEnd) throw reader.Error("text after the end of the document");
            return value;
        }

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s) => _s = s;

            public bool AtEnd => _i >= _s.Length;

            public FormatException Error(string what)
            {
                int line = 1;
                for (int k = 0; k < _i && k < _s.Length; k++) if (_s[k] == '\n') line++;
                return new FormatException($"JSON line {line}: {what}");
            }

            public void SkipSpace()
            {
                while (!AtEnd)
                {
                    char c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') _i++;
                    // Comments are not JSON, but hand-written data files are easier with them.
                    else if (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '/')
                        while (!AtEnd && _s[_i] != '\n') _i++;
                    else break;
                }
            }

            public object Value()
            {
                if (AtEnd) throw Error("unexpected end");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return Object();
                    case '[': return Array();
                    case '"': return String();
                    case 't': Word("true"); return true;
                    case 'f': Word("false"); return false;
                    case 'n': Word("null"); return null;
                }
                if (c == '-' || char.IsDigit(c)) return Number();
                throw Error($"unexpected '{c}'");
            }

            private void Word(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Error($"expected {word}");
                _i += word.Length;
            }

            private void Expect(char c)
            {
                SkipSpace();
                if (AtEnd || _s[_i] != c) throw Error($"expected '{c}'");
                _i++;
            }

            private Dictionary<string, object> Object()
            {
                var result = new Dictionary<string, object>();
                _i++;
                SkipSpace();
                if (!AtEnd && _s[_i] == '}') { _i++; return result; }
                while (true)
                {
                    SkipSpace();
                    if (AtEnd || _s[_i] != '"') throw Error("expected a key");
                    string key = String();
                    Expect(':');
                    SkipSpace();
                    if (result.ContainsKey(key)) throw Error($"key \"{key}\" given twice");
                    result[key] = Value();
                    SkipSpace();
                    if (AtEnd) throw Error("unexpected end in an object");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return result; }
                    throw Error("expected ',' or '}'");
                }
            }

            private List<object> Array()
            {
                var result = new List<object>();
                _i++;
                SkipSpace();
                if (!AtEnd && _s[_i] == ']') { _i++; return result; }
                while (true)
                {
                    SkipSpace();
                    result.Add(Value());
                    SkipSpace();
                    if (AtEnd) throw Error("unexpected end in a list");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return result; }
                    throw Error("expected ',' or ']'");
                }
            }

            private string String()
            {
                _i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) throw Error("unterminated string");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw Error("unterminated string");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw Error("bad \\u escape");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw Error($"bad escape \\{e}");
                    }
                }
            }

            private double Number()
            {
                int start = _i;
                if (_s[_i] == '-') _i++;
                while (!AtEnd && (char.IsDigit(_s[_i]) || _s[_i] == '.' || _s[_i] == 'e' || _s[_i] == 'E' || _s[_i] == '+' || _s[_i] == '-')) _i++;
                if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    throw Error("bad number");
                return d;
            }
        }
    }

    /// <summary>Typed reading of a parsed JSON object, with errors that name the missing field.</summary>
    public sealed class JsonObject
    {
        private readonly Dictionary<string, object> _values;
        private readonly string _where;

        public JsonObject(object value, string where)
        {
            _values = value as Dictionary<string, object> ?? throw new FormatException($"{where}: expected an object");
            _where = where;
        }

        public bool Has(string key) => _values.ContainsKey(key) && _values[key] != null;

        public string String(string key, string fallback = null)
        {
            if (!Has(key)) return fallback ?? throw Missing(key);
            return _values[key] as string ?? throw new FormatException($"{_where}.{key}: expected text");
        }

        public double Number(string key, double? fallback = null)
        {
            if (!Has(key)) return fallback ?? throw Missing(key);
            return _values[key] is double d ? d : throw new FormatException($"{_where}.{key}: expected a number");
        }

        public int Int(string key, int? fallback = null) => (int)Math.Round(Number(key, fallback));

        public bool Bool(string key, bool fallback = false)
        {
            if (!Has(key)) return fallback;
            return _values[key] is bool b ? b : throw new FormatException($"{_where}.{key}: expected true or false");
        }

        public T Enum<T>(string key, T? fallback = null) where T : struct
        {
            if (!Has(key)) return fallback ?? throw Missing(key);
            string text = String(key);
            if (System.Enum.TryParse(text, true, out T value)) return value;
            throw new FormatException($"{_where}.{key}: \"{text}\" is not one of {string.Join(", ", System.Enum.GetNames(typeof(T)))}");
        }

        public JsonObject Object(string key) => Has(key) ? new JsonObject(_values[key], $"{_where}.{key}") : null;

        public IReadOnlyList<JsonObject> Objects(string key)
        {
            var result = new List<JsonObject>();
            if (!Has(key)) return result;
            var list = _values[key] as List<object> ?? throw new FormatException($"{_where}.{key}: expected a list");
            for (int i = 0; i < list.Count; i++) result.Add(new JsonObject(list[i], $"{_where}.{key}[{i}]"));
            return result;
        }

        public IReadOnlyList<string> Strings(string key)
        {
            var result = new List<string>();
            if (!Has(key)) return result;
            var list = _values[key] as List<object> ?? throw new FormatException($"{_where}.{key}: expected a list");
            foreach (var item in list) result.Add(item as string ?? throw new FormatException($"{_where}.{key}: expected text"));
            return result;
        }

        /// <summary>An object of name to number, such as reputation changes per voice.</summary>
        public IReadOnlyDictionary<string, double> Numbers(string key)
        {
            var result = new Dictionary<string, double>();
            if (!Has(key)) return result;
            var map = _values[key] as Dictionary<string, object> ?? throw new FormatException($"{_where}.{key}: expected an object");
            foreach (var pair in map)
                result[pair.Key] = pair.Value is double d ? d : throw new FormatException($"{_where}.{key}.{pair.Key}: expected a number");
            return result;
        }

        private FormatException Missing(string key) => new FormatException($"{_where}: missing \"{key}\"");
    }
}

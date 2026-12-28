using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FairDawn.Simulation.Data
{
    /// <summary>
    /// Writes what <see cref="Json.Parse"/> reads (dictionaries, lists, text, numbers, booleans,
    /// null) as indented JSON, always the same way, so a data file saved twice does not change.
    /// </summary>
    public static class JsonWriter
    {
        private const int InlineWidth = 90;

        public static string Write(object value)
        {
            var sb = new StringBuilder();
            Value(sb, value, 0);
            return sb.Append('\n').ToString();
        }

        /// <summary>A deep copy of a parsed document.</summary>
        public static object Copy(object value)
        {
            switch (value)
            {
                case Dictionary<string, object> map:
                    var m = new Dictionary<string, object>();
                    foreach (var pair in map) m[pair.Key] = Copy(pair.Value);
                    return m;
                case List<object> list:
                    var l = new List<object>();
                    foreach (var item in list) l.Add(Copy(item));
                    return l;
                default: return value;
            }
        }

        private static void Value(StringBuilder sb, object value, int depth)
        {
            switch (value)
            {
                case Dictionary<string, object> map:
                    Block(sb, '{', '}', depth, map, Inline(value), (pair, d) =>
                    {
                        Text(sb, pair.Key);
                        sb.Append(": ");
                        Value(sb, pair.Value, d);
                    });
                    break;
                case List<object> list:
                    Block(sb, '[', ']', depth, list, Inline(value), (item, d) => Value(sb, item, d));
                    break;
                default: Scalar(sb, value); break;
            }
        }

        private static void Block<T>(StringBuilder sb, char open, char close, int depth, ICollection<T> items, string inline, Action<T, int> write)
        {
            if (inline != null) { sb.Append(inline); return; }
            sb.Append(open).Append('\n');
            int i = 0;
            foreach (var item in items)
            {
                sb.Append(' ', (depth + 1) * 2);
                write(item, depth + 1);
                if (++i < items.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(' ', depth * 2).Append(close);
        }

        /// <summary>A short list or object of plain values on one line, or null when it needs a block.</summary>
        private static string Inline(object value)
        {
            var sb = new StringBuilder();
            if (value is List<object> list)
            {
                if (list.Count == 0) return "[]";
                sb.Append("[ ");
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is Dictionary<string, object> || list[i] is List<object>) return null;
                    if (i > 0) sb.Append(", ");
                    Scalar(sb, list[i]);
                }
                sb.Append(" ]");
            }
            else if (value is Dictionary<string, object> map)
            {
                if (map.Count == 0) return "{}";
                sb.Append("{ ");
                int i = 0;
                foreach (var pair in map)
                {
                    if (pair.Value is Dictionary<string, object> || pair.Value is List<object>) return null;
                    if (i++ > 0) sb.Append(", ");
                    Text(sb, pair.Key);
                    sb.Append(": ");
                    Scalar(sb, pair.Value);
                }
                sb.Append(" }");
            }
            return sb.Length <= InlineWidth ? sb.ToString() : null;
        }

        private static void Scalar(StringBuilder sb, object value)
        {
            switch (value)
            {
                case null: sb.Append("null"); break;
                case string s: Text(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case double d: sb.Append(d.ToString("0.######", CultureInfo.InvariantCulture)); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                default: throw new ArgumentException($"JSON cannot hold a {value.GetType().Name}");
            }
        }

        private static void Text(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            sb.Append('"');
        }
    }
}

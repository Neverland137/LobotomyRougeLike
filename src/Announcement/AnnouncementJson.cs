using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace NewGameMode
{
    // The game's stripped Mono runtime cannot load Json.NET's object serializer.
    public static class AnnouncementJson
    {
        public static T Read<T>(string json)
        {
            Parser parser = new Parser(json);
            object value = parser.ReadValue(0);
            parser.SkipSpace();
            if (!parser.End) throw new FormatException("Extra JSON content");
            return (T)ConvertValue(value, typeof(T));
        }

        sealed class Parser
        {
            readonly string text;
            int index;
            public Parser(string input) { text = input ?? ""; }
            public bool End { get { return index == text.Length; } }
            public void SkipSpace() { while (index < text.Length && (text[index] == ' ' || text[index] == '\t' || text[index] == '\r' || text[index] == '\n' || (index == 0 && text[index] == '\ufeff'))) index++; }
            bool Take(char c) { SkipSpace(); if (index < text.Length && text[index] == c) { index++; return true; } return false; }
            void Require(char c) { if (!Take(c)) throw new FormatException("Expected " + c + " at " + index); }
            public object ReadValue(int depth)
            {
                if (depth > 48) throw new FormatException("JSON nesting limit exceeded");
                SkipSpace();
                if (index >= text.Length) throw new FormatException("Unexpected end of JSON");
                char c = text[index];
                if (c == '"') return ReadString();
                if (c == '{')
                {
                    index++;
                    var result = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Take('}')) return result;
                    do
                    {
                        SkipSpace();
                        if (index >= text.Length || text[index] != '"') throw new FormatException("Expected property name");
                        string key = ReadString();
                        Require(':');
                        if (result.ContainsKey(key)) throw new FormatException("Duplicate JSON property");
                        result.Add(key, ReadValue(depth + 1));
                        if (Take('}')) return result;
                        Require(',');
                        // Tolerate a trailing comma before }, which hand-edited
                        // announcement files commonly contain.
                        if (Take('}')) return result;
                    } while (true);
                }
                if (c == '[')
                {
                    index++;
                    var result = new List<object>();
                    if (Take(']')) return result;
                    do
                    {
                        result.Add(ReadValue(depth + 1));
                        if (Take(']')) return result;
                        Require(',');
                        // Tolerate a trailing comma before ].
                        if (Take(']')) return result;
                    } while (true);
                }
                if (ReadLiteral("true")) return true;
                if (ReadLiteral("false")) return false;
                if (ReadLiteral("null")) return null;
                int start = index;
                if (c == '-') index++;
                if (index >= text.Length || text[index] < '0' || text[index] > '9') throw new FormatException("Expected JSON value");
                if (text[index] == '0') index++;
                else while (index < text.Length && text[index] >= '0' && text[index] <= '9') index++;
                bool fractional = false;
                if (index < text.Length && text[index] == '.')
                {
                    fractional = true; index++; int digits = index;
                    while (index < text.Length && text[index] >= '0' && text[index] <= '9') index++;
                    if (digits == index) throw new FormatException("Invalid fraction");
                }
                if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
                {
                    fractional = true; index++;
                    if (index < text.Length && (text[index] == '+' || text[index] == '-')) index++;
                    int digits = index;
                    while (index < text.Length && text[index] >= '0' && text[index] <= '9') index++;
                    if (digits == index) throw new FormatException("Invalid exponent");
                }
                string raw = text.Substring(start, index - start);
                if (fractional)
                {
                    double number;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || double.IsInfinity(number) || double.IsNaN(number)) throw new FormatException("Invalid number");
                    return number;
                }
                long integer;
                if (!long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out integer)) throw new FormatException("Invalid integer");
                return integer;
            }
            bool ReadLiteral(string value)
            {
                if (index + value.Length > text.Length || string.CompareOrdinal(text, index, value, 0, value.Length) != 0) return false;
                index += value.Length; return true;
            }
            string ReadString()
            {
                Require('"');
                var result = new StringBuilder();
                while (index < text.Length)
                {
                    char c = text[index++];
                    if (c == '"') return result.ToString();
                    if (c < 32) throw new FormatException("Unescaped control character");
                    if (c != '\\') { result.Append(c); continue; }
                    if (index >= text.Length) throw new FormatException("Incomplete escape");
                    c = text[index++];
                    switch (c)
                    {
                        case '"': case '\\': case '/': result.Append(c); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        case 'u':
                            if (index + 4 > text.Length) throw new FormatException("Incomplete Unicode escape");
                            int code;
                            if (!int.TryParse(text.Substring(index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) throw new FormatException("Invalid Unicode escape");
                            result.Append((char)code); index += 4; break;
                        default: throw new FormatException("Invalid string escape");
                    }
                }
                throw new FormatException("Unterminated JSON string");
            }
        }

        static object ConvertValue(object value, Type type)
        {
            if (value == null) return null;
            if (type == typeof(string)) { if (value is string) return value; throw new FormatException("Expected string"); }
            if (type == typeof(int) || type == typeof(long) || type == typeof(bool)) return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
            if (type.IsArray)
            {
                var values = value as List<object>;
                if (values == null) throw new FormatException("Expected array");
                Type itemType = type.GetElementType();
                Array array = Array.CreateInstance(itemType, values.Count);
                for (int i = 0; i < values.Count; i++) array.SetValue(ConvertValue(values[i], itemType), i);
                return array;
            }
            var fields = value as Dictionary<string, object>;
            if (fields == null) throw new FormatException("Expected object");
            object instance = Activator.CreateInstance(type);
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object item;
                if (fields.TryGetValue(field.Name, out item) && item != null) field.SetValue(instance, ConvertValue(item, field.FieldType));
            }
            return instance;
        }

        public static string Write(object value) { var result = new StringBuilder(); WriteValue(result, value); return result.ToString(); }
        static void WriteString(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\b': text.Append("\\b"); break;
                    case '\f': text.Append("\\f"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    default: if (c < 32) text.Append("\\u").Append(((int)c).ToString("x4")); else text.Append(c); break;
                }
            }
            text.Append('"');
        }
        static void WriteValue(StringBuilder text, object value)
        {
            if (value == null) { text.Append("null"); return; }
            if (value is string) { WriteString(text, (string)value); return; }
            if (value is int || value is long) { text.Append(Convert.ToString(value, CultureInfo.InvariantCulture)); return; }
            if (value is bool) { text.Append((bool)value ? "true" : "false"); return; }
            var array = value as Array;
            if (array != null)
            {
                text.Append('[');
                for (int i = 0; i < array.Length; i++) { if (i > 0) text.Append(','); WriteValue(text, array.GetValue(i)); }
                text.Append(']'); return;
            }
            text.Append('{'); bool first = true;
            foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!first) text.Append(','); first = false;
                WriteString(text, field.Name); text.Append(':'); WriteValue(text, field.GetValue(value));
            }
            text.Append('}');
        }
    }
}

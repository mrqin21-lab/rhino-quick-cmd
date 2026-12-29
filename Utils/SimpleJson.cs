using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using RhinoQuickCmd.Models;

namespace RhinoQuickCmd.Utils
{
    /// <summary>
    /// 零第三方依赖的轻量级 RFC 8259 JSON 序列化与反序列化工具
    /// </summary>
    public static class SimpleJson
    {
        public static string SerializeConfig(QuickCmdConfig config)
        {
            if (config == null)
            {
                config = new QuickCmdConfig();
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"version\": ").Append(config.Version.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"density\": ").Append(EscapeString(string.IsNullOrEmpty(config.Density) ? "Normal" : config.Density)).Append(",\n");
            sb.Append("  \"showSearchBox\": ").Append(config.ShowSearchBox ? "true" : "false").Append(",\n");
            sb.Append("  \"showAliasBadge\": ").Append(config.ShowAliasBadge ? "true" : "false").Append(",\n");
            sb.Append("  \"autoSwitchIme\": ").Append(config.AutoSwitchIme ? "true" : "false").Append(",\n");
            sb.Append("  \"switchChineseOnLeaveRhino\": ").Append(config.SwitchChineseOnLeaveRhino ? "true" : "false").Append(",\n");
            sb.Append("  \"items\": [");

            List<CommandItem> items = config.Items;
            if (items != null && items.Count > 0)
            {
                sb.Append("\n");
                for (int i = 0; i < items.Count; i++)
                {
                    CommandItem item = items[i];
                    if (item == null)
                    {
                        continue;
                    }

                    sb.Append("    {\n");
                    sb.Append("      \"id\": ").Append(EscapeString(string.IsNullOrEmpty(item.Id) ? Guid.NewGuid().ToString("N") : item.Id)).Append(",\n");
                    sb.Append("      \"isSeparator\": ").Append(item.IsSeparator ? "true" : "false").Append(",\n");
                    sb.Append("      \"name\": ").Append(EscapeString(item.Name)).Append(",\n");
                    sb.Append("      \"macro\": ").Append(EscapeString(item.Macro)).Append(",\n");
                    sb.Append("      \"alias\": ").Append(EscapeString(item.Alias)).Append(",\n");
                    sb.Append("      \"accentColor\": ").Append(EscapeString(string.IsNullOrEmpty(item.AccentColor) ? "None" : item.AccentColor)).Append(",\n");
                    sb.Append("      \"cancelPrevious\": ").Append(item.CancelPrevious ? "true" : "false").Append("\n");
                    sb.Append("    }");
                    if (i < items.Count - 1)
                    {
                        sb.Append(",");
                    }
                    sb.Append("\n");
                }
                sb.Append("  ]");
            }
            else
            {
                sb.Append("]");
            }

            sb.Append("\n}\n");
            return sb.ToString();
        }

        public static QuickCmdConfig DeserializeConfig(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("JSON 内容为空");
            }

            // 兼容可能存在的 UTF-8 BOM
            if (json.Length > 0 && json[0] == '\uFEFF')
            {
                json = json.Substring(1);
            }

            Parser parser = new Parser(json);
            object rootObj = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.IsAtEnd)
            {
                throw new FormatException("JSON 末尾存在多余字符");
            }

            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            if (root == null)
            {
                throw new FormatException("JSON 根节点必须是对象");
            }

            QuickCmdConfig config = new QuickCmdConfig();
            config.Version = GetInt(root, "version", 1);
            string density = GetString(root, "density", "Normal");
            if (density != "Compact" && density != "Normal" && density != "Relaxed")
            {
                density = "Normal";
            }
            config.Density = density;
            config.ShowSearchBox = GetBool(root, "showSearchBox", true);
            config.ShowAliasBadge = GetBool(root, "showAliasBadge", true);
            config.AutoSwitchIme = GetBool(root, "autoSwitchIme", true);
            config.SwitchChineseOnLeaveRhino = GetBool(root, "switchChineseOnLeaveRhino", true);
            config.Items = new List<CommandItem>();

            object itemsObj;
            if (root.TryGetValue("items", out itemsObj) && itemsObj != null)
            {
                List<object> list = itemsObj as List<object>;
                if (list == null)
                {
                    throw new FormatException("items 字段必须是数组");
                }

                for (int i = 0; i < list.Count; i++)
                {
                    Dictionary<string, object> map = list[i] as Dictionary<string, object>;
                    if (map == null)
                    {
                        continue;
                    }

                    CommandItem item = new CommandItem();
                    string id = GetString(map, "id", "");
                    item.Id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id;
                    item.IsSeparator = GetBool(map, "isSeparator", false);
                    item.Name = GetString(map, "name", "");
                    item.Macro = GetString(map, "macro", "");
                    item.Alias = GetString(map, "alias", "");
                    string color = GetString(map, "accentColor", "None");
                    item.AccentColor = string.IsNullOrEmpty(color) ? "None" : color;
                    item.CancelPrevious = GetBool(map, "cancelPrevious", !item.IsSeparator);
                    config.Items.Add(item);
                }
            }

            return config;
        }

        public static string EscapeString(string value)
        {
            if (value == null)
            {
                return "\"\"";
            }

            StringBuilder sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static string GetString(Dictionary<string, object> dict, string key, string defaultValue)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return defaultValue;
            }
            string s = value as string;
            if (s != null)
            {
                return s;
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static bool GetBool(Dictionary<string, object> dict, string key, bool defaultValue)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return defaultValue;
            }
            if (value is bool)
            {
                return (bool)value;
            }
            string s = value as string;
            if (s != null)
            {
                bool parsed;
                if (bool.TryParse(s, out parsed))
                {
                    return parsed;
                }
            }
            return defaultValue;
        }

        private static int GetInt(Dictionary<string, object> dict, string key, int defaultValue)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null)
            {
                return defaultValue;
            }
            if (value is double)
            {
                return (int)Math.Round((double)value);
            }
            if (value is long)
            {
                return (int)(long)value;
            }
            if (value is int)
            {
                return (int)value;
            }
            string s = value as string;
            if (s != null)
            {
                int parsed;
                if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    return parsed;
                }
            }
            return defaultValue;
        }

        /// <summary>
        /// 递归下降 JSON 解析器
        /// </summary>
        private sealed class Parser
        {
            private readonly string _text;
            private int _pos;

            public Parser(string text)
            {
                _text = text;
                _pos = 0;
            }

            public bool IsAtEnd
            {
                get { return _pos >= _text.Length; }
            }

            public void SkipWhitespace()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (_pos >= _text.Length)
                {
                    throw new FormatException("JSON 意外结束");
                }

                char c = _text[_pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') return ParseLiteral("true", true);
                if (c == 'f') return ParseLiteral("false", false);
                if (c == 'n') return ParseLiteral("null", null);
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();

                throw new FormatException("JSON 位置 " + _pos.ToString(CultureInfo.InvariantCulture) + " 存在非法字符: " + c);
            }

            private Dictionary<string, object> ParseObject()
            {
                Dictionary<string, object> obj = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                _pos++; // skip '{'
                SkipWhitespace();
                if (_pos < _text.Length && _text[_pos] == '}')
                {
                    _pos++;
                    return obj;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _text.Length || _text[_pos] != '"')
                    {
                        throw new FormatException("JSON 对象键必须为字符串，位置: " + _pos.ToString(CultureInfo.InvariantCulture));
                    }
                    string key = ParseString();
                    SkipWhitespace();
                    if (_pos >= _text.Length || _text[_pos] != ':')
                    {
                        throw new FormatException("JSON 对象缺少冒号，位置: " + _pos.ToString(CultureInfo.InvariantCulture));
                    }
                    _pos++; // skip ':'
                    object value = ParseValue();
                    obj[key] = value;

                    SkipWhitespace();
                    if (_pos >= _text.Length)
                    {
                        throw new FormatException("JSON 对象未闭合");
                    }
                    if (_text[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }
                    if (_text[_pos] == '}')
                    {
                        _pos++;
                        return obj;
                    }
                    throw new FormatException("JSON 对象分隔符非法，位置: " + _pos.ToString(CultureInfo.InvariantCulture));
                }
            }

            private List<object> ParseArray()
            {
                List<object> list = new List<object>();
                _pos++; // skip '['
                SkipWhitespace();
                if (_pos < _text.Length && _text[_pos] == ']')
                {
                    _pos++;
                    return list;
                }

                while (true)
                {
                    object value = ParseValue();
                    list.Add(value);

                    SkipWhitespace();
                    if (_pos >= _text.Length)
                    {
                        throw new FormatException("JSON 数组未闭合");
                    }
                    if (_text[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }
                    if (_text[_pos] == ']')
                    {
                        _pos++;
                        return list;
                    }
                    throw new FormatException("JSON 数组分隔符非法，位置: " + _pos.ToString(CultureInfo.InvariantCulture));
                }
            }

            private string ParseString()
            {
                _pos++; // skip opening '"'
                StringBuilder sb = new StringBuilder();
                while (_pos < _text.Length)
                {
                    char c = _text[_pos++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }
                    if (c == '\\')
                    {
                        if (_pos >= _text.Length)
                        {
                            throw new FormatException("JSON 转义字符不完整");
                        }
                        char esc = _text[_pos++];
                        switch (esc)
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
                                if (_pos + 4 > _text.Length)
                                {
                                    throw new FormatException("JSON Unicode 转义不完整");
                                }
                                string hex = _text.Substring(_pos, 4);
                                int codePoint;
                                if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out codePoint))
                                {
                                    throw new FormatException("JSON Unicode 转义无效: \\u" + hex);
                                }
                                sb.Append((char)codePoint);
                                _pos += 4;
                                break;
                            default:
                                throw new FormatException("JSON 未知转义字符: \\" + esc);
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                throw new FormatException("JSON 字符串未闭合");
            }

            private object ParseLiteral(string literal, object result)
            {
                if (_pos + literal.Length > _text.Length)
                {
                    throw new FormatException("JSON 字面量不完整: " + literal);
                }
                if (string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0)
                {
                    throw new FormatException("JSON 非法字面量，位置: " + _pos.ToString(CultureInfo.InvariantCulture));
                }
                _pos += literal.Length;
                return result;
            }

            private double ParseNumber()
            {
                int start = _pos;
                if (_text[_pos] == '-')
                {
                    _pos++;
                }
                if (_pos >= _text.Length)
                {
                    throw new FormatException("JSON 数字不完整");
                }
                if (_text[_pos] == '0')
                {
                    _pos++;
                }
                else if (_text[_pos] >= '1' && _text[_pos] <= '9')
                {
                    while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        _pos++;
                    }
                }
                else
                {
                    throw new FormatException("JSON 数字格式非法");
                }

                if (_pos < _text.Length && _text[_pos] == '.')
                {
                    _pos++;
                    if (_pos >= _text.Length || _text[_pos] < '0' || _text[_pos] > '9')
                    {
                        throw new FormatException("JSON 小数部分非法");
                    }
                    while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        _pos++;
                    }
                }

                if (_pos < _text.Length && (_text[_pos] == 'e' || _text[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _text.Length && (_text[_pos] == '+' || _text[_pos] == '-'))
                    {
                        _pos++;
                    }
                    if (_pos >= _text.Length || _text[_pos] < '0' || _text[_pos] > '9')
                    {
                        throw new FormatException("JSON 指数部分非法");
                    }
                    while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        _pos++;
                    }
                }

                string numStr = _text.Substring(start, _pos - start);
                double number;
                if (!double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    throw new FormatException("JSON 数字解析失败: " + numStr);
                }
                return number;
            }
        }
    }
}

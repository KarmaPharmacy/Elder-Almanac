using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AccountCataloger.Core.Models;

namespace AccountCataloger.Core.Parsing
{
    public static class LuaTableParser
    {
        public static Dictionary<string, LuaValue> ParseFile(string text)
        {
            var result = new Dictionary<string, LuaValue>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text))
                return result;

            var engine = new ParserEngine(text);
            engine.ParseTopLevelAssignments(result);
            return result;
        }

        public static LuaValue ParseTableAssignment(string text, string prefix)
        {
            if (string.IsNullOrEmpty(text))
                throw new ArgumentException("Lua source cannot be null or empty.", nameof(text));
            if (string.IsNullOrEmpty(prefix))
                throw new ArgumentException("Prefix cannot be null or empty.", nameof(prefix));

            string stem = prefix.TrimEnd('=', ' ', '\t');
            int startPos = FindCodeAssignmentStart(text, stem);

            if (startPos < 0)
                throw new FormatException($"Lua table assignment prefix '{prefix}' was not found.");

            var engine = new ParserEngine(text, startPos);
            engine.SkipWhitespaceAndComments();
            return engine.ParseValue();
        }

        private static int FindCodeAssignmentStart(string text, string stem)
        {
            int len = text.Length;
            int i = 0;
            while (i < len)
            {
                char c = text[i];
                if (c == '"' || c == '\'')
                {
                    i++;
                    while (i < len && text[i] != c)
                    {
                        if (text[i] == '\\') i += 2;
                        else i++;
                    }
                    i++;
                    continue;
                }

                if (c == '-' && i + 1 < len && text[i + 1] == '-')
                {
                    i += 2;
                    while (i < len && text[i] != '\n') i++;
                    continue;
                }

                if (c == stem[0] && i + stem.Length <= len &&
                    string.Compare(text, i, stem, 0, stem.Length, StringComparison.Ordinal) == 0)
                {
                    int p = i + stem.Length;
                    while (p < len && (text[p] == ' ' || text[p] == '\t')) p++;
                    if (p < len && text[p] == '=')
                        return p + 1;
                }

                i++;
            }
            return -1;
        }

        private sealed class ParserEngine
        {
            private readonly string _text;
            private readonly int _len;
            private readonly StringBuilder _sb = new StringBuilder(256);
            private readonly List<byte> _utf8Bytes = new List<byte>(32);
            private int _pos;

            public ParserEngine(string text, int startPos = 0)
            {
                _text = text;
                _len = text.Length;
                _pos = startPos;
                if (_pos == 0 && _len > 0 && _text[0] == '\uFEFF')
                    _pos = 1;
            }

            public void ParseTopLevelAssignments(Dictionary<string, LuaValue> target)
            {
                while (true)
                {
                    SkipWhitespaceAndComments();
                    while (_pos < _len && (_text[_pos] == ';' || _text[_pos] == ','))
                    {
                        _pos++;
                        SkipWhitespaceAndComments();
                    }

                    if (_pos >= _len)
                        break;

                    string ident = ReadIdentifier();
                    if (ident.Length == 0)
                        throw new FormatException($"Unexpected character '{_text[_pos]}' at position {_pos}.");

                    if (string.Equals(ident, "local", StringComparison.Ordinal))
                    {
                        SkipWhitespaceAndComments();
                        ident = ReadIdentifier();
                        if (ident.Length == 0)
                            throw new FormatException($"Expected identifier after 'local' at position {_pos}.");
                    }

                    SkipWhitespaceAndComments();
                    if (_pos >= _len || _text[_pos] != '=')
                        throw new FormatException($"Expected '=' after top-level identifier '{ident}' at position {_pos}.");
                    _pos++;

                    SkipWhitespaceAndComments();
                    target[ident] = ParseValue();
                }
            }

            public void SkipWhitespaceAndComments()
            {
                while (_pos < _len)
                {
                    while (_pos < _len && _text[_pos] <= ' ')
                        _pos++;

                    if (_pos + 1 < _len && _text[_pos] == '-' && _text[_pos + 1] == '-')
                    {
                        _pos += 2;
                        if (_pos < _len && _text[_pos] == '[' && TrySkipLongBracket())
                            continue;

                        while (_pos < _len && _text[_pos] != '\n')
                            _pos++;
                        continue;
                    }

                    break;
                }
            }

            private bool TrySkipLongBracket()
            {
                int save = _pos;
                if (_pos >= _len || _text[_pos] != '[')
                    return false;

                int p = _pos + 1;
                int eqCount = 0;
                while (p < _len && _text[p] == '=')
                {
                    eqCount++;
                    p++;
                }

                if (p >= _len || _text[p] != '[')
                {
                    _pos = save;
                    return false;
                }

                _pos = p + 1;
                while (_pos < _len)
                {
                    if (_text[_pos] == ']')
                    {
                        int end = _pos + 1;
                        int matchedEq = 0;
                        while (matchedEq < eqCount && end < _len && _text[end] == '=')
                        {
                            matchedEq++;
                            end++;
                        }
                        if (matchedEq == eqCount && end < _len && _text[end] == ']')
                        {
                            _pos = end + 1;
                            return true;
                        }
                    }
                    _pos++;
                }

                return true;
            }

            public LuaValue ParseValue()
            {
                SkipWhitespaceAndComments();
                if (_pos >= _len)
                    throw new FormatException("Unexpected end of Lua input while parsing value.");

                char c = _text[_pos];
                if (c == '{')
                    return ParseTable();
                if (c == '"' || c == '\'')
                    return LuaValue.FromString(ParseQuotedString());
                if (c == '[' && TryReadLongBracketString(out string longStr))
                    return LuaValue.FromString(longStr);
                if (c == '-' || c == '+' || c == '.' || (c >= '0' && c <= '9'))
                    return ParseNumber();

                string ident = ReadIdentifier();
                if (ident == "true") return LuaValue.FromBool(true);
                if (ident == "false") return LuaValue.FromBool(false);
                if (ident == "nil") return LuaValue.Nil;

                throw new FormatException($"Unexpected token '{(ident.Length > 0 ? ident : c.ToString())}' at position {_pos}.");
            }

            private LuaValue ParseTable()
            {
                _pos++; // '{'
                List<LuaValue>? seqList = null;
                Dictionary<string, LuaValue>? map = null;
                bool canBeList = true;
                int implicitIndex = 1;
                int expectedIntKey = 1;

                while (true)
                {
                    SkipWhitespaceAndComments();
                    if (_pos >= _len)
                        throw new FormatException("Unterminated Lua table '{'.");

                    if (_text[_pos] == '}')
                    {
                        _pos++;
                        break;
                    }

                    if (_text[_pos] == '[')
                    {
                        if (TryReadLongBracketString(out string longPosStr))
                        {
                            AddPositional(LuaValue.FromString(longPosStr), implicitIndex++, ref seqList, ref map, ref canBeList, ref expectedIntKey);
                        }
                        else
                        {
                            _pos++; // '['
                            SkipWhitespaceAndComments();
                            string keyStr;
                            bool isIntKey = false;
                            long intKeyVal = 0;

                            if (_pos < _len && (_text[_pos] == '"' || _text[_pos] == '\''))
                            {
                                keyStr = ParseQuotedString();
                            }
                            else if (_pos < _len && IsIdentStart(_text[_pos]))
                            {
                                keyStr = ReadIdentifier();
                            }
                            else
                            {
                                LuaValue keyVal = ParseNumber();
                                if (keyVal.IsInteger)
                                {
                                    isIntKey = true;
                                    intKeyVal = keyVal.AsLong();
                                    keyStr = intKeyVal.ToString(CultureInfo.InvariantCulture);
                                }
                                else
                                {
                                    keyStr = keyVal.AsString();
                                }
                            }

                            SkipWhitespaceAndComments();
                            if (_pos >= _len || _text[_pos] != ']')
                                throw new FormatException($"Expected ']' after table key '{keyStr}' at position {_pos}.");
                            _pos++;

                            SkipWhitespaceAndComments();
                            if (_pos >= _len || _text[_pos] != '=')
                                throw new FormatException($"Expected '=' after table key '[{keyStr}]' at position {_pos}.");
                            _pos++;

                            LuaValue val = ParseValue();
                            if (isIntKey && canBeList && intKeyVal == expectedIntKey)
                            {
                                if (seqList == null) seqList = new List<LuaValue>();
                                seqList.Add(val);
                                expectedIntKey++;
                            }
                            else
                            {
                                map = EnsureMap(ref seqList, ref map, ref canBeList);
                                map[keyStr] = val;
                            }
                        }
                    }
                    else if (IsIdentStart(_text[_pos]))
                    {
                        string ident = ReadIdentifier();
                        SkipWhitespaceAndComments();
                        if (_pos < _len && _text[_pos] == '=')
                        {
                            _pos++;
                            LuaValue val = ParseValue();
                            map = EnsureMap(ref seqList, ref map, ref canBeList);
                            map[ident] = val;
                        }
                        else
                        {
                            LuaValue keywordVal;
                            if (ident == "true") keywordVal = LuaValue.FromBool(true);
                            else if (ident == "false") keywordVal = LuaValue.FromBool(false);
                            else if (ident == "nil") keywordVal = LuaValue.Nil;
                            else throw new FormatException($"Unexpected identifier '{ident}' inside table at position {_pos}.");

                            AddPositional(keywordVal, implicitIndex++, ref seqList, ref map, ref canBeList, ref expectedIntKey);
                        }
                    }
                    else
                    {
                        LuaValue val = ParseValue();
                        AddPositional(val, implicitIndex++, ref seqList, ref map, ref canBeList, ref expectedIntKey);
                    }

                    SkipWhitespaceAndComments();
                    if (_pos < _len && (_text[_pos] == ',' || _text[_pos] == ';'))
                        _pos++;
                }

                if (seqList != null && canBeList)
                    return LuaValue.FromList(seqList);

                return LuaValue.FromMap(map ?? new Dictionary<string, LuaValue>(StringComparer.Ordinal));
            }

            private static void AddPositional(
                LuaValue val,
                int index,
                ref List<LuaValue>? seqList,
                ref Dictionary<string, LuaValue>? map,
                ref bool canBeList,
                ref int expectedIntKey)
            {
                if (canBeList && index == expectedIntKey)
                {
                    if (seqList == null) seqList = new List<LuaValue>();
                    seqList.Add(val);
                    expectedIntKey++;
                }
                else
                {
                    map = EnsureMap(ref seqList, ref map, ref canBeList);
                    map[index.ToString(CultureInfo.InvariantCulture)] = val;
                }
            }

            private static Dictionary<string, LuaValue> EnsureMap(
                ref List<LuaValue>? seqList,
                ref Dictionary<string, LuaValue>? map,
                ref bool canBeList)
            {
                canBeList = false;
                if (map == null)
                    map = new Dictionary<string, LuaValue>(StringComparer.Ordinal);

                if (seqList != null)
                {
                    for (int i = 0; i < seqList.Count; i++)
                        map[(i + 1).ToString(CultureInfo.InvariantCulture)] = seqList[i];
                    seqList = null;
                }

                return map;
            }

            private string ParseQuotedString()
            {
                char quote = _text[_pos++];
                _sb.Clear();
                _utf8Bytes.Clear();

                while (_pos < _len)
                {
                    char c = _text[_pos++];
                    if (c == quote)
                    {
                        FlushUtf8Bytes();
                        return _sb.ToString();
                    }

                    if (c == '\\')
                    {
                        if (_pos >= _len)
                            throw new FormatException("Unterminated escape sequence in Lua string.");

                        char esc = _text[_pos++];
                        if (esc >= '0' && esc <= '9')
                        {
                            int val = esc - '0';
                            for (int k = 0; k < 2 && _pos < _len; k++)
                            {
                                char next = _text[_pos];
                                if (next < '0' || next > '9')
                                    break;
                                val = val * 10 + (next - '0');
                                _pos++;
                            }
                            _utf8Bytes.Add((byte)(val & 0xFF));
                            continue;
                        }

                        if ((esc == 'x' || esc == 'X') && _pos + 1 < _len &&
                            TryParseHex(_text[_pos], out int h1) && TryParseHex(_text[_pos + 1], out int h2))
                        {
                            _pos += 2;
                            _utf8Bytes.Add((byte)((h1 << 4) | h2));
                            continue;
                        }

                        FlushUtf8Bytes();
                        switch (esc)
                        {
                            case 'n': _sb.Append('\n'); break;
                            case 'r': _sb.Append('\r'); break;
                            case 't': _sb.Append('\t'); break;
                            case '\\': _sb.Append('\\'); break;
                            case '"': _sb.Append('"'); break;
                            case '\'': _sb.Append('\''); break;
                            case 'a': _sb.Append('\a'); break;
                            case 'b': _sb.Append('\b'); break;
                            case 'f': _sb.Append('\f'); break;
                            case 'v': _sb.Append('\v'); break;
                            case '\r':
                                if (_pos < _len && _text[_pos] == '\n') _pos++;
                                _sb.Append('\n');
                                break;
                            case '\n':
                                _sb.Append('\n');
                                break;
                            default:
                                _sb.Append(esc);
                                break;
                        }
                    }
                    else
                    {
                        FlushUtf8Bytes();
                        _sb.Append(c);
                    }
                }

                throw new FormatException("Unterminated Lua string literal.");
            }

            private void FlushUtf8Bytes()
            {
                if (_utf8Bytes.Count == 0)
                    return;

                byte[] arr = _utf8Bytes.ToArray();
                _sb.Append(Encoding.UTF8.GetString(arr));
                _utf8Bytes.Clear();
            }

            private bool TryReadLongBracketString(out string value)
            {
                value = string.Empty;
                if (_pos + 1 >= _len || _text[_pos] != '[')
                    return false;

                int p = _pos + 1;
                int eqCount = 0;
                while (p < _len && _text[p] == '=')
                {
                    eqCount++;
                    p++;
                }

                if (p >= _len || _text[p] != '[')
                    return false;

                int contentStart = p + 1;
                if (contentStart < _len && _text[contentStart] == '\r')
                    contentStart++;
                if (contentStart < _len && _text[contentStart] == '\n')
                    contentStart++;

                int scan = contentStart;
                while (scan < _len)
                {
                    if (_text[scan] == ']')
                    {
                        int end = scan + 1;
                        int matchedEq = 0;
                        while (matchedEq < eqCount && end < _len && _text[end] == '=')
                        {
                            matchedEq++;
                            end++;
                        }
                        if (matchedEq == eqCount && end < _len && _text[end] == ']')
                        {
                            value = _text.Substring(contentStart, scan - contentStart);
                            _pos = end + 1;
                            return true;
                        }
                    }
                    scan++;
                }

                throw new FormatException("Unterminated Lua long bracket string.");
            }

            private LuaValue ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;

                if (_pos < _len && (_text[_pos] == '-' || _text[_pos] == '+'))
                    _pos++;

                if (_pos + 1 < _len && _text[_pos] == '0' && (_text[_pos + 1] == 'x' || _text[_pos + 1] == 'X'))
                {
                    _pos += 2;
                    int hexStart = _pos;
                    while (_pos < _len && IsHex(_text[_pos]))
                        _pos++;
                    string hex = _text.Substring(hexStart, _pos - hexStart);
                    bool negative = _text[start] == '-';
                    if (long.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long hx))
                        return LuaValue.FromNumber(negative ? -hx : hx);
                    throw new FormatException($"Invalid hex number at position {start}.");
                }

                while (_pos < _len)
                {
                    char c = _text[_pos];
                    if (c >= '0' && c <= '9')
                    {
                        _pos++;
                    }
                    else if (c == '.')
                    {
                        isFloat = true;
                        _pos++;
                    }
                    else if (c == 'e' || c == 'E')
                    {
                        isFloat = true;
                        _pos++;
                        if (_pos < _len && (_text[_pos] == '+' || _text[_pos] == '-'))
                            _pos++;
                    }
                    else
                    {
                        break;
                    }
                }

                string raw = _text.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lval))
                    return LuaValue.FromNumber(lval);

                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double dval))
                    return LuaValue.FromNumber(dval);

                throw new FormatException($"Invalid Lua number '{raw}' at position {start}.");
            }

            private string ReadIdentifier()
            {
                if (_pos >= _len || !IsIdentStart(_text[_pos]))
                    return string.Empty;

                int start = _pos;
                _pos++;
                while (_pos < _len && IsIdentContinue(_text[_pos]))
                    _pos++;
                return _text.Substring(start, _pos - start);
            }

            private static bool IsIdentStart(char c) =>
                (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';

            private static bool IsIdentContinue(char c) =>
                IsIdentStart(c) || (c >= '0' && c <= '9');

            private static bool IsHex(char c) =>
                (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

            private static bool TryParseHex(char c, out int val)
            {
                if (c >= '0' && c <= '9') { val = c - '0'; return true; }
                if (c >= 'a' && c <= 'f') { val = c - 'a' + 10; return true; }
                if (c >= 'A' && c <= 'F') { val = c - 'A' + 10; return true; }
                val = 0;
                return false;
            }
        }
    }
}

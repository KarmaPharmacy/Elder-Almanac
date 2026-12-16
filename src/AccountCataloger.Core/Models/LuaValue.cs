using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AccountCataloger.Core.Models
{
    public enum LuaValueKind
    {
        Nil,
        Bool,
        Number,
        String,
        List,
        Map,
    }

    public sealed class LuaValue
    {
        public static readonly LuaValue Nil = new LuaValue(LuaValueKind.Nil);
        private static readonly IReadOnlyList<LuaValue> EmptyList = Array.Empty<LuaValue>();
        private static readonly IReadOnlyDictionary<string, LuaValue> EmptyMap =
            new Dictionary<string, LuaValue>(StringComparer.Ordinal);

        private readonly bool _boolVal;
        private readonly double _numVal;
        private readonly long _longVal;
        private readonly bool _isInteger;
        private readonly string? _strVal;
        private readonly IReadOnlyList<LuaValue>? _listVal;
        private readonly IReadOnlyDictionary<string, LuaValue>? _mapVal;

        private LuaValue(LuaValueKind kind)
        {
            Kind = kind;
        }

        private LuaValue(bool b) : this(LuaValueKind.Bool) => _boolVal = b;

        private LuaValue(long l) : this(LuaValueKind.Number)
        {
            _isInteger = true;
            _longVal = l;
            _numVal = l;
        }

        private LuaValue(double d) : this(LuaValueKind.Number)
        {
            _isInteger = false;
            _numVal = d;
            _longVal = (long)d;
        }

        private LuaValue(string s) : this(LuaValueKind.String) => _strVal = s;
        private LuaValue(IReadOnlyList<LuaValue> list) : this(LuaValueKind.List) => _listVal = list;
        private LuaValue(IReadOnlyDictionary<string, LuaValue> map) : this(LuaValueKind.Map) => _mapVal = map;

        public LuaValueKind Kind { get; }
        public bool IsNil => Kind == LuaValueKind.Nil;
        public bool IsBool => Kind == LuaValueKind.Bool;
        public bool IsNumber => Kind == LuaValueKind.Number;
        public bool IsString => Kind == LuaValueKind.String;
        public bool IsList => Kind == LuaValueKind.List;
        public bool IsMap => Kind == LuaValueKind.Map;
        public bool IsInteger => _isInteger;

        public static LuaValue FromBool(bool v) => new LuaValue(v);
        public static LuaValue FromNumber(long v) => new LuaValue(v);
        public static LuaValue FromNumber(double v) => new LuaValue(v);
        public static LuaValue FromString(string? v) => v == null ? Nil : new LuaValue(v);
        public static LuaValue FromList(IReadOnlyList<LuaValue> list) => new LuaValue(list);
        public static LuaValue FromMap(IReadOnlyDictionary<string, LuaValue> map) => new LuaValue(map);

        public bool AsBool(bool defaultValue = false)
        {
            if (Kind == LuaValueKind.Bool) return _boolVal;
            if (Kind == LuaValueKind.Number) return _numVal != 0;
            if (Kind == LuaValueKind.String && _strVal != null)
            {
                string s = _strVal.Trim().ToLowerInvariant();
                if (s == "true" || s == "1" || s == "yes") return true;
                if (s == "false" || s == "0" || s == "no") return false;
            }
            return defaultValue;
        }

        public long AsLong(long defaultValue = 0)
        {
            if (Kind == LuaValueKind.Number) return _isInteger ? _longVal : (long)_numVal;
            if (Kind == LuaValueKind.String && long.TryParse(_strVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
                return parsed;
            if (Kind == LuaValueKind.String && double.TryParse(_strVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                return (long)d;
            return defaultValue;
        }

        public double AsDouble(double defaultValue = 0.0)
        {
            if (Kind == LuaValueKind.Number) return _numVal;
            if (Kind == LuaValueKind.String && double.TryParse(_strVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                return parsed;
            return defaultValue;
        }

        public string AsString(string defaultValue = "")
        {
            if (Kind == LuaValueKind.String) return _strVal ?? defaultValue;
            if (Kind == LuaValueKind.Number)
                return _isInteger ? _longVal.ToString(CultureInfo.InvariantCulture) : _numVal.ToString(CultureInfo.InvariantCulture);
            if (Kind == LuaValueKind.Bool) return _boolVal ? "true" : "false";
            return defaultValue;
        }

        public IReadOnlyList<LuaValue> AsList()
        {
            if (Kind == LuaValueKind.List) return _listVal ?? EmptyList;
            if (Kind == LuaValueKind.Map && _mapVal != null)
            {
                return _mapVal
                    .OrderBy(kv => int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : int.MaxValue)
                    .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => kv.Value)
                    .ToList();
            }
            return EmptyList;
        }

        public IReadOnlyDictionary<string, LuaValue> AsMap()
        {
            if (Kind == LuaValueKind.Map) return _mapVal ?? EmptyMap;
            return EmptyMap;
        }

        public LuaValue Get(string key)
        {
            if (Kind == LuaValueKind.Map && _mapVal != null && _mapVal.TryGetValue(key, out var val))
                return val;
            return Nil;
        }

        public string GetString(string key, string def = "") => Get(key).AsString(def);
        public long GetLong(string key, long def = 0) => Get(key).AsLong(def);
        public int GetInt(string key, int def = 0) => (int)Get(key).AsLong(def);
        public double GetDouble(string key, double def = 0.0) => Get(key).AsDouble(def);
        public bool GetBool(string key, bool def = false) => Get(key).AsBool(def);

        public object? ToPlainObject()
        {
            switch (Kind)
            {
                case LuaValueKind.Nil:
                    return null;
                case LuaValueKind.Bool:
                    return _boolVal;
                case LuaValueKind.Number:
                    return _isInteger ? (object)_longVal : _numVal;
                case LuaValueKind.String:
                    return _strVal;
                case LuaValueKind.List:
                    var list = new List<object?>((_listVal ?? EmptyList).Count);
                    foreach (var item in _listVal ?? EmptyList) list.Add(item.ToPlainObject());
                    return list;
                case LuaValueKind.Map:
                    var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (var kv in _mapVal ?? EmptyMap) dict[kv.Key] = kv.Value.ToPlainObject();
                    return dict;
                default:
                    return null;
            }
        }

        public static LuaValue FromPlainObject(object? value)
        {
            if (value == null) return Nil;
            if (value is LuaValue lv) return lv;
            if (value is bool b) return FromBool(b);
            if (value is string s) return FromString(s);
            if (value is int i) return FromNumber((long)i);
            if (value is long l) return FromNumber(l);
            if (value is short sh) return FromNumber((long)sh);
            if (value is byte by) return FromNumber((long)by);
            if (value is sbyte sb) return FromNumber((long)sb);
            if (value is ushort us) return FromNumber((long)us);
            if (value is uint ui) return FromNumber((long)ui);
            if (value is ulong ul) return ul <= (ulong)long.MaxValue ? FromNumber((long)ul) : FromNumber((double)ul);
            if (value is float fl) return FromNumber((double)fl);
            if (value is double db) return FromNumber(db);
            if (value is decimal dec)
            {
                if (dec == decimal.Truncate(dec) && dec >= long.MinValue && dec <= long.MaxValue)
                    return FromNumber((long)dec);
                return FromNumber((double)dec);
            }

            if (value is System.Collections.IDictionary dict)
            {
                var map = new Dictionary<string, LuaValue>(dict.Count, StringComparer.Ordinal);
                foreach (System.Collections.DictionaryEntry de in dict)
                {
                    string key = de.Key?.ToString() ?? string.Empty;
                    map[key] = FromPlainObject(de.Value);
                }
                return FromMap(map);
            }

            if (value is System.Collections.IEnumerable seq)
            {
                var list = new List<LuaValue>();
                foreach (var item in seq)
                    list.Add(FromPlainObject(item));
                return FromList(list);
            }

            return FromString(value.ToString());
        }
    }
}

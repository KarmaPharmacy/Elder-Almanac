using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace AccountCataloger.Core.Serialization
{
    /// <summary>
    /// Built-in .NET Framework 4.8 JSON codec requiring zero external runtime DLLs.
    /// </summary>
    public static class JsonCodec
    {
        private static JavaScriptSerializer CreateSerializer()
        {
            return new JavaScriptSerializer
            {
                MaxJsonLength = int.MaxValue,
                RecursionLimit = 256,
            };
        }

        public static string Serialize(object? value, bool indented = false)
        {
            if (value == null) return "null";
            string compact = CreateSerializer().Serialize(value);
            return indented ? FormatJson(compact) : compact;
        }

        public static T? Deserialize<T>(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return default;
            return CreateSerializer().Deserialize<T>(json);
        }

        public static Dictionary<string, object?> ParseObject(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new Dictionary<string, object?>(StringComparer.Ordinal);
            var obj = CreateSerializer().Deserialize<Dictionary<string, object?>>(json);
            return obj ?? new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        private static string FormatJson(string json)
        {
            var sb = new StringBuilder(json.Length + 256);
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;

            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (escaped)
                {
                    sb.Append(c);
                    escaped = false;
                    continue;
                }
                if (c == '\\' && inQuotes)
                {
                    sb.Append(c);
                    escaped = true;
                    continue;
                }
                if (c == '"')
                {
                    sb.Append(c);
                    inQuotes = !inQuotes;
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(c);
                    continue;
                }

                switch (c)
                {
                    case '{':
                    case '[':
                        sb.Append(c);
                        if (i + 1 < json.Length && json[i + 1] != '}' && json[i + 1] != ']')
                        {
                            indent++;
                            sb.AppendLine();
                            sb.Append(' ', indent * 2);
                        }
                        break;
                    case '}':
                    case ']':
                        if (i > 0 && json[i - 1] != '{' && json[i - 1] != '[')
                        {
                            indent = Math.Max(0, indent - 1);
                            sb.AppendLine();
                            sb.Append(' ', indent * 2);
                        }
                        sb.Append(c);
                        break;
                    case ',':
                        sb.Append(c);
                        sb.AppendLine();
                        sb.Append(' ', indent * 2);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        if (!char.IsWhiteSpace(c)) sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}

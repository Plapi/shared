using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace com.Plapamaru.Shared.Analytics
{
    public sealed class AnalyticsEvent
    {
        private readonly Dictionary<string, object> _properties = new Dictionary<string, object>();

        public AnalyticsEvent(string name)
        {
            Name = name;
        }

        public string Name { get; }
        public IReadOnlyDictionary<string, object> Properties => _properties;

        public AnalyticsEvent Add(string key, object value)
        {
            if (!string.IsNullOrEmpty(key) && value != null)
                _properties[key] = value;
            return this;
        }

        public bool Has(string key)
        {
            return _properties.ContainsKey(key);
        }

        public void Send()
        {
            Analytics.Send(this);
        }

        public override string ToString()
        {
            var text = new StringBuilder(Name);
            var first = true;
            foreach (var pair in _properties)
            {
                text.Append(first ? " { " : ", ").Append(pair.Key).Append(": ").Append(Format(pair.Value));
                first = false;
            }
            if (!first)
                text.Append(" }");
            return text.ToString();
        }

        private static string Format(object value)
        {
            return value switch
            {
                float number => number.ToString("0.###", CultureInfo.InvariantCulture),
                double number => number.ToString("0.######", CultureInfo.InvariantCulture),
                _ => System.Convert.ToString(value, CultureInfo.InvariantCulture)
            };
        }
    }
}

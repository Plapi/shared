using System;
using System.Collections.Generic;
using System.Globalization;
using mixpanel;

namespace com.Plapamaru.Shared.Analytics
{
    public sealed class MixpanelAnalytics : IAnalyticsSink
    {
        private MixpanelAnalytics()
        {
        }

        public static string Token
        {
            get
            {
                var settings = MixpanelSettings.Instance;
#if UNITY_EDITOR || DEBUG
                return settings.DebugToken;
#else
                return settings.RuntimeToken;
#endif
            }
        }

        public static MixpanelAnalytics Start()
        {
            if (string.IsNullOrWhiteSpace(Token))
                return null;
            if (!Mixpanel.IsInitialized())
                Mixpanel.Init();
            return Mixpanel.IsInitialized() ? new MixpanelAnalytics() : null;
        }

        public void Identify(string userId)
        {
            if (Mixpanel.DistinctId != userId)
                Mixpanel.Identify(userId);
        }

        public void Track(string eventName, IReadOnlyDictionary<string, object> properties)
        {
            Mixpanel.Track(eventName, ToValue(properties));
        }

        public void SetUser(IReadOnlyDictionary<string, object> properties)
        {
            Mixpanel.People.Set(ToValue(properties));
        }

        public void Flush()
        {
            Mixpanel.Flush();
        }

        private static Value ToValue(IReadOnlyDictionary<string, object> properties)
        {
            var value = new Value();
            if (properties == null)
                return value;
            foreach (var pair in properties)
            {
                var converted = Convert(pair.Value);
                if (converted != null)
                    value[pair.Key] = converted;
            }
            return value;
        }

        private static Value Convert(object value)
        {
            return value switch
            {
                null => null,
                string text => text,
                bool flag => flag,
                int number => number,
                long number => number,
                float number => number,
                double number => number,
                decimal number => number,
                DateTime time => time,
                Enum enumValue => enumValue.ToString(),
                IEnumerable<string> list => new List<string>(list),
                _ => System.Convert.ToString(value, CultureInfo.InvariantCulture)
            };
        }
    }
}

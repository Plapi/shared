using System;
using System.Collections.Generic;
using UnityEngine;

namespace com.Plapamaru.Shared.Analytics
{
    public static class Analytics
    {
        private const int RecentLimit = 100;

        private static IAnalyticsSink _sink;
        private static readonly List<AnalyticsEvent> RecentEvents = new List<AnalyticsEvent>();

        public static bool LogEvents { get; set; }
        public static bool IsSending => _sink != null;
        public static IReadOnlyList<AnalyticsEvent> Recent => RecentEvents;

        public static event Action<AnalyticsEvent> Enrich;
        public static event Action<AnalyticsEvent> Sent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sink = null;
            Enrich = null;
            Sent = null;
            LogEvents = false;
            RecentEvents.Clear();
        }

        public static void Start(IAnalyticsSink sink)
        {
            _sink = sink;
        }

        public static AnalyticsEvent Event(string name)
        {
            return new AnalyticsEvent(name);
        }

        public static void Track(string name)
        {
            Event(name).Send();
        }

        public static void Send(AnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent == null || string.IsNullOrEmpty(analyticsEvent.Name))
                return;
            try
            {
                Enrich?.Invoke(analyticsEvent);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Analytics enrich failed for {analyticsEvent.Name}: {exception.Message}");
            }
            if (LogEvents)
                Debug.Log($"[Analytics] {analyticsEvent}");
            RecentEvents.Add(analyticsEvent);
            if (RecentEvents.Count > RecentLimit)
                RecentEvents.RemoveAt(0);
            Sent?.Invoke(analyticsEvent);
            _sink?.Track(analyticsEvent.Name, analyticsEvent.Properties);
        }

        public static void Identify(string userId)
        {
            if (!string.IsNullOrEmpty(userId))
                _sink?.Identify(userId);
        }

        public static void SetUser(IReadOnlyDictionary<string, object> properties)
        {
            if (properties != null && properties.Count > 0)
                _sink?.SetUser(properties);
        }

        public static void Flush()
        {
            _sink?.Flush();
        }
    }
}

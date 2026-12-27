using System;
using System.Collections.Generic;
using UnityEngine;

namespace com.Plapamaru.Shared.Localization
{
    public static class Localization
    {
        private const int MaxCached = 2048;

        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();

        private static TextTable _table;

        public static event Action Changed;

#if UNITY_EDITOR
        public static event Action<string> Missed;
#endif

        public static bool IsOriginal => _table == null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Cache.Clear();
            _table = null;
            Changed = null;
#if UNITY_EDITOR
            Missed = null;
#endif
        }

        public static void Use(TextTable table)
        {
            if (_table == table)
                return;
            _table = table;
            Cache.Clear();
            Changed?.Invoke();
        }

        public static string Translate(string text)
        {
            if (_table == null || string.IsNullOrEmpty(text))
                return text;
            if (Cache.TryGetValue(text, out var cached))
                return cached;
            var found = _table.TryTranslate(text, out var translated);
#if UNITY_EDITOR
            if (!found)
                Missed?.Invoke(text);
#endif
            if (Cache.Count >= MaxCached)
                Cache.Clear();
            Cache[text] = translated;
            return translated;
        }
    }
}

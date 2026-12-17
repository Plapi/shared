using System;
using System.Globalization;
using UnityEngine.Networking;

namespace com.Plapamaru.Shared.Utilities
{
    public static class StringUtils
    {
        public static string FormatCompact(long value)
        {
            long abs = value < 0 ? -value : value;
            return abs switch
            {
                >= 1_000_000_000 => Compact(value, 1_000_000_000D, "B"),
                >= 1_000_000 => Compact(value, 1_000_000D, "M"),
                >= 1_000 => Compact(value, 1_000D, "k"),
                _ => value.ToString("N0", CultureInfo.InvariantCulture)
            };
        }

        private static string Compact(long value, double unit, string suffix)
        {
            var scaled = value / unit;
            scaled = Math.Abs(scaled) < 100D ? Math.Truncate(scaled * 10D) / 10D : Math.Truncate(scaled);
            return scaled.ToString("0.#", CultureInfo.InvariantCulture) + suffix;
        }

        public static string EscapeURL(string text)
        {
            return UnityWebRequest.EscapeURL(text).Replace("+", "%20");
        }
    }
}

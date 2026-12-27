using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace com.Plapamaru.Shared.Localization
{
    public static class FontFallbacks
    {
        private const uint Space = 0x20;
        private const uint NoBreakSpace = 0xA0;

        private static readonly Dictionary<TMP_FontAsset, List<TMP_FontAsset>> Originals = new Dictionary<TMP_FontAsset, List<TMP_FontAsset>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Application.quitting -= Restore;
            Application.quitting += Restore;
            Restore();
        }

        public static void Add(TMP_FontAsset font, TMP_FontAsset fallback)
        {
            if (font == null)
                return;
            if (font.characterLookupTable.TryGetValue(Space, out var space))
                font.characterLookupTable.TryAdd(NoBreakSpace, space);
            if (fallback == null || Originals.ContainsKey(font))
                return;
            var original = font.fallbackFontAssetTable;
            Originals[font] = original;
            font.fallbackFontAssetTable = original != null ? new List<TMP_FontAsset>(original) { fallback } : new List<TMP_FontAsset> { fallback };
        }

        private static void Restore()
        {
            foreach (var (font, original) in Originals)
            {
                if (font != null)
                    font.fallbackFontAssetTable = original;
            }
            Originals.Clear();
        }
    }
}

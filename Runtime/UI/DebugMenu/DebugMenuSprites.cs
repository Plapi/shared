using UnityEngine;

namespace com.Plapamaru.Shared.UI
{
    internal static class DebugMenuSprites
    {
        private static Sprite _rounded;
        private static Sprite _circle;

        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null)
                    _rounded = Create(64, 20f, true);
                return _rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                    _circle = Create(128, 64f, false);
                return _circle;
            }
        }

        private static Sprite Create(int size, float radius, bool sliced)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Max(radius - (x + 0.5f), x + 0.5f - (size - radius), 0f);
                    var dy = Mathf.Max(radius - (y + 0.5f), y + 0.5f - (size - radius), 0f);
                    var alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.UI
{
    public class DebugMenuList
    {
        private const float RowHeight = 96f;
        private const int TextSize = 34;

        private static readonly Color ButtonColor = new(0.24f, 0.42f, 0.78f, 1f);
        private static readonly Color OnColor = new(0.2f, 0.62f, 0.32f, 1f);
        private static readonly Color OffColor = new(0.32f, 0.34f, 0.4f, 1f);

        private readonly DebugMenu _menu;
        private readonly RectTransform _root;
        private readonly bool _horizontal;

        internal DebugMenuList(DebugMenu menu, RectTransform root, bool horizontal)
        {
            _menu = menu;
            _root = root;
            _horizontal = horizontal;
        }

        public void Section(string title)
        {
            var text = _menu.CreateText(_root, title, 40, TextAnchor.LowerLeft, FontStyle.Bold);
            text.text = title;
            text.color = DebugMenu.AccentColor;
            var layout = text.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = _root.childCount > 1 ? 90f : 60f;
        }

        public void Label(string text, float width = 0f)
        {
            Label(() => text, width);
        }

        public void Label(Func<string> text, float width = 0f, int size = TextSize)
        {
            var label = _menu.CreateText(_root, "Label", size, _horizontal ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft);
            label.color = new Color(0.88f, 0.9f, 0.95f);
            SetWidth(label.gameObject, width);
            string shown = null;
            _menu.AddRefresher(() =>
            {
                var value = text() ?? string.Empty;
                if (value == shown)
                    return;
                shown = value;
                label.text = value;
                label.gameObject.SetActive(value.Length > 0);
            });
        }

        public void Button(string label, Action onClick, Func<bool> interactable = null, bool close = false, float width = 0f)
        {
            AddButton(() => label, onClick, interactable, close, width, null);
        }

        public void Button(Func<string> label, Action onClick, Func<bool> interactable = null, bool close = false, float width = 0f)
        {
            AddButton(label, onClick, interactable, close, width, null);
        }

        public void Toggle(string label, Func<bool> get, Action<bool> set, Func<bool> interactable = null)
        {
            Row(row =>
            {
                row.Label(label);
                row.AddButton(() => get() ? "ON" : "OFF", () => set(!get()), interactable, false, 200f, () => get() ? OnColor : OffColor);
            });
        }

        public void Row(Action<DebugMenuList> build)
        {
            var rect = DebugMenu.Rect("Row", _root);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            rect.gameObject.AddComponent<LayoutElement>().minHeight = RowHeight;
            build(new DebugMenuList(_menu, rect, true));
        }

        public void Space(float height = 12f)
        {
            var rect = DebugMenu.Rect("Space", _root);
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = height;
            layout.preferredWidth = height;
        }

        private void AddButton(Func<string> label, Action onClick, Func<bool> interactable, bool close, float width, Func<Color> color)
        {
            var rect = DebugMenu.Rect("Button", _root);
            var image = DebugMenu.AddImage(rect, DebugMenuSprites.Rounded, ButtonColor, true);
            image.pixelsPerUnitMultiplier = 1.6f;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.3f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = RowHeight;
            layout.preferredHeight = RowHeight;
            SetWidth(rect.gameObject, width);

            var text = _menu.CreateText(rect, "Label", TextSize, TextAnchor.MiddleCenter, FontStyle.Bold);
            DebugMenu.Stretch(text.rectTransform, 12f, 0f, 12f, 0f);

            button.onClick.AddListener(() =>
            {
                if (close)
                    _menu.Close();
                onClick?.Invoke();
                _menu.Refresh();
            });

            string shown = null;
            _menu.AddRefresher(() =>
            {
                var value = label() ?? string.Empty;
                if (value != shown)
                {
                    shown = value;
                    text.text = value;
                }
                if (interactable != null)
                    button.interactable = interactable();
                if (color != null)
                    image.color = color();
            });
        }

        private void SetWidth(GameObject target, float width)
        {
            if (!_horizontal)
                return;
            if (!target.TryGetComponent<LayoutElement>(out var layout))
                layout = target.AddComponent<LayoutElement>();
            if (width > 0f)
            {
                layout.minWidth = width;
                layout.preferredWidth = width;
                layout.flexibleWidth = 0f;
            }
            else
            {
                layout.flexibleWidth = 1f;
            }
        }
    }
}

using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.UI
{
    internal class DebugMenuButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float Size = 112f;
        private const float PulseDuration = 0.7f;
        private const float PressedScale = 0.88f;

        private RectTransform _rect;
        private RectTransform _area;
        private RectTransform _visual;
        private Image _ring;
        private string _positionKey;
        private bool _dragged;
        private bool _pressed;
        private Coroutine _pulse;

        public RectTransform Rect => _rect;

        public event Action Clicked;

        public static DebugMenuButton Create(RectTransform area, Sprite icon, DebugMenu menu, string positionKey, Vector2 defaultPosition)
        {
            var rect = DebugMenu.Rect("DebugButton", area);
            rect.sizeDelta = new Vector2(Size, Size);
            rect.anchoredPosition = Vector2.zero;

            var ring = DebugMenu.Rect("Ring", rect);
            ring.sizeDelta = new Vector2(Size, Size);
            var ringImage = DebugMenu.AddImage(ring, DebugMenuSprites.Circle, Color.clear);

            var visual = DebugMenu.Rect("Visual", rect);
            visual.sizeDelta = new Vector2(Size, Size);
            DebugMenu.AddImage(visual, DebugMenuSprites.Circle, DebugMenu.AccentColor, true);
            var inner = DebugMenu.Rect("Inner", visual);
            inner.sizeDelta = new Vector2(Size - 10f, Size - 10f);
            DebugMenu.AddImage(inner, DebugMenuSprites.Circle, new Color(0.11f, 0.13f, 0.19f, 0.92f));
            if (icon != null)
            {
                var iconRect = DebugMenu.Rect("Icon", visual);
                iconRect.sizeDelta = new Vector2(Size * 0.62f, Size * 0.62f);
                DebugMenu.AddImage(iconRect, icon, Color.white).preserveAspect = true;
            }
            else
            {
                var text = menu.CreateText(visual, "Label", 30, TextAnchor.MiddleCenter, FontStyle.Bold);
                text.text = "DBG";
                text.color = DebugMenu.AccentColor;
                DebugMenu.Stretch(text.rectTransform);
            }

            var button = rect.gameObject.AddComponent<DebugMenuButton>();
            button._rect = rect;
            button._area = area;
            button._visual = visual;
            button._ring = ringImage;
            button._positionKey = positionKey;
            button.SetPosition(LoadPosition(positionKey, defaultPosition));
            return button;
        }

        public void Pulse(float delay)
        {
            if (!isActiveAndEnabled)
                return;
            if (_pulse != null)
                StopCoroutine(_pulse);
            _pulse = StartCoroutine(PulseRoutine(delay));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _dragged = false;
            _pressed = true;
            if (_pulse == null)
                _visual.localScale = Vector3.one * PressedScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
            if (_pulse == null)
                _visual.localScale = Vector3.one;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dragged)
                return;
            Clicked?.Invoke();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragged = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, eventData.position, eventData.pressEventCamera, out var local))
                SetPosition(UnityEngine.Rect.PointToNormalized(_area.rect, local));
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            var anchor = _rect.anchorMin;
            PlayerPrefs.SetString(_positionKey, string.Format(CultureInfo.InvariantCulture, "{0},{1}", anchor.x, anchor.y));
            PlayerPrefs.Save();
        }

        private void OnDisable()
        {
            _pulse = null;
            _pressed = false;
            _visual.localScale = Vector3.one;
            _ring.color = Color.clear;
        }

        private void SetPosition(Vector2 normalized)
        {
            var size = _area.rect.size;
            var marginX = size.x > 0f ? Size * 0.5f / size.x : 0f;
            var marginY = size.y > 0f ? Size * 0.5f / size.y : 0f;
            normalized.x = Mathf.Clamp(normalized.x, marginX, 1f - marginX);
            normalized.y = Mathf.Clamp(normalized.y, marginY, 1f - marginY);
            _rect.anchorMin = _rect.anchorMax = normalized;
            _rect.anchoredPosition = Vector2.zero;
        }

        private static Vector2 LoadPosition(string key, Vector2 fallback)
        {
            var parts = PlayerPrefs.GetString(key, string.Empty).Split(',');
            if (parts.Length == 2
                && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                return new Vector2(x, y);
            return fallback;
        }

        private IEnumerator PulseRoutine(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);
            for (var time = 0f; time < PulseDuration; time += Time.unscaledDeltaTime)
            {
                var t = time / PulseDuration;
                var scale = 1f + 0.35f * Mathf.Sin(t * Mathf.PI * 3f) * (1f - t);
                _visual.localScale = Vector3.one * (_pressed ? scale * PressedScale : scale);
                _ring.rectTransform.localScale = Vector3.one * (1f + 1.3f * UIEase.OutCubic.Evaluate(t));
                var ring = DebugMenu.AccentColor;
                ring.a = 0.85f * (1f - t);
                _ring.color = ring;
                yield return null;
            }
            _visual.localScale = Vector3.one * (_pressed ? PressedScale : 1f);
            _ring.color = Color.clear;
            _pulse = null;
        }
    }
}

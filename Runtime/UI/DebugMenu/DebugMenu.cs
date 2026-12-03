using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.UI
{
    public class DebugMenu : MonoBehaviour
    {
        private const string PositionKey = "DebugMenu.ButtonPosition";
        private const float HeaderHeight = 120f;
        private const float RefreshInterval = 0.2f;

        internal static readonly Color CardColor = new(0.11f, 0.13f, 0.19f, 0.97f);
        internal static readonly Color AccentColor = new(1f, 0.8f, 0.3f, 1f);

        private readonly List<Action> _refreshers = new();
        private GameObject _panel;
        private DebugMenuButton _button;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Font _font;
        private float _refreshTime;
        private bool _frozeTime;
        private float _timeScale;
        private bool _pausedAudio;

        public static DebugMenu Instance { get; private set; }

        public bool IsOpen => _panel != null && _panel.activeSelf;
        public bool FreezeTime { get; set; } = true;
        public DebugMenuList Items { get; private set; }

        public bool ButtonVisible
        {
            get => _button != null && _button.gameObject.activeSelf;
            set
            {
                _button.gameObject.SetActive(value);
                if (!value)
                    Close();
            }
        }

        public event Action<bool> OpenChanged;

        public static DebugMenu Create(string title, Sprite icon = null, Vector2? buttonPosition = null, int sortingOrder = 32000)
        {
            if (Instance != null)
                Destroy(Instance.gameObject);
            var go = new GameObject("DebugMenu", typeof(RectTransform));
            DontDestroyOnLoad(go);
            var menu = go.AddComponent<DebugMenu>();
            menu.Build(title, icon, buttonPosition ?? new Vector2(0.1f, 0.8f), sortingOrder);
            return menu;
        }

        public void Open()
        {
            if (IsOpen)
                return;
            _panel.SetActive(true);
            _scroll.verticalNormalizedPosition = 1f;
            Freeze();
            Refresh();
            OpenChanged?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            _panel.SetActive(false);
            Unfreeze();
            OpenChanged?.Invoke(false);
        }

        public void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open();
        }

        public void Pulse(float delay = 0f)
        {
            if (ButtonVisible)
                _button.Pulse(delay);
        }

        public bool Contains(Vector2 screenPosition)
        {
            return IsOpen || ButtonVisible && RectTransformUtility.RectangleContainsScreenPoint(_button.Rect, screenPosition, null);
        }

        public void Clear()
        {
            for (var i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);
            _refreshers.Clear();
        }

        public void Refresh()
        {
            _refreshTime = 0f;
            foreach (var refresher in _refreshers)
                refresher();
        }

        internal void AddRefresher(Action refresher)
        {
            _refreshers.Add(refresher);
            if (IsOpen)
                refresher();
        }

        internal Text CreateText(Transform parent, string name, int size, TextAnchor alignment, FontStyle style = FontStyle.Normal)
        {
            var text = Rect(name, parent).gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        internal static RectTransform Rect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static RectTransform Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        internal static Image AddImage(RectTransform rect, Sprite sprite, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private void Build(string title, Sprite icon, Vector2 buttonPosition, int sortingOrder)
        {
            Instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            var buttonArea = Stretch(Rect("ButtonArea", transform));
            buttonArea.gameObject.AddComponent<UISafeArea>();
            _button = DebugMenuButton.Create(buttonArea, icon, this, PositionKey, buttonPosition);
            _button.Clicked += Toggle;
            _button.gameObject.SetActive(false);

            BuildPanel(title);
            _panel.SetActive(false);
        }

        private void BuildPanel(string title)
        {
            var panel = Stretch(Rect("Panel", transform));
            _panel = panel.gameObject;
            var dim = AddImage(panel, null, new Color(0f, 0f, 0f, 0.55f), true);
            var dimButton = panel.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.navigation = new Navigation { mode = Navigation.Mode.None };
            dimButton.targetGraphic = dim;
            dimButton.onClick.AddListener(Close);

            var safe = Stretch(Rect("SafeArea", panel));
            safe.gameObject.AddComponent<UISafeArea>();
            var card = Stretch(Rect("Card", safe), 24f, 24f, 24f, 24f);
            AddImage(card, DebugMenuSprites.Rounded, CardColor, true);

            var header = Rect("Header", card);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = Vector2.one;
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, HeaderHeight);
            var titleText = CreateText(header, "Title", 46, TextAnchor.MiddleLeft, FontStyle.Bold);
            titleText.text = title;
            titleText.color = AccentColor;
            Stretch(titleText.rectTransform, 36f, 0f, 220f, 0f);

            var closeRect = Rect("Close", header);
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-24f, 0f);
            closeRect.sizeDelta = new Vector2(180f, 84f);
            var closeImage = AddImage(closeRect, DebugMenuSprites.Rounded, new Color(0.75f, 0.25f, 0.25f), true);
            closeImage.pixelsPerUnitMultiplier = 1.6f;
            var close = closeRect.gameObject.AddComponent<Button>();
            close.targetGraphic = closeImage;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(Close);
            var closeText = CreateText(closeRect, "Label", 34, TextAnchor.MiddleCenter, FontStyle.Bold);
            closeText.text = "Close";
            Stretch(closeText.rectTransform);

            var viewport = Stretch(Rect("Viewport", card), 0f, 12f, 0f, HeaderHeight);
            AddImage(viewport, null, Color.clear, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            _content = Rect("Content", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = Vector2.one;
            _content.pivot = new Vector2(0.5f, 1f);
            _content.sizeDelta = Vector2.zero;
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 0, 40);
            layout.spacing = 14f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.scrollSensitivity = 40f;

            Items = new DebugMenuList(this, _content, false);
        }

        private void Update()
        {
            if (!IsOpen)
                return;
            _refreshTime += Time.unscaledDeltaTime;
            if (_refreshTime >= RefreshInterval)
                Refresh();
        }

        private void Freeze()
        {
            if (!FreezeTime)
                return;
            if (Time.timeScale > 0f)
            {
                _timeScale = Time.timeScale;
                Time.timeScale = 0f;
                _frozeTime = true;
            }
            if (!AudioListener.pause)
            {
                AudioListener.pause = true;
                _pausedAudio = true;
            }
        }

        private void Unfreeze()
        {
            if (_frozeTime && Time.timeScale == 0f)
                Time.timeScale = _timeScale;
            if (_pausedAudio)
                AudioListener.pause = false;
            _frozeTime = false;
            _pausedAudio = false;
        }

        private void OnDestroy()
        {
            Unfreeze();
            if (Instance == this)
                Instance = null;
        }
    }
}

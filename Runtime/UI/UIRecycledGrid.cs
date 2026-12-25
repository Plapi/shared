using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.UI
{
    [RequireComponent(typeof(RectTransform))]
    public class UIRecycledGrid : MonoBehaviour
    {
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private Vector2 _cellSize = new Vector2(100f, 100f);
        [SerializeField] private Vector2 _spacing;
        [SerializeField] private RectOffset _padding = new RectOffset();
        [SerializeField, Min(1)] private int _columns = 1;
        [Tooltip("Rows kept alive above and below the viewport.")]
        [SerializeField, Min(0)] private int _extraRows = 1;

        private readonly Dictionary<int, Component> _visible = new Dictionary<int, Component>();
        private readonly Stack<Component> _free = new Stack<Component>();
        private readonly List<int> _released = new List<int>();
        private readonly Vector3[] _corners = new Vector3[4];
        private Func<Component> _create;
        private Action<Component, int> _bind;
        private RectTransform _content;
        private bool _listening;

        public int Count { get; private set; }
        public ScrollRect Scroll => _scroll;

        private RectTransform Content => _content != null ? _content : _content = (RectTransform)transform;

        private void OnDestroy()
        {
            if (_listening && _scroll != null)
                _scroll.onValueChanged.RemoveListener(OnScrolled);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_bind == null)
                return;
            foreach (var pair in _visible)
                Place(pair.Value, pair.Key);
            UpdateVisible(false);
        }

        public void Setup<T>(int count, Func<T> create, Action<T, int> bind) where T : Component
        {
            if (!_listening)
            {
                _scroll.onValueChanged.AddListener(OnScrolled);
                _listening = true;
            }

            _create = () => create();
            _bind = (item, index) => bind((T)item, index);
            Count = Mathf.Max(0, count);
            Content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, ContentHeight());
            UpdateVisible(true);
        }

        public void Refresh()
        {
            UpdateVisible(true);
        }

        public T GetVisible<T>(int index) where T : Component
        {
            return _visible.TryGetValue(index, out var item) ? item as T : null;
        }

        public void ScrollTo(int index)
        {
            var viewport = _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;
            var scrollable = Content.rect.height - viewport.rect.height;
            if (scrollable <= 0f || index < 0 || index >= Count)
                _scroll.verticalNormalizedPosition = 1f;
            else
            {
                var center = CellTop(index) + _cellSize.y / 2f;
                var offset = Mathf.Clamp(center - viewport.rect.height / 2f, 0f, scrollable);
                _scroll.verticalNormalizedPosition = 1f - offset / scrollable;
            }

            _scroll.velocity = Vector2.zero;
            UpdateVisible(false);
        }

        private void OnScrolled(Vector2 _)
        {
            UpdateVisible(false);
        }

        private void UpdateVisible(bool rebind)
        {
            if (_bind == null)
                return;

            VisibleRange(out var first, out var last);

            _released.Clear();
            foreach (var pair in _visible)
            {
                if (pair.Key < first || pair.Key > last)
                    _released.Add(pair.Key);
            }
            foreach (var index in _released)
            {
                var item = _visible[index];
                _visible.Remove(index);
                item.gameObject.SetActive(false);
                _free.Push(item);
            }

            for (var i = first; i <= last; i++)
            {
                if (_visible.TryGetValue(i, out var item))
                {
                    if (rebind)
                    {
                        Place(item, i);
                        _bind(item, i);
                    }
                    continue;
                }

                item = _free.Count > 0 ? _free.Pop() : _create();
                _visible.Add(i, item);
                Place(item, i);
                item.gameObject.SetActive(true);
                _bind(item, i);
            }
        }

        private void VisibleRange(out int first, out int last)
        {
            first = 0;
            last = -1;
            if (Count == 0)
                return;

            var viewport = _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;
            viewport.GetWorldCorners(_corners);
            var content = Content;
            var top = content.rect.yMax - content.InverseTransformPoint(_corners[1]).y;
            var bottom = content.rect.yMax - content.InverseTransformPoint(_corners[0]).y;

            var rowStep = _cellSize.y + _spacing.y;
            var rows = (Count + _columns - 1) / _columns;
            var firstRow = Mathf.FloorToInt((top - _padding.top) / rowStep) - _extraRows;
            var lastRow = Mathf.FloorToInt((bottom - _padding.top) / rowStep) + _extraRows;
            firstRow = Mathf.Clamp(firstRow, 0, rows - 1);
            lastRow = Mathf.Clamp(lastRow, firstRow, rows - 1);

            first = firstRow * _columns;
            last = Mathf.Min(Count - 1, (lastRow + 1) * _columns - 1);
        }

        private void Place(Component item, int index)
        {
            var rect = (RectTransform)item.transform;
            var columns = Mathf.Clamp(_columns, 1, Mathf.Max(1, Count));
            var gridWidth = columns * _cellSize.x + (columns - 1) * _spacing.x;
            var left = _padding.left + (Content.rect.width - _padding.horizontal - gridWidth) / 2f;
            var x = left + index % _columns * (_cellSize.x + _spacing.x) + _cellSize.x / 2f;
            var y = CellTop(index) + _cellSize.y / 2f;

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.sizeDelta = _cellSize;
            rect.anchoredPosition = new Vector2(x - (0.5f - rect.pivot.x) * _cellSize.x, -y - (0.5f - rect.pivot.y) * _cellSize.y);
        }

        private float CellTop(int index)
        {
            return _padding.top + index / _columns * (_cellSize.y + _spacing.y);
        }

        private float ContentHeight()
        {
            var rows = (Count + _columns - 1) / _columns;
            var cells = rows > 0 ? rows * _cellSize.y + (rows - 1) * _spacing.y : 0f;
            return _padding.vertical + cells;
        }
    }
}

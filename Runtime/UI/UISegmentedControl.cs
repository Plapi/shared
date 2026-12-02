using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.UI
{
    [DisallowMultipleComponent]
    [AddComponentMenu("UI/Segmented Control")]
    public class UISegmentedControl : MonoBehaviour
    {
        [Serializable]
        public class ValueChangedEvent : UnityEvent<int>
        {
        }

        [Tooltip("One button per option, siblings of the indicator.")]
        [SerializeField] private Button[] _options;
        [Tooltip("Optional, same order as Options: tinted Selected / Normal Color.")]
        [SerializeField] private Graphic[] _labels;
        [Tooltip("Slides under the selected option.")]
        [SerializeField] private RectTransform _indicator;
        [SerializeField] private Color _selectedColor = Color.white;
        [SerializeField] private Color _normalColor = new Color(0.46f, 0.78f, 1f);
        [SerializeField, Min(0)] private int _value;
        [SerializeField, Min(0f)] private float _duration = 0.18f;
        [SerializeField] private UIEase _ease = UIEase.OutBack;
        [SerializeField] private ValueChangedEvent _onValueChanged = new ValueChangedEvent();

        private Coroutine _routine;

        public int Value
        {
            get => _value;
            set => Set(value, true);
        }

        public int Count => _options != null ? _options.Length : 0;
        public ValueChangedEvent OnValueChanged => _onValueChanged;

        public void SetValueWithoutNotify(int value)
        {
            Set(value, false);
        }

        private void Awake()
        {
            for (var i = 0; i < Count; i++)
            {
                var index = i;
                if (_options[i] != null)
                    _options[i].onClick.AddListener(() => Value = index);
            }
        }

        private void OnEnable()
        {
            Snap();
        }

        private void OnDisable()
        {
            _routine = null;
        }

        private void Set(int value, bool notify)
        {
            value = Mathf.Clamp(value, 0, Mathf.Max(0, Count - 1));
            if (value == _value)
                return;

            _value = value;
            if (!isActiveAndEnabled || _duration <= 0f)
                Snap();
            else
                Animate();

            if (notify)
                _onValueChanged.Invoke(value);
        }

        private void Snap()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            UpdateLabels();
            if (_indicator != null && TryGetTarget(out var target))
                _indicator.localPosition = target;
        }

        private void Animate()
        {
            UpdateLabels();
            if (_indicator == null || !TryGetTarget(out var target))
                return;

            if (_routine != null)
                StopCoroutine(_routine);
            _routine = StartCoroutine(Slide(_indicator.localPosition, target));
        }

        private IEnumerator Slide(Vector3 from, Vector3 to)
        {
            for (var elapsed = 0f; elapsed < _duration; elapsed += Time.unscaledDeltaTime)
            {
                _indicator.localPosition = Vector3.LerpUnclamped(from, to, _ease.Evaluate(elapsed / _duration));
                yield return null;
            }

            _indicator.localPosition = to;
            _routine = null;
        }

        private bool TryGetTarget(out Vector3 position)
        {
            position = default;
            if (_value >= Count || _options[_value] == null)
                return false;

            position = _options[_value].transform.localPosition;
            return true;
        }

        private void UpdateLabels()
        {
            if (_labels == null)
                return;

            for (var i = 0; i < _labels.Length; i++)
            {
                if (_labels[i] != null)
                    _labels[i].color = i == _value ? _selectedColor : _normalColor;
            }
        }
    }
}

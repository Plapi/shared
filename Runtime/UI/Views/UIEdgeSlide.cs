using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace com.Plapamaru.Shared.UI
{
    public class UIEdgeSlide : UITransition
    {
        [SerializeField] private RectTransform _target;
        [SerializeField] private UIEdge _edge = UIEdge.Left;
        [Tooltip("Extra distance past the screen edge when hidden.")]
        [SerializeField, Min(0f)] private float _padding = 40f;
        [SerializeField, Min(0f)] private float _delay;
        [SerializeField] private UIEase _showEase = UIEase.OutBack;
        [SerializeField] private UIEase _hideEase = UIEase.InBack;

        private readonly Vector3[] _corners = new Vector3[4];
        private CancellationTokenSource _cts;
        private float _speed = 1f;
        private bool _captured;
        private Vector2 _shownPosition;

        public UIEdge Edge
        {
            get => _edge;
            set => _edge = value;
        }

        public float Delay
        {
            get => _delay;
            set => _delay = Mathf.Max(0f, value);
        }

        public float Speed
        {
            get => _speed;
            set => _speed = Mathf.Max(0.01f, value);
        }

        private RectTransform Target
        {
            get
            {
                if (_target == null)
                    _target = (RectTransform)transform;

                return _target;
            }
        }

        public void Recapture()
        {
            Cancel();
            _captured = false;
            Capture();
        }

        public override void SetShown()
        {
            Cancel();
            Capture();
            Target.anchoredPosition = _shownPosition;
        }

        public override void SetHidden()
        {
            Cancel();
            Capture();
            Target.anchoredPosition = HiddenPosition();
        }

        public override UniTask Show(CancellationToken cancellationToken)
        {
            Capture();
            return Slide(_shownPosition, _showEase, cancellationToken);
        }

        public override UniTask Hide(CancellationToken cancellationToken)
        {
            Capture();
            return Slide(HiddenPosition(), _hideEase, cancellationToken);
        }

        private async UniTask Slide(Vector2 to, UIEase ease, CancellationToken cancellationToken)
        {
            Cancel();
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            _cts = cts;
            var target = Target;
            var from = target.anchoredPosition;
            var delay = _delay / _speed;
            var duration = Duration / _speed;
            var total = delay + duration;
            try
            {
                await UITween.Run(total, t =>
                {
                    var local = duration > 0f ? Mathf.Clamp01((t * total - delay) / duration) : 1f;
                    target.anchoredPosition = Vector2.LerpUnclamped(from, to, ease.Evaluate(local));
                }, cts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
            }
            finally
            {
                if (_cts == cts)
                {
                    _cts = null;
                    cts.Dispose();
                }
            }
        }

        private void Cancel()
        {
            var cts = _cts;
            _cts = null;
            if (cts == null)
                return;
            cts.Cancel();
            cts.Dispose();
        }

        private Vector2 HiddenPosition()
        {
            var target = Target;
            var canvas = target.GetComponentInParent<Canvas>();
            if (canvas == null || target.parent == null)
                return _shownPosition;

            var parent = target.parent;
            var shift = _shownPosition - target.anchoredPosition;
            var (min, max) = Bounds(target, parent);
            min += shift;
            max += shift;
            var (screenMin, screenMax) = Bounds((RectTransform)canvas.rootCanvas.transform, parent);

            var offset = Vector2.zero;
            if (_edge == UIEdge.Left || _edge == UIEdge.TopLeft || _edge == UIEdge.BottomLeft)
                offset.x = screenMin.x - _padding - max.x;
            else if (_edge == UIEdge.Right || _edge == UIEdge.TopRight || _edge == UIEdge.BottomRight)
                offset.x = screenMax.x + _padding - min.x;
            if (_edge == UIEdge.Top || _edge == UIEdge.TopLeft || _edge == UIEdge.TopRight)
                offset.y = screenMax.y + _padding - min.y;
            else if (_edge == UIEdge.Bottom || _edge == UIEdge.BottomLeft || _edge == UIEdge.BottomRight)
                offset.y = screenMin.y - _padding - max.y;

            return _shownPosition + offset;
        }

        private (Vector2 Min, Vector2 Max) Bounds(RectTransform rect, Transform space)
        {
            rect.GetWorldCorners(_corners);
            var a = (Vector2)space.InverseTransformPoint(_corners[0]);
            var b = (Vector2)space.InverseTransformPoint(_corners[2]);
            return (Vector2.Min(a, b), Vector2.Max(a, b));
        }

        private void Capture()
        {
            if (_captured)
                return;

            _captured = true;
            _shownPosition = Target.anchoredPosition;
        }
    }
}

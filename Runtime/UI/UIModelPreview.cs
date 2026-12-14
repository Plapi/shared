using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("UI/Model Preview")]
    public class UIModelPreview : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const int FitSides = 24;
        private const int MaxTextureSize = 2048;
        private const float FlickWindow = 0.08f;
        private const float TextureDepth = -100f;
        private const float ScreenDepth = 100f;

        [Tooltip("Layer of the preview stage. The model is moved to it and the preview camera renders only it.")]
        [SerializeField] private int _layer;
        [Tooltip("Where the stage is placed in the world, far from anything the main camera sees.")]
        [SerializeField] private Vector3 _stagePosition = new Vector3(0f, -5000f, 0f);
        [SerializeField, Range(5f, 90f)] private float _fieldOfView = 25f;
        [Tooltip("Camera angle looking down on the model.")]
        [SerializeField, Range(-89f, 89f)] private float _pitch = 18f;
        [Tooltip("Model yaw when it is shown.")]
        [SerializeField] private float _startYaw = 145f;
        [Tooltip("Empty margin around the model, as a fraction of the frame on each side. The fit covers every yaw, so the model never leaves the frame.")]
        [SerializeField, Range(0f, 0.4f)] private float _padding = 0.04f;
        [Tooltip("Moves the model in the frame, as a fraction of the frame height (positive = up).")]
        [SerializeField, Range(-0.5f, 0.5f)] private float _offsetY;
        [Tooltip("Degrees turned by dragging across the whole width of the image.")]
        [SerializeField] private float _dragDegrees = 360f;
        [Tooltip("How fast the spin left after a drag slows down.")]
        [SerializeField, Min(0f)] private float _inertiaDamping = 3f;
        [SerializeField, Min(0f)] private float _maxSpinSpeed = 1080f;
        [Tooltip("Degrees per second the model turns on its own when nobody drags it (0 = off).")]
        [SerializeField] private float _idleSpeed = 12f;
        [Tooltip("Seconds after a drag before the idle spin comes back.")]
        [SerializeField, Min(0f)] private float _idleDelay = 2f;
        [SerializeField, Min(0f)] private float _idleBlend = 1f;
        [SerializeField, Range(0.25f, 2f)] private float _resolutionScale = 1f;
        [SerializeField] private int _antiAliasing = 4;
        [Tooltip("Soft blob drawn flat under the model so it sits on the ground (empty = none).")]
        [SerializeField] private Sprite _shadowSprite;
        [SerializeField] private Color _shadowColor = new Color(0f, 0f, 0f, 0.55f);
        [Tooltip("Shadow size relative to the model footprint (x = width, y = length).")]
        [SerializeField] private Vector2 _shadowScale = new Vector2(1.4f, 1.25f);

        private RawImage _image;
        private Transform _stage;
        private Transform _pivot;
        private Camera _camera;
        private RenderTexture _texture;
        private GameObject _model;
        private Transform _surroundings;
        private float _surroundingsRadius;
        private int _surroundingsLayers;
        private float _surroundingsDistance = 1f;
        private float? _surroundingsPitch;
        private float? _surroundingsOffsetY;
        private float _surroundingsOffsetX;
        private Vector3 _surroundingsOffset;
        private bool _surroundingsTurn = true;
        private SpriteRenderer _shadow;
        private Canvas _canvas;
        private Vector2? _frameSize;
        private float _yaw;
        private float _velocity;
        private float _idle;
        private float _sinceDrag = float.MaxValue;
        private float _lastDragTime;
        private bool _dragging;

        public GameObject Model => _model;
        public Transform Surroundings => _surroundings;
        public Camera Camera => _camera;
        public bool RendersToScreen => Image == null;

        private RawImage Image => _image != null ? _image : _image = GetComponent<RawImage>();

        public float FieldOfView
        {
            get => _fieldOfView;
            set
            {
                _fieldOfView = value;
                if (_model != null)
                    Frame();
            }
        }

        public Vector2? FrameSize
        {
            get => _frameSize;
            set
            {
                if (_frameSize == value)
                    return;
                _frameSize = value;
                if (_model != null)
                    Frame();
            }
        }

        public float StartYaw
        {
            get => _startYaw;
            set => _startYaw = value;
        }

        public float Yaw
        {
            get => _yaw;
            set
            {
                _yaw = value;
                ApplyYaw();
            }
        }

        private void OnEnable()
        {
            _canvas = GetComponentInParent<Canvas>();
            if (_camera != null)
                _camera.enabled = _model != null;
            UpdateTexture();
        }

        private void OnDisable()
        {
            if (_camera != null)
                _camera.enabled = false;
            ReleaseTexture();
        }

        private void OnDestroy()
        {
            ReleaseTexture();
            if (_stage != null)
                Destroy(_stage.gameObject);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled)
                UpdateTexture();
        }

        private void Update()
        {
            if (_model == null || _dragging)
                return;
            float delta = Time.unscaledDeltaTime;
            _sinceDrag += delta;
            _velocity *= Mathf.Exp(-_inertiaDamping * delta);
            float idleTarget = _sinceDrag >= _idleDelay ? 1f : 0f;
            _idle = _idleBlend > 0f ? Mathf.MoveTowards(_idle, idleTarget, delta / _idleBlend) : idleTarget;
            _yaw += (_velocity + _idleSpeed * _idle) * delta;
            ApplyYaw();
        }

        public void Show(GameObject model, bool resetYaw = true)
        {
            Clear();
            if (model == null)
                return;
            EnsureStage();
            _model = model;
            foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = _layer;
            model.transform.SetParent(_pivot, false);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            if (resetYaw)
            {
                _yaw = _startYaw;
                _velocity = 0f;
                _idle = 0f;
                _sinceDrag = 0f;
            }
            Frame();
            ApplyYaw();
            _camera.enabled = isActiveAndEnabled;
            UpdateTexture();
        }

        public void SetSurroundings(Transform surroundings, float radius, int layers, float distanceScale = 1f, float? pitch = null, float? offsetY = null, bool turnWithModel = true, float offsetX = 0f)
        {
            _surroundingsOffsetX = surroundings != null ? offsetX : 0f;
            _surroundingsTurn = turnWithModel;
            _surroundingsOffsetY = surroundings != null ? offsetY : null;
            _surroundingsDistance = surroundings != null ? Mathf.Max(0.1f, distanceScale) : 1f;
            _surroundingsPitch = surroundings != null ? pitch : null;
            _surroundings = surroundings;
            _surroundingsRadius = surroundings != null ? Mathf.Max(0f, radius) : 0f;
            _surroundingsLayers = surroundings != null ? layers : 0;
            if (surroundings == null)
            {
                if (_model != null)
                    Frame();
                else if (_camera != null)
                    _camera.cullingMask = 1 << _layer;
                return;
            }
            EnsureStage();
            if (_model != null)
                Frame();
            ApplyYaw();
        }

        public void Clear()
        {
            if (_model != null)
                Destroy(_model);
            _model = null;
            if (_camera != null)
                _camera.enabled = false;
            if (Image != null)
                Image.enabled = false;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_model == null)
                return;
            _dragging = true;
            _velocity = 0f;
            _idle = 0f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging)
                return;
            float width = ((RectTransform)transform).rect.width * (_canvas != null ? _canvas.scaleFactor : 1f);
            if (width <= 0f)
                return;
            float degrees = -eventData.delta.x / width * _dragDegrees;
            _yaw += degrees;
            ApplyYaw();
            float delta = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            _velocity = Mathf.Clamp(Mathf.Lerp(_velocity, degrees / delta, 0.5f), -_maxSpinSpeed, _maxSpinSpeed);
            _lastDragTime = Time.unscaledTime;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging)
                return;
            _dragging = false;
            _sinceDrag = 0f;
            if (Time.unscaledTime - _lastDragTime > FlickWindow)
                _velocity = 0f;
        }

        private void EnsureStage()
        {
            if (_stage != null)
                return;
            _stage = new GameObject($"{name} Stage").transform;
            _stage.position = _stagePosition;
            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(_stage, false);
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(_stage, false);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.cullingMask = 1 << _layer;
            _camera.fieldOfView = _fieldOfView;
            _camera.allowHDR = false;
            _camera.useOcclusionCulling = false;
            _camera.depth = RendersToScreen ? ScreenDepth : TextureDepth;
        }

        private void Frame()
        {
            var points = new List<Vector3>();
            Matrix4x4 toModel = _model.transform.worldToLocalMatrix;
            foreach (MeshFilter filter in _model.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                    continue;
                Bounds bounds = filter.sharedMesh.bounds;
                Matrix4x4 matrix = toModel * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1);
                    points.Add(matrix.MultiplyPoint3x4(bounds.min + Vector3.Scale(bounds.size, corner)));
                }
            }
            if (points.Count == 0)
                return;

            Vector3 min = points[0], max = points[0];
            foreach (Vector3 point in points)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            Vector3 center = (min + max) * 0.5f;
            PlaceShadow(min, max);
            float radius = 0f;
            foreach (Vector3 point in points)
                radius = Mathf.Max(radius, new Vector2(point.x - center.x, point.z - center.z).magnitude);
            float halfHeight = (max.y - min.y) * 0.5f;
            if (_frameSize.HasValue)
            {
                radius = _frameSize.Value.x;
                halfHeight = _frameSize.Value.y * 0.5f;
            }
            _model.transform.localPosition = new Vector3(-center.x, -min.y - halfHeight, -center.z);

            Quaternion rotation = Quaternion.Euler(_surroundingsPitch ?? _pitch, 0f, 0f);
            Quaternion inverse = Quaternion.Inverse(rotation);
            Vector2 size = ((RectTransform)transform).rect.size;
            float aspect = size.y > 0f ? size.x / size.y : 1f;
            float tanFullV = Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frame = 1f - 2f * _padding;
            float tanV = tanFullV * frame;
            float tanH = tanFullV * aspect * frame;
            float maxH = float.MinValue, minH = float.MaxValue, maxV = float.MinValue, minV = float.MaxValue, minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < FitSides; i++)
            {
                float angle = i * Mathf.PI * 2f / FitSides;
                var ring = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                foreach (float y in new[] { -halfHeight, halfHeight })
                {
                    Vector3 local = inverse * new Vector3(ring.x, y, ring.z);
                    minZ = Mathf.Min(minZ, local.z);
                    maxZ = Mathf.Max(maxZ, local.z);
                    maxH = Mathf.Max(maxH, local.x - tanH * local.z);
                    minH = Mathf.Min(minH, local.x + tanH * local.z);
                    maxV = Mathf.Max(maxV, local.y - tanV * local.z);
                    minV = Mathf.Min(minV, local.y + tanV * local.z);
                }
            }
            float distance = Mathf.Max((maxH - minH) / (2f * tanH), (maxV - minV) / (2f * tanV));
            float depth = (minZ + maxZ) * 0.5f + distance;
            distance *= _surroundingsDistance;
            float frameHeight = 2f * depth * _surroundingsDistance * tanFullV;
            var position = new Vector3((maxH + minH) * 0.5f - _surroundingsOffsetX * frameHeight * aspect, (maxV + minV) * 0.5f - (_surroundingsOffsetY ?? _offsetY) * frameHeight, -distance);
            _camera.transform.SetLocalPositionAndRotation(rotation * position, rotation);
            _camera.fieldOfView = _fieldOfView;
            _camera.nearClipPlane = _surroundings != null ? 0.3f : Mathf.Max(0.01f, distance - radius * 2f - halfHeight * 2f);
            _camera.farClipPlane = distance + Mathf.Max(radius, _surroundingsRadius) * 2f + halfHeight * 2f;
            _camera.cullingMask = (1 << _layer) | _surroundingsLayers;
            _surroundingsOffset = new Vector3(0f, -halfHeight, 0f);
        }

        private void PlaceShadow(Vector3 min, Vector3 max)
        {
            if (_shadowSprite == null)
                return;
            if (_shadow == null || _shadow.transform.parent != _model.transform)
            {
                var shadowObject = new GameObject("Shadow");
                shadowObject.layer = _layer;
                shadowObject.transform.SetParent(_model.transform, false);
                _shadow = shadowObject.AddComponent<SpriteRenderer>();
            }
            _shadow.sprite = _shadowSprite;
            _shadow.color = _shadowColor;
            Vector3 size = _shadowSprite.bounds.size;
            Transform shadowTransform = _shadow.transform;
            shadowTransform.localPosition = new Vector3((min.x + max.x) * 0.5f, min.y + 0.01f, (min.z + max.z) * 0.5f);
            shadowTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowTransform.localScale = new Vector3(
                size.x > 0f ? (max.x - min.x) * _shadowScale.x / size.x : 1f,
                size.y > 0f ? (max.z - min.z) * _shadowScale.y / size.y : 1f,
                1f);
        }

        private void ApplyYaw()
        {
            _yaw = Mathf.Repeat(_yaw, 360f);
            if (_pivot == null)
                return;
            _pivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_surroundings != null)
                _surroundings.SetPositionAndRotation(_pivot.TransformPoint(_surroundingsOffset), _surroundingsTurn ? _pivot.rotation : _stage.rotation);
        }

        private void UpdateTexture()
        {
            if (RendersToScreen)
            {
                if (_model != null && _camera != null)
                    Frame();
                return;
            }
            if (_model == null || _camera == null)
            {
                _image.enabled = false;
                return;
            }
            Vector2 size = ((RectTransform)transform).rect.size * ((_canvas != null ? _canvas.scaleFactor : 1f) * _resolutionScale);
            int width = Mathf.Clamp(Mathf.RoundToInt(size.x), 16, MaxTextureSize);
            int height = Mathf.Clamp(Mathf.RoundToInt(size.y), 16, MaxTextureSize);
            if (_texture == null || _texture.width != width || _texture.height != height)
            {
                ReleaseTexture();
                _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"{name} Preview",
                    antiAliasing = Mathf.Max(1, _antiAliasing)
                };
                _texture.Create();
                Frame();
            }
            _camera.targetTexture = _texture;
            _image.texture = _texture;
            _image.enabled = true;
        }

        private void ReleaseTexture()
        {
            if (_camera != null)
                _camera.targetTexture = null;
            if (_image != null)
                _image.texture = null;
            if (_texture == null)
                return;
            _texture.Release();
            Destroy(_texture);
            _texture = null;
        }
    }
}

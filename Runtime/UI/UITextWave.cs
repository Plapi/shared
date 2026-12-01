#if SHARED_TMP
using TMPro;
using UnityEngine;

namespace com.Plapamaru.Shared.UI
{
    [RequireComponent(typeof(TMP_Text))]
    public class UITextWave : MonoBehaviour
    {
        [SerializeField] private float _height = 20f;
        [SerializeField] private float _scale = 0.15f;
        [SerializeField, Min(0.01f)] private float _hopDuration = 0.3f;
        [SerializeField, Min(0f)] private float _charDelay = 0.04f;
        [SerializeField, Min(0f)] private float _interval = 1.5f;

        private TMP_Text _text;
        private float _startTime;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            _startTime = Time.unscaledTime;
        }

        private void OnDisable()
        {
            if (_text != null)
                _text.ForceMeshUpdate();
        }

        private void LateUpdate()
        {
            _text.ForceMeshUpdate();
            var info = _text.textInfo;
            var count = info.characterCount;
            if (count == 0)
                return;

            var period = count * _charDelay + _hopDuration + _interval;
            var time = (Time.unscaledTime - _startTime) % period;
            for (var i = 0; i < count; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible)
                    continue;

                var t = (time - i * _charDelay) / _hopDuration;
                if (t <= 0f || t >= 1f)
                    continue;

                var hop = Mathf.Sin(t * Mathf.PI);
                var vertices = info.meshInfo[character.materialReferenceIndex].vertices;
                var first = character.vertexIndex;
                var center = (vertices[first] + vertices[first + 2]) * 0.5f;
                var scale = 1f + hop * _scale;
                var offset = new Vector3(0f, hop * _height, 0f);
                for (var v = first; v < first + 4; v++)
                    vertices[v] = center + (vertices[v] - center) * scale + offset;
            }

            _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
    }
}
#endif

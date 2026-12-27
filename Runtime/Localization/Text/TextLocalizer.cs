using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace com.Plapamaru.Shared.Localization
{
    public static class TextLocalizer
    {
        private class Translator : ITextPreprocessor
        {
            public string PreprocessText(string text) => Localization.Translate(text);
        }

        private class Keeper : ITextPreprocessor
        {
            public string PreprocessText(string text) => text;
        }

        private static readonly ITextPreprocessor Translated = new Translator();
        private static readonly ITextPreprocessor Kept = new Keeper();

        private static bool _enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            _enabled = false;
        }

        public static void Enable()
        {
            if (_enabled)
                return;
            _enabled = true;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            Localization.Changed += Refresh;
        }

        public static void Attach(GameObject root)
        {
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                Attach(label);
        }

        public static void SetName(this TMP_Text label, string name)
        {
            Use(label, Kept);
            label.text = name;
        }

        public static void SetWords(this TMP_Text label, string words)
        {
            Use(label, Translated);
            label.text = words;
        }

        public static string Shown(this TMP_Text label)
        {
            return label.textPreprocessor == null ? label.text : label.textPreprocessor.PreprocessText(label.text);
        }

        public static void Refresh()
        {
            foreach (var label in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                if (label.textPreprocessor == Translated)
                    label.havePropertiesChanged = true;
            }
        }

        private static void Use(TMP_Text label, ITextPreprocessor preprocessor)
        {
            if (label.textPreprocessor == preprocessor)
                return;
            label.textPreprocessor = preprocessor;
            label.havePropertiesChanged = true;
        }

        private static void Attach(TMP_Text label)
        {
            if (label.textPreprocessor != null)
                return;
            var input = label.GetComponentInParent<TMP_InputField>(true);
            label.textPreprocessor = input != null && input.textComponent == label ? Kept : Translated;
        }

        private static void OnTextChanged(Object changed)
        {
            if (changed is not TMP_Text { textPreprocessor: null } label)
                return;
            Attach(label);
            if (label.Shown() == label.text)
                return;
            label.ForceMeshUpdate();
            LayoutRebuilder.MarkLayoutForRebuild(label.rectTransform);
        }
    }
}

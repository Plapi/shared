using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace com.Plapamaru.Shared.Localization
{
    public class TextTable
    {
        private const string Currencies = "$€£¥₱₹₩₽₺₫฿";
        private const int MaxDepth = 4;

        private readonly CultureInfo _culture;
        private readonly string _thousands;
        private readonly string _decimal;
        private readonly Dictionary<string, string> _texts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _anyCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<char, List<TextTemplate>> _templates = new Dictionary<char, List<TextTemplate>>();

        public TextTable(IEnumerable<KeyValuePair<string, string>> texts, CultureInfo culture, string thousands = ",", string decimalPoint = ".")
        {
            _culture = culture;
            _thousands = thousands;
            _decimal = decimalPoint;
            foreach (var (original, translation) in texts)
            {
                if (TextTemplate.IsTemplate(original))
                {
                    var template = new TextTemplate(original, translation);
                    if (!_templates.TryGetValue(template.FirstChar, out var list))
                        _templates[template.FirstChar] = list = new List<TextTemplate>();
                    list.Add(template);
                }
                else
                {
                    _texts[original] = translation;
                    _anyCase.TryAdd(original, translation);
                }
            }
            foreach (var list in _templates.Values)
                list.Sort((a, b) => b.Weight.CompareTo(a.Weight));
        }

        public bool TryTranslate(string text, out string translated)
        {
            return TryTranslate(text, 0, out translated);
        }

        private bool TryTranslate(string text, int depth, out string translated)
        {
            if (_texts.TryGetValue(text, out translated))
                return true;
            if (!HasLetters(text))
            {
                translated = FormatNumbers(text);
                return true;
            }
            if (depth < MaxDepth && (TryTemplates(text, text[0], depth, out translated) || TryTemplates(text, TextTemplate.AnyChar, depth, out translated)))
                return true;
            if (IsUpper(text) && text.IndexOf('<') < 0 && _anyCase.TryGetValue(text, out var other))
            {
                translated = other.ToUpper(_culture);
                return true;
            }
            translated = FormatNumbers(text);
            return false;
        }

        private bool TryTemplates(string text, char first, int depth, out string translated)
        {
            translated = null;
            if (!_templates.TryGetValue(first, out var list))
                return false;
            foreach (var template in list)
            {
                if (!template.TryMatch(text, out var values))
                    continue;
                for (var i = 0; i < values.Length; i++)
                {
                    if (values[i] == null || template.IsName(i))
                        continue;
                    TryTranslate(values[i], depth + 1, out values[i]);
                }
                translated = template.Fill(values);
                return true;
            }
            return false;
        }

        private static bool HasLetters(string text)
        {
            var tag = false;
            foreach (var c in text)
            {
                if (c == '<')
                    tag = true;
                else if (c == '>')
                    tag = false;
                else if (!tag && char.IsLetter(c))
                    return true;
            }
            return false;
        }

        private static bool IsUpper(string text)
        {
            foreach (var c in text)
            {
                if (char.IsLower(c))
                    return false;
            }
            return true;
        }

        private string FormatNumbers(string text)
        {
            if (_thousands == "," && _decimal == "." || text.IndexOfAny(Separators) < 0 || text.IndexOfAny(CurrencyChars) >= 0)
                return text;
            StringBuilder builder = null;
            var tag = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '<')
                    tag = true;
                else if (c == '>')
                    tag = false;
                string changed = null;
                if (!tag && i > 0 && IsDigit(text, i - 1) && IsDigit(text, i + 1))
                {
                    if (c == ',' && IsDigit(text, i + 2) && IsDigit(text, i + 3) && !IsDigit(text, i + 4))
                        changed = _thousands;
                    else if (c == '.' && !IsPartOfVersion(text, i))
                        changed = _decimal;
                }
                if (changed != null)
                {
                    builder ??= new StringBuilder(text, 0, i, text.Length + 4);
                    builder.Append(changed);
                }
                else
                {
                    builder?.Append(c);
                }
            }
            return builder?.ToString() ?? text;
        }

        private static readonly char[] Separators = { ',', '.' };
        private static readonly char[] CurrencyChars = Currencies.ToCharArray();

        private static bool IsDigit(string text, int index)
        {
            return index >= 0 && index < text.Length && text[index] >= '0' && text[index] <= '9';
        }

        private static bool IsPartOfVersion(string text, int dot)
        {
            var left = dot - 1;
            while (IsDigit(text, left))
                left--;
            var right = dot + 1;
            while (IsDigit(text, right))
                right++;
            return left > 0 && text[left] == '.' && IsDigit(text, left - 1)
                || right < text.Length && text[right] == '.' && IsDigit(text, right + 1);
        }
    }
}

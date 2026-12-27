using System;
using System.Collections.Generic;
using System.Text;

namespace com.Plapamaru.Shared.Localization
{
    public class TextTemplate
    {
        public const char AnyChar = '\0';

        private enum Kind
        {
            Text,
            Number,
            Name
        }

        private readonly struct Slot
        {
            public readonly int Index;
            public readonly Kind Kind;

            public Slot(int index, Kind kind)
            {
                Index = index;
                Kind = kind;
            }
        }

        private readonly string[] _literals;
        private readonly Slot[] _slots;
        private readonly string[] _fillLiterals;
        private readonly Slot[] _fillSlots;
        private readonly bool[] _names;

        public char FirstChar => _literals[0].Length > 0 ? _literals[0][0] : AnyChar;
        public int Weight { get; }

        public TextTemplate(string original, string translation)
        {
            Parse(original, out _literals, out _slots);
            Parse(translation, out _fillLiterals, out _fillSlots);
            var count = 0;
            foreach (var slot in _slots)
                count = Math.Max(count, slot.Index + 1);
            _names = new bool[count];
            foreach (var slot in _slots)
            {
                _names[slot.Index] = slot.Kind == Kind.Name;
                Weight += slot.Kind == Kind.Number ? 1 : 0;
            }
            foreach (var slot in _fillSlots)
            {
                if (slot.Index >= count)
                    throw new FormatException($"\"{translation}\" uses {{{slot.Index}}}, which \"{original}\" doesn't have");
            }
            foreach (var literal in _literals)
                Weight += literal.Length * 2;
        }

        public static bool IsTemplate(string text)
        {
            return NextSlot(text, 0, out _, out _, out _);
        }

        public bool IsName(int index)
        {
            return _names[index];
        }

        public bool TryMatch(string text, out string[] values)
        {
            values = null;
            var last = _literals[_literals.Length - 1];
            if (!text.StartsWith(_literals[0], StringComparison.Ordinal) || !text.EndsWith(last, StringComparison.Ordinal))
                return false;
            var end = text.Length - last.Length;
            var at = _literals[0].Length;
            if (at >= end)
                return false;
            var found = new string[_names.Length];
            for (var i = 0; i < _slots.Length; i++)
            {
                var stop = end;
                if (i < _slots.Length - 1)
                {
                    stop = at + 1 <= end ? text.IndexOf(_literals[i + 1], at + 1, end - at - 1, StringComparison.Ordinal) : -1;
                    if (stop < 0)
                        return false;
                }
                if (stop <= at)
                    return false;
                var value = text.Substring(at, stop - at);
                var slot = _slots[i];
                if (slot.Kind == Kind.Number && !IsNumber(value) || found[slot.Index] != null && found[slot.Index] != value)
                    return false;
                found[slot.Index] = value;
                at = stop + _literals[i + 1].Length;
            }
            values = found;
            return true;
        }

        public string Fill(IReadOnlyList<string> values)
        {
            var builder = new StringBuilder(_fillLiterals[0]);
            for (var i = 0; i < _fillSlots.Length; i++)
                builder.Append(values[_fillSlots[i].Index]).Append(_fillLiterals[i + 1]);
            return builder.ToString();
        }

        private static bool IsNumber(string value)
        {
            var digits = false;
            foreach (var c in value)
            {
                if (c >= '0' && c <= '9')
                    digits = true;
                else if (c != '.' && c != ',' && c != ':' && c != '+' && c != '-')
                    return false;
            }
            return digits;
        }

        private static void Parse(string text, out string[] literals, out Slot[] slots)
        {
            var parts = new List<string>();
            var found = new List<Slot>();
            var from = 0;
            while (NextSlot(text, from, out var start, out var end, out var slot))
            {
                parts.Add(text.Substring(from, start - from));
                found.Add(slot);
                from = end;
            }
            parts.Add(text.Substring(from));
            literals = parts.ToArray();
            slots = found.ToArray();
        }

        private static bool NextSlot(string text, int from, out int start, out int end, out Slot slot)
        {
            end = 0;
            slot = default;
            for (start = text.IndexOf('{', from); start >= 0; start = text.IndexOf('{', start + 1))
            {
                var close = text.IndexOf('}', start);
                if (close < 0)
                    return false;
                var inside = text.Substring(start + 1, close - start - 1);
                var colon = inside.IndexOf(':');
                if (!int.TryParse(colon < 0 ? inside : inside.Substring(0, colon), out var index))
                    continue;
                var kind = colon < 0 ? "" : inside.Substring(colon + 1);
                slot = new Slot(index, kind == "#" ? Kind.Number : kind == "name" ? Kind.Name : Kind.Text);
                end = close + 1;
                return true;
            }
            return false;
        }
    }
}

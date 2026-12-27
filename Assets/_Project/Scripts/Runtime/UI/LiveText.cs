using System.Text;
using UnityEngine.UIElements;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// A label that is rewritten only when its key changes. All labels share one StringBuilder, so a frame in which
    /// nothing changed allocates nothing. Usage: if (t.Changed(key)) { t.Begin().Append(...); t.End(); }
    /// </summary>
    public sealed class LiveText
    {
        private static readonly StringBuilder Shared = new StringBuilder(512);
        private readonly TextElement _element;
        private long _key = long.MinValue;

        public LiveText(TextElement element) { _element = element; }

        public bool Changed(long key)
        {
            if (key == _key) return false;
            _key = key;
            return true;
        }

        public StringBuilder Begin() => Shared.Clear();
        public void End() => _element.text = Shared.ToString();

        public void Set(string text) => _element.text = text;
    }

    /// <summary>Number strings made once and reused, for values that change every frame (speed, distance, patience).</summary>
    public static class NumberText
    {
        private static readonly string[] Plain = new string[10000];
        private static readonly string[] Percents = new string[101];

        public static string Get(int value)
        {
            if (value < 0 || value >= Plain.Length) return value.ToString();
            return Plain[value] ?? (Plain[value] = value.ToString());
        }

        public static string Percent(float value01)
        {
            int p = value01 <= 0f ? 0 : value01 >= 1f ? 100 : (int)(value01 * 100f + 0.5f);
            return Percents[p] ?? (Percents[p] = "%" + p);
        }

        /// <summary>Fills the table before play, so the first journey does not allocate either.</summary>
        public static void Warm(int count)
        {
            for (int i = 0; i < count; i++) Get(i);
            for (int i = 0; i <= 100; i++) Percent(i / 100f);
        }
    }
}

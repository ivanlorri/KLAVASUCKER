using System;
using System.Collections.Generic;
using System.Text;

namespace Klava
{
    class Stroke
    {
        public int Vk; public bool Shift; public bool Caps;
        public Stroke(int vk, bool shift, bool caps) { Vk = vk; Shift = shift; Caps = caps; }
    }

    class Word
    {
        public List<Stroke> Keys = new List<Stroke>();
        public int Lang;       // layout the word is currently shown in
        public bool Auto;      // was converted automatically
        public bool Locked;    // user decided manually, don't touch
    }

    // Standard US QWERTY and Russian ЙЦУКЕН layouts.
    static class Lay
    {
        public const int EN = 0, RU = 1;

        class E { public char EnN, EnS, RuN, RuS; public bool EnL, RuL; }
        static E[] map = new E[256];
        static Dictionary<char, int[]>[] rev = { new Dictionary<char, int[]>(), new Dictionary<char, int[]>() };

        static Lay()
        {
            string ru = "фисвуапршолдьтщзйкыегмцчня";
            for (int i = 0; i < 26; i++)
            {
                char l = (char)('a' + i); char r = ru[i];
                Add(0x41 + i, l, char.ToUpper(l), r, char.ToUpper(r), true, true);
            }
            string ens = ")!@#$%^&*(", rus = ")!\"№;%:?*(";
            for (int i = 0; i < 10; i++) Add(0x30 + i, (char)('0' + i), ens[i], (char)('0' + i), rus[i], false, false);
            Add(0xC0, '`', '~', 'ё', 'Ё', false, true);
            Add(0xBD, '-', '_', '-', '_', false, false);
            Add(0xBB, '=', '+', '=', '+', false, false);
            Add(0xDB, '[', '{', 'х', 'Х', false, true);
            Add(0xDD, ']', '}', 'ъ', 'Ъ', false, true);
            Add(0xBA, ';', ':', 'ж', 'Ж', false, true);
            Add(0xDE, '\'', '"', 'э', 'Э', false, true);
            Add(0xBC, ',', '<', 'б', 'Б', false, true);
            Add(0xBE, '.', '>', 'ю', 'Ю', false, true);
            Add(0xBF, '/', '?', '.', ',', false, false);
            Add(0xDC, '\\', '|', '\\', '/', false, false);
            Add(0xE2, '\\', '|', '\\', '/', false, false);
        }

        static void Add(int vk, char enN, char enS, char ruN, char ruS, bool enL, bool ruL)
        {
            E e = new E(); e.EnN = enN; e.EnS = enS; e.RuN = ruN; e.RuS = ruS; e.EnL = enL; e.RuL = ruL;
            map[vk] = e;
            if (vk == 0xE2) return;
            if (!rev[EN].ContainsKey(enN)) rev[EN][enN] = new[] { vk, 0 };
            if (!rev[EN].ContainsKey(enS)) rev[EN][enS] = new[] { vk, 1 };
            if (!rev[RU].ContainsKey(ruN)) rev[RU][ruN] = new[] { vk, 0 };
            if (!rev[RU].ContainsKey(ruS)) rev[RU][ruS] = new[] { vk, 1 };
        }

        public static bool Has(int vk) { return vk >= 0 && vk < 256 && map[vk] != null; }

        public static bool IsLetter(int vk, int lang)
        {
            if (!Has(vk)) return false;
            return lang == EN ? map[vk].EnL : map[vk].RuL;
        }

        public static char Ch(int vk, bool shift, bool caps, int lang)
        {
            E e = map[vk];
            bool letter = lang == EN ? e.EnL : e.RuL;
            bool up = letter ? (shift ^ caps) : shift;
            if (lang == EN) return up ? e.EnS : e.EnN;
            return up ? e.RuS : e.RuN;
        }

        public static char Ch(Stroke s, int lang) { return Ch(s.Vk, s.Shift, s.Caps, lang); }

        public static string Text(List<Stroke> keys, int lang)
        {
            StringBuilder sb = new StringBuilder(keys.Count);
            foreach (Stroke s in keys) sb.Append(Ch(s, lang));
            return sb.ToString();
        }

        // For tests: which key + shift produces this char in a layout
        public static int[] KeyFor(char c, int lang)
        {
            int[] r;
            return rev[lang].TryGetValue(c, out r) ? r : null;
        }

        public static bool IsLetterChar(char c, int lang)
        {
            if (lang == EN) return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
            return (c >= 'а' && c <= 'я') || (c >= 'А' && c <= 'Я') || c == 'ё' || c == 'Ё';
        }

        public static int Dominant(string s)
        {
            int en = 0, ru = 0;
            foreach (char c in s) { if (IsLetterChar(c, EN)) en++; else if (IsLetterChar(c, RU)) ru++; }
            return ru > en ? RU : EN;
        }

        public static string ConvertText(string s, int from, int to)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                int[] k;
                if (rev[from].TryGetValue(c, out k)) sb.Append(Ch(k[0], k[1] == 1, false, to));
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}

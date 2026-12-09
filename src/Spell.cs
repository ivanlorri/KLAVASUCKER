using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Klava
{
    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellCheckerFactory
    {
        IEnumString SupportedLanguages { get; }
        [return: MarshalAs(UnmanagedType.Bool)] bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string tag);
        ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string tag);
    }

    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellChecker
    {
        string LanguageTag { [return: MarshalAs(UnmanagedType.LPWStr)] get; }
        IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);
    }

    [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumSpellingError
    {
        [PreserveSig] int Next(out IntPtr err);
    }

    class Spell
    {
        ISpellChecker[] chk = new ISpellChecker[2];
        Dictionary<string, bool>[] cache = { new Dictionary<string, bool>(), new Dictionary<string, bool>() };
        public SortedSet<string> User;   // "Мои слова" — always count as real words
        public bool HasEn { get { return chk[Lay.EN] != null; } }
        public bool HasRu { get { return chk[Lay.RU] != null; } }

        static readonly HashSet<string>[] common = {
            new HashSet<string>(("the be to of and a in that have i it for not on with he as you do at this but his by from they we say her she or an will my one all would there their what so up out if about who get which go me when make can like time no just him know take people into year your good some could them see other than then now look only come its over think also back after use two how our work first well way even new want because any these give day most us is are was were been has had did does am yes hi hello thanks please ok okay why where here very more much right sorry help need file test code git").Split(' ')),
            new HashSet<string>(("и в не на я что он с то а как это по но она к у ты из мы за вы так же от все всё бы было его о вот да для уже только мне ещё еще нет или ну если меня когда даже до вас нас их ее её был была были будет может надо очень тут там где кто чем себя ни тебя сейчас потом здесь всего этот эта эти того тоже чтобы просто хорошо привет спасибо пожалуйста можно нужно сегодня завтра вчера давай буду есть сделать сделал знаю думаю хочу могу почему зачем который которая которые время день раз год люди человек работа дело слово вообще конечно короче брат типа норм ладно окей понял понятно сказал говорю иди пойду пошли будем много мало больше меньше потому после через над под при про без между перед со об во ко какой какая какие такой такая такие свой своя свои мой моя мои твой твоя наш ваш один два три новый делать сказать знать видеть идти дать взять смотреть писать работать ничего никто всегда никогда опять снова теперь сразу вместе ага угу кстати блин щас пока").Split(' '))
        };
        static readonly HashSet<string>[] single = {
            new HashSet<string>(new[] { "a", "i" }),
            new HashSet<string>(new[] { "а", "в", "и", "к", "о", "с", "у", "я" })
        };

        public Spell()
        {
            try
            {
                var f = (ISpellCheckerFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC")));
                if (f.IsSupported("en-US")) chk[Lay.EN] = f.CreateSpellChecker("en-US");
                if (f.IsSupported("ru-RU")) chk[Lay.RU] = f.CreateSpellChecker("ru-RU");
                Known("привет", Lay.RU); Known("hello", Lay.EN); // warm up
            }
            catch { }
        }

        public static string Norm(string s, int lang)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && !Lay.IsLetterChar(s[a], lang)) a++;
            while (b >= a && !Lay.IsLetterChar(s[b], lang)) b--;
            return a > b ? "" : s.Substring(a, b - a + 1).ToLowerInvariant();
        }

        static bool CleanWord(string n, int lang)
        {
            foreach (char c in n) if (!Lay.IsLetterChar(c, lang) && c != '-' && !(lang == Lay.EN && c == '\'')) return false;
            return true;
        }

        public bool Common(string norm, int lang) { return common[lang].Contains(norm); }

        public bool Known(string s, int lang)
        {
            string n = Norm(s, lang);
            if (n.Length == 0 || !CleanWord(n, lang)) return false;
            if (User != null && User.Contains(n)) return true;
            if (n.Length == 1) return single[lang].Contains(n);
            if (common[lang].Contains(n)) return true;
            bool r;
            if (cache[lang].TryGetValue(n, out r)) return r;
            r = false;
            if (chk[lang] != null)
            {
                try { r = Ok(chk[lang], n) || Ok(chk[lang], char.ToUpperInvariant(n[0]) + n.Substring(1)); }
                catch { r = false; }
            }
            if (cache[lang].Count > 20000) cache[lang].Clear();
            cache[lang][n] = r;
            return r;
        }

        static bool Ok(ISpellChecker c, string w)
        {
            IEnumSpellingError e = c.Check(w);
            IntPtr err;
            int hr = e.Next(out err);
            if (err != IntPtr.Zero) Marshal.Release(err);
            Marshal.ReleaseComObject(e);
            return hr == 1; // S_FALSE: no errors
        }

        // Does the string look like a possible word of this language (for words missing in dictionaries)
        public static bool Plausible(string s, int lang)
        {
            string n = Norm(s, lang);
            if (n.Length == 0 || !CleanWord(n, lang)) return false;
            if (n.Length == 1) return single[lang].Contains(n);
            string vowels = lang == Lay.EN ? "aeiouy" : "аеёиоуыэюя";
            if (n.IndexOfAny(vowels.ToCharArray()) < 0) return false;
            int run = 0;
            foreach (char c in n)
            {
                if (vowels.IndexOf(c) >= 0 || c == '-' || c == '\'') run = 0;
                else if (++run > 5) return false;
            }
            if (lang == Lay.RU)
            {
                if ("ьъы".IndexOf(n[0]) >= 0) return false;
                for (int i = 1; i < n.Length; i++)
                {
                    char p = n[i - 1], c = n[i];
                    if ((c == 'ь' || c == 'ъ') && (vowels.IndexOf(p) >= 0 || p == 'ь' || p == 'ъ' || p == 'й')) return false;
                    if (p == 'й' && c == 'й') return false;
                }
            }
            return true;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The game's languages. Every text the player reads comes from here:
    /// <list type="bullet">
    /// <item>interface lines: Resources/Idiomas/&lt;code&gt;.txt, one "key = text" per line (\n is a line break,
    /// {0} {1} are filled in by the code, lines starting with # are notes);</item>
    /// <item>the story: Historia.json (Spanish) and Historia_&lt;code&gt;.json;</item>
    /// <item>the credits: Creditos.txt (Spanish) and Creditos_&lt;code&gt;.txt.</item>
    /// </list>
    /// The first launch picks the system's language (Spanish, Portuguese or French; anything else gets English);
    /// Options → Idioma changes it and remembers it. "-idioma en" on the command line forces one (capture runs).
    /// A line missing in a language falls back to Spanish.
    /// </summary>
    public static class Loc
    {
        public static readonly string[] Codes = { "es", "en", "pt", "fr" };
        /// <summary>Each language's name in itself, as the options page shows it.</summary>
        public static readonly string[] Names = { "Español", "English", "Português", "Français" };

        /// <summary>Tests pin a language here (it survives entering Play Mode, unlike the rest).</summary>
        public static string Force;

        const string PrefKey = "tln_idioma";
        static string lang;
        static Dictionary<string, string> table, spanish;

        /// <summary>Raised after the language changes (texts cached elsewhere reload).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // domain reload is off in the editor
        {
            lang = null;
            table = spanish = null;
        }

        /// <summary>The current language code (es, en, pt, fr).</summary>
        public static string Lang
        {
            get
            {
                if (lang == null)
                    lang = Pick();
                return lang;
            }
        }

        public static int Index => Mathf.Max(0, Array.IndexOf(Codes, Lang));
        public static bool IsSpanish => Lang == "es";

        public static void Set(string code)
        {
            if (Array.IndexOf(Codes, code) < 0)
                code = "es";
            PlayerPrefs.SetString(PrefKey, code);
            PlayerPrefs.Save();
            Use(code);
        }

        /// <summary>Switch for this session only, without remembering it (tests).</summary>
        public static void Use(string code)
        {
            lang = Array.IndexOf(Codes, code) >= 0 ? code : "es";
            table = null;
            StoryDatabase.Reload();
            Changed?.Invoke();
        }

        /// <summary>The next language in the list (the options button cycles through them).</summary>
        public static void Next() => Set(Codes[(Index + 1) % Codes.Length]);

        static string Pick()
        {
            if (Array.IndexOf(Codes, Force) >= 0)
                return Force;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-idioma");
            if (i >= 0 && i + 1 < args.Length && Array.IndexOf(Codes, args[i + 1]) >= 0)
                return args[i + 1];
            string saved = PlayerPrefs.GetString(PrefKey, "");
            if (Array.IndexOf(Codes, saved) >= 0)
                return saved;
            return Application.systemLanguage switch
            {
                SystemLanguage.Spanish => "es",
                SystemLanguage.Portuguese => "pt",
                SystemLanguage.French => "fr",
                SystemLanguage.Catalan => "es",
                SystemLanguage.Basque => "es",
                _ => "en",
            };
        }

        /// <summary>The line <paramref name="key"/> in the current language.</summary>
        public static string T(string key)
        {
            table ??= Load(Lang);
            if (table.TryGetValue(key, out var s))
                return s;
            spanish ??= Load("es");
            if (spanish.TryGetValue(key, out s))
                return s;
            Debug.LogWarning($"[Loc] falta el texto «{key}»");
            return key;
        }

        /// <summary>The line <paramref name="key"/>, or <paramref name="fallback"/> when no language has it.</summary>
        public static string T(string key, string fallback)
        {
            table ??= Load(Lang);
            spanish ??= Load("es");
            return table.TryGetValue(key, out var s) || spanish.TryGetValue(key, out s) ? s : fallback;
        }

        /// <summary>The line <paramref name="key"/> with {0}, {1}... filled in.</summary>
        public static string F(string key, params object[] args)
        {
            string format = T(key);
            try { return string.Format(format, args); }
            catch (FormatException) { return format; }
        }

        /// <summary>A text resource in the current language: name_&lt;code&gt; if there is one, else name (Spanish).</summary>
        public static TextAsset Resource(string name)
        {
            if (!IsSpanish)
            {
                var own = Resources.Load<TextAsset>(name + "_" + Lang);
                if (own != null)
                    return own;
            }
            return Resources.Load<TextAsset>(name);
        }

        /// <summary>Every line of a language's file (tests compare them).</summary>
        public static Dictionary<string, string> Load(string code)
        {
            var dict = new Dictionary<string, string>();
            var file = Resources.Load<TextAsset>("Idiomas/" + code);
            if (file == null)
                return dict;
            foreach (var raw in file.text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#')
                    continue;
                int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                if (eq <= 0)
                    continue;
                dict[line.Substring(0, eq).Trim()] = line.Substring(eq + 3).Replace("\\n", "\n");
            }
            return dict;
        }
    }
}

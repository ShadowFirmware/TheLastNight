using UnityEngine;

namespace TheLastNight
{
    /// <summary>Player options, stored in PlayerPrefs and applied immediately.</summary>
    public static class Settings
    {
        const string Prefix = "tln_";

        public static float Sensitivity { get => Get("sens", 0.12f); set => Set("sens", value); }
        public static float Volume { get => Get("vol", 0.9f); set { Set("vol", value); AudioListener.volume = value; } }
        /// <summary>-1..1, added to the post-processing exposure.</summary>
        public static float Brightness { get => Get("bright", 0f); set => Set("bright", value); }
        public static bool InvertY { get => Get("invy", 0f) > 0.5f; set => Set("invy", value ? 1f : 0f); }
        /// <summary>First-time tips (TutorialHints). Switching them back on shows them all again.</summary>
        public static bool Hints { get => Get("hints", 1f) > 0.5f; set { if (value && !Hints) TutorialHints.ResetSeen(); Set("hints", value ? 1f : 0f); } }
        /// <summary>Your name in co-op rooms (empty: "Jugador N"). Letters, digits and spaces, up to 16.</summary>
        public static string PlayerName
        {
            get => PlayerPrefs.GetString(Prefix + "nombre", "");
            set { PlayerPrefs.SetString(Prefix + "nombre", CleanName(value)); PlayerPrefs.Save(); }
        }

        public static string CleanName(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
                if ((char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-') && sb.Length < 16)
                    sb.Append(c);
            return sb.ToString().TrimStart();
        }

        /// <summary>Co-op proximity voice chat (VoiceChat).</summary>
        public static bool VoiceChat { get => Get("voz", 1f) > 0.5f; set => Set("voz", value ? 1f : 0f); }

        public static bool Fullscreen
        {
            get => Get("full", 1f) > 0.5f;
            set { Set("full", value ? 1f : 0f); Screen.fullScreen = value; }
        }
        /// <summary>Index into QualitySettings.names (0 = lowest).</summary>
        public static int Quality
        {
            get => Mathf.Clamp((int)Get("quality", QualitySettings.names.Length - 1), 0, QualitySettings.names.Length - 1);
            set { Set("quality", value); QualitySettings.SetQualityLevel(value, true); }
        }

        /// <summary>Apply stored values at startup.</summary>
        public static void ApplyAll()
        {
            AudioListener.volume = Volume;
            if (!Application.isEditor)
                Screen.fullScreen = Fullscreen;
            if (QualitySettings.GetQualityLevel() != Quality)
                QualitySettings.SetQualityLevel(Quality, true);
        }

        static float Get(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);

        static void Set(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, value);
            PlayerPrefs.Save();
        }
    }
}

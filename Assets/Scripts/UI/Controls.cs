using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace TheLastNight
{
    /// <summary>Everything the player can rebind in Opciones → Controles.</summary>
    public enum GameAction
    {
        Adelante, Atras, Izquierda, Derecha, Correr, Agacharse, AgacharseMantener, Saltar,
        Interactuar, UsarObjeto, FotoLucia, Espacio1, Espacio2, Espacio3, Espacio4,
    }

    /// <summary>
    /// Keyboard bindings: defaults, the player's own choices (PlayerPrefs) and queries for gameplay code.
    /// Assigning a key that another action uses swaps the two, so no key is ever bound twice.
    /// Esc (pause / back) and the mouse wheel (inventory) are fixed.
    /// </summary>
    public static class Controls
    {
        const string Prefix = "tln_key_";

        static readonly Key[] Defaults =
        {
            Key.W, Key.S, Key.A, Key.D, Key.LeftShift, Key.C, Key.LeftCtrl, Key.Space,
            Key.E, Key.F, Key.Q, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
        };

        static Key[] current;

        public static readonly GameAction[] All = (GameAction[])Enum.GetValues(typeof(GameAction));

        public static string Label(GameAction a) => a switch
        {
            GameAction.Adelante => "Avanzar",
            GameAction.Atras => "Retroceder",
            GameAction.Izquierda => "Izquierda",
            GameAction.Derecha => "Derecha",
            GameAction.Correr => "Correr (mantener)",
            GameAction.Agacharse => "Agacharse (alternar)",
            GameAction.AgacharseMantener => "Agacharse (mantener)",
            GameAction.Saltar => "Saltar",
            GameAction.Interactuar => "Interactuar",
            GameAction.UsarObjeto => "Usar objeto del inventario",
            GameAction.FotoLucia => "Mirar la foto de Lucía",
            GameAction.Espacio1 => "Espacio 1 del inventario",
            GameAction.Espacio2 => "Espacio 2 del inventario",
            GameAction.Espacio3 => "Espacio 3 del inventario",
            _ => "Espacio 4 del inventario",
        };

        static Key[] Current
        {
            get
            {
                if (current != null)
                    return current;
                current = new Key[Defaults.Length];
                for (int i = 0; i < Defaults.Length; i++)
                {
                    int stored = PlayerPrefs.GetInt(Prefix + All[i], (int)Defaults[i]);
                    current[i] = Enum.IsDefined(typeof(Key), stored) && (Key)stored != Key.None ? (Key)stored : Defaults[i];
                }
                return current;
            }
        }

        public static Key Get(GameAction a) => Current[(int)a];
        public static Key Default(GameAction a) => Defaults[(int)a];
        public static bool IsDefault => Array.TrueForAll(All, a => Get(a) == Default(a));

        /// <summary>Keys that can't be taken: Esc pauses and backs out of menus.</summary>
        public static bool Reserved(Key key) => key == Key.Escape || key == Key.None;

        /// <summary>Bind <paramref name="key"/> to <paramref name="action"/>; whoever had it gets the old key.</summary>
        public static void Set(GameAction action, Key key)
        {
            if (Reserved(key))
                return;
            var keys = Current;
            int i = (int)action, other = Array.IndexOf(keys, key);
            if (other >= 0 && other != i)
                keys[other] = keys[i];
            keys[i] = key;
            Save();
        }

        /// <summary>Copy of the current bindings (tests restore them afterwards).</summary>
        public static Key[] Snapshot() => (Key[])Current.Clone();

        public static void Restore(Key[] keys)
        {
            current = (Key[])keys.Clone();
            Save();
        }

        public static void ResetAll()
        {
            current = (Key[])Defaults.Clone();
            Save();
        }

        static void Save()
        {
            for (int i = 0; i < All.Length; i++)
                PlayerPrefs.SetInt(Prefix + All[i], (int)Current[i]);
            PlayerPrefs.Save();
        }

        static KeyControl Control(GameAction a)
        {
            var kb = Keyboard.current;
            return kb == null ? null : kb[Get(a)];
        }

        public static bool Pressed(GameAction a) => Control(a)?.wasPressedThisFrame == true;
        public static bool Held(GameAction a) => Control(a)?.isPressed == true;

        /// <summary>Name of the bound key as printed on the player's keyboard ("E", "Mayús izq.", ...).</summary>
        public static string KeyName(GameAction a) => KeyName(Get(a));

        public static string KeyName(Key key)
        {
            switch (key)
            {
                case Key.Space: return "Espacio";
                case Key.LeftShift: return "Shift izq.";
                case Key.RightShift: return "Shift der.";
                case Key.LeftCtrl: return "Ctrl izq.";
                case Key.RightCtrl: return "Ctrl der.";
                case Key.LeftAlt: return "Alt izq.";
                case Key.RightAlt: return "Alt der.";
                case Key.Tab: return "Tab";
                case Key.Enter: return "Enter";
                case Key.Backspace: return "Retroceso";
                case Key.UpArrow: return "Flecha ↑";
                case Key.DownArrow: return "Flecha ↓";
                case Key.LeftArrow: return "Flecha ←";
                case Key.RightArrow: return "Flecha →";
            }
            var kb = Keyboard.current;
            string shown = kb != null ? kb[key].displayName : null;
            return string.IsNullOrEmpty(shown) ? key.ToString() : shown.ToUpperInvariant();
        }

        /// <summary>The first key pressed this frame (for rebinding), or Key.None.</summary>
        public static Key AnyKeyPressed()
        {
            var kb = Keyboard.current;
            if (kb == null)
                return Key.None;
            foreach (var k in kb.allKeys)
                if (k != null && k.wasPressedThisFrame && k.keyCode != Key.None)
                    return k.keyCode;
            return Key.None;
        }

        /// <summary>"E - Abrir" → "&lt;bound key&gt; - Abrir": prompts are written with E and shown with the real key.</summary>
        public static string Localize(string prompt)
        {
            if (string.IsNullOrEmpty(prompt) || !prompt.StartsWith("E - "))
                return prompt;
            return KeyName(GameAction.Interactuar) + " - " + prompt.Substring(4);
        }
    }
}

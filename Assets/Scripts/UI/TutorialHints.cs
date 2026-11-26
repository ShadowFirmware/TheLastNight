using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// First-time tips: the first time something important happens, a short note explains it (each one only
    /// once per player, unless "Consejos" is switched off in Options). The objective line announces changes.
    /// </summary>
    public class TutorialHints : MonoBehaviour
    {
        public static TutorialHints Instance { get; private set; }

        readonly Queue<string> pending = new Queue<string>();
        float nextCheck, nextShow;
        string lastObjective;

        static readonly string[] Ids = { "brillo", "inventario", "cordura", "criatura", "puerta", "llave", "recuerdo", "escondite" };

        void Awake() => Instance = this;

        public static void ResetSeen()
        {
            foreach (var id in Ids)
                PlayerPrefs.DeleteKey("tln_tip_" + id);
            PlayerPrefs.Save();
        }

        void Tip(string id, string text)
        {
            if (!Settings.Hints || PlayerPrefs.GetInt("tln_tip_" + id, 0) == 1)
                return;
            PlayerPrefs.SetInt("tln_tip_" + id, 1);
            PlayerPrefs.Save();
            pending.Enqueue(text);
        }

        void Update()
        {
            var ui = UIManager.Instance;
            var gm = GameManager.Instance;
            if (ui == null || gm == null || gm.Phase != GamePhase.Playing || ui.BlocksInput)
                return;
            if (pending.Count > 0 && Time.unscaledTime >= nextShow)
            {
                ui.ShowHint(pending.Dequeue());
                nextShow = Time.unscaledTime + 9f;
            }
            if (Time.unscaledTime < nextCheck)
                return;
            nextCheck = Time.unscaledTime + 0.4f;

            string objective = Guide.Objective();
            if (lastObjective != null && objective != lastObjective)
                ui.Message("Nuevo objetivo: " + objective, 5f);
            lastObjective = objective;

            string use = Controls.KeyName(GameAction.UsarObjeto), act = Controls.KeyName(GameAction.Interactuar);
            string prompt = ui.Prompt ?? "";
            if (prompt.Contains("Cerrada con llave"))
                Tip("puerta", "Esta puerta está cerrada con llave. Las llaves brillan en amarillo; con la llave correcta se abre sola.");
            else if (prompt.Length > 0 && !prompt.Contains("escondite") && !prompt.Contains("Esconderse"))
                Tip("brillo", $"Puedes interactuar con lo que señalas: [{act}]. El brillo te dice qué es: azul recuerdo, naranja documento, amarillo llave, verde algo que te ayuda.");
            var inv = Inventory.Instance;
            if (inv != null && Enumerable.Range(0, Inventory.Size).Any(i => inv[i] != null))
                Tip("inventario", $"Lo guardaste en tu inventario. Elige el espacio con {Controls.KeyName(GameAction.Espacio1)}-{Controls.KeyName(GameAction.Espacio4)} o la rueda, y úsalo con [{use}].");
            if (SanitySystem.Instance != null && SanitySystem.Instance.Value < 70f)
                Tip("cordura", $"Tu cordura está bajando (abajo a la izquierda). La oscuridad y la criatura la consumen; velas, medicinas y fotos de Lucía la recuperan con [{use}].");
            if (MonsterAI.All.Any(m => m.IsVisible))
                Tip("criatura", $"Algo está en la casa contigo. No te quedes mirándolo: aléjate y escóndete en un ropero o bajo una cama con [{act}].");
            var state = GameState.Instance;
            if (state != null && state.Keys.Count > 0)
                Tip("llave", "Encontraste una llave: aparece en tu lista, arriba a la izquierda. Ve a su puerta y ábrela.");
            if (state != null && state.Objects.Count > 0)
                Tip("recuerdo", "Cada recuerdo de Lucía que encuentras la despierta más. Después de tomarlo, prepárate para correr.");
            var player = FindAnyObjectByType<FirstPersonController>();
            if (player != null && player.IsHidden)
                Tip("escondite", $"Escondido no te encuentra... salvo que te haya visto entrar. Puedes mirar alrededor y salir con [{act}].");
        }
    }
}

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

        void Awake()
        {
            Instance = this;
            Loc.Changed += ForgetObjective;
        }

        void OnDestroy() => Loc.Changed -= ForgetObjective;

        /// <summary>The language changed: the objective reads differently but it is not a new one.</summary>
        void ForgetObjective() => lastObjective = null;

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
                ui.Message(Loc.F("tip.objective", objective), 5f);
            lastObjective = objective;

            string use = Controls.KeyName(GameAction.UsarObjeto), act = Controls.KeyName(GameAction.Interactuar);
            var player = FindAnyObjectByType<PlayerInteractor>();
            var target = player != null ? player.Target : null;
            if (target is Door door && door.Locked && !door.DemoClosed && !player.HasKey(door.keyId))
                Tip("puerta", Loc.T("tip.puerta"));
            else if (target != null && !(target is HidingSpot))
                Tip("brillo", Loc.F("tip.brillo", act));
            var inv = Inventory.Instance;
            if (inv != null && Enumerable.Range(0, Inventory.Size).Any(i => inv[i] != null))
                Tip("inventario", Loc.F("tip.inventario", Controls.KeyName(GameAction.Espacio1), Controls.KeyName(GameAction.Espacio4), use));
            if (SanitySystem.Instance != null && SanitySystem.Instance.Value < 70f)
                Tip("cordura", Loc.F("tip.cordura", use));
            if (MonsterAI.All.Any(m => m.IsVisible))
                Tip("criatura", Loc.F("tip.criatura", act));
            var state = GameState.Instance;
            if (state != null && state.Keys.Count > 0)
                Tip("llave", Loc.T("tip.llave"));
            if (state != null && state.Objects.Count > 0)
                Tip("recuerdo", Loc.T("tip.recuerdo"));
            if (player != null && player.Controller.IsHidden)
                Tip("escondite", Loc.F("tip.escondite", act));
        }
    }
}

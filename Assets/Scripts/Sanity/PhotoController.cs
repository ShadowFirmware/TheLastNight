using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// Photos of Lucía the player carries in the <see cref="Inventory"/> (design doc §5: +15 sanity). Use one from
    /// its slot with E, or press Q: it rises into view, sanity comes back while you look at it, and after
    /// <see cref="lookSeconds"/> that photo is spent. Once taken out it can't be put back early.
    /// You walk slowly while holding it.
    /// </summary>
    public class PhotoController : MonoBehaviour
    {
        public float sanityPerPhoto = 15f;
        public float lookSeconds = 3f;

        /// <summary>The local player's (each player carries its own).</summary>
        public static PhotoController Instance => Players.Local != null ? Players.Local.Photo : null;

        /// <summary>Photos in the inventory.</summary>
        public int Charges => Inventory.Instance != null ? Inventory.Instance.Count(ResourceType.Fotografia) : 0;
        public bool IsOut { get; private set; }

        Texture2D image;
        float raise, lookedFor;

        void Awake()
        {
            image = Resources.Load<Texture2D>("Imagenes/foto_lucia");
        }

        public void TakeOut()
        {
            if (IsOut)
                return;
            if (Charges <= 0)
            {
                if (UIManager.Instance != null)
                    UIManager.Instance.Message(Loc.T("photo.none"));
                return;
            }
            IsOut = true;
            if (LuciaVoices.Instance != null && Random.value < 0.5f)   // looking at her, she answers
                LuciaVoices.Instance.Say(Random.value < 0.5f ? "frio" : "no_te_vayas", null, 0.6f);
            lookedFor = 0f;
        }

        public void PutAway() => IsOut = false;

        void Update()
        {
            var kb = Keyboard.current;
            bool blocked = GameManager.IsBusy || (UIManager.Instance != null && UIManager.Instance.BlocksInput);
            if (kb != null && Controls.Pressed(GameAction.FotoLucia) && !blocked)
            {
                if (!IsOut)   // once out, you look at her until the end: it can't be put back
                    TakeOut();
            }
            raise = Mathf.MoveTowards(raise, IsOut ? 1f : 0f, Time.deltaTime * 2.5f);
            if (!IsOut || raise < 0.95f || Charges <= 0)
                return;

            // sanity flows back while looking, the photo is spent at the end
            float rate = sanityPerPhoto / lookSeconds;
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Change(rate * Time.deltaTime);
            lookedFor += Time.deltaTime;
            if (lookedFor >= lookSeconds)
            {
                Inventory.Instance.Remove(ResourceType.Fotografia);
                IsOut = false;
                if (UIManager.Instance != null)
                    UIManager.Instance.Message(Loc.T("photo.done"));
            }
        }

        void OnGUI()
        {
            if (raise <= 0.001f)
                return;
            float h = Screen.height * 0.55f;
            float w = h * (image != null ? image.width / (float)image.height : 0.8f);
            float ease = 1f - (1f - raise) * (1f - raise);   // ease-out
            float sway = Mathf.Sin(Time.time * 1.3f) * 6f;
            var rect = new Rect((Screen.width - w) / 2 + sway, Screen.height - ease * (h + Screen.height * 0.12f), w, h);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-3f + Mathf.Sin(Time.time * 0.9f) * 1.5f, rect.center);
            GUI.color = new Color(0, 0, 0, 0.5f);
            GUI.DrawTexture(new Rect(rect.x + 10, rect.y + 12, rect.width, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (image != null)
                GUI.DrawTexture(rect, image, ScaleMode.ScaleToFit);
            else
                GUI.Box(rect, "Lucía");
            GUI.matrix = m;
        }
    }
}

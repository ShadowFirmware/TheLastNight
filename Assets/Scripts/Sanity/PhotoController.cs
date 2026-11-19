using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// Photos of Lucía the player carries (design doc §5: +15 sanity). Press Q to take one out: it rises into
    /// view, sanity comes back while you look at it, and after <see cref="lookSeconds"/> that photo is spent.
    /// Q again puts it away early (nothing spent). You walk slowly and can't interact while holding it.
    /// </summary>
    public class PhotoController : MonoBehaviour
    {
        public float sanityPerPhoto = 15f;
        public float lookSeconds = 3f;

        public static PhotoController Instance { get; private set; }

        public int Charges { get; private set; }
        public bool IsOut { get; private set; }

        Texture2D image;
        float raise, lookedFor;

        void Awake()
        {
            Instance = this;
            image = Resources.Load<Texture2D>("Imagenes/foto_lucia");
        }

        public void AddCharge() => Charges++;

        public void TakeOut()
        {
            if (Charges <= 0)
            {
                if (UIManager.Instance != null)
                    UIManager.Instance.Message("No llevas ninguna foto de Lucía.");
                return;
            }
            IsOut = true;
            lookedFor = 0f;
        }

        public void PutAway() => IsOut = false;

        void Update()
        {
            var kb = Keyboard.current;
            bool blocked = GameManager.IsBusy || (UIManager.Instance != null && UIManager.Instance.BlocksInput);
            if (kb != null && kb.qKey.wasPressedThisFrame && !blocked)
            {
                if (IsOut) PutAway();
                else TakeOut();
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
                Charges--;
                IsOut = false;
                if (UIManager.Instance != null)
                    UIManager.Instance.Message("Lucía, sonriendo sin un diente. Guardas la foto, arrugada de tanto mirarla.");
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

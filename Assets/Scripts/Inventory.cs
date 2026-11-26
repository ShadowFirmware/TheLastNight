using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// Four pockets for the sanity resources (medicine, candle, Lucía's photo), one item each. Pick a slot with
    /// 1-4 (rebindable, see Controls) or the mouse wheel (the same number again lets go of it), and the "Usar objeto" key (F by default)
    /// uses it, whatever you are pointing at. Nothing is used unless you choose to.
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        public const int Size = 4;

        public static Inventory Instance { get; private set; }

        /// <summary>Selected slot, or -1 for empty hands.</summary>
        public int Selected { get; private set; } = -1;

        readonly ResourceType?[] slots = new ResourceType?[Size];

        void Awake()
        {
            Instance = this;
        }

        public ResourceType? this[int slot] => slots[slot];
        public bool IsFull => slots.All(s => s != null);
        public int Count(ResourceType type) => slots.Count(s => s == type);
        public ResourceType? SelectedItem => Selected >= 0 ? slots[Selected] : null;

        public static string NameOf(ResourceType type) => type switch
        {
            ResourceType.Medicamento => "Medicamento",
            ResourceType.Fotografia => "Foto de Lucía",
            _ => "Vela",
        };

        /// <summary>Fits under the icon in a slot.</summary>
        public static string ShortName(ResourceType type) => type switch
        {
            ResourceType.Medicamento => "Pastillas",
            ResourceType.Fotografia => "Foto",
            _ => "Vela",
        };

        /// <summary>Put an item in the first free slot; false when all four are taken.</summary>
        public bool TryAdd(ResourceType type)
        {
            int free = System.Array.IndexOf(slots, null);
            if (free < 0)
                return false;
            slots[free] = type;
            Changed();
            return true;
        }

        /// <summary>Take one item of this type out (the selected slot first if it holds one).</summary>
        public bool Remove(ResourceType type)
        {
            int i = Selected >= 0 && slots[Selected] == type ? Selected : System.Array.IndexOf(slots, type);
            if (i < 0)
                return false;
            slots[i] = null;
            Changed();
            return true;
        }

        public void Select(int slot) => Selected = slot >= 0 && slot < Size ? slot : -1;

        /// <summary>Use what is in the selected slot. False if the hands are empty or it can't be used now.</summary>
        public bool UseSelected()
        {
            var item = SelectedItem;
            if (item == null)
                return false;
            var sanity = SanitySystem.Instance;
            var ui = UIManager.Instance;
            switch (item.Value)
            {
                case ResourceType.Medicamento:
                    if (sanity != null && sanity.Value >= 99f)
                    {
                        ui?.Message("Todavía no lo necesitas. Mejor guardarlo.");
                        return false;
                    }
                    sanity?.Change(ResourcePickup.MedicineAmount);
                    ui?.Message("Las pastillas de mamá. El temblor de las manos se calma.");
                    Remove(item.Value);
                    break;
                case ResourceType.Vela:
                    if (sanity != null && sanity.CandleActive)
                    {
                        ui?.Message("Ya tienes una vela encendida.");
                        return false;
                    }
                    sanity?.LightCandle(ResourcePickup.CandleSeconds, ResourcePickup.CandleRecoverPerSecond, ResourcePickup.CandleLossMultiplier);
                    ui?.Message("Enciendes la vela. La llama no da mucha luz, pero el miedo pesa menos.");
                    Remove(item.Value);
                    break;
                default:   // the photo is spent only once you have looked at it long enough (PhotoController)
                    if (PhotoController.Instance == null)
                        return false;
                    PhotoController.Instance.TakeOut();
                    return true;
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, 0.4f);
            return true;
        }

        void Update()
        {
            if (GameManager.IsBusy || (UIManager.Instance != null && UIManager.Instance.BlocksInput))
                return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (Controls.Pressed(GameAction.Espacio1) || kb.numpad1Key.wasPressedThisFrame) Toggle(0);
                if (Controls.Pressed(GameAction.Espacio2) || kb.numpad2Key.wasPressedThisFrame) Toggle(1);
                if (Controls.Pressed(GameAction.Espacio3) || kb.numpad3Key.wasPressedThisFrame) Toggle(2);
                if (Controls.Pressed(GameAction.Espacio4) || kb.numpad4Key.wasPressedThisFrame) Toggle(3);
            }
            if (Controls.Pressed(GameAction.UsarObjeto))   // its own key: works while pointing at things or hidden
                UseSelected();
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel < -0.01f) Selected = Selected < 0 ? 0 : (Selected + 1) % Size;
                else if (wheel > 0.01f) Selected = Selected < 0 ? Size - 1 : (Selected + Size - 1) % Size;
            }
        }

        void Toggle(int slot) => Selected = Selected == slot ? -1 : slot;

        void Changed()
        {
            if (GameState.Instance != null)
                GameState.Instance.NotifyChanged();   // checkpoint, so a saved run keeps what you carry
        }

        // ------------------------------------------------------------------ save
        public string[] Save() => slots.Select(s => s?.ToString() ?? "").ToArray();

        public void Load(string[] saved)
        {
            for (int i = 0; i < Size; i++)
                slots[i] = saved != null && i < saved.Length && System.Enum.TryParse<ResourceType>(saved[i], out var t) ? t : null;
        }
    }
}

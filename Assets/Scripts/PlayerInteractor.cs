using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>PlayerInteraction (design doc §9): finds what is under the crosshair and uses it with E.</summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerInteractor : MonoBehaviour
    {
        public Camera viewCamera;
        public float reach = 2.6f;

        public FirstPersonController Controller { get; private set; }

        void Awake()
        {
            Controller = GetComponent<FirstPersonController>();
        }

        public bool HasKey(string id) => GameState.Instance != null && GameState.Instance.HasKey(id);

        public void Message(string text, float seconds = 3.5f)
        {
            if (UIManager.Instance != null)
                UIManager.Instance.Message(text, seconds);
        }

        void Update()
        {
            var ui = UIManager.Instance;
            string prompt = null;
            var keyboard = Keyboard.current;
            if (keyboard != null && !GameManager.IsBusy && (ui == null || !ui.BlocksInput))
            {
                if (Controller.IsHidden)
                {
                    prompt = "E - Salir del escondite";
                    if (keyboard.eKey.wasPressedThisFrame)
                        Controller.Unhide();
                }
                else
                {
                    var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
                    if (Physics.Raycast(ray, out var hit, reach, ~0, QueryTriggerInteraction.Collide))
                    {
                        var target = hit.collider.GetComponentInParent<IInteractable>();
                        if (target != null)
                        {
                            prompt = target.Prompt(this);
                            if (keyboard.eKey.wasPressedThisFrame)
                                target.Interact(this);
                        }
                    }
                }
            }
            if (ui != null)
                ui.SetPrompt(prompt);
        }
    }
}

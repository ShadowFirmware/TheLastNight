using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// PlayerController (design doc §9): WASD, Shift to run, Space to jump, C / Ctrl to crouch, mouse look.
    /// Head bob while walking, a dip when landing, smooth crouch. Running is loud (the creature hears it);
    /// crouching is quiet. In the old house scene (no FlashlightController) F still toggles the flashlight.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        public Transform cameraPivot;
        public Light flashlight;
        public float walkSpeed = 2.2f;
        public float sprintSpeed = 4.5f;
        public float crouchSpeed = 1.1f;
        public float gravity = -15f;
        public float jumpHeight = 0.8f;
        [Tooltip("How far the creature hears running footsteps")] public float sprintNoiseRadius = 12f;

        [Header("Body")]
        public float standHeight = 1.75f;
        public float crouchHeight = 1.05f;
        public float standEye = 1.6f;
        public float crouchEye = 0.9f;

        [Header("Head bob")]
        public float bobWalk = 0.035f;
        public float bobRun = 0.065f;
        public float bobCrouch = 0.02f;

        /// <summary>The player's camera, also while the menu camera is showing.</summary>
        public static Camera View { get; private set; }

        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsHidden => hidingSpot != null;
        public float HiddenSince { get; private set; }
        /// <summary>Where the monster has to reach to grab the player (the hiding spot's exit when hidden).</summary>
        public Vector3 CatchPoint => IsHidden ? hidingSpot.exitPoint.position : transform.position;
        /// <summary>A standing position to come back to (outside any hiding spot).</summary>
        public Vector3 SafePosition => IsHidden ? hidingSpot.exitPoint.position : transform.position;

        /// <summary>Downward speed while grounded (m/s); also used by the stair test.</summary>
        public const float GroundSnap = 8f;

        CharacterController controller;
        float pitch, verticalVelocity, hideYaw, stepDistance, airTime;
        float eye, bobPhase, bobAmount, landDip;
        bool crouchToggle, wasGrounded = true;
        HidingSpot hidingSpot;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            View = cameraPivot.GetComponent<Camera>();
            eye = standEye;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (GameManager.Instance == null)   // old house scene: no menus, keep the cursor captured
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            bool blocked = GameManager.IsBusy || (UIManager.Instance != null && UIManager.Instance.BlocksInput);
            if (keyboard == null || mouse == null || blocked)
            {
                IsSprinting = false;
                return;
            }

            Look(mouse);
            if (IsHidden)
                return;

            if (keyboard.cKey.wasPressedThisFrame)
                crouchToggle = !crouchToggle;
            bool wantCrouch = crouchToggle || keyboard.leftCtrlKey.isPressed;
            if (!wantCrouch && IsCrouching && !RoomToStand())
                wantCrouch = true;   // something overhead: stay down
            IsCrouching = wantCrouch;

            Vector2 input = new Vector2(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
            bool photoOut = PhotoController.Instance != null && PhotoController.Instance.IsOut;
            IsSprinting = keyboard.leftShiftKey.isPressed && input.y > 0f && !IsCrouching && !photoOut;
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            if (photoOut)
                speed *= 0.6f;
            Vector3 move = transform.TransformDirection(new Vector3(input.x, 0f, input.y));
            move = Vector3.ClampMagnitude(move, 1f) * speed;

            bool grounded = controller.isGrounded;
            if (grounded)
            {
                if (!wasGrounded && airTime > 0.3f)
                    landDip = Mathf.Min(0.12f, airTime * 0.15f);
                airTime = 0f;
                // a firm push into the ground keeps the player glued to stairs and slopes going down
                verticalVelocity = -GroundSnap;
                if (keyboard.spaceKey.wasPressedThisFrame && !IsCrouching)
                    verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }
            else
                airTime += Time.deltaTime;
            wasGrounded = grounded;
            verticalVelocity += gravity * Time.deltaTime;
            Vector3 horizontal = move;
            move.y = verticalVelocity;
            controller.Move(move * Time.deltaTime);

            UpdateBody(horizontal.magnitude, grounded);
            Footsteps(horizontal.magnitude * Time.deltaTime);

            bool legacyToggle = flashlight != null && flashlight.GetComponent<FlashlightController>() == null;
            if (legacyToggle && keyboard.fKey.wasPressedThisFrame)
                flashlight.enabled = !flashlight.enabled;
        }

        void Look(Mouse mouse)
        {
            Vector2 look = mouse.delta.ReadValue() * Settings.Sensitivity;
            if (Settings.InvertY)
                look.y = -look.y;
            transform.Rotate(0f, look.x, 0f);
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            if (IsHidden)
            {
                // peeking out of a hiding place: limited head turn, no movement
                float yaw = Mathf.Clamp(Mathf.DeltaAngle(hideYaw, transform.eulerAngles.y), -60f, 60f);
                transform.rotation = Quaternion.Euler(0f, hideYaw + yaw, 0f);
                pitch = Mathf.Clamp(pitch, -30f, 30f);
            }
            cameraPivot.localEulerAngles = new Vector3(pitch, 0f, cameraPivot.localEulerAngles.z);
        }

        /// <summary>Crouch height, head bob and landing dip.</summary>
        void UpdateBody(float speed, bool grounded)
        {
            float targetHeight = IsCrouching ? crouchHeight : standHeight;
            float h = Mathf.MoveTowards(controller.height, targetHeight, Time.deltaTime * 4f);
            if (!Mathf.Approximately(h, controller.height))
            {
                controller.height = h;
                controller.center = new Vector3(0f, h / 2f, 0f);
            }
            eye = Mathf.Lerp(eye, IsCrouching ? crouchEye : standEye, Time.deltaTime * 10f);

            float amplitude = IsCrouching ? bobCrouch : IsSprinting ? bobRun : bobWalk;
            bobAmount = Mathf.Lerp(bobAmount, grounded && speed > 0.1f ? amplitude : 0f, Time.deltaTime * 8f);
            bobPhase += speed * Time.deltaTime * (IsSprinting ? 2.4f : 3.2f);
            landDip = Mathf.MoveTowards(landDip, 0f, Time.deltaTime * 0.5f);
            cameraPivot.localPosition = new Vector3(Mathf.Cos(bobPhase) * bobAmount * 0.6f,
                                                    eye + Mathf.Sin(bobPhase * 2f) * bobAmount - landDip, 0f);
            float roll = Mathf.Cos(bobPhase) * bobAmount * 18f;
            cameraPivot.localEulerAngles = new Vector3(pitch, 0f, roll);
        }

        bool RoomToStand()
        {
            float r = controller.radius * 0.9f;
            Vector3 bottom = transform.position + Vector3.up * (r + 0.05f);
            return !Physics.SphereCast(bottom, r, Vector3.up, out _, standHeight - r - 0.05f, ~0, QueryTriggerInteraction.Ignore);
        }

        void Footsteps(float travelled)
        {
            if (!controller.isGrounded || travelled <= 0f)
                return;
            stepDistance += travelled;
            float stride = IsSprinting ? 1.6f : IsCrouching ? 0.8f : 1.1f;
            if (stepDistance < stride)
                return;
            stepDistance = 0f;
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Pasos, transform.position, IsSprinting ? 0.25f : IsCrouching ? 0.04f : 0.12f);
            if (IsSprinting)
                GameEvents.MakeNoise(transform.position, sprintNoiseRadius);
        }

        public void Hide(HidingSpot spot)
        {
            Vector3 look = spot.exitPoint.position - spot.EyePosition;
            look.y = 0f;
            hidingSpot = spot;
            HiddenSince = Time.time;
            controller.enabled = false;
            transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : transform.forward);
            hideYaw = transform.eulerAngles.y;
            transform.position = spot.EyePosition - Vector3.up * eye;
            pitch = 0f;
            bobAmount = 0f;
            if (flashlight != null && flashlight.GetComponent<FlashlightController>() == null)
                flashlight.enabled = false;
        }

        public void Unhide()
        {
            if (!IsHidden)
                return;
            transform.position = hidingSpot.exitPoint.position + Vector3.up * 0.05f;
            hidingSpot = null;
            controller.enabled = true;
        }

        /// <summary>Move the player (checkpoints): the CharacterController must be off while teleporting.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            hidingSpot = null;
            controller.enabled = false;
            transform.SetPositionAndRotation(position + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            verticalVelocity = 0f;
            pitch = 0f;
        }
    }
}

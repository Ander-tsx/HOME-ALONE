using HomeAlone.Core;
using HomeAlone.Hiding;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomeAlone.Player
{
    /// <summary>First-person kid: look, walk/sprint/crouch with stamina, noise output, interaction and hiding.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonPlayer : MonoBehaviour
    {
        [Header("References")]
        public Transform cameraRoot;

        [Header("Movement")]
        public float walkSpeed = 2.6f;
        public float sprintSpeed = 4.8f;
        public float crouchSpeed = 1.3f;
        public float gravity = -20f;
        public float standHeight = 1.35f;
        public float crouchHeight = 0.85f;
        public float eyeBelowTop = 0.15f;

        [Header("Look")]
        public float mouseSensitivity = 0.1f;
        public float maxPitch = 80f;

        [Header("Stamina")]
        public float maxStamina = 5f;
        public float staminaRegen = 1.2f;

        [Header("Interaction")]
        [Tooltip("Max distance at which E works (marker shows filled).")]
        public float interactDistance = 2f;
        [Tooltip("Max distance at which the small outline ring is visible.")]
        public float markerDistance = 5.5f;
        public float interactAngle = 55f;

        [Header("Noise radius (m)")]
        public float sprintNoise = 11f;
        public float walkNoise = 4.5f;
        public float crouchNoise = 1.2f;

        [Header("Confinement (the kid can never leave the house)")]
        public bool restrictToBounds = true;
        public Vector2 boundsMinXZ = new Vector2(-9.75f, -7.7f);
        public Vector2 boundsMaxXZ = new Vector2(-0.35f, 3.7f);

        public bool IsHidden { get; private set; }
        public bool IsCrouching { get; private set; }
        public float NoiseRadius { get; private set; }
        public float Stamina { get; private set; }
        public float Pitch => pitch;
        public IInteractable Focus { get; private set; }
        public Vector3 EyePosition => cameraRoot != null ? cameraRoot.position : transform.position + Vector3.up * 1.2f;

        CharacterController cc;
        HidingSpot currentSpot;
        float pitch;
        float verticalVelocity;
        float currentHeight;
        bool exhausted;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            currentHeight = standHeight;
            Stamina = maxStamina;
            ApplyHeight();
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && (gm.State == GameState.Won || gm.State == GameState.Lost))
            {
                NoiseRadius = 0f;
                Focus = null;
                return;
            }

            bool cinematic = gm != null && gm.State == GameState.Intro;
            if (!cinematic) Look();

            if (IsHidden)
            {
                NoiseRadius = 0f;
                Focus = currentSpot;
                if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame && currentSpot != null)
                    currentSpot.Interact(this);
                return;
            }

            if (!cinematic) Move();
            else NoiseRadius = 0f;

            ClampToBounds();

            if (cinematic)
            {
                Focus = null;
                return;
            }

            UpdateFocus();
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame && Focus != null)
                Focus.Interact(this);

            if (gm != null && gm.State == GameState.Prep &&
                Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
                gm.StartRaidNow();
        }

        [Header("Weight")]
        public float lookResponsiveness = 14f;
        public float acceleration = 5f;
        public float deceleration = 6.5f;
        Vector2 lookSmooth;
        Vector3 moveVel;

        void Look()
        {
            if (Mouse.current == null || Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 raw = Mouse.current.delta.ReadValue() * mouseSensitivity;
            // heavy, smoothed look: the head has weight
            lookSmooth = Vector2.Lerp(lookSmooth, raw, 1f - Mathf.Exp(-lookResponsiveness * Time.deltaTime));
            Vector2 d = lookSmooth;
            transform.Rotate(0f, d.x, 0f);
            pitch = Mathf.Clamp(pitch - d.y, -maxPitch, maxPitch);
        }

        void LateUpdate()
        {
            // CameraDirector overrides rotation afterwards when it needs to; otherwise this is the player's view.
            if (cameraRoot != null && GetComponent<CameraDirector>() == null)
                cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Move()
        {
            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool wantSprint = false, wantCrouch = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                wantSprint = kb.leftShiftKey.isPressed;
                wantCrouch = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
            }
            input = Vector2.ClampMagnitude(input, 1f);
            bool moving = input.sqrMagnitude > 0.01f;

            IsCrouching = wantCrouch;
            bool sprinting = wantSprint && moving && !IsCrouching && !exhausted && Stamina > 0f;

            if (sprinting) Stamina = Mathf.Max(0f, Stamina - Time.deltaTime);
            else Stamina = Mathf.Min(maxStamina, Stamina + staminaRegen * Time.deltaTime);
            if (Stamina <= 0f) exhausted = true;
            else if (Stamina > maxStamina * 0.3f) exhausted = false;

            float speed = IsCrouching ? crouchSpeed : (sprinting ? sprintSpeed : walkSpeed);
            Vector3 desired = (transform.right * input.x + transform.forward * input.y) * speed;
            float rate = moving ? acceleration : deceleration;
            moveVel = Vector3.MoveTowards(moveVel, desired, rate * Time.deltaTime);
            Vector3 move = moveVel;

            if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            move.y = verticalVelocity;
            cc.Move(move * Time.deltaTime);

            NoiseRadius = !moving ? 0f : (IsCrouching ? crouchNoise : (sprinting ? sprintNoise : walkNoise));

            float target = IsCrouching ? crouchHeight : standHeight;
            currentHeight = Mathf.MoveTowards(currentHeight, target, 4f * Time.deltaTime);
            ApplyHeight();
        }

        void ClampToBounds()
        {
            if (!restrictToBounds || !cc.enabled) return;
            Vector3 p = transform.position;
            float x = Mathf.Clamp(p.x, boundsMinXZ.x, boundsMaxXZ.x);
            float z = Mathf.Clamp(p.z, boundsMinXZ.y, boundsMaxXZ.y);
            if (Mathf.Approximately(x, p.x) && Mathf.Approximately(z, p.z)) return;
            cc.enabled = false;
            transform.position = new Vector3(x, p.y, z);
            cc.enabled = true;
        }

        void ApplyHeight()
        {
            cc.height = currentHeight;
            cc.center = new Vector3(0f, currentHeight * 0.5f, 0f);
            if (cameraRoot != null)
            {
                var p = cameraRoot.localPosition;
                p.y = currentHeight - eyeBelowTop;
                cameraRoot.localPosition = p;
            }
        }

        void UpdateFocus()
        {
            Focus = null;
            if (cameraRoot == null) return;
            Vector3 eye = cameraRoot.position;
            float best = float.MaxValue;

            foreach (var it in InteractableRegistry.All)
            {
                if (!it.CanInteract(this)) continue;
                Vector3 to = it.MarkerPosition - eye;
                float d = to.magnitude;
                if (d > interactDistance) continue;
                float ang = Vector3.Angle(cameraRoot.forward, to);
                if (ang > interactAngle) continue;
                if (Physics.Linecast(eye, it.MarkerPosition, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.distance < d - 0.7f) continue;

                float score = d + ang * 0.03f;
                if (score < best)
                {
                    best = score;
                    Focus = it;
                }
            }
        }

        public void EnterHiding(HidingSpot spot)
        {
            currentSpot = spot;
            IsHidden = true;
            IsCrouching = true;
            cc.enabled = false;
            transform.position = spot.HidePosition;
            pitch = 0f;
        }

        public void ExitHiding(HidingSpot spot)
        {
            IsHidden = false;
            currentSpot = null;
            transform.position = spot.ExitPosition;
            cc.enabled = true;
            verticalVelocity = 0f;
        }

        /// <summary>Teleport helper (e.g. spawn at the window).</summary>
        public void TeleportTo(Vector3 position, float yaw)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cc.enabled = wasEnabled;
        }
    }
}

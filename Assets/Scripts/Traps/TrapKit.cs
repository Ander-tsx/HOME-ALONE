using HomeAlone.Core;
using HomeAlone.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HomeAlone.Traps
{
    /// <summary>The kid's limited trap inventory. 1-4 select a trap, left click places it where you look.</summary>
    [RequireComponent(typeof(FirstPersonPlayer))]
    public class TrapKit : MonoBehaviour
    {
        [Tooltip("Uses per TrapKind, in enum order: Marbles, Glue, Alarm, PaintBucket.")]
        public int[] counts = { 2, 1, 1, 1 };
        public float placeDistance = 3f;
        [Range(0f, 1f)] public float minFloorNormalY = 0.7f;

        public int Selected { get; private set; }

        FirstPersonPlayer player;

        void Awake()
        {
            player = GetComponent<FirstPersonPlayer>();
            if (counts == null || counts.Length != 4) counts = new[] { 2, 1, 1, 1 };
        }

        public int CountOf(TrapKind k) => counts[(int)k];

        public void Add(TrapKind k, int amount)
        {
            counts[(int)k] += amount;
            Selected = (int)k;
        }

        public int Total
        {
            get { int t = 0; foreach (int c in counts) t += c; return t; }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Prep && gm.State != GameState.Raid)) return;
            if (player.IsHidden) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (kb.digit1Key.wasPressedThisFrame) Selected = 0;
            if (kb.digit2Key.wasPressedThisFrame) Selected = 1;
            if (kb.digit3Key.wasPressedThisFrame) Selected = 2;
            if (kb.digit4Key.wasPressedThisFrame) Selected = 3;

            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) TryPlace();
        }

        void TryPlace()
        {
            if (counts[Selected] <= 0) return;
            var cam = player.cameraRoot;
            if (cam == null) return;
            if (!Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, placeDistance, ~0, QueryTriggerInteraction.Ignore)) return;
            if (hit.normal.y < minFloorNormalY) return;

            Trap.Create((TrapKind)Selected, hit.point);
            counts[Selected]--;
        }
    }
}

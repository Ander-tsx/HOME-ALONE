using System.Collections;
using HomeAlone.Enemy;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>
    /// Swinging door. Put this on a hinge object whose child is the door geometry.
    /// Thieves open closed doors on their own (locked doors take longer and are noisy);
    /// the player toggles unlocked doors. Locked doors are never usable by the player.
    /// </summary>
    public class Door : MonoBehaviour, IInteractable
    {
        public float openAngle = 100f;
        public float swingSpeed = 220f;
        public bool locked;
        public float thiefOpenDelay = 0.8f;
        public float thiefBreakSeconds = 2.5f;
        public Vector3 markerLocalOffset;
        public float thiefReach = 1.6f;

        public bool IsOpen { get; private set; }

        float angle;
        Thief pendingThief;
        Vector3 center;
        Quaternion closedRotation;

        public Vector3 MarkerPosition => transform.TransformPoint(markerLocalOffset);

        void Awake()
        {
            closedRotation = transform.localRotation;
        }

        void OnEnable() { InteractableRegistry.Register(this); }
        void OnDisable() { InteractableRegistry.Unregister(this); }

        public bool CanInteract(FirstPersonPlayer player)
        {
            return !locked;
        }

        public void Interact(FirstPersonPlayer player)
        {
            if (locked) return;
            IsOpen = !IsOpen;
            NoiseSystem.Emit(MarkerPosition, 5f);
        }

        void Update()
        {
            float target = IsOpen ? openAngle : 0f;
            angle = Mathf.MoveTowards(angle, target, swingSpeed * Time.deltaTime);
            transform.localRotation = closedRotation * Quaternion.Euler(0f, angle, 0f);

            var gm = GameManager.Instance;
            if (IsOpen || pendingThief != null || gm == null || gm.State != GameState.Raid) return;

            Vector3 mp = MarkerPosition;
            foreach (var t in gm.Thieves)
            {
                if (t == null) continue;
                Vector3 d = t.transform.position - mp;
                d.y = 0f;
                if (d.sqrMagnitude < thiefReach * thiefReach)
                {
                    StartCoroutine(OpenForThief(t));
                    break;
                }
            }
        }

        IEnumerator OpenForThief(Thief t)
        {
            pendingThief = t;
            float wait = locked ? thiefBreakSeconds : thiefOpenDelay;
            t.Pause(wait);
            if (locked)
            {
                CameraDirector.Shake(0.12f, wait);
                NoiseSystem.Emit(MarkerPosition, 18f);
            }
            yield return new WaitForSeconds(wait);
            locked = false;
            IsOpen = true;
            if (locked == false) NoiseSystem.Emit(MarkerPosition, 6f);
            pendingThief = null;
        }
    }
}

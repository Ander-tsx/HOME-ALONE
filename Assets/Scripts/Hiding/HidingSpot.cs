using System.Collections.Generic;
using HomeAlone.Core;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Hiding
{
    /// <summary>
    /// A place the kid can hide (under a table, behind a sofa, in the shower, under a bed...).
    /// Interaction is distance-based through <see cref="InteractableRegistry"/>, no collider needed.
    /// </summary>
    public class HidingSpot : MonoBehaviour, IInteractable
    {
        public static readonly List<HidingSpot> All = new List<HidingSpot>();

        [Tooltip("Where the player stands/crouches while hidden. Defaults to this transform.")]
        public Transform hidePoint;
        [Tooltip("Where the player appears when leaving. Defaults to 1 m in front.")]
        public Transform exitPoint;
        public float markerHeight = 0.8f;
        [Range(0f, 1f)] public float findChance = 0.35f;

        public FirstPersonPlayer Occupant { get; private set; }

        public Vector3 MarkerPosition => transform.position + Vector3.up * markerHeight;
        public Vector3 HidePosition => hidePoint != null ? hidePoint.position : transform.position;
        public Vector3 ExitPosition => exitPoint != null ? exitPoint.position : transform.position + transform.forward * 1f;

        void OnEnable()
        {
            All.Add(this);
            InteractableRegistry.Register(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            InteractableRegistry.Unregister(this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); }

        public bool CanInteract(FirstPersonPlayer player)
        {
            return Occupant == null || Occupant == player;
        }

        public void Interact(FirstPersonPlayer player)
        {
            if (Occupant == null)
            {
                Occupant = player;
                player.EnterHiding(this);
            }
            else if (Occupant == player)
            {
                Occupant = null;
                player.ExitHiding(this);
            }
        }

        /// <summary>Called by a thief that searches this spot. Returns true if the occupant was found.</summary>
        public bool Search()
        {
            return Occupant != null && Random.value < findChance;
        }
    }
}

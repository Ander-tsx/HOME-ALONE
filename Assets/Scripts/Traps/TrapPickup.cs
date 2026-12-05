using HomeAlone.Core;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Traps
{
    /// <summary>A grabbable item that adds uses of a trap to the kid's kit.</summary>
    public class TrapPickup : MonoBehaviour, IInteractable
    {
        public TrapKind kind = TrapKind.Marbles;
        public int amount = 1;
        public Vector3 markerOffset = new Vector3(0f, 0.25f, 0f);

        public Vector3 MarkerPosition => transform.position + markerOffset;

        void OnEnable() { InteractableRegistry.Register(this); }
        void OnDisable() { InteractableRegistry.Unregister(this); }

        public bool CanInteract(FirstPersonPlayer player) { return true; }

        public void Interact(FirstPersonPlayer player)
        {
            var kit = player.GetComponent<TrapKit>();
            if (kit == null) return;
            kit.Add(kind, amount);
            Destroy(gameObject);
        }
    }
}

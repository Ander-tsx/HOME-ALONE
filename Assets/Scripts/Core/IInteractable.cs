using System.Collections.Generic;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Core
{
    public interface IInteractable
    {
        /// <summary>World position where the HUD draws the interaction marker.</summary>
        Vector3 MarkerPosition { get; }
        bool CanInteract(FirstPersonPlayer player);
        void Interact(FirstPersonPlayer player);
    }

    /// <summary>All active interactables. The HUD and the player query this instead of raycasting.</summary>
    public static class InteractableRegistry
    {
        public static readonly List<IInteractable> All = new List<IInteractable>();

        public static void Register(IInteractable it)
        {
            if (!All.Contains(it)) All.Add(it);
        }

        public static void Unregister(IInteractable it)
        {
            All.Remove(it);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
        }
    }
}

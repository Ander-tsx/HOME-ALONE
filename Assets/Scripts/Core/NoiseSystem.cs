using System;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>Global noise bus. Anything loud (traps, alarms, the player sprinting) emits here; thieves listen.</summary>
    public static class NoiseSystem
    {
        public static event Action<Vector3, float> OnNoise;

        public static void Emit(Vector3 position, float radius)
        {
            OnNoise?.Invoke(position, radius);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnNoise = null;
        }
    }
}

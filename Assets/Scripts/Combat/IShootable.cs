using UnityEngine;

namespace HomeAlone.Combat
{
    /// <summary>Anything bullets can damage (thief ragdoll, Santa body, ...).</summary>
    public interface IShootable
    {
        /// <summary>Apply a hit. Returns true if it killed the target.</summary>
        bool Hit(float damage, RaycastHit hit, Vector3 dir);
    }
}

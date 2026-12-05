using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>
    /// The "NavProxy" layer holds invisible simplified floors/ramps used only to bake the NavMesh.
    /// They must never collide with anything, so we disable that layer against all others at startup.
    /// </summary>
    public static class PhysicsSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            int proxy = LayerMask.NameToLayer("NavProxy");
            if (proxy >= 0)
                for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(proxy, i, true);

            // Ragdoll limbs must not fight each other or other thieves.
            int thief = LayerMask.NameToLayer("Thief");
            if (thief >= 0) Physics.IgnoreLayerCollision(thief, thief, true);
        }
    }
}

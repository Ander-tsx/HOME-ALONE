using HomeAlone.Combat;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>Ammo you can grab with E (shows the interaction marker when near). Used for map gifts and enemy drops.</summary>
    public class AmmoCrate : MonoBehaviour, IInteractable
    {
        public static int Active;
        public int rounds = 40;
        public Vector3 markerOffset = new Vector3(0f, 0.5f, 0f);
        public bool spin = true;
        float angle;

        public Vector3 MarkerPosition => transform.position + markerOffset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = 0; }

        public static AmmoCrate Spawn(GameObject prefab, Vector3 pos, int rounds = 40, bool spin = true)
        {
            var go = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.value * 360f, 0f));
            var c = go.GetComponent<AmmoCrate>();
            if (c == null) c = go.AddComponent<AmmoCrate>();
            c.rounds = rounds;
            c.spin = spin;
            return c;
        }

        void OnEnable() { Active++; InteractableRegistry.Register(this); }
        void OnDisable() { Active--; InteractableRegistry.Unregister(this); }

        void Update()
        {
            if (!spin) return;
            angle += Time.deltaTime * 25f;
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        public bool CanInteract(FirstPersonPlayer player)
        {
            var gun = player.GetComponent<PlayerGun>();
            return gun != null && gun.Has;
        }

        public void Interact(FirstPersonPlayer player)
        {
            var gun = player.GetComponent<PlayerGun>();
            if (gun == null) return;
            gun.AddAmmo(rounds);
            Destroy(gameObject);
        }
    }
}

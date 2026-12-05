using HomeAlone.Combat;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>A gift-wrapped ammo crate. Walk over it to collect 40 rounds.</summary>
    public class AmmoCrate : MonoBehaviour
    {
        public static int Active;
        public int rounds = 40;
        public float pickupRadius = 1.4f;

        FirstPersonPlayer player;
        float spin;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = 0; }

        public static AmmoCrate Spawn(GameObject prefab, Vector3 pos)
        {
            var go = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.value * 360f, 0f));
            var c = go.GetComponent<AmmoCrate>();
            if (c == null) c = go.AddComponent<AmmoCrate>();
            return c;
        }

        void OnEnable() { Active++; }
        void OnDisable() { Active--; }

        void Start() { player = FindAnyObjectByType<FirstPersonPlayer>(); }

        void Update()
        {
            spin += Time.deltaTime * 40f;
            transform.rotation = Quaternion.Euler(0f, spin, 0f);
            if (player == null) return;
            Vector3 d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > pickupRadius * pickupRadius) return;
            var gun = player.GetComponent<PlayerGun>();
            if (gun == null) return;
            gun.AddAmmo(rounds);
            GunAudio.PlayAt(GunAudio.Reload, transform.position, 0.7f, 1.3f, 0f);
            Destroy(gameObject);
        }
    }
}

using HomeAlone.Combat;
using HomeAlone.Core;
using UnityEngine;

namespace HomeAlone.Player
{
    /// <summary>The player is a SWAT operator: submachine gun from the start, fluorescent hum in the ears.</summary>
    [RequireComponent(typeof(FirstPersonPlayer))]
    public class SwatLoadout : MonoBehaviour
    {
        public GameObject gunPrefab;
        public AnimationClip viewClip;
        public float reloadSeconds = 2.2f;
        public int startReserve = 120;

        void Start()
        {
            StartCoroutine(GunAudio.Warmup());
            var gun = GetComponent<PlayerGun>();
            if (gun == null) gun = gameObject.AddComponent<PlayerGun>();
            gun.reserve = startReserve;
            gun.reloadSeconds = reloadSeconds;
            gun.Acquire(gunPrefab, viewClip);

            var hum = gameObject.AddComponent<AudioSource>();
            hum.clip = GunAudio.Hum;
            hum.loop = true;
            hum.spatialBlend = 0f;
            hum.volume = 0.22f;
            hum.Play();
        }
    }
}

using HomeAlone.Combat;
using HomeAlone.Player;
using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>The way out of the Backrooms. Reach it to win. It hums faintly so a patient listener can find it.</summary>
    public class ExitZone : MonoBehaviour
    {
        public float radius = 2.4f;
        FirstPersonPlayer player;
        AudioSource hum;

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonPlayer>();
            hum = gameObject.AddComponent<AudioSource>();
            hum.clip = GunAudio.Hum;
            hum.loop = true;
            hum.spatialBlend = 1f;
            hum.pitch = 0.5f;
            hum.volume = 0.55f;
            hum.minDistance = 3f;
            hum.maxDistance = 45f;
            hum.rolloffMode = AudioRolloffMode.Linear;
            hum.Play();
        }

        void Update()
        {
            if (player == null) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Raid) return;
            Vector3 d = player.transform.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude < radius * radius) gm.Win("Salida alcanzada.");
        }
    }
}

using UnityEngine;

namespace HomeAlone.Environment
{
    /// <summary>Dying-fluorescent flicker for backrooms lights.</summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        public float baseIntensity = 2.4f;
        [Range(0f, 1f)] public float flickerChance = 0.08f;
        Light l;
        float until;
        float seed;

        void Awake() { l = GetComponent<Light>(); seed = Random.value * 100f; }

        void Update()
        {
            if (Time.time < until) { l.intensity = baseIntensity * Random.Range(0.05f, 0.7f); return; }
            l.intensity = baseIntensity * (0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 7f, seed));
            if (Random.value < flickerChance * Time.deltaTime * 6f) until = Time.time + Random.Range(0.05f, 0.35f);
        }
    }
}

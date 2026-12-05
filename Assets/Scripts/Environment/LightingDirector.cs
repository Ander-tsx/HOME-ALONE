using System.Collections;
using System.Collections.Generic;
using HomeAlone.Combat;
using UnityEngine;

namespace HomeAlone.Environment
{
    /// <summary>
    /// Mostly-dark backrooms: most fluorescents are dead, the rest flicker, and every so often the whole place blacks out
    /// completely (only the flashlight works). Christmas bulbs go out too.
    /// </summary>
    public class LightingDirector : MonoBehaviour
    {
        public static bool Blackout { get; private set; }

        public Vector2 litSeconds = new Vector2(35f, 75f);
        public Vector2 darkSeconds = new Vector2(7f, 15f);
        public Material[] bulbMaterials;

        readonly List<Light> lights = new List<Light>();
        readonly List<float> baseIntensity = new List<float>();
        Color[] bulbBase;
        Color ambientLit, fogLit;
        float ambientScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Blackout = false; }

        void Start()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) continue;
                if (l.GetComponentInParent<HomeAlone.Player.FirstPersonPlayer>() != null) continue; // flashlight & muzzle stay on
                lights.Add(l);
                baseIntensity.Add(l.intensity);
            }
            ambientLit = RenderSettings.ambientLight;
            fogLit = RenderSettings.fogColor;
            if (bulbMaterials != null)
            {
                bulbBase = new Color[bulbMaterials.Length];
                for (int i = 0; i < bulbMaterials.Length; i++) bulbBase[i] = bulbMaterials[i].GetColor("_EmissionColor");
            }
            StartCoroutine(Cycle());
        }

        void OnDestroy()
        {
            // never leave the shared material assets dark
            if (bulbMaterials != null && bulbBase != null)
                for (int i = 0; i < bulbMaterials.Length; i++) if (bulbMaterials[i] != null) bulbMaterials[i].SetColor("_EmissionColor", bulbBase[i]);
            Blackout = false;
        }

        IEnumerator Cycle()
        {
            yield return new WaitForSeconds(Random.Range(25f, 45f));
            while (true)
            {
                // power failing: stutter
                for (int i = 0; i < 6; i++) { Apply(Random.value < 0.5f ? 0.1f : 1f); yield return new WaitForSeconds(Random.Range(0.04f, 0.18f)); }
                Blackout = true;
                Apply(0f);
                GunAudio.PlayAt(GunAudio.Thud, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 0.9f, 0.45f, 0f);
                yield return new WaitForSeconds(Random.Range(darkSeconds.x, darkSeconds.y));
                // power coming back: stutter
                for (int i = 0; i < 5; i++) { Apply(Random.value < 0.5f ? 0.15f : 0f); yield return new WaitForSeconds(Random.Range(0.05f, 0.2f)); }
                Blackout = false;
                Apply(1f);
                yield return new WaitForSeconds(Random.Range(litSeconds.x, litSeconds.y));
            }
        }

        void Apply(float k)
        {
            for (int i = 0; i < lights.Count; i++)
            {
                if (lights[i] == null) continue;
                var fl = lights[i].GetComponent<FlickerLight>();
                if (fl != null) { fl.enabled = k > 0.99f; if (k <= 0.99f) lights[i].intensity = baseIntensity[i] * k; }
                else lights[i].intensity = baseIntensity[i] * k;
            }
            RenderSettings.ambientLight = ambientLit * k;
            RenderSettings.fogColor = fogLit * k;
            if (bulbMaterials != null && bulbBase != null)
                for (int i = 0; i < bulbMaterials.Length; i++) bulbMaterials[i].SetColor("_EmissionColor", bulbBase[i] * k);
        }
    }
}

using UnityEngine;

namespace HomeAlone.Environment
{
    /// <summary>
    /// Procedural snowfall. A box-shaped emitter hovers above the followed target (usually the player camera),
    /// so snow is always falling around the viewer without needing a huge particle system.
    /// </summary>
    public class SnowStorm : MonoBehaviour
    {
        public Transform follow;
        public Material material;
        public float areaSize = 36f;
        public float height = 14f;
        public float emissionRate = 2500f;
        public Vector2 wind = new Vector2(1.2f, 0.4f);
        public Vector2 fallSpeed = new Vector2(1.4f, 2.4f);
        public Vector2 flakeSize = new Vector2(0.04f, 0.1f);

        ParticleSystem ps;

        void Awake()
        {
            Build();
        }

        void Build()
        {
            var go = new GameObject("SnowParticles");
            go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = (height + 4f) / fallSpeed.x;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(flakeSize.x, flakeSize.y);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.maxParticles = 25000;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.rateOverTime = emissionRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(areaSize, 1f, areaSize);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(wind.x - 0.4f, wind.x + 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-fallSpeed.y, -fallSpeed.x);
            vel.z = new ParticleSystem.MinMaxCurve(wind.y - 0.4f, wind.y + 0.4f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.3f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material != null) renderer.sharedMaterial = material;

            // Pre-warm so snow is already falling when the match starts.
            ps.Simulate(main.startLifetime.constant, true, true);
            ps.Play();
        }

        void LateUpdate()
        {
            Transform t = follow != null ? follow : (Camera.main != null ? Camera.main.transform : null);
            if (t != null) transform.position = t.position + Vector3.up * height;
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace HomeAlone.EditorTools
{
    /// <summary>
    /// Replaces glTFast "Shader Graphs/glTF-pbr*" materials with plain URP/Lit material assets
    /// (cheaper, consistent lighting, WebGL friendly). Textures keep pointing at the imported sub-assets.
    /// </summary>
    public static class GltfMaterialConverter
    {
        public static int Convert(GameObject root, string folder, float emissionScale = 1f)
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var map = new Dictionary<Material, Material>();
            int made = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    if (m == null || !m.shader.name.Contains("glTF")) continue;
                    Material nm;
                    if (!map.TryGetValue(m, out nm))
                    {
                        nm = Make(m, lit, folder, emissionScale);
                        map[m] = nm;
                        made++;
                    }
                    ms[i] = nm;
                    changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
            AssetDatabase.SaveAssets();
            return made;
        }

        static T Get<T>(Material m, string prop, T def, System.Func<Material, string, T> getter)
        {
            return m.HasProperty(prop) ? getter(m, prop) : def;
        }

        static Material Make(Material m, Shader lit, string folder, float emissionScale)
        {
            var nm = new Material(lit);
            string safe = Regex.Replace(m.name, "[^a-zA-Z0-9_\\-]", "_");
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + safe + ".mat");

            Color diff = m.HasProperty("diffuseFactor") ? m.GetColor("diffuseFactor") : (m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : Color.white);
            nm.SetColor("_BaseColor", diff);
            Texture dt = m.HasProperty("diffuseTexture") ? m.GetTexture("diffuseTexture") : (m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : null);
            if (dt != null) nm.SetTexture("_BaseMap", dt);

            Texture nt = m.HasProperty("normalTexture") ? m.GetTexture("normalTexture") : null;
            if (nt != null) { nm.SetTexture("_BumpMap", nt); nm.SetFloat("_BumpScale", 0.7f); nm.EnableKeyword("_NORMALMAP"); }

            bool spec = m.HasProperty("specularFactor");
            if (spec)
            {
                nm.SetFloat("_WorkflowMode", 0f);
                nm.EnableKeyword("_SPECULAR_SETUP");
                nm.SetColor("_SpecColor", m.GetColor("specularFactor"));
                Texture sg = m.HasProperty("specularGlossinessTexture") ? m.GetTexture("specularGlossinessTexture") : null;
                float gloss = m.HasProperty("glossinessFactor") ? m.GetFloat("glossinessFactor") : 0.3f;
                if (sg != null) { nm.SetTexture("_SpecGlossMap", sg); nm.EnableKeyword("_SPECGLOSSMAP"); nm.SetFloat("_Smoothness", 1f); }
                else nm.SetFloat("_Smoothness", Mathf.Clamp01(gloss));
            }
            else
            {
                float metal = m.HasProperty("metallicFactor") ? m.GetFloat("metallicFactor") : 0f;
                float rough = m.HasProperty("roughnessFactor") ? m.GetFloat("roughnessFactor") : 0.7f;
                Texture mr = m.HasProperty("metallicRoughnessTexture") ? m.GetTexture("metallicRoughnessTexture") : null;
                // URP expects smoothness in alpha of the metallic map; a metallic-roughness map can't be used as-is, so use factors only.
                nm.SetFloat("_Metallic", Mathf.Min(0.6f, mr != null ? metal * 0.5f : metal));
                nm.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough));
            }

            Color em = m.HasProperty("emissiveFactor") ? m.GetColor("emissiveFactor") : Color.black;
            Texture et = m.HasProperty("emissiveTexture") ? m.GetTexture("emissiveTexture") : null;
            float strength = m.HasProperty("emissiveStrength") ? m.GetFloat("emissiveStrength") : 1f;
            if (em.maxColorComponent > 0.01f)
            {
                nm.EnableKeyword("_EMISSION");
                nm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                nm.SetColor("_EmissionColor", em * Mathf.Max(1f, strength) * emissionScale);
                if (et != null) nm.SetTexture("_EmissionMap", et);
            }

            bool doubleSided = m.HasProperty("_BUILTIN_CullMode") && m.GetFloat("_BUILTIN_CullMode") == 0f;
            nm.SetFloat("_Cull", doubleSided ? 0f : 2f);
            nm.name = safe;
            AssetDatabase.CreateAsset(nm, path);
            return nm;
        }
    }
}

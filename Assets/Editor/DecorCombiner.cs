using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HomeAlone.EditorTools
{
    /// <summary>
    /// Merges thousands of tiny decoration renderers (bulbs, ornaments, gifts, wreaths...) into a handful of meshes per
    /// (world chunk, material), saved as assets. Keeps the look, kills the draw calls: essential for WebGL.
    /// </summary>
    public static class DecorCombiner
    {
        class Key { public int cx, cz; public Material mat; }

        public static string Combine(string[] rootNames, float chunk, string skipNameContains)
        {
            var log = new System.Text.StringBuilder();
            System.IO.Directory.CreateDirectory("Assets/Generated/Decor");
            var groups = new Dictionary<string, List<CombineInstance>>();
            var mats = new Dictionary<string, Material>();
            var chunks = new Dictionary<string, Vector2Int>();
            var toRemove = new List<MeshRenderer>();
            int skipped = 0;

            foreach (var rn in rootNames)
            {
                var root = GameObject.Find(rn);
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!string.IsNullOrEmpty(skipNameContains) && r.GetComponentInParent<Transform>() != null && InNamed(r.transform, skipNameContains)) { skipped++; continue; }
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mesh = mf.sharedMesh;
                    if (!mesh.isReadable) { skipped++; continue; }
                    var ms = r.sharedMaterials;
                    int cx = Mathf.FloorToInt(r.transform.position.x / chunk), cz = Mathf.FloorToInt(r.transform.position.z / chunk);
                    for (int s = 0; s < mesh.subMeshCount && s < ms.Length; s++)
                    {
                        if (ms[s] == null) continue;
                        string key = cx + "_" + cz + "_" + ms[s].name + "_" + AssetDatabase.GetAssetPath(ms[s]).GetHashCode();
                        if (!groups.ContainsKey(key)) { groups[key] = new List<CombineInstance>(); mats[key] = ms[s]; chunks[key] = new Vector2Int(cx, cz); }
                        groups[key].Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = r.transform.localToWorldMatrix });
                    }
                    toRemove.Add(r);
                }
            }

            var holder = GameObject.Find("DecorCombined"); if (holder != null) Object.DestroyImmediate(holder);
            holder = new GameObject("DecorCombined");
            int made = 0, verts = 0;
            foreach (var kv in groups)
            {
                // split so a mesh never exceeds the 32-bit index budget we want on WebGL (keep < 60k verts per piece for 16-bit friendliness)
                var list = kv.Value; int i = 0; int part = 0;
                while (i < list.Count)
                {
                    var batch = new List<CombineInstance>(); int vc = 0;
                    while (i < list.Count && vc + list[i].mesh.vertexCount < 60000) { batch.Add(list[i]); vc += list[i].mesh.vertexCount; i++; }
                    if (batch.Count == 0) { batch.Add(list[i]); i++; }
                    var m = new Mesh { name = "Decor_" + kv.Key + "_" + part };
                    m.CombineMeshes(batch.ToArray(), true, true);
                    m.RecalculateBounds();
                    AssetDatabase.CreateAsset(m, "Assets/Generated/Decor/" + m.name + ".asset");
                    var go = new GameObject(m.name); go.transform.SetParent(holder.transform);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats[kv.Key];
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    go.isStatic = true;
                    made++; verts += m.vertexCount; part++;
                }
            }
            // remove the originals' renderers (keep colliders/lights/prefab roots intact)
            int removed = 0;
            foreach (var r in toRemove)
            {
                if (r == null) continue;
                var go = r.gameObject;
                var mf = go.GetComponent<MeshFilter>();
                Object.DestroyImmediate(r);
                if (mf != null) Object.DestroyImmediate(mf);
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1) Object.DestroyImmediate(go);
                removed++;
            }
            AssetDatabase.SaveAssets();
            log.AppendLine("combined meshes=" + made + " verts=" + verts + " renderersRemoved=" + removed + " skipped=" + skipped);
            return log.ToString();
        }

        static bool InNamed(Transform t, string part)
        {
            for (var p = t; p != null; p = p.parent) if (p.name.Contains(part)) return true;
            return false;
        }
    }
}

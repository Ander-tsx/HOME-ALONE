using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HomeAlone.EditorTools
{
    /// <summary>
    /// Scatters the Christmas decoration through the maze using LOW-POLY procedural pieces, then
    /// merges them per chunk/material (see DecorCombiner). Everything is saved in the scene.
    /// </summary>
    public static class DecorBuilder
    {
        static Mesh LowSphere(int lon, int lat)
        {
            var m = new Mesh { name = "LowSphere" + lon + "x" + lat };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int y = 0; y <= lat; y++)
                for (int x = 0; x <= lon; x++)
                {
                    float a = x * 2f * Mathf.PI / lon, b = y * Mathf.PI / lat;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(d * 0.5f); n.Add(d);
                }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * (lon + 1) + x;
                    t.AddRange(new[] { i, i + lon + 1, i + 1, i + 1, i + lon + 1, i + lon + 2 });
                }
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh LowCylinder(int sides)
        {
            var m = new Mesh { name = "LowCyl" + sides };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * 0.5f + Vector3.up); n.Add(d); v.Add(d * 0.5f + Vector3.down); n.Add(d);
            }
            for (int i = 0; i < sides; i++) { int k = i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        static Material Mat(string name, Color c, float smooth, float metal, bool emissive = false, float emis = 3f)
        {
            string path = "Assets/Materials/Decor/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emis); }
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Build()
        {
            var sb = new System.Text.StringBuilder();
            System.IO.Directory.CreateDirectory("Assets/Generated"); System.IO.Directory.CreateDirectory("Assets/Materials/Decor");
            foreach (var n in new[] { "Decor", "Decor2", "DecorCombined" }) { var o = GameObject.Find(n); if (o != null) Object.DestroyImmediate(o); }
            var rng = new System.Random(4242);
            var info = GameObject.Find("MazeInfo");
            var rooms = new List<Vector3>(); foreach (Transform t in info.transform.Find("MazeRooms")) rooms.Add(t.position);
            var dead = new List<Vector3>(); foreach (Transform t in info.transform.Find("MazeDeadEnds")) dead.Add(t.position);
            var verts = UnityEngine.AI.NavMesh.CalculateTriangulation().vertices;
            Vector3 start = info.transform.position;
            System.Func<Vector3> pick = () => { for (int i = 0; i < 30; i++) { var v = verts[rng.Next(verts.Length)]; if (Vector3.Distance(v, start) > 5f) return v; } return verts[0]; };

            var sphM = LowSphere(8, 6); AssetDatabase.CreateAsset(sphM, "Assets/Generated/LowSphere8.asset");
            var sphHi = LowSphere(12, 8); AssetDatabase.CreateAsset(sphHi, "Assets/Generated/LowSphere12.asset");
            var cylM = LowCylinder(8); AssetDatabase.CreateAsset(cylM, "Assets/Generated/LowCyl8.asset");
            var cub = GameObject.CreatePrimitive(PrimitiveType.Cube); var cubM = cub.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(cub);

            var orn = new[] { Mat("OrnRed", new Color(0.75f, 0.04f, 0.05f), 0.95f, 0.6f), Mat("OrnGold", new Color(0.9f, 0.7f, 0.2f), 0.95f, 0.9f), Mat("OrnBlue", new Color(0.1f, 0.2f, 0.75f), 0.95f, 0.6f), Mat("OrnSilver", new Color(0.85f, 0.87f, 0.9f), 0.95f, 0.9f) };
            var snow = Mat("Snow2", new Color(0.9f, 0.92f, 0.97f), 0.25f, 0f); var coal = Mat("Coal", new Color(0.03f, 0.03f, 0.03f), 0.3f, 0f);
            var carrot = Mat("Carrot", new Color(0.95f, 0.4f, 0.05f), 0.3f, 0f); var cloth = Mat("ScarfRed", new Color(0.7f, 0.05f, 0.06f), 0.2f, 0f); var twine = Mat("Twine", new Color(0.8f, 0.75f, 0.6f), 0.1f, 0f);
            var star = Mat("StarGlow", new Color(1f, 0.85f, 0.3f), 0.3f, 0f, true, 3f);
            var candy = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Decor/Candy.mat");
            var paper = new[] { Mat("PaperRed", new Color(0.7f, 0.05f, 0.07f), 0.5f, 0f), Mat("PaperGreen", new Color(0.05f, 0.4f, 0.12f), 0.5f, 0f), Mat("PaperBlue", new Color(0.1f, 0.2f, 0.65f), 0.5f, 0f), Mat("PaperWhite", new Color(0.85f, 0.85f, 0.9f), 0.5f, 0f) };
            var ribbon = Mat("Ribbon", new Color(0.9f, 0.75f, 0.2f), 0.7f, 0.6f);
            var bulbs = new Material[4]; for (int i = 0; i < 4; i++) bulbs[i] = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Decor/Bulb" + i + ".mat");
            var wreathMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Generated/Wreath.asset");
            var wreathGreen = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Decor/WreathGreen.mat"); var wreathRed = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Decor/WreathRed.mat");

            var root = new GameObject("Decor");
            System.Func<Mesh, Material, Transform, Vector3, Vector3, GameObject> prim = (m, mt, par, pos, scl) =>
            {
                var g = new GameObject("p"); g.transform.SetParent(par); g.transform.position = pos; g.transform.localScale = scl;
                g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mt; return g;
            };
            System.Func<Vector3, float, Vector3> ceilingAbove = (p, max) => { RaycastHit h; return Physics.Raycast(p + Vector3.up * 1.2f, Vector3.up, out h, max) ? h.point : Vector3.zero; };

            // trees (prefab instances stay as they are; one light in three)
            var treeP = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChristmasTree.prefab"); int trees = 0;
            System.Action<Vector3, float> tree = (p, s) =>
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(treeP, root.transform); t.transform.position = p; t.transform.rotation = Quaternion.Euler(0, rng.Next(360), 0); t.transform.localScale = Vector3.one * s;
                var tc = t.AddComponent<CapsuleCollider>(); tc.radius = 0.5f; tc.height = 2.4f; tc.center = new Vector3(0, 1.2f, 0);
                var l = t.GetComponentInChildren<Light>(); if (l != null && trees % 3 != 0) Object.DestroyImmediate(l.gameObject);
                trees++;
            };
            foreach (var r in rooms) tree(r + new Vector3(0.5f, 0, 0.5f), 1f);
            foreach (var d in dead) if (rng.NextDouble() < 0.25) tree(d, 0.8f + (float)rng.NextDouble() * 0.4f);
            tree(start + new Vector3(3f, 0, 0), 1f);

            // gifts: box + two ribbon slabs + a bow
            var gRoot = new GameObject("Gifts"); gRoot.transform.SetParent(root.transform); int gifts = 0;
            System.Action<Vector3> gift = p =>
            {
                float s = 0.3f + (float)rng.NextDouble() * 0.35f; float h = s * (0.6f + (float)rng.NextDouble() * 0.5f); float yaw = rng.Next(360);
                var pm = paper[rng.Next(4)]; var rot = Quaternion.Euler(0, yaw, 0);
                var b = prim(cubM, pm, gRoot.transform, p + Vector3.up * h * 0.5f, new Vector3(s, h, s)); b.transform.rotation = rot;
                var r1 = prim(cubM, ribbon, gRoot.transform, p + Vector3.up * h * 0.5f, new Vector3(s * 1.02f, h * 1.02f, s * 0.14f)); r1.transform.rotation = rot;
                var r2 = prim(cubM, ribbon, gRoot.transform, p + Vector3.up * h * 0.5f, new Vector3(s * 0.14f, h * 1.02f, s * 1.02f)); r2.transform.rotation = rot;
                var bw = prim(sphM, ribbon, gRoot.transform, p + Vector3.up * (h + 0.03f), new Vector3(s * 0.3f, s * 0.2f, s * 0.3f)); bw.transform.rotation = rot;
                gifts++;
            };
            foreach (var d in dead) if (rng.NextDouble() < 0.7) { int n = 1 + rng.Next(4); for (int k = 0; k < n; k++) gift(d + new Vector3((float)rng.NextDouble() * 1.6f - 0.8f, 0, (float)rng.NextDouble() * 1.6f - 0.8f)); }
            foreach (var r in rooms) for (int k = 0; k < 6; k++) gift(r + new Vector3((float)rng.NextDouble() * 5f - 2.5f, 0, (float)rng.NextDouble() * 5f - 2.5f));
            for (int i = 0; i < 200; i++) gift(pick());

            // hanging ornaments and stars
            var oRoot = new GameObject("Ornaments"); oRoot.transform.SetParent(root.transform); int on = 0, sn = 0;
            for (int i = 0; i < 600; i++)
            {
                var p = pick() + new Vector3((float)rng.NextDouble() * 2.4f - 1.2f, 0, (float)rng.NextDouble() * 2.4f - 1.2f); var c = ceilingAbove(p, 3f); if (c == Vector3.zero) continue;
                float len = 0.25f + (float)rng.NextDouble() * 0.9f, r = 0.07f + (float)rng.NextDouble() * 0.08f; Vector3 top = c + Vector3.down * 0.01f;
                prim(cylM, twine, oRoot.transform, top + Vector3.down * len * 0.5f, new Vector3(0.012f, len * 0.5f, 0.012f));
                prim(sphHi, orn[rng.Next(4)], oRoot.transform, top + Vector3.down * (len + r), Vector3.one * r * 2f); on++;
            }
            for (int i = 0; i < 90; i++)
            {
                var p = pick() + new Vector3((float)rng.NextDouble() * 2f - 1f, 0, (float)rng.NextDouble() * 2f - 1f); var c = ceilingAbove(p, 3f); if (c == Vector3.zero) continue;
                float yaw = rng.Next(360);
                var a = prim(cubM, star, oRoot.transform, c + Vector3.down * 0.55f, new Vector3(0.28f, 0.28f, 0.04f)); a.transform.rotation = Quaternion.Euler(0, yaw, 45);
                var b = prim(cubM, star, oRoot.transform, c + Vector3.down * 0.55f, new Vector3(0.28f, 0.28f, 0.04f)); b.transform.rotation = Quaternion.Euler(0, yaw, 0);
                prim(cylM, twine, oRoot.transform, c + Vector3.down * 0.27f, new Vector3(0.012f, 0.27f, 0.012f)); sn++;
            }

            // snowmen
            var sRoot = new GameObject("Snowmen"); sRoot.transform.SetParent(root.transform); int snm = 0;
            System.Action<Vector3> snowman = p =>
            {
                float s = 0.9f + (float)rng.NextDouble() * 0.5f; var g = new GameObject("Snowman"); g.transform.SetParent(sRoot.transform); g.transform.position = p; g.transform.rotation = Quaternion.Euler(0, rng.Next(360), 0);
                prim(sphHi, snow, g.transform, p + Vector3.up * 0.38f * s, Vector3.one * 0.78f * s); prim(sphHi, snow, g.transform, p + Vector3.up * 0.98f * s, Vector3.one * 0.56f * s); prim(sphHi, snow, g.transform, p + Vector3.up * 1.42f * s, Vector3.one * 0.4f * s);
                Vector3 f = g.transform.forward, rt = g.transform.right;
                prim(sphM, coal, g.transform, p + Vector3.up * 1.47f * s + f * 0.17f * s + rt * 0.07f * s, Vector3.one * 0.05f * s); prim(sphM, coal, g.transform, p + Vector3.up * 1.47f * s + f * 0.17f * s - rt * 0.07f * s, Vector3.one * 0.05f * s);
                var nose = prim(cylM, carrot, g.transform, p + Vector3.up * 1.41f * s + f * 0.26f * s, new Vector3(0.05f, 0.1f, 0.05f) * s); nose.transform.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(90, 0, 0);
                prim(cylM, coal, g.transform, p + Vector3.up * 1.66f * s, new Vector3(0.3f, 0.012f, 0.3f) * s); prim(cylM, coal, g.transform, p + Vector3.up * 1.76f * s, new Vector3(0.2f, 0.1f, 0.2f) * s);
                prim(cylM, cloth, g.transform, p + Vector3.up * 1.2f * s, new Vector3(0.42f, 0.03f, 0.42f) * s);
                for (int k = 0; k < 3; k++) prim(sphM, coal, g.transform, p + Vector3.up * (0.85f + k * 0.14f) * s + f * 0.27f * s, Vector3.one * 0.05f * s);
                var a1 = prim(cylM, twine, g.transform, p + Vector3.up * 1.0f * s + rt * 0.4f * s, new Vector3(0.02f, 0.28f, 0.02f) * s); a1.transform.rotation = g.transform.rotation * Quaternion.Euler(0, 0, -60);
                var a2 = prim(cylM, twine, g.transform, p + Vector3.up * 1.0f * s - rt * 0.4f * s, new Vector3(0.02f, 0.28f, 0.02f) * s); a2.transform.rotation = g.transform.rotation * Quaternion.Euler(0, 0, 60);
                var col = g.AddComponent<CapsuleCollider>(); col.radius = 0.4f * s; col.height = 1.7f * s; col.center = new Vector3(0, 0.85f * s, 0); snm++;
            };
            foreach (var d in dead) if (rng.NextDouble() < 0.25) snowman(d + new Vector3(0.6f, 0, 0.6f));
            foreach (var r in rooms) { snowman(r + new Vector3(-1.6f, 0, 1.2f)); snowman(r + new Vector3(1.8f, 0, -1.5f)); }

            // candy canes, wreaths, string lights on walls
            var wRoot = new GameObject("WallDecor"); wRoot.transform.SetParent(root.transform); int cn = 0, wn = 0, bn = 0, strands = 0;
            for (int i = 0; i < 220; i++)
            {
                var p = pick() + Vector3.up * 0.3f; Vector3 dir = Quaternion.Euler(0, rng.Next(360), 0) * Vector3.forward; RaycastHit hit;
                if (!Physics.Raycast(p, dir, out hit, 4f) || Mathf.Abs(hit.normal.y) > 0.3f) continue; float h = 0.7f + (float)rng.NextDouble() * 0.7f;
                var g = prim(cylM, candy, wRoot.transform, hit.point + hit.normal * 0.12f + Vector3.up * (h * 0.5f - 0.3f), new Vector3(0.05f, h * 0.5f, 0.05f));
                var hook = prim(cylM, candy, wRoot.transform, g.transform.position + Vector3.up * h * 0.5f + hit.normal * 0.05f, new Vector3(0.05f, 0.08f, 0.05f)); hook.transform.rotation = Quaternion.LookRotation(hit.normal) * Quaternion.Euler(90, 0, 0); cn++;
            }
            for (int s = 0; s < 300; s++)
            {
                var p = pick() + Vector3.up * (1.3f + (float)rng.NextDouble() * 0.7f); Vector3 dir = Quaternion.Euler(0, rng.Next(360), 0) * Vector3.forward; RaycastHit hit;
                if (!Physics.Raycast(p, dir, out hit, 4f) || Mathf.Abs(hit.normal.y) > 0.3f) continue;
                var w = prim(wreathMesh, wreathGreen, wRoot.transform, hit.point + hit.normal * 0.1f, Vector3.one); w.transform.rotation = Quaternion.LookRotation(-hit.normal);
                var bow = prim(cubM, wreathRed, wRoot.transform, w.transform.position + w.transform.up * -0.34f, new Vector3(0.2f, 0.1f, 0.05f)); bow.transform.rotation = w.transform.rotation * Quaternion.Euler(0, 0, 20); wn++;
            }
            for (int s = 0; s < 480; s++)
            {
                var p = pick() + Vector3.up * (1.5f + (float)rng.NextDouble() * 0.8f); Vector3 dir = Quaternion.Euler(0, rng.Next(360), 0) * Vector3.forward; RaycastHit hit;
                if (!Physics.Raycast(p, dir, out hit, 5f) || Mathf.Abs(hit.normal.y) > 0.3f) continue;
                Vector3 tang = Vector3.Cross(Vector3.up, hit.normal).normalized; int n = 12 + rng.Next(10); Vector3 st = hit.point + hit.normal * 0.07f - tang * 0.22f * n * 0.5f; strands++;
                for (int k = 0; k < n; k++) { prim(sphM, bulbs[(k + s) % 4], wRoot.transform, st + tang * 0.22f * k + Vector3.down * (Mathf.Sin(k * Mathf.PI / (n - 1)) * 0.3f), Vector3.one * 0.09f); bn++; }
            }
            var ld = GameObject.Find("Director").GetComponent<HomeAlone.Environment.LightingDirector>();
            var list = new List<Material>(bulbs) { star, AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Maze/Lamp.mat"), AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Maze/ExitSign.mat") };
            ld.bulbMaterials = list.ToArray();
            sb.AppendLine("trees=" + trees + " gifts=" + gifts + " ornaments=" + on + " stars=" + sn + " snowmen=" + snm + " candy=" + cn + " wreaths=" + wn + " strands=" + strands + " bulbs=" + bn);
            sb.AppendLine(DecorCombiner.Combine(new[] { "Decor" }, 32f, "ChristmasTree"));
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }
    }
}

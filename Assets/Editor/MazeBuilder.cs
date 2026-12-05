using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HomeAlone.EditorTools
{
    /// <summary>
    /// Generates a large, disorienting Backrooms maze (DFS maze + loops + open pillar rooms), chunked, with
    /// world-space UVs, saved meshes and mesh colliders. Returns start/exit and useful cell lists for decor and lights.
    /// </summary>
    public class MazeBuilder
    {
        public int cols = 32, rows = 32;
        public float cell = 3.2f, wallH = 2.7f, wallT = 0.2f;
        public int seed = 1225;
        public float loopChance = 0.16f;
        public int roomCount = 16;
        public float lampChance = 0.30f;

        // walls: vertical wall at (r,c) is between cell (r,c-1) and (r,c); horizontal at (r,c) between (r-1,c) and (r,c)
        public bool[,] vWall, hWall;
        public bool[,] pillar;
        public List<Vector3> lampPositions = new List<Vector3>();
        public List<Vector3> roomCenters = new List<Vector3>();
        public List<Vector3> deadEnds = new List<Vector3>();
        public List<Vector3> allCells = new List<Vector3>();
        public Vector3 start, exit;
        public GameObject root;

        System.Random rng;
        Material wallMat, floorMat, ceilMat, lampMat;

        public Vector3 CellCenter(int r, int c) { return new Vector3((c + 0.5f) * cell, 0f, (r + 0.5f) * cell); }

        public void GenerateOnly() { rng = new System.Random(seed); Generate(); }

        /// <summary>Shortest path (in cells) from the start room to the exit room.</summary>
        public int PathCells()
        {
            var dist = new int[rows, cols];
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) dist[r, c] = -1;
            var q = new Queue<Vector2Int>(); q.Enqueue(new Vector2Int(1, 1)); dist[1, 1] = 0;
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                int r = p.x, c = p.y;
                if (r > 0 && !hWall[r, c] && dist[r - 1, c] < 0) { dist[r - 1, c] = dist[r, c] + 1; q.Enqueue(new Vector2Int(r - 1, c)); }
                if (r < rows - 1 && !hWall[r + 1, c] && dist[r + 1, c] < 0) { dist[r + 1, c] = dist[r, c] + 1; q.Enqueue(new Vector2Int(r + 1, c)); }
                if (c > 0 && !vWall[r, c] && dist[r, c - 1] < 0) { dist[r, c - 1] = dist[r, c] + 1; q.Enqueue(new Vector2Int(r, c - 1)); }
                if (c < cols - 1 && !vWall[r, c + 1] && dist[r, c + 1] < 0) { dist[r, c + 1] = dist[r, c] + 1; q.Enqueue(new Vector2Int(r, c + 1)); }
            }
            return dist[rows - 2, cols - 2];
        }

        public void Build(Material wall, Material floor, Material ceiling, Material lamp)
        {
            wallMat = wall; floorMat = floor; ceilMat = ceiling; lampMat = lamp;
            rng = new System.Random(seed);
            Generate();
            Meshes();
        }

        void Generate()
        {
            vWall = new bool[rows, cols + 1];
            hWall = new bool[rows + 1, cols];
            pillar = new bool[rows, cols];
            for (int r = 0; r < rows; r++) for (int c = 0; c <= cols; c++) vWall[r, c] = true;
            for (int r = 0; r <= rows; r++) for (int c = 0; c < cols; c++) hWall[r, c] = true;

            // DFS (recursive backtracker, iterative)
            var seen = new bool[rows, cols];
            var stack = new Stack<Vector2Int>();
            var cur = new Vector2Int(0, 0); seen[0, 0] = true; stack.Push(cur);
            int[] dr = { -1, 1, 0, 0 }, dc = { 0, 0, -1, 1 };
            while (stack.Count > 0)
            {
                cur = stack.Peek();
                var opts = new List<int>();
                for (int d = 0; d < 4; d++)
                {
                    int nr = cur.x + dr[d], nc = cur.y + dc[d];
                    if (nr >= 0 && nr < rows && nc >= 0 && nc < cols && !seen[nr, nc]) opts.Add(d);
                }
                if (opts.Count == 0) { stack.Pop(); continue; }
                int k = opts[rng.Next(opts.Count)];
                int r2 = cur.x + dr[k], c2 = cur.y + dc[k];
                Open(cur.x, cur.y, r2, c2);
                seen[r2, c2] = true; stack.Push(new Vector2Int(r2, c2));
            }

            // loops: knock out random interior walls
            for (int r = 1; r < rows; r++) for (int c = 0; c < cols; c++) if (hWall[r, c] && rng.NextDouble() < loopChance) hWall[r, c] = false;
            for (int r = 0; r < rows; r++) for (int c = 1; c < cols; c++) if (vWall[r, c] && rng.NextDouble() < loopChance) vWall[r, c] = false;

            // open rooms with pillars
            for (int i = 0; i < roomCount; i++)
            {
                int w = 3 + rng.Next(3), h = 3 + rng.Next(3);
                int r0 = 2 + rng.Next(Mathf.Max(1, rows - h - 4)), c0 = 2 + rng.Next(Mathf.Max(1, cols - w - 4));
                for (int r = r0; r < r0 + h; r++) for (int c = c0; c < c0 + w; c++)
                {
                    if (c > c0) vWall[r, c] = false;
                    if (r > r0) hWall[r, c] = false;
                    if ((r - r0) % 2 == 1 && (c - c0) % 2 == 1) pillar[r, c] = true;
                }
                roomCenters.Add(CellCenter(r0 + h / 2, c0 + w / 2));
            }
            // start + exit rooms (3x3, open)
            OpenRoom(0, 0, 3, 3); OpenRoom(rows - 3, cols - 3, 3, 3);
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) { pillar[r, c] = false; pillar[rows - 3 + r, cols - 3 + c] = false; }
            start = CellCenter(1, 1); exit = CellCenter(rows - 2, cols - 2);

            // bookkeeping
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++)
            {
                var cc = CellCenter(r, c);
                allCells.Add(cc);
                int walls = (hWall[r, c] ? 1 : 0) + (hWall[r + 1, c] ? 1 : 0) + (vWall[r, c] ? 1 : 0) + (vWall[r, c + 1] ? 1 : 0);
                if (walls >= 3 && !pillar[r, c]) deadEnds.Add(cc);
                if (r % 2 == 0 && c % 2 == 0 && rng.NextDouble() < lampChance) lampPositions.Add(new Vector3(cc.x, wallH - 0.05f, cc.z));
            }
            lampPositions.Add(new Vector3(start.x, wallH - 0.05f, start.z));
            lampPositions.Add(new Vector3(exit.x, wallH - 0.05f, exit.z));
        }

        void Open(int r1, int c1, int r2, int c2)
        {
            if (r2 == r1 - 1) hWall[r1, c1] = false;
            else if (r2 == r1 + 1) hWall[r2, c2] = false;
            else if (c2 == c1 - 1) vWall[r1, c1] = false;
            else vWall[r1, c2] = false;
        }

        void OpenRoom(int r0, int c0, int h, int w)
        {
            for (int r = r0; r < r0 + h; r++) for (int c = c0; c < c0 + w; c++)
            {
                if (c > c0) vWall[r, c] = false;
                if (r > r0) hWall[r, c] = false;
            }
        }

        // ---------- mesh generation ----------

        class Chunk { public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int>[] tri = { new List<int>(), new List<int>(), new List<int>(), new List<int>() }; }

        void Quad(Chunk ch, int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float uvScale)
        {
            int i = ch.v.Count;
            ch.v.Add(a); ch.v.Add(b); ch.v.Add(c); ch.v.Add(d);
            for (int k = 0; k < 4; k++) ch.n.Add(normal);
            // planar world-space UVs from the dominant axis of the normal
            Vector3 an = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            foreach (var p in new[] { a, b, c, d })
            {
                Vector2 u = an.y > an.x && an.y > an.z ? new Vector2(p.x, p.z) : (an.x > an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                ch.uv.Add(u * uvScale);
            }
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(cross, normal) >= 0f) { ch.tri[sub].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            else { ch.tri[sub].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); }
        }

        void Box(Chunk ch, int sub, Vector3 min, Vector3 max, bool top, float uvScale)
        {
            Vector3 p000 = new Vector3(min.x, min.y, min.z), p100 = new Vector3(max.x, min.y, min.z), p110 = new Vector3(max.x, max.y, min.z), p010 = new Vector3(min.x, max.y, min.z);
            Vector3 p001 = new Vector3(min.x, min.y, max.z), p101 = new Vector3(max.x, min.y, max.z), p111 = new Vector3(max.x, max.y, max.z), p011 = new Vector3(min.x, max.y, max.z);
            Quad(ch, sub, p000, p100, p110, p010, Vector3.back, uvScale);
            Quad(ch, sub, p101, p001, p011, p111, Vector3.forward, uvScale);
            Quad(ch, sub, p001, p000, p010, p011, Vector3.left, uvScale);
            Quad(ch, sub, p100, p101, p111, p110, Vector3.right, uvScale);
            if (top) Quad(ch, sub, p010, p110, p111, p011, Vector3.up, uvScale);
        }

        void Meshes()
        {
            System.IO.Directory.CreateDirectory("Assets/Generated");
            root = new GameObject("Maze");
            int chunk = 8;
            float uvS = 0.5f;
            for (int cr = 0; cr < rows; cr += chunk)
                for (int cc = 0; cc < cols; cc += chunk)
                {
                    var ch = new Chunk();
                    int rEnd = Mathf.Min(rows, cr + chunk), cEnd = Mathf.Min(cols, cc + chunk);
                    for (int r = cr; r < rEnd; r++)
                        for (int c = cc; c < cEnd; c++)
                        {
                            float x0 = c * cell, x1 = (c + 1) * cell, z0 = r * cell, z1 = (r + 1) * cell;
                            Quad(ch, 1, new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), Vector3.up, uvS);
                            Quad(ch, 2, new Vector3(x0, wallH, z0), new Vector3(x1, wallH, z0), new Vector3(x1, wallH, z1), new Vector3(x0, wallH, z1), Vector3.down, uvS);
                            float t = wallT * 0.5f;
                            if (hWall[r, c]) Box(ch, 0, new Vector3(x0 - t, 0, z0 - t), new Vector3(x1 + t, wallH, z0 + t), false, uvS);
                            if (vWall[r, c]) Box(ch, 0, new Vector3(x0 - t, 0, z0 - t), new Vector3(x0 + t, wallH, z1 + t), false, uvS);
                            if (r == rows - 1 && hWall[rows, c]) Box(ch, 0, new Vector3(x0 - t, 0, z1 - t), new Vector3(x1 + t, wallH, z1 + t), false, uvS);
                            if (c == cols - 1 && vWall[r, cols]) Box(ch, 0, new Vector3(x1 - t, 0, z0 - t), new Vector3(x1 + t, wallH, z1 + t), false, uvS);
                            if (pillar[r, c]) { float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f; Box(ch, 0, new Vector3(cx - 0.3f, 0, cz - 0.3f), new Vector3(cx + 0.3f, wallH, cz + 0.3f), false, uvS); }
                        }
                    // lamp panels (emissive)
                    foreach (var lp in lampPositions)
                    {
                        int lr = Mathf.FloorToInt(lp.z / cell), lc = Mathf.FloorToInt(lp.x / cell);
                        if (lr < cr || lr >= rEnd || lc < cc || lc >= cEnd) continue;
                        Box(ch, 3, new Vector3(lp.x - 0.6f, wallH - 0.05f, lp.z - 0.3f), new Vector3(lp.x + 0.6f, wallH - 0.01f, lp.z + 0.3f), false, 1f);
                    }
                    var m = new Mesh { name = "MazeChunk_" + cr + "_" + cc, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    m.SetVertices(ch.v); m.SetNormals(ch.n); m.SetUVs(0, ch.uv);
                    m.subMeshCount = 4;
                    for (int s = 0; s < 4; s++) m.SetTriangles(ch.tri[s], s);
                    m.RecalculateBounds();
                    AssetDatabase.CreateAsset(m, "Assets/Generated/" + m.name + ".asset");
                    var go = new GameObject(m.name); go.transform.SetParent(root.transform);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { wallMat, floorMat, ceilMat, lampMat };
                    go.AddComponent<MeshCollider>().sharedMesh = m;
                    go.isStatic = true;
                }
            AssetDatabase.SaveAssets();
        }
    }
}

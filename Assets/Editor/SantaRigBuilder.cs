using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HomeAlone.EditorTools
{
    /// <summary>
    /// Builds Assets/Prefabs/Santa.prefab from santa_rig.glb (meshes pre-split into HEAD/TORSO/ARML/ARMR/LEGL/LEGR in Blender):
    /// Pelvis > Torso > Head/ArmL/ArmR and Pelvis > LegL/LegR pivots with colliders, rigid bodies and character joints.
    /// </summary>
    public static class SantaRigBuilder
    {
        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Santa/santa_rig.glb");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            log.AppendLine("materials: " + GltfMaterialConverter.Convert(inst, "Assets/Materials/Santa", 1f));

            // group renderers by segment suffix
            var segs = new Dictionary<string, List<Renderer>>();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                int i = r.name.LastIndexOf("__");
                if (i < 0) continue;
                string k = r.name.Substring(i + 2);
                if (!segs.ContainsKey(k)) segs[k] = new List<Renderer>();
                segs[k].Add(r);
            }

            // orient so the beard points to +Z, then scale and ground it
            Bounds all = Combined(inst.GetComponentsInChildren<Renderer>());
            Vector3 headC = Combined(segs["HEAD"]).center;
            Renderer beard = null;
            foreach (var r in segs["HEAD"]) if (r.name.StartsWith("Beard")) beard = r;
            if (beard != null)
            {
                Vector3 f = beard.bounds.center - headC; f.y = 0f;
                if (f.sqrMagnitude > 1e-6f) inst.transform.rotation = Quaternion.FromToRotation(f.normalized, Vector3.forward) * inst.transform.rotation;
            }
            inst.transform.localScale = inst.transform.localScale * 1.1f;
            all = Combined(inst.GetComponentsInChildren<Renderer>());
            inst.transform.position += new Vector3(-all.center.x, -all.min.y, -all.center.z);
            all = Combined(inst.GetComponentsInChildren<Renderer>());
            log.AppendLine("size " + all.size.ToString("F2"));

            var root = new GameObject("Santa");
            var agent = root.AddComponent<UnityEngine.AI.NavMeshAgent>();
            root.AddComponent<HomeAlone.Enemy.Thief>();
            int layer = LayerMask.NameToLayer("Thief");

            Bounds bLegL = Combined(segs["LEGL"]), bLegR = Combined(segs["LEGR"]), bTorso = Combined(segs["TORSO"]), bHead = Combined(segs["HEAD"]);
            Bounds bArmL = Combined(segs["ARML"]), bArmR = Combined(segs["ARMR"]);
            float hipY = Mathf.Max(bLegL.max.y, bLegR.max.y);

            var pelvis = Pivot("Pelvis", root.transform, new Vector3(0f, hipY, 0f));
            var torso = Pivot("Torso", pelvis, new Vector3(0f, hipY, 0f));
            var head = Pivot("Head", torso, new Vector3(bHead.center.x, bHead.min.y + 0.02f, bHead.center.z));
            var armL = Pivot("ArmL", torso, new Vector3(bArmL.center.x, bArmL.max.y - 0.1f, bArmL.center.z));
            var armR = Pivot("ArmR", torso, new Vector3(bArmR.center.x, bArmR.max.y - 0.1f, bArmR.center.z));
            var legL = Pivot("LegL", pelvis, new Vector3(bLegL.center.x, bLegL.max.y, bLegL.center.z));
            var legR = Pivot("LegR", pelvis, new Vector3(bLegR.center.x, bLegR.max.y, bLegR.center.z));

            Attach(segs["TORSO"], torso); Attach(segs["HEAD"], head); Attach(segs["ARML"], armL); Attach(segs["ARMR"], armR);
            Attach(segs["LEGL"], legL); Attach(segs["LEGR"], legR);

            // colliders + rigid bodies + joints
            var prb = Body(pelvis, 14f, layer);
            var pc = pelvis.gameObject.AddComponent<BoxCollider>(); pc.size = new Vector3(0.45f, 0.25f, 0.3f); pc.center = new Vector3(0f, -0.05f, 0f);
            var trb = Body(torso, 26f, layer); Box(torso, bTorso, 0.85f); Joint(trb, prb, 28f, 35f);
            var hrb = Body(head, 5f, layer); Sphere(head, bHead); Joint(hrb, trb, 35f, 55f);
            var alb = Body(armL, 4f, layer); Cap(armL, bArmL); Joint(alb, trb, 45f, 85f);
            var arb = Body(armR, 4f, layer); Cap(armR, bArmR); Joint(arb, trb, 45f, 85f);
            var llb = Body(legL, 9f, layer); Cap(legL, bLegL); Joint(llb, prb, 25f, 70f);
            var lrb = Body(legR, 9f, layer); Cap(legR, bLegR); Joint(lrb, prb, 25f, 70f);
            Object.DestroyImmediate(inst);

            var th = root.GetComponent<HomeAlone.Enemy.Thief>();
            th.patrolSpeed = 0.75f; th.investigateSpeed = 1.3f; th.chaseSpeed = 1.9f; th.sightRange = 16f; th.fieldOfView = 130f; th.eyeHeight = 1.7f; th.catchDistance = 1.3f;
            agent.radius = 0.4f; agent.height = 2f; agent.acceleration = 3f; agent.angularSpeed = 140f;
            root.AddComponent<HomeAlone.Combat.SantaBody>();
            root.AddComponent<HomeAlone.Enemy.SantaAnimator>();
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Santa.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static Bounds Combined(IEnumerable<Renderer> rs)
        {
            Bounds b = new Bounds(); bool first = true;
            foreach (var r in rs) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return b;
        }

        static Transform Pivot(string name, Transform parent, Vector3 world)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, true);
            g.transform.position = world;
            g.transform.rotation = Quaternion.identity;
            return g.transform;
        }

        static void Attach(List<Renderer> rs, Transform pivot)
        {
            foreach (var r in rs) { r.transform.SetParent(pivot, true); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        }

        static Rigidbody Body(Transform t, float mass, int layer)
        {
            var rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass; rb.isKinematic = true;
            t.gameObject.layer = layer;
            return rb;
        }

        static void Joint(Rigidbody rb, Rigidbody parent, float twist, float swing)
        {
            var j = rb.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.enablePreprocessing = false;
            j.enableProjection = true;
            j.lowTwistLimit = new SoftJointLimit { limit = -twist };
            j.highTwistLimit = new SoftJointLimit { limit = twist };
            j.swing1Limit = new SoftJointLimit { limit = swing };
            j.swing2Limit = new SoftJointLimit { limit = swing };
        }

        static void Box(Transform t, Bounds wb, float shrink)
        {
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = t.InverseTransformPoint(wb.center);
            c.size = wb.size * shrink;
        }

        static void Sphere(Transform t, Bounds wb)
        {
            var c = t.gameObject.AddComponent<SphereCollider>();
            c.center = t.InverseTransformPoint(wb.center);
            c.radius = Mathf.Max(wb.extents.x, wb.extents.y, wb.extents.z) * 0.85f;
        }

        static void Cap(Transform t, Bounds wb)
        {
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.center = t.InverseTransformPoint(wb.center);
            c.radius = Mathf.Max(0.07f, Mathf.Min(wb.size.x, wb.size.z) * 0.45f);
            c.height = Mathf.Max(c.radius * 2.2f, wb.size.y);
        }
    }
}

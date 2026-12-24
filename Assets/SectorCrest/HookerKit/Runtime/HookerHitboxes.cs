using System;
using System.Collections.Generic;
using UnityEngine;

namespace SectorCrest.HookerKit
{
    [DisallowMultipleComponent]
    public sealed class HookerHitboxes : MonoBehaviour
    {
        [Serializable] private sealed class Profile { public Shape[] shapes; }
        [Serializable] private sealed class Shape { public string label,bone,kind; public float[] xyz; public int[] indices; }
        [SerializeField] private List<HookerHitZone> zones = new List<HookerHitZone>();
        public IReadOnlyList<HookerHitZone> Zones => zones;
        private readonly List<Mesh> owned = new List<Mesh>();

        public static HookerHitboxes Build(GameObject model, bool mirrorX = true)
        {
            if (!model) throw new ArgumentNullException(nameof(model));
            var h = model.GetComponent<HookerHitboxes>();
            if (!h) h = model.AddComponent<HookerHitboxes>();
            h.BuildOrRepair(mirrorX);
            return h;
        }
        private void BuildOrRepair(bool mirrorX)
        {
            var text = Resources.Load<TextAsset>("HookerHitboxes");
            if (!text) throw new InvalidOperationException("HookerHitboxes.json not imported.");
            var profile = JsonUtility.FromJson<Profile>(text.text);
            if (profile == null || profile.shapes == null || profile.shapes.Length != 44)
                throw new InvalidOperationException("Expected 44 zones in Hooker profile.");
            var bones = new Dictionary<string,Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Bone_", StringComparison.Ordinal)) continue;
                if (bones.ContainsKey(t.name)) throw new InvalidOperationException("Duplicate Hooker bone " + t.name);
                bones[t.name] = t;
            }
            foreach (var shape in profile.shapes)
                if (!bones.ContainsKey(shape.bone)) throw new InvalidOperationException("Missing Hooker bone " + shape.bone);
            var prior = new Dictionary<string,HookerHitZone>();
            foreach (var z in GetComponentsInChildren<HookerHitZone>(true))
            {
                if (!prior.ContainsKey(z.label)) prior[z.label] = z;
                else throw new InvalidOperationException("Duplicate Hooker hitzone " + z.label);
            }
            zones.Clear();
            foreach (var shape in profile.shapes)
            {
                if (!prior.TryGetValue(shape.label, out var zone) || !zone)
                {
                    zone = new GameObject("HB_" + shape.label).AddComponent<HookerHitZone>();
                    zone.gameObject.layer = gameObject.layer;
                }
                zone.transform.SetParent(bones[shape.bone], false);
                zone.transform.localPosition = Vector3.zero; zone.transform.localRotation = Quaternion.identity;
                zone.transform.localScale = Vector3.one;
                zone.label = shape.label; zone.kind = (HookerHitKind)Enum.Parse(typeof(HookerHitKind), shape.kind);
                var mc = zone.GetComponent<MeshCollider>();
                if (!mc) mc = zone.gameObject.AddComponent<MeshCollider>();
                var mesh = new Mesh { name = "Hooker_" + shape.label };
                Vector3[] vv = new Vector3[shape.xyz.Length / 3];
                for (int i=0; i<vv.Length; i++)
                    vv[i] = new Vector3(shape.xyz[i*3] * (mirrorX ? -1 : 1), shape.xyz[i*3+1], shape.xyz[i*3+2]);
                int[] tri = (int[])shape.indices.Clone();
                if (mirrorX) for (int i=0;i<tri.Length;i+=3) { int tmp=tri[i+1];tri[i+1]=tri[i+2];tri[i+2]=tmp; }
                mesh.vertices=vv;mesh.triangles=tri;mesh.RecalculateBounds();mesh.RecalculateNormals();
                var old=mc.sharedMesh;mc.sharedMesh=mesh;mc.convex=true;mc.isTrigger=true;
                owned.Add(mesh);
                if (old && owned.Remove(old)) { if (Application.isPlaying) Destroy(old); else DestroyImmediate(old); }
                zones.Add(zone);prior.Remove(shape.label);
            }
            foreach(var stale in prior.Values)
            { if (!stale) continue; stale.gameObject.SetActive(false); if (Application.isPlaying) Destroy(stale.gameObject); else DestroyImmediate(stale.gameObject); }
        }
        // Editor persists copied collider assets; runtime only owns generated, temporary meshes.
        void OnDestroy()
        {
            if (Application.isPlaying) foreach (var m in owned) if(m) Destroy(m);
            owned.Clear();
        }
    }
}

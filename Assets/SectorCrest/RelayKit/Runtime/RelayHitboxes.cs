using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.RelayKit {
    // Separate damage zones; not a movement collider. Mesh vertices are glTF bone-local.
    [DisallowMultipleComponent]
    public sealed partial class RelayHitboxes : MonoBehaviour {
        [SerializeField] List<RelayHitZone> zones = new List<RelayHitZone>();
        public IReadOnlyList<RelayHitZone> Zones => zones;
        [SerializeField] bool mirrorX = true; // glTFast right-to-left handed conversion
        public bool MirrorX => mirrorX;
        public static string Canonical(string name) => name.Replace(":","").Replace("_","");
        public static Transform FindBone(Transform root, string sourceName) {
            string key = Canonical(sourceName);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (Canonical(t.name) == key) return t;
            return null;
        }
        public static RelayHitboxes Build(GameObject model, bool mirror = true) {
            if (!model) throw new ArgumentNullException(nameof(model));
            var h = model.GetComponent<RelayHitboxes>();
            if (!h) h = model.AddComponent<RelayHitboxes>();
            h.Rebuild(mirror); return h;
        }
        public void Rebuild(bool mirror = true) {
            Dictionary<string,Transform> bones = new Dictionary<string,Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) {
                string key = Canonical(t.name);
                if (!bones.ContainsKey(key)) bones.Add(key,t);
            }
            // Validate every shape before mutating; malformed import should not silently lose zones.
            foreach (var shape in Shapes)
                if (!bones.ContainsKey(Canonical(shape.bone))) throw new InvalidOperationException("Relay skeleton missing bone " + shape.bone);
            Dictionary<string,RelayHitZone> previous = new Dictionary<string,RelayHitZone>();
            foreach (var z in GetComponentsInChildren<RelayHitZone>(true))
                if (!previous.ContainsKey(z.Label)) previous.Add(z.Label,z);
            zones.Clear(); mirrorX = mirror;
            foreach (var shape in Shapes) {
                var bone = bones[Canonical(shape.bone)];
                if (!previous.TryGetValue(shape.label,out var zone) || !zone) {
                    var child = new GameObject("HB_" + shape.label);
                    child.layer = gameObject.layer;
                    zone = child.AddComponent<RelayHitZone>();
                }
                zone.transform.SetParent(bone,false);
                zone.transform.localPosition = Vector3.zero;
                zone.transform.localRotation = Quaternion.identity;
                zone.transform.localScale = Vector3.one;
                zone.gameObject.SetActive(true);
                var mc = zone.GetComponent<MeshCollider>();
                if (!mc) mc = zone.gameObject.AddComponent<MeshCollider>();
                if (zone.MirrorX != mirror || !mc.sharedMesh || mc.sharedMesh.name != "Relay_"+shape.label) {
                    var mesh = new Mesh { name="Relay_"+shape.label };
                    var v = new Vector3[shape.xyz.Length/3];
                    for(int i=0;i<v.Length;i++) v[i] = new Vector3(shape.xyz[i*3]*(mirror?-1f:1f),shape.xyz[i*3+1],shape.xyz[i*3+2]);
                    int[] indices = (int[])shape.indices.Clone();
                    if (mirror) for(int i=0;i<indices.Length;i+=3) { int tmp=indices[i+1]; indices[i+1]=indices[i+2]; indices[i+2]=tmp; }
                    mesh.vertices=v;mesh.triangles=indices;mesh.RecalculateBounds();mesh.RecalculateNormals();
                    mc.sharedMesh=mesh;
                }
                mc.convex=true;mc.isTrigger=true;
                zone.Bind(shape.label,shape.kind,mc,mirror);
                zones.Add(zone);previous.Remove(shape.label);
            }
            foreach (var stale in previous.Values) {
                if (!stale) continue;
                stale.gameObject.SetActive(false);
                if(Application.isPlaying) Destroy(stale.gameObject); else DestroyImmediate(stale.gameObject);
            }
        }
        sealed class Shape {
            public readonly string label,bone;
            public readonly RelayHitKind kind;
            public readonly float[] xyz;
            public readonly int[] indices;
            public Shape(string label,string bone,RelayHitKind kind,float[] xyz,int[] indices) {
                this.label=label;this.bone=bone;this.kind=kind;this.xyz=xyz;this.indices=indices;
            }
        }
    }
}

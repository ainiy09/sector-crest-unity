using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.BroodBeetleKit
{
    [DisallowMultipleComponent]
    public sealed class BroodBeetleHitboxes : MonoBehaviour
    {
        [Serializable] public sealed class Shape { public string name,bone,kind; public float[] vertices; public int[] triangles; }
        [Serializable] public sealed class Profile { public Shape[] shapes; }
        public List<BroodHitZone> zones = new List<BroodHitZone>();
        public CapsuleCollider MovementCollider;
        public const float RecommendedScale = .72f;
        public static BroodBeetleHitboxes Build(GameObject unitRoot, GameObject model, TextAsset profile, bool mirrorX = true, bool addMoveCapsule = true)
        {
            if (!unitRoot || !model || !profile) throw new ArgumentNullException("Unit root, imported model and profile required.");
            var shapes = JsonUtility.FromJson<Profile>(profile.text)?.shapes;
            if (shapes == null || shapes.Length == 0) throw new InvalidOperationException("Brood hitbox profile missing shapes.");
            var node = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Bone_", StringComparison.Ordinal))
                {
                    if (node.ContainsKey(t.name)) throw new InvalidOperationException("Duplicate bone " + t.name);
                    node[t.name] = t;
                }
            foreach (var s in shapes)
                if (!node.ContainsKey(s.bone) || s.vertices == null || s.vertices.Length < 12 || s.triangles == null || s.triangles.Length < 12)
                    throw new InvalidOperationException("Incompatible brood asset/profile: " + s.bone + "/" + s.name);
            var result=unitRoot.GetComponent<BroodBeetleHitboxes>();
            if (!result) result=unitRoot.AddComponent<BroodBeetleHitboxes>();
            if (result.zones.Count > 0) throw new InvalidOperationException("Brood hitbox set already built. Reuse/instantiate existing prefab.");
            foreach (var s in shapes)
            {
                var obj = new GameObject("BroodHB_" + s.name);
                obj.layer = unitRoot.layer; obj.transform.SetParent(node[s.bone], false);
                var v = new Vector3[s.vertices.Length/3];
                for (int i=0;i<v.Length;i++) v[i]=new Vector3(s.vertices[3*i]*(mirrorX?-1f:1f),s.vertices[3*i+1],s.vertices[3*i+2]);
                int[] tri=(int[])s.triangles.Clone();
                if (mirrorX) for (int i=0;i<tri.Length;i+=3) { int tmp=tri[i+1];tri[i+1]=tri[i+2];tri[i+2]=tmp; }
                var mesh=new Mesh {name="BroodHB_"+s.name};
                mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateBounds();mesh.RecalculateNormals();
                var mc=obj.AddComponent<MeshCollider>();
                mc.sharedMesh=mesh; mc.convex=true; mc.isTrigger=true;
                var hit=obj.AddComponent<BroodHitZone>();hit.shapeName=s.name;hit.boneName=s.bone;hit.colliderRef=mc;
                if (!Enum.TryParse(s.kind, out hit.kind)) hit.kind=BroodHitKind.Body;
                result.zones.Add(hit);
            }
            if (addMoveCapsule)
            {
                // Compact thorax footprint: legs are damage triggers, not movement obstacles.
                var go=new GameObject("BroodMovementCollider");
                go.transform.SetParent(unitRoot.transform,false); go.layer=unitRoot.layer;
                var c=go.AddComponent<CapsuleCollider>();
                float sx=Mathf.Abs(model.transform.localScale.x), sy=Mathf.Abs(model.transform.localScale.y);
                c.center=new Vector3(0,.15f*sy,0);
                c.radius=.16f*sx;c.height=.33f*sy;c.direction=1;c.isTrigger=false;
                result.MovementCollider=c;
            }
            return result;
        }
    }
}

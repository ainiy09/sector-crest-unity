using System;
using System.Collections.Generic;
using UnityEngine;

namespace SectorCrest.FullGame
{
    // Binds the pre-fit bone-local hulls to the ACTUAL game model (not the kit's separate lab).
    // No Physics colliders: the moving mesh is the authoritative damage surface in CrestAnatomy.
    internal sealed class CrestVariantHitboxes
    {
        [Serializable] sealed class Catalog { public Profile[] profiles; }
        [Serializable] sealed class Profile { public int variant; public Shape[] shapes; }
        [Serializable] sealed class Shape
        {
            public string bone,label; public int zone,accent;
            public float[] xyz; public int[] edges;
            [NonSerialized] public Mesh wire;
            [NonSerialized] public Bounds bounds;
        }
        sealed class Bound
        {
            public Shape shape; public Transform bone;
        }
        static readonly Dictionary<int,Profile> profiles=new Dictionary<int,Profile>();
        static readonly HashSet<int> warned=new HashSet<int>();
        static bool loaded;
        static Material material;
        readonly List<Bound> bound=new List<Bound>();
        public int Count=>bound.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach(var p in profiles.Values) foreach(var h in p.shapes) if(h.wire)UnityEngine.Object.Destroy(h.wire);
            if(material)UnityEngine.Object.Destroy(material);
            material=null;profiles.Clear();warned.Clear();loaded=false;
        }
        static void Load()
        {
            if(loaded)return;
            loaded=true;
            var asset=Resources.Load<TextAsset>("CrestVariantHitboxes");
            if(!asset)return;
            var catalog=JsonUtility.FromJson<Catalog>(asset.text);
            if(catalog?.profiles==null)return;
            foreach(var p in catalog.profiles)if(p?.shapes!=null)
            {
                foreach(var h in p.shapes) if(h.xyz!=null && h.xyz.Length>=3)
                {
                    h.bounds=new Bounds(new Vector3(-h.xyz[0],h.xyz[1],h.xyz[2]),Vector3.zero);
                    for(int i=3;i<h.xyz.Length;i+=3)h.bounds.Encapsulate(new Vector3(-h.xyz[i],h.xyz[i+1],h.xyz[i+2]));
                }
                profiles[p.variant]=p;
            }
        }
        static string Canonical(string name)
        {
            // glTFast sanitizes colons; allow exactly the same alphanumeric name afterward.
            var s=new System.Text.StringBuilder(name.Length);
            foreach(char c in name)if(char.IsLetterOrDigit(c))s.Append(char.ToLowerInvariant(c));
            return s.ToString();
        }
        public static CrestVariantHitboxes Bind(int variant,Transform rig,Dictionary<Transform,int> zones)
        {
            if(variant<1 || variant>12 || !rig)return null;
            Load();
            if(!profiles.TryGetValue(variant,out var profile))
            {
                if(warned.Add(variant))Debug.LogWarning("Sector Crest: missing variant hitbox profile "+variant,rig);
                return null;
            }
            var byName=new Dictionary<string,Transform>(StringComparer.Ordinal);
            // Prefer actual skin bones over equally named helper nodes.
            foreach(var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach(var bone in skin.bones)if(bone && !byName.ContainsKey(Canonical(bone.name)))byName.Add(Canonical(bone.name),bone);
            foreach(var t in rig.GetComponentsInChildren<Transform>(true))
                if(!byName.ContainsKey(Canonical(t.name)))byName.Add(Canonical(t.name),t);
            var result=new CrestVariantHitboxes();
            var missing=new HashSet<string>();
            foreach(var h in profile.shapes)
            {
                if(h.zone<0 || h.zone>=CrestAnatomy.Names.Length || h.xyz==null || h.edges==null || !byName.TryGetValue(Canonical(h.bone),out var bone))
                {missing.Add(h.bone);continue;}
                result.bound.Add(new Bound{shape=h,bone=bone});
            }
            if(missing.Count>0 && warned.Add(variant))Debug.LogWarning("Sector Crest: variant "+variant+" missing "+missing.Count+" hitbox bones: "+string.Join(", ",missing),rig);
            if(result.Count==0)return null; // A missing model must retain the old fallback.
            // Avoid pulling in a different creature's Bone_* config (e.g. brood vs healer).
            if(missing.Count==0)zones.Clear();
            foreach(var b in result.bound)zones[b.bone]=b.shape.zone;
            return result;
        }
        static Mesh Wire(Shape h)
        {
            if(h.wire)return h.wire;
            var vertices=new Vector3[h.xyz.Length/3];
            var colors=new Color[vertices.Length];
            Color color=h.accent==1?new Color(.75f,.75f,.75f):h.accent==2?new Color(1,.55f,.08f):CrestAnatomy.ZoneColor(h.zone);
            // Source profiles are glTF right-handed coordinates; all four kit builders mirror X.
            for(int i=0;i<vertices.Length;i++)
            { vertices[i]=new Vector3(-h.xyz[3*i],h.xyz[3*i+1],h.xyz[3*i+2]);colors[i]=color; }
            var mesh=new Mesh{name="Crest zone "+h.label};
            mesh.vertices=vertices;mesh.colors=colors;mesh.SetIndices(h.edges,MeshTopology.Lines,0);
            mesh.RecalculateBounds();h.wire=mesh;return mesh;
        }
        public void Draw(Camera camera,int removed)
        {
            if(!material)
            {
                var shader=Shader.Find("Hidden/Internal-Colored");if(!shader)return;
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                material.SetInt("_ZWrite",0); material.SetInt("_ZTest",8); material.SetInt("_Cull",0);
                material.renderQueue=4001;
            }
            foreach(var b in bound)
                if(b.bone && b.bone.gameObject.activeInHierarchy && (removed&(1<<b.shape.zone))==0)
                    Graphics.DrawMesh(Wire(b.shape),b.bone.localToWorldMatrix,material,0,camera);
        }
        // The fallback classifier is initialized once per surface; ray/triangle intersection still
        // tests the real baked mesh, even in this fallback. Hulls only help select the damage label.
        internal sealed class Classifier
        {
            internal struct Item { public Matrix4x4 inverse,matrix; public Bounds bounds; public int zone; }
            internal Item[] items;
            public int Classify(Vector3 point)
            {
                int zone=0;float best=float.MaxValue;
                foreach(var h in items)
                {
                    var q=h.inverse.MultiplyPoint3x4(point);
                    Vector3 clamped=h.bounds.ClosestPoint(q);
                    float distance=h.matrix.MultiplyVector(q-clamped).sqrMagnitude;
                    // Inside overlapping hull bounds, prefer the nearest fitted center.
                    float d=distance+.001f*h.matrix.MultiplyVector(q-h.bounds.center).sqrMagnitude;
                    if(d<best){best=d;zone=h.zone;}
                }
                return zone;
            }
        }
        internal Classifier BeginClassifier()
        {
            var items=new List<Classifier.Item>(bound.Count);
            foreach(var b in bound)if(b.bone)items.Add(new Classifier.Item
            {inverse=b.bone.worldToLocalMatrix,matrix=b.bone.localToWorldMatrix,bounds=b.shape.bounds,zone=b.shape.zone});
            return new Classifier{items=items.ToArray()};
        }
        public Transform ClosestBone(int zone,Vector3 point)
        {
            Transform nearest=null;float best=float.MaxValue;
            foreach(var b in bound)if(b.bone && b.shape.zone==zone)
            {
                float distance=(b.bone.position-point).sqrMagnitude;
                if(distance<best){best=distance;nearest=b.bone;}
            }
            return nearest;
        }
    }
}

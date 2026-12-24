using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Native prefabs/materials are serialized here by the explicit editor command.
    // No files are loaded from disk or imported while the game is running.
    public class CrestVisualLibrary : ScriptableObject
    {
        [Serializable] public class Entry
        {
            public string key,source;
            public GameObject prefab;
            public AnimationClip[] clips=Array.Empty<AnimationClip>();
        }
        public Entry[] entries=Array.Empty<Entry>();
        public Texture2D bomberFace,runnerFace,spitterFace;
        static CrestVisualLibrary cached;
        public static CrestVisualLibrary Current { get { if(!cached)cached=Resources.Load<CrestVisualLibrary>("SectorCrest/FullGame/VisualLibrary");return cached; } }
        public Entry Find(string key){foreach(var entry in entries)if(entry.key==key)return entry;return null;}
        // One untouched, inactive visual per common type. No recycled state from dismembered actors.
        static readonly Dictionary<string,GameObject> spare=new Dictionary<string,GameObject>();
        static readonly string[] warmIds={"enemy/grunt","enemy/bomber","enemy/runner","enemy/spitter"};
        static int next;
        static Transform stock;
        public static void BeginStock(){
            spare.Clear();next=0;
            var holder=new GameObject("Inactive enemy stock");
            holder.SetActive(false);stock=holder.transform;stock.SetParent(CrestMap.Root.transform,false);
            if(Current)CrestAnimationBank.Resolve(warmIds[0]);
        }
        public static void WarmOne(){
            if(!stock || !Current)return;
            for(int step=0;step<warmIds.Length;step++){
                string id=warmIds[next++%warmIds.Length];
                if(spare.TryGetValue(id,out var exists) && exists)continue;
                var entry=CrestAnimationBank.Resolve(id) ?? Current.Find(id);
                if(entry==null || !entry.prefab)continue;
                spare[id]=Create(entry,stock,id);return;
            }
        }
        public static GameObject Spawn(string key,Transform parent,out Entry entry)
        {
            entry=CrestAnimationBank.Resolve(key) ?? (Current?Current.Find(key):null);if(entry==null || !entry.prefab)return null;
            if(spare.TryGetValue(key,out var ready) && ready){
                spare.Remove(key);ready.transform.SetParent(parent,false);return ready;
            }
            return Create(entry,parent,key);
        }
        internal static GameObject Create(Entry entry,Transform parent,string key){
            var go=Instantiate(entry.prefab,parent,false);go.name=key;
            foreach(var collider in go.GetComponentsInChildren<Collider>(true)){collider.enabled=false;Destroy(collider);}
            foreach(var animation in go.GetComponentsInChildren<Animation>(true))animation.enabled=false;
            foreach(var animator in go.GetComponentsInChildren<Animator>(true)){animator.enabled=false;animator.applyRootMotion=false;}
            foreach(var script in go.GetComponentsInChildren<MonoBehaviour>(true))
                if(script && script.GetType().Namespace!=null && script.GetType().Namespace.StartsWith("GLTFast") && script.GetType().Name.Contains("Animation"))script.enabled=false;
            return go;
        }
        public static Bounds BoundsOf(GameObject go)
        {
            var measured=new Bounds(Vector3.zero,Vector3.zero);bool hasPoint=false;
            Matrix4x4 toLocal=go.transform.parent?go.transform.parent.worldToLocalMatrix:Matrix4x4.identity;
            var vertices=new List<Vector3>();Mesh snapshot=null;
            try
            {
                foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if(!renderer.enabled || !renderer.gameObject.activeInHierarchy)continue;
                    var matrix=toLocal*renderer.transform.localToWorldMatrix;
                    if(renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                    {
                        if(!snapshot)snapshot=new Mesh();snapshot.Clear();
                        // localBounds may include animation envelopes and is not the posed mesh.
                        // The pose helper compensates renderer scale, then the matrix applies it exactly once.
                        var reference=new CrestPoseCoordinates.Reference(skin,skin.sharedMesh);bool verified=false,manual=false;
                        CrestPoseCoordinates.BakeVerified(skin,snapshot,reference,ref verified,ref manual);vertices.Clear();snapshot.GetVertices(vertices);
                        foreach(var vertex in vertices)Include(ref measured,ref hasPoint,matrix.MultiplyPoint3x4(vertex));
                    }
                    else
                    {
                        var filter=renderer.GetComponent<MeshFilter>();
                        var bounds=filter && filter.sharedMesh?filter.sharedMesh.bounds:renderer.localBounds;
                        for(int corner=0;corner<8;corner++)Include(ref measured,ref hasPoint,matrix.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1))));
                    }
                }
            }
            finally{if(snapshot)Destroy(snapshot);}
            if(!hasPoint)throw new InvalidOperationException("No visible model vertices: "+go.name);
            return measured;
        }
        static void Include(ref Bounds bounds,ref bool initialized,Vector3 point)
        {if(!initialized){bounds=new Bounds(point,Vector3.zero);initialized=true;}else bounds.Encapsulate(point);}
        public static GameObject Fit(GameObject model,Transform parent,float size,bool height,bool feet,Bounds? poseBounds=null)
        {
            var holder=new GameObject("ModelFit");holder.transform.SetParent(parent,false);model.transform.SetParent(holder.transform,false);
            var bounds=poseBounds??BoundsOf(model);float extent=height?bounds.size.y:Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            if(!float.IsFinite(extent) || extent<.001f)throw new InvalidOperationException("Invalid model dimensions: "+model.name);
            float factor=size/extent;holder.transform.localScale=Vector3.one*factor;
            holder.transform.localPosition=new Vector3(-bounds.center.x,feet?-bounds.min.y:-bounds.center.y,-bounds.center.z)*factor;
            return holder;
        }
        public static Transform Bone(Transform root,string name)
        {foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name==name || t.name.EndsWith(":"+name))return t;return null;}
    }
}

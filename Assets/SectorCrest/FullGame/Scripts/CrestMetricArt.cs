using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.FullGame
{
    // Cosmetic metre-space anchor. The logical parent owns lifetime and pose, not scale.
    // The render hierarchy lives at a unit-scale scene root: no avatar/bone/session scale
    // can multiply a tiny imported model, even while the parent is rotated or reparented.
    [DefaultExecutionOrder(10000)]
    public sealed class CrestMetricArt : MonoBehaviour
    {
        public enum Origin { Center, Ground, Preserve }
        Transform visual;
        bool cameraHidden;
        static readonly HashSet<string> reported=new HashSet<string>();
        public Transform Visual => visual;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetReports(){reported.Clear();}
        public static GameObject MakeRoot(string name)
        {
            var root=new GameObject(name+" [metric visual]");
            root.layer=2;
            root.SetActive(false);
            return root;
        }
        public static CrestMetricArt Bind(Transform anchor,Transform root)
        {
            if(!anchor||!root)return null;
            var follower=anchor.gameObject.AddComponent<CrestMetricArt>();
            follower.visual=root;
            follower.Sync();
            return follower;
        }
        public void SetCameraHidden(bool hidden){cameraHidden=hidden;Sync();}
        public void Sync()
        {
            if(!visual)return;
            visual.SetPositionAndRotation(transform.position,transform.rotation);
            visual.localScale=Vector3.one;
            bool show=isActiveAndEnabled&&!cameraHidden;
            if(visual.gameObject.activeSelf!=show)visual.gameObject.SetActive(show);
        }
        void LateUpdate(){Sync();}
        void OnEnable(){Sync();}
        void OnDisable(){if(visual)visual.gameObject.SetActive(false);}
        void OnDestroy(){if(visual){visual.gameObject.SetActive(false);Destroy(visual.gameObject);}}
        public static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
        public static void Reject(string name,Vector3 size,string why)
        {
            if(reported.Add(name+"/"+why))Debug.LogWarning("[SC metric art] "+name+" rejected: "+why+" ("+size.ToString("F4")+" m). Using safe fallback or no model.");
        }
        public static Renderer[] MeshRenderers(GameObject model)
        {
            var list=new List<Renderer>();
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if(r is SkinnedMeshRenderer skin && skin.sharedMesh){list.Add(r);continue;}
                if(r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)list.Add(r);
            }
            return list.ToArray();
        }
        static bool Points(Transform frame,Renderer[] renderers,List<Vector3> corners,out Bounds bounds)
        {
            bounds=new Bounds(Vector3.zero,Vector3.zero);corners.Clear();
            if(!frame||renderers==null||renderers.Length==0)return false;
            Matrix4x4 toLocal=frame.worldToLocalMatrix;
            foreach(var rr in renderers)
            {
                if(!rr)continue;
                Bounds b;
                if(rr is SkinnedMeshRenderer skin && skin.sharedMesh)b=skin.localBounds;
                else if(rr.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh)b=filter.sharedMesh.bounds;
                else continue;
                Matrix4x4 matrix=toLocal*rr.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    Vector3 p=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1f:1f,(i&2)==0?-1f:1f,(i&4)==0?-1f:1f)));
                    if(!Finite(p))return false;
                    if(corners.Count==0)bounds=new Bounds(p,Vector3.zero);
                    else bounds.Encapsulate(p);
                    corners.Add(p);
                }
            }
            return corners.Count>0&&Finite(bounds.size)&&bounds.size.sqrMagnitude>0;
        }
        static float Span(Vector3 v)=>Mathf.Max(v.x,Mathf.Max(v.y,v.z));
        static float Diameter(List<Vector3> corners,Vector3 center)
        {
            float squared=0;
            foreach(var p in corners)squared=Mathf.Max(squared,(p-center).sqrMagnitude);
            return 2*Mathf.Sqrt(squared);
        }
        // Normalize the actual imported mesh hierarchy while the detached root is still
        // inactive and identity. The separate fitting transform preserves import matrices.
        // Cap circumdiameter, not merely the axis-aligned maximum at one rotation.
        public static bool Fit(string title,Transform root,Transform fitting,Renderer[] renderers,float target,float cap,Origin origin,bool height=false)
        {
            if(!root||root.parent||!fitting||fitting.parent!=root||!float.IsFinite(target)||target<=0||cap<target)return false;
            root.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            root.localScale=Vector3.one;
            fitting.localPosition=Vector3.zero;fitting.localRotation=Quaternion.identity;fitting.localScale=Vector3.one;
            var corners=new List<Vector3>(renderers.Length*8);
            if(!Points(root,renderers,corners,out var original)){Reject(title,Vector3.zero,"missing or nonfinite mesh bounds");return false;}
            float span=height?original.size.y:Span(original.size);
            float diameter=Diameter(corners,original.center);
            if(!float.IsFinite(span)||!float.IsFinite(diameter)||span<1e-8f||diameter<1e-8f){Reject(title,original.size,"invalid dimensions");return false;}
            float scale=Mathf.Min(target/span,cap/diameter);
            if(!float.IsFinite(scale)||scale<1e-12f||scale>1e8f){Reject(title,original.size,"unstable scale");return false;}
            Vector3 center=origin==Origin.Preserve?Vector3.zero:original.center;
            if(origin==Origin.Ground)center.y=original.min.y;
            fitting.localScale=Vector3.one*scale;
            fitting.localPosition=-center*scale;
            if(!Points(root,renderers,corners,out var final) ||
                Span(final.size)>cap+.002f || Diameter(corners,final.center)>cap+.002f ||
                (origin==Origin.Ground&&Mathf.Abs(final.min.y)>.003f) ||
                (origin==Origin.Center&&final.center.sqrMagnitude>.000009f) ||
                (origin==Origin.Preserve&&final.center.magnitude>cap))
            {Reject(title,final.size,"post-fit world-metre bound / pivot");return false;}
            if((height?final.size.y:Span(final.size))<target*.45f){Reject(title,final.size,"post-fit model too small");return false;}
            return true;
        }
        public static bool TryWorldSize(Transform root,Renderer[] renderers,out Vector3 size,out float diameter)
        {
            var corners=new List<Vector3>(renderers.Length*8);
            if(!root||root.parent||(root.lossyScale-Vector3.one).sqrMagnitude>.000001f||!Points(root,renderers,corners,out var bounds)){size=Vector3.zero;diameter=0;return false;}
            size=bounds.size;diameter=Diameter(corners,bounds.center);
            return Finite(size)&&float.IsFinite(diameter);
        }
        public static void Sanitize(GameObject model)
        {
            foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            foreach(var c in model.GetComponentsInChildren<Collider>(true)){c.enabled=false;Destroy(c);}
            foreach(var rb in model.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.detectCollisions=false;Destroy(rb);}
            foreach(var a in model.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in model.GetComponentsInChildren<Animation>(true))a.enabled=false;
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))
            {r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
        }
    }
}

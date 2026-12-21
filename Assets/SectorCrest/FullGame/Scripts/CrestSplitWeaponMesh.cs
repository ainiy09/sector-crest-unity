using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // Artist-authored alternative mesh banks are optional. Original assets, materials and muzzle
    // anchors remain intact. The four named markers let us align an FBX regardless of importer axes.
    internal static class CrestSplitWeaponMesh
    {
        static readonly Dictionary<string,float> axialSize=new Dictionary<string,float>
        {
            {"shmel",.57f},{"grom",.76f},{"impuls",.75f},{"razlom",.795f},{"relsa",.865f},
            {"vihr",.79f},{"granit",.69f},{"peklo",.755f},{"plazmator",.725f},
            {"kriostaz",.72f},{"grozovoy-kontur",.73f}
        };
        static readonly Dictionary<string,float> mirrorCache=new Dictionary<string,float>();
        internal static Transform TryBind(string id,Transform model)
        {
            if(!axialSize.TryGetValue(id,out var length))return null;
            var prefab=Resources.Load<GameObject>("SectorCrest/FullGame/ReloadParts/"+id);
            if(!prefab)return null;
            var previous=model.GetComponentsInChildren<MeshRenderer>(true);
            if(previous.Length==0)return null;
            var reflection=CrestVisualFactory.Group(model,"CrestSplitVisual",Vector3.zero);
            var frame=CrestVisualFactory.Group(reflection,"CrestSplitFrame",Vector3.zero);
            var art=Object.Instantiate(prefab,frame,false).transform;
            art.gameObject.SetActive(true);
            var zero=CrestVisualLibrary.Bone(art,"CrestOrigin");
            var x=CrestVisualLibrary.Bone(art,"CrestAxisX");
            var y=CrestVisualLibrary.Bone(art,"CrestAxisY");
            var z=CrestVisualLibrary.Bone(art,"CrestAxisZ");
            var module=CrestVisualLibrary.Bone(art,"ReloadModule");
            var body=CrestVisualLibrary.Bone(art,"MeshBody");
            if(!body)body=CrestVisualLibrary.Bone(art,"Body");
            if(!zero || !x || !y || !z || !module || !body ||
                !module.GetComponentInChildren<MeshRenderer>(true) || !body.GetComponentInChildren<MeshRenderer>(true))
                return Abandon(reflection,id,"missing registration markers or body/module");
            Vector3 p=frame.InverseTransformPoint(zero.position);
            Vector3 dx=frame.InverseTransformPoint(x.position)-p,dy=frame.InverseTransformPoint(y.position)-p,dz=frame.InverseTransformPoint(z.position)-p;
            if(dz.sqrMagnitude<1e-8f || Mathf.Abs(dx.magnitude/dz.magnitude-1)>.02f || Mathf.Abs(dy.magnitude/dz.magnitude-1)>.02f ||
                Mathf.Abs(Vector3.Dot(dy.normalized,dz.normalized))>.02f)
                return Abandon(reflection,id,"non-uniform registration markers");
            float scale=length/dz.magnitude;
            frame.localRotation=Quaternion.Inverse(Quaternion.LookRotation(dz,dy));
            frame.localScale=Vector3.one*scale;
            frame.localPosition=-(frame.localRotation*(p*scale));

            // Some FBX exporters change coordinate handedness. Resolve lateral reflection by
            // comparing the same model against existing upright geometry, once per id.
            if(!mirrorCache.TryGetValue(id,out float side))
            {
                float markerSide=Vector3.Dot(Vector3.Cross(dy,dz),dx)>=0?1:-1;
                var source=Voxels(previous,model,false);
                var replacements=art.GetComponentsInChildren<MeshRenderer>(true);
                var a=Voxels(replacements,model,false);
                var b=Voxels(replacements,model,true);
                if(source.Count>10 && a.Count>10)
                {
                    float same=Agreement(source,a),reflected=Agreement(source,b);
                    if(Mathf.Max(same,reflected)<.40f)return Abandon(reflection,id,"large silhouette mismatch");
                    side=Mathf.Abs(same-reflected)<.012f?markerSide:(same>reflected?1:-1);
                }
                else side=markerSide;
                mirrorCache[id]=side;
            }
            reflection.localScale=new Vector3(side,1,1);
            Material[] finish=previous[0].sharedMaterials;
            if(finish.Length==0 || !finish[0])return Abandon(reflection,id,"missing original material");
            foreach(var r in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter=r.GetComponent<MeshFilter>();
                if(!filter || !filter.sharedMesh)continue;
                r.gameObject.layer=previous[0].gameObject.layer;
                r.shadowCastingMode=previous[0].shadowCastingMode;r.receiveShadows=previous[0].receiveShadows;
                var material=new Material[filter.sharedMesh.subMeshCount];
                for(int i=0;i<material.Length;i++)
                {
                    bool cutCap=i>0 && (id=="impuls" || id=="grom" || id=="granit" || id=="peklo");
                    material[i]=cutCap?CrestVisualFactory.Paint(0x2d353d):finish[Mathf.Min(i,finish.Length-1)];
                }
                r.sharedMaterials=material;
            }
            foreach(var r in previous)r.enabled=false;
            return module;
        }
        static Transform Abandon(Transform root,string id,string why)
        {
            root.gameObject.SetActive(false);Object.Destroy(root.gameObject);
            Debug.LogWarning("Sector Crest reload mesh "+id+": "+why+"; original model kept.");
            return null;
        }
        static HashSet<Vector3Int> Voxels(IEnumerable<MeshRenderer> renderers,Transform frame,bool flipX)
        {
            var set=new HashSet<Vector3Int>();
            foreach(var r in renderers)
            {
                var f=r.GetComponent<MeshFilter>();
                if(!f || !f.sharedMesh || !f.sharedMesh.isReadable)continue;
                var matrix=frame.worldToLocalMatrix*f.transform.localToWorldMatrix;
                foreach(var vert in f.sharedMesh.vertices)
                {
                    Vector3 q=matrix.MultiplyPoint3x4(vert)*64f;
                    set.Add(new Vector3Int(Mathf.RoundToInt(flipX?-q.x:q.x),Mathf.RoundToInt(q.y),Mathf.RoundToInt(q.z)));
                }
            }
            return set;
        }
        static float Agreement(HashSet<Vector3Int> original,HashSet<Vector3Int> candidate)
        {
            int overlap=0;
            foreach(var v in candidate)
                if(original.Contains(v) || original.Contains(v+Vector3Int.right) || original.Contains(v+Vector3Int.left))
                    overlap++;
            return (float)overlap/Mathf.Max(candidate.Count,original.Count);
        }
    }
}

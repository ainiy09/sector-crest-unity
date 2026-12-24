using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // One posed surface per renderer, shared by every pellet in a frame.
    public sealed class CrestAnatomy : MonoBehaviour
    {
        public struct Hit
        {
            public float distance;
            public Vector3 point;
            public int zone;public bool reservoir;
            public CrestEnemy enemy;
            public Collider other;
        }
        public static readonly string[] Names={"Корпус","Голова","Левая рука","Правая рука","Левая нога","Правая нога","Левое крыло","Правое крыло","Щит","Лапа 1","Лапа 2","Лапа 3","Лапа 4","Лапа 5","Лапа 6","Лапа 7","Лапа 8","Внешняя левая рука"};
        static readonly Color[] palette={Color.cyan,Color.red,Color.yellow,Color.green,new Color(1,.4f,0),Color.magenta,Color.yellow,Color.green,Color.white,Color.yellow,Color.green,Color.magenta,Color.blue,new Color(.62f,.35f,1),Color.white,new Color(1,.7f,.25f),new Color(.2f,.75f,1),new Color(.8f,.3f,1)};
        public static Color ZoneColor(int zone)=>palette[Mathf.Clamp(zone,0,palette.Length-1)];
        public const int MultiLegMask=0x1FE00;
        public static bool IsLegZone(int zone)=>zone==4 || zone==5 || (zone>=9 && zone<=16);
        public sealed class Surface
        {
            public Renderer renderer;
            public SkinnedMeshRenderer skin;
            public Mesh baked,original,cut,overlay,woundMesh;
            public CrestWoundGeometry.Patch woundPatch; public GameObject woundObject; public Renderer woundRenderer;
            public int[] weld; public Vector3[] woundVertices; public bool dynamicWound;
            public int[][] triangles;
            public int[][] regions;
            public int frame=-1,constant;
            public Vector3[] vertices,restPoints;public float tankOffset;
            public MeshCollider query;
            public MeshFilter proxy;
            public int overlayMask=-1;
            public int[] mapping;
            internal CrestPoseCoordinates.Reference poseReference;
            public bool poseVerified,poseManual;
            public Vector3[] display;
            public void Pose()
            {
                if(frame==Time.frameCount)return;
                frame=Time.frameCount;
                if(skin)
                {
                    if(poseReference==null)poseReference=new CrestPoseCoordinates.Reference(skin,original);
                    CrestPoseCoordinates.BakeVerified(skin,baked,poseReference,ref poseVerified,ref poseManual);
                    baked.RecalculateBounds();vertices=baked.vertices;
                }
            }
        }
        readonly List<Surface> surfaces=new List<Surface>();
        readonly Dictionary<Transform,int> zones=new Dictionary<Transform,int>();
        CrestEnemy actor;
        int removed,emitted;
        Transform rig;
        bool wholeBody;
        CrestVariantHitboxes variantHitboxes;
        internal Transform VariantHitBone(int zone,Vector3 point)=>variantHitboxes?.ClosestBone(zone,point);
        static readonly List<GameObject> pieces=new List<GameObject>();
        static Material debugMaterial;
        public static void ClearPieces(){foreach(var g in pieces)if(g)Destroy(g);pieces.Clear();CrestGoreFx.ClearAll();}
        public void Setup(CrestEnemy enemy,Transform model,Transform shield,GameObject disguise)
        {
            actor=enemy;rig=model;wholeBody=actor.Id.StartsWith("mimic",System.StringComparison.Ordinal);
            
            foreach(var t in rig.GetComponentsInChildren<Transform>(true))
            {
                string n=t.name.Replace("mixamorig","").Replace(":","");int z=0;
                if(n=="Head" || n=="Neck" || n=="sk-part-head")z=1;
                if(n=="LeftArm" || n=="sk-part-armLeft")z=2;
                if(n=="RightArm" || n=="sk-part-armRight")z=3;
                if(n=="LeftUpLeg" || n=="sk-part-legLeft")z=4;
                if(n=="RightUpLeg" || n=="sk-part-legRight")z=5;
                if(actor.Id=="biohead")z=n=="Bone_004"?6:n=="Bone_002"?7:0;
                if(actor.Id=="venom" && actor.Phase.Value==2)
                    z=n=="Bone_050"?1:n=="Bone_045"?2:n=="Bone_049"?3:n=="Bone_007"?4:n=="Bone_011"?5:0;
                if(n.StartsWith("Bone_"))
                {
                    var skeleton=actor.Data["skeleton"];int k=9;
                    foreach(var chain in skeleton["legs"].Items){foreach(var bone in chain.Items)if(n==bone.S() && k<=16)z=k;k++;}
                    if(n==skeleton["head"].S())z=1;
                    foreach(var bone in skeleton["head"].Items)if(n==bone.S())z=1;
                }
                if(z!=0 && !wholeBody)zones[t]=z;
            }
            int profile=actor.Variant.Value>0?actor.Variant.Value:CrestRoster.Slot(actor.Id);
            if(!wholeBody && profile>0 && actor.Extra!=null)variantHitboxes=CrestVariantHitboxes.Bind(profile,rig,zones);
            // The shield is now physically parented to RightHand, underneath the body rig.
            // Exclude the whole mount subtree from body (including the grip) and register
            // its actual independent surface exactly once in zone 8.
            Register(rig,-1,shield);if(shield)Register(shield,8);if(disguise)Register(disguise.transform,0);
        }
        int Zone(Transform t)
        {
            if(wholeBody)return 0;
            for(;t && t!=rig.parent;t=t.parent)if(zones.TryGetValue(t,out int z))return z;
            return actor.Id=="biohead"?1:0;
        }
        void Register(Transform parent,int forced,Transform exclude=null)
        {
            foreach(var r in parent.GetComponentsInChildren<Renderer>(true))
            {
                if(exclude && (r.transform==exclude || r.transform.IsChildOf(exclude)))continue;
                var skin=r as SkinnedMeshRenderer;var filter=r.GetComponent<MeshFilter>();
                Mesh mesh=skin?skin.sharedMesh:filter?filter.sharedMesh:null;if(!mesh)continue;
                var s=new Surface{renderer=r,skin=skin,original=mesh,constant=forced>=0?forced:Zone(r.transform)};
                if(skin)s.baked=new Mesh();
                else if(mesh.isReadable)s.vertices=mesh.vertices;
                else
                {
                    // Static read-protected imports (shield, disguised pickup) can still be raycast using their mesh.
                    var child=new GameObject("Surface query");child.layer=2;child.transform.SetParent(r.transform,false);
                    var query=child.AddComponent<MeshCollider>();query.sharedMesh=mesh;query.enabled=false;
                    s.query=query;
                }
                surfaces.Add(s);
            }
        }
        // Interpolate the impact back into the unposed mesh, so a moving arm or back hit cannot trigger the tank.
        bool Reservoir(Surface s,int a,int b,int c,float u,float w,Vector3 point)
        {
            if(actor.Id!="bomber")return false;
            if(s.original.isReadable){
                if(s.restPoints==null){
                    s.restPoints=s.original.vertices;
                    // Mirrored X on glTFast. Detect the side using the crown of the supplied 7812-vertex rig.
                    if(s.restPoints.Length==7812){
                        var top=s.restPoints[0];
                        foreach(var pt in s.restPoints)if(pt.y>top.y)top=pt;
                        s.tankOffset=Mathf.Sign(top.x-s.original.bounds.center.x)*.02737f;
                    }
                }
                var verts=s.restPoints;
                Vector3 v=verts[a]*(1-u-w)+verts[b]*u+verts[c]*w;
                var bounds=s.original.bounds;
                float h=bounds.size.y;
                if(h>.001f){
                    float x=(v.x-bounds.center.x)/h,y=(v.y-bounds.min.y)/h,z=(v.z-bounds.center.z)/h;
                    x-=s.tankOffset;
                    return z>.079f && x*x/.00754f+(y-.67f)*(y-.67f)/.00878f<=1;
                }
            }
            var local=actor.transform.InverseTransformDirection(point-actor.transform.position)/Mathf.Max(.1f,actor.Height);
            return local.z>.075f && local.x*local.x/.011f+(local.y-.17f)*(local.y-.17f)/.0064f<=1;
        }
        static readonly Dictionary<(Mesh,int,int,int,int),(int[][] triangles,int[][] regions)> topology=
            new Dictionary<(Mesh,int,int,int,int),(int[][],int[][])>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTopology()=>topology.Clear();
        void Prepare(Surface s)
        {
            s.Pose();if(s.triangles!=null)return;
            var key=(s.original,actor.Kind.Value,actor.Phase.Value,actor.Variant.Value,s.constant);
            bool reusable=s.skin && s.original.isReadable;
            if(reusable && topology.TryGetValue(key,out var saved)){
                s.triangles=saved.triangles;s.regions=saved.regions;return;
            }
            Mesh source=s.original.isReadable?s.original:s.skin?s.baked:s.original;
            s.triangles=new int[source.subMeshCount][];s.regions=new int[source.subMeshCount][];
            int[] labels=null;
            if(s.skin && s.constant!=8 && !wholeBody && zones.Count>0)
            {
                labels=new int[s.vertices.Length];var bones=s.skin.bones;
                var weights=s.original.isReadable?s.original.boneWeights:null;
                if(weights!=null && weights.Length==labels.Length)
                {
                    int[] ids=new int[bones.Length];for(int i=0;i<ids.Length;i++)ids[i]=Zone(bones[i]);
                    var stavenRest=actor.Id=="shield-heavy"?s.original.vertices:null;
                    for(int i=0;i<labels.Length;i++)
                    {
                        var w=weights[i];int best=w.boneIndex0;float value=w.weight0;
                        if(w.weight1>value){best=w.boneIndex1;value=w.weight1;}
                        if(w.weight2>value){best=w.boneIndex2;value=w.weight2;}
                        if(w.weight3>value)best=w.boneIndex3;
                        if(best>=0 && best<ids.Length)labels[i]=ids[best];
                        // On this inspected GLB, lower lateral panels of the head shell
                        // carry shoulder weights. Correct only the plate's bind-pose edge,
                        // not arms/torso; ray intersection remains on the actual posed mesh.
                        if(stavenRest!=null && labels[i]!=1 && labels[i]!=4 && labels[i]!=5 &&
                           CrestStavenArmor.HeadPlate(stavenRest[i],s.original.bounds))labels[i]=1;
                    }
                }
                else if(variantHitboxes!=null)
                {
                    // Read-protected variant import: classify against fitted bone-local hull extents
                    // in the actual initial pose, rather than borrowing another creature's skeleton.
                    var classifier=variantHitboxes.BeginClassifier();
                    for(int i=0;i<labels.Length;i++)
                        labels[i]=classifier.Classify(s.renderer.transform.TransformPoint(s.vertices[i]));
                }
                else
                {
                    // For read-protected legacy imports, classify the posed vertices by adjacent bone segments.
                    var a=new List<Vector3>();var b=new List<Vector3>();var ids=new List<int>();
                    foreach(var bone in bones)if(bone)
                    {
                        a.Add(bone.position);b.Add(bone.childCount>0?bone.GetChild(0).position:bone.position);ids.Add(Zone(bone));
                    }
                    for(int i=0;i<labels.Length;i++)
                    {
                        Vector3 point=s.renderer.transform.TransformPoint(s.vertices[i]);float best=float.MaxValue;
                        for(int j=0;j<a.Count;j++)
                        {
                            var d=b[j]-a[j];float f=Mathf.Clamp01(Vector3.Dot(point-a[j],d)/Mathf.Max(.000001f,d.sqrMagnitude));
                            float dist=(point-a[j]-d*f).sqrMagnitude;if(dist<best){best=dist;labels[i]=ids[j];}
                        }
                    }
                }
            }
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                int[] tri=s.triangles[sub]=source.GetTriangles(sub);int[] parts=s.regions[sub]=new int[tri.Length/3];
                for(int k=0;k<tri.Length;k+=3)
                {
                    int z=s.constant;
                    if(labels!=null){int x=labels[tri[k]],y=labels[tri[k+1]],v=labels[tri[k+2]];z=y==v?y:x;}
                    parts[k/3]=z;
                }
            }
            if(reusable)topology[key]=(s.triangles,s.regions);
        }
        bool Visible(Surface s)=>s.renderer && s.renderer.gameObject.activeInHierarchy && (s.renderer.enabled || s.proxy) && (s.constant!=8 || actor.Shield.Value>0);
        public bool Trace(Ray ray,float limit,out Hit hit)
        {
            if(actor && (actor.Id=="shield" || actor.Id=="shield-heavy"))
            {
                var view=actor.GetComponent<CrestEnemyAppearance>();
                if(view && view.PrepareStavenTrace())PoseChanged();
            }
            hit=new Hit{distance=limit};bool found=false;
            foreach(var s in surfaces)
            {
                if(!Visible(s))continue;
                var bounds=s.renderer.bounds;bounds.Expand(.18f);
                if(s.skin){
                    // Imported bind-pose bounds may omit animated extremities.
                    bounds.Encapsulate(new Bounds(actor.transform.position,Vector3.one*actor.Height*2.6f));
                    if(!bounds.IntersectRay(ray,out float broad) || broad>hit.distance)continue;
                    s.Pose();
                    if(s.vertices.Length==0)continue;
                    var localRay=new Ray(s.skin.transform.InverseTransformPoint(ray.origin),s.skin.transform.InverseTransformVector(ray.direction));
                    if(!s.baked.bounds.IntersectRay(localRay))continue;
                }
                if(!bounds.IntersectRay(ray,out float near) || near>hit.distance)continue;
                if(s.query)
                {
                    s.query.enabled=true;
                    // Read-protected shield assets use their real mesh as a temporary
                    // query collider; synchronize the just-posed hand/plate transform.
                    if(s.constant==8)Physics.SyncTransforms();
                    try{if(s.query.Raycast(ray,out var exact,hit.distance)){found=true;hit=new Hit{enemy=actor,zone=s.constant,point=exact.point,distance=exact.distance};}}
                    finally{s.query.enabled=false;}
                    continue;
                }
                Prepare(s);var tr=s.renderer.transform;
                var origin=tr.InverseTransformPoint(ray.origin);var direction=tr.InverseTransformVector(ray.direction);
                for(int j=0;j<s.triangles.Length;j++)
                {
                    var tri=s.triangles[j];var v=s.vertices;
                    for(int i=0;i<tri.Length;i+=3)
                    {
                        int zone=s.regions[j][i/3];if((removed&(1<<zone))!=0)continue;
                        var a=v[tri[i]];var e1=v[tri[i+1]]-a;var e2=v[tri[i+2]]-a;
                        var p=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,p);if(Mathf.Abs(det)<1e-12f)continue;
                        var t=origin-a;float u=Vector3.Dot(t,p)/det;if(u<0 || u>1)continue;
                        var q=Vector3.Cross(t,e1);float w=Vector3.Dot(direction,q)/det;if(w<0 || w+u>1)continue;
                        float dist=Vector3.Dot(e2,q)/det;if(dist<0 || dist>=hit.distance)continue;
                        found=true;hit=new Hit{enemy=actor,zone=zone,point=ray.GetPoint(dist),distance=dist,reservoir=zone==0 && Reservoir(s,tri[i],tri[i+1],tri[i+2],u,w,ray.GetPoint(dist))};
                    }
                }
            }
            return found;
        }
        public static List<Hit> Cast(Vector3 origin,Vector3 direction,float range,Transform ignore)
        {
            var result=new List<Hit>();var ray=new Ray(origin,direction.normalized);
            foreach(var h in Physics.RaycastAll(ray,range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(ignore && h.transform.IsChildOf(ignore))continue;
                var mob=h.collider.GetComponentInParent<CrestEnemy>();
                if(mob){if(mob.Alive && !mob.Anatomy)result.Add(new Hit{enemy=mob,distance=h.distance,point=h.point});continue;}
                result.Add(new Hit{other=h.collider,distance=h.distance,point=h.point});range=Mathf.Min(range,h.distance);
            }
            foreach(var mob in CrestEnemy.All)
                if(mob && mob.Alive && mob.Anatomy && mob.Anatomy.Trace(ray,range,out var hit))result.Add(hit);
            result.Sort((a,b)=>a.distance.CompareTo(b.distance));return result;
        }
        int[] Filter(Surface s,int sub,int only)
        {
            var result=new List<int>();var tri=s.triangles[sub];
            for(int i=0;i<tri.Length;i+=3)
            {
                int z=s.regions[sub][i/3];if(only>=0?z!=only:(removed&(1<<z))!=0)continue;
                result.Add(tri[i]);result.Add(tri[i+1]);result.Add(tri[i+2]);
            }
            return result.ToArray();
        }
        void Mask(Surface s)
        {
            if(!s.skin){s.renderer.enabled=false;return;}
            if(!s.cut)
            {
                if(s.original.isReadable)s.cut=Instantiate(s.original);
                else
                {
                    var child=new GameObject("Visible wound mesh");child.transform.SetParent(s.skin.transform,false);
                    s.proxy=child.AddComponent<MeshFilter>();child.AddComponent<MeshRenderer>().sharedMaterials=s.skin.sharedMaterials;
                    s.cut=Instantiate(s.baked);s.proxy.sharedMesh=s.cut;s.skin.enabled=false;
                }
            }
            for(int sub=0;sub<s.triangles.Length;sub++)s.cut.SetTriangles(Filter(s,sub,-1),sub,false);
            if(!s.proxy)s.skin.sharedMesh=s.cut;
            s.frame=-1;
        }
        Vector3[] WoundRest(Surface s)
        {
            if(s.original.isReadable)
            {
                if(s.restPoints==null)s.restPoints=s.original.vertices;
                return s.restPoints;
            }
            return s.vertices;
        }
        CrestWoundGeometry.Patch WoundPatch(Surface s,System.Predicate<int> included)
        {
            var points=WoundRest(s);
            if(points==null || points.Length<3)return null;
            if(s.weld==null)s.weld=CrestWoundGeometry.Weld(points);
            return CrestWoundGeometry.Build(points,s.triangles,s.regions,included,s.weld);
        }
        static void DestroyCap(Surface s)
        {
            if(s.woundObject){s.woundObject.SetActive(false);Destroy(s.woundObject);}
            if(s.woundMesh)Destroy(s.woundMesh);
            s.woundObject=null;s.woundMesh=null;s.woundRenderer=null;s.woundPatch=null;s.woundVertices=null;
        }
        void RefreshWound(Surface s)
        {
            if(!s.skin)return;
            var patch=WoundPatch(s,z=>(removed&(1<<z))==0);
            DestroyCap(s);
            if(patch==null)return;
            // Where possible the rim and inner vertices are skinned with the exact
            // original bone weights. This tracks both authored motion and ragdoll
            // without sampling an extra full mob mesh every frame.
            bool skinned=s.original.isReadable && s.original.boneWeights.Length==s.original.vertexCount &&
                         s.original.bindposes.Length>0;
            s.woundPatch=patch;s.dynamicWound=!skinned;
            var obj=new GameObject("Crest - wound surface");obj.layer=2;
            obj.transform.SetParent(s.skin.transform,false);s.woundObject=obj;
            s.woundMesh=patch.Make(skinned?WoundRest(s):s.vertices,default,skinned?s.original:null);
            if(skinned)
            {
                var renderer=obj.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=s.woundMesh;
                renderer.bones=s.skin.bones;renderer.rootBone=s.skin.rootBone;
                renderer.localBounds=s.skin.localBounds;renderer.updateWhenOffscreen=false;
                renderer.quality=s.skin.quality;s.woundRenderer=renderer;
            }
            else
            {
                obj.AddComponent<MeshFilter>().sharedMesh=s.woundMesh;s.woundRenderer=obj.AddComponent<MeshRenderer>();
                s.woundMesh.MarkDynamic();s.woundVertices=new Vector3[patch.vertexCount];
            }
            s.woundRenderer.sharedMaterial=CrestGoreFx.TissueMaterial;
            s.woundRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            s.woundRenderer.receiveShadows=true;
        }
        void LateUpdate()
        {
            foreach(var s in surfaces)
            {
                if(s.proxy && s.skin && s.renderer.gameObject.activeInHierarchy)
                {s.Pose();s.cut.vertices=s.vertices;s.cut.normals=s.baked.normals;s.cut.RecalculateBounds();}
                if(s.dynamicWound && s.woundMesh && s.woundPatch!=null && s.renderer.gameObject.activeInHierarchy)
                {s.Pose();s.woundPatch.Fill(s.vertices,s.woundVertices);s.woundMesh.vertices=s.woundVertices;s.woundMesh.RecalculateNormals();s.woundMesh.RecalculateBounds();}
                // Transparent stalkers should not reveal a bright opaque stump
                // while their original material is in ghost mode.
                if(s.woundRenderer && actor && (actor.Id=="stalker" || actor.Id=="phantom"))
                {
                    var mat=s.renderer.sharedMaterial;
                    s.woundRenderer.enabled=!mat || mat.renderQueue<3000;
                }
            }
        }
        Transform ZoneRoot(int zone,Vector3 near)
        {
            Transform best=null;float d=float.MaxValue;
            foreach(var kv in zones)
            {
                if(kv.Value!=zone || !kv.Key)continue;
                if(kv.Key.parent && Zone(kv.Key.parent)==zone)continue;
                float dist=(kv.Key.position-near).sqrMagnitude;
                if(dist<d){best=kv.Key;d=dist;}
            }
            return best;
        }
        Transform SurvivingParent(Transform bone,int zone)
        {
            var t=bone?bone.parent:rig;
            while(t && t!=rig && ((removed&(1<<Zone(t)))!=0 || Zone(t)==zone))t=t.parent;
            return t?t:rig;
        }
        static void AddDetachedCap(Transform fragment,Mesh mesh)
        {
            if(!fragment || !mesh)return;
            var obj=new GameObject("Crest - detached wound cap");obj.layer=2;obj.transform.SetParent(fragment,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=CrestGoreFx.TissueMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            obj.AddComponent<CrestPartMesh>().owned=mesh;
        }
        // Fallback for separate procedural meshes or an exceptional topology with no
        // shared cut loop. Fit an oval to the proximal limb section in world space.
        void FittedCap(Surface s,int zone,Transform fragment,bool newCut,out Vector3 center,out Vector3 dir,out float radius)
        {
            var tr=s.renderer.transform;var bone=ZoneRoot(zone,s.renderer.bounds.center);
            center=bone?bone.position:s.renderer.bounds.center;
            dir=s.renderer.bounds.center-center;
            if(bone && bone.childCount>0)
            {
                Vector3 test=bone.GetChild(0).position-center;
                if(test.sqrMagnitude>dir.sqrMagnitude*.08f)dir=test;
            }
            if(dir.sqrMagnitude<.00001f)dir=zone==1?Vector3.up:transform.forward;
            dir.Normalize();Vector3 u=Vector3.Cross(dir,Mathf.Abs(dir.y)>.9f?Vector3.right:Vector3.up).normalized,v=Vector3.Cross(dir,u);
            float actorHeight=actor?actor.Height:1.9f;
            float limit=Mathf.Clamp(actorHeight*.135f,.035f,.25f),rx=0,ry=0;
            float threshold=Mathf.Max(.035f,actorHeight*.09f);
            var vertices=s.vertices;
            if(vertices!=null)
            {
                // Inspect only the detached region's vertices; a complete skinned
                // body bounds would otherwise inflate the cap beyond the limb.
                for(int sub=0;sub<s.triangles.Length;sub++)
                {
                    var tri=s.triangles[sub];var reg=s.regions[sub];
                    for(int i=0;i<tri.Length;i+=3)if(reg[i/3]==zone)
                    for(int j=0;j<3;j++)
                    {
                        Vector3 d=tr.TransformPoint(vertices[tri[i+j]])-center;
                        if(Mathf.Abs(Vector3.Dot(d,dir))>threshold)continue;
                        rx=Mathf.Max(rx,Mathf.Abs(Vector3.Dot(d,u)));ry=Mathf.Max(ry,Mathf.Abs(Vector3.Dot(d,v)));
                    }
                }
            }
            float fallback=Mathf.Clamp(actorHeight*(zone==1?.058f:zone==4 || zone==5?.05f:.032f),.018f,limit);
            rx=Mathf.Clamp(rx>.005f?rx:fallback,.012f,limit);ry=Mathf.Clamp(ry>.005f?ry:fallback,.012f,limit);
            radius=Mathf.Sqrt(rx*ry);
            if(newCut)
            {
                var parent=SurvivingParent(bone,zone);if(parent)
                {
                    var obj=new GameObject("Crest - fitted stump");obj.layer=2;obj.transform.SetPositionAndRotation(center,Quaternion.LookRotation(dir,v));obj.transform.SetParent(parent,true);
                    var mesh=CrestWoundGeometry.FittedOval(Vector3.zero,Vector3.forward,rx,ry);
                    if(mesh)
                    {
                        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                        var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=CrestGoreFx.TissueMaterial;
                        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        obj.AddComponent<CrestPartMesh>().owned=mesh;
                    }else Destroy(obj);
                }
            }
            if(fragment)
            {
                var obj=new GameObject("Crest - fitted detached cap");obj.layer=2;obj.transform.SetPositionAndRotation(center,Quaternion.LookRotation(-dir,v));obj.transform.SetParent(fragment,true);
                var mesh=CrestWoundGeometry.FittedOval(Vector3.zero,Vector3.forward,rx,ry);
                if(mesh)
                {
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=CrestGoreFx.TissueMaterial;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    obj.AddComponent<CrestPartMesh>().owned=mesh;
                }else Destroy(obj);
            }
        }
        public void Sever(int zone,Vector3 dir,bool emit)
        {
            if(zone<=0 || zone==8 || zone>=Names.Length)return;
            int bit=1<<zone;bool newCut=(removed&bit)==0;
            // LostParts can arrive a frame before ImpactRpc in co-op. Silent
            // reconstruction masks the geometry, but must NOT consume the later
            // impact's one-time debris/blood emission.
            bool visual=emit && (emitted&bit)==0;
            if(!newCut && !visual)return;
            removed|=bit;if(visual)emitted|=bit;
            var debris=visual?new GameObject("Detached "+Names[zone]):null;
            bool any=false;Bounds box=default;
            Vector3 woundCenter=default,woundAxis=default;float woundRadius=0;Transform anchor=null;bool staticFallback=false;
            if(debris){debris.transform.SetPositionAndRotation(transform.position,transform.rotation);if(CrestMap.Root)debris.transform.SetParent(CrestMap.Root.transform,true);}
            foreach(var s in surfaces)
            {
                if(s.query || !s.renderer || !s.renderer.gameObject.activeInHierarchy || (!s.skin && s.constant!=zone))continue;
                if(newCut && !Visible(s))continue;
                // Static parts masked by the silent network state can be rendered
                // from their original mesh for the later ImpactRpc.
                Prepare(s);bool matched=false;
                foreach(var arr in s.regions)if(System.Array.IndexOf(arr,zone)>=0){matched=true;break;}
                if(!matched)continue;
                var tr=s.renderer.transform;
                Transform part=null;
                if(debris)
                {
                    var mesh=Instantiate(s.skin?s.baked:s.original);
                    var obj=new GameObject("Part");obj.layer=2;obj.transform.SetPositionAndRotation(tr.position,tr.rotation);obj.transform.localScale=tr.lossyScale;obj.transform.SetParent(debris.transform,true);part=obj.transform;
                    for(int j=0;j<s.triangles.Length;j++)
                    {
                        var indices=Filter(s,j,zone);mesh.SetTriangles(indices,j,false);
                        foreach(int vi in indices)
                        {
                            var pt=debris.transform.InverseTransformPoint(tr.TransformPoint(s.vertices[vi]));
                            if(!any){box=new Bounds(pt,Vector3.zero);any=true;}else box.Encapsulate(pt);
                        }
                    }
                    // Ghost stalking material is not copied onto the exposed surface.
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterials=s.renderer.sharedMaterials;
                    obj.AddComponent<CrestPartMesh>().owned=mesh;
                }
                var isolated=s.skin?WoundPatch(s,z=>z==zone):null;
                Vector3 center,axis;float radius;
                if(isolated!=null)
                {
                    // Same exact polygon as the stump, opposite side winding;
                    // converted to ordinary mesh so it follows thrown debris.
                    if(part)AddDetachedCap(part,isolated.Make(s.vertices));
                    center=tr.TransformPoint(isolated.Center(s.vertices));
                    axis=-tr.TransformDirection(isolated.Normal(s.vertices));
                    var root=ZoneRoot(zone,center);
                    if(root && root.childCount>0)
                    {
                        Vector3 toward=root.GetChild(0).position-center;
                        if(toward.sqrMagnitude>.00001f && Vector3.Dot(axis,toward)<0)axis=-axis;
                    }
                    var wscale=tr.lossyScale;float factor=Mathf.Max(Mathf.Abs(wscale.x),Mathf.Abs(wscale.y),Mathf.Abs(wscale.z));
                    radius=isolated.Radius(s.vertices)*factor;
                    if(newCut)RefreshWound(s);
                    // If the union's winding is degenerate, still close the stump.
                    if(newCut && !s.woundRenderer)FittedCap(s,zone,null,true,out center,out axis,out radius);
                }
                else
                {
                    bool fallback=newCut && (s.skin || !staticFallback);
                    FittedCap(s,zone,(s.skin || !staticFallback)?part:null,fallback,out center,out axis,out radius);
                    if(!s.skin)staticFallback=true;
                }
                if(radius>woundRadius)
                {
                    woundRadius=radius;woundCenter=center;woundAxis=axis;
                    anchor=SurvivingParent(ZoneRoot(zone,center),zone);
                }
                if(newCut)Mask(s);
            }
            if(visual && woundRadius>0)
                CrestGoreFx.Sever(anchor,woundCenter,woundAxis,woundRadius);
            if(!debris)return;if(!any){Destroy(debris);return;}
            debris.layer=2;var col=debris.AddComponent<BoxCollider>();col.center=box.center;col.size=Vector3.Max(box.size*.75f,Vector3.one*.035f);
            var body=debris.AddComponent<Rigidbody>();body.mass=zone==1?4:6;body.centerOfMass=box.center;body.linearVelocity=dir.normalized*3.4f+Vector3.up*1.35f;body.angularVelocity=Vector3.Cross(dir,Vector3.up)*7+Vector3.forward*3;
            foreach(var mob in CrestEnemy.All)if(mob)foreach(var other in mob.GetComponents<Collider>())if(other.enabled)Physics.IgnoreCollision(col,other);
            foreach(var player in CrestPlayer.All)if(player)foreach(var other in player.GetComponentsInChildren<Collider>())if(other.enabled)Physics.IgnoreCollision(col,other);
            pieces.RemoveAll(g=>!g);pieces.Add(debris);if(pieces.Count>24){Destroy(pieces[0]);pieces.RemoveAt(0);}
            Destroy(debris,6);
        }
        public void PoseChanged(){
            foreach(var s in surfaces)if(s.skin)s.frame=-1;
        }
        public string Probe(){
            int checkedMeshes=0, tests=0, hits=0, bad=0, refs=0, noRefs=0, manual=0;float maxError=0;
            var parts=new HashSet<int>();
            foreach(var s in surfaces){
                if(!Visible(s) || s.query)continue;
                if(s.skin)s.frame=-1;
                Prepare(s);checkedMeshes++;
                foreach(var group in s.regions)foreach(int part in group)parts.Add(part);
                if(s.vertices==null || s.vertices.Length==0){bad++;continue;}

                var tr=s.renderer.transform;
                if(s.skin)
                {
                    if(s.poseReference!=null && s.poseReference.Valid)
                    {
                        float error=s.poseReference.ErrorWorld(s.vertices);if(error>=0){refs++;maxError=Mathf.Max(maxError,error);
                        if(error>.002f+.001f*s.renderer.bounds.size.magnitude)bad++;}
                        else noRefs++;
                    }
                    else noRefs++;
                    if(s.poseManual)manual++;
                    var worldBounds=new Bounds(tr.TransformPoint(s.vertices[0]),Vector3.zero);
                    foreach(var local in s.vertices)worldBounds.Encapsulate(tr.TransformPoint(local));
                    // A renderer's culling envelope can be deliberately larger than the pose.
                    // Only gross OUTSIDE bounds are suspect; compare to the independent visible renderer.
                    var visibleBounds=s.renderer.bounds;visibleBounds.Expand(Mathf.Max(.12f,actor.Height*.25f));
                    if(!visibleBounds.Contains(worldBounds.min) || !visibleBounds.Contains(worldBounds.max))bad++;
                }
                foreach(var v in s.vertices)if(float.IsInfinity(v.sqrMagnitude)||float.IsNaN(v.sqrMagnitude)){bad++;break;}
                foreach(var axis in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right}){

                    // Target real surface vertices rather than the centre of an empty AABB.
                    for(int i=1;i<=3;i++){
                        var at=tr.TransformPoint(s.vertices[i*s.vertices.Length/4]);
                        var ray=new Ray(at-axis*actor.Height*3,axis);
                        tests++;
                        if(Trace(ray,actor.Height*6,out var h) && h.zone>=0 && h.zone<Names.Length && (removed&(1<<h.zone))==0 &&
                           (h.point-ray.GetPoint(h.distance)).sqrMagnitude<.00001f)hits++;
                    }
                }
            }
            if(wholeBody && (parts.Count!=1 || !parts.Contains(0)))bad++;
            bool contract=CrestPoseCoordinates.ContractOK;
            return (checkedMeshes>0 && hits>0 && bad==0 && contract?"OK":"CHECK")+" meshes="+checkedMeshes+
                " zones="+parts.Count+" rays="+hits+"/"+tests+" bad="+bad+" independent="+refs+" noRef="+noRefs+
                " maxPoseError="+maxError.ToString("F5")+"m manual="+manual+(noRefs>0?" [read-protected: contract/bounds only]":"");
        }
        public void DrawZones(Camera camera)
        {
            if(!debugMaterial){
                var shader=Resources.Load<Shader>("CrestZoneOverlay");
                if(!shader){Debug.LogError("Missing CrestZoneOverlay");return;}
                debugMaterial=new Material(shader);
            }
            foreach(var s in surfaces)if(Visible(s) && !s.query)
            {
                Prepare(s);
                if(!s.overlay){s.overlay=new Mesh();s.overlay.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;}
                // Rebuild topology only on a cut. Pose vertices are renderer-local (scale compensated).
                if(s.overlayMask!=removed)
                {
                    var indices=new List<int>();var colors=new List<Color>();
                    for(int j=0;j<s.triangles.Length;j++)
                    {
                        var tri=s.triangles[j];
                        for(int k=0;k<tri.Length;k+=3)
                        {
                            int z=s.regions[j][k/3];if((removed&(1<<z))!=0)continue;
                            Color tint=ZoneColor(z);
                            tint.a=.73f;
                            if(z==0 && actor.Id=="bomber"){
                                var mid=(s.vertices[tri[k]]+s.vertices[tri[k+1]]+s.vertices[tri[k+2]])/3;
                                if(Reservoir(s,tri[k],tri[k+1],tri[k+2],1f/3,1f/3,s.renderer.transform.TransformPoint(mid)))tint=new Color(1,.29f,0);
                            }
                            for(int c=0;c<3;c++){indices.Add(tri[k+c]);colors.Add(tint);}
                        }
                    }
                    s.mapping=indices.ToArray();s.display=new Vector3[s.mapping.Length];
                    for(int i=0;i<indices.Count;i++)indices[i]=i;
                    s.overlay.Clear();s.overlay.vertices=s.display;s.overlay.SetColors(colors);
                    s.overlay.SetTriangles(indices,0,false);s.overlayMask=removed;
                }
                for(int i=0;i<s.display.Length;i++)s.display[i]=s.vertices[s.mapping[i]];
                s.overlay.vertices=s.display;s.overlay.RecalculateBounds();
                Graphics.DrawMesh(s.overlay,s.renderer.transform.localToWorldMatrix,debugMaterial,0,camera,0,null,
                    UnityEngine.Rendering.ShadowCastingMode.Off,false);
            }
            if(actor.Revealed.Value && CrestPhysicsLab.Current && CrestPhysicsLab.Current.wires)variantHitboxes?.Draw(camera,removed);
        }
        void OnDestroy(){foreach(var s in surfaces){DestroyCap(s);if(s.baked)Destroy(s.baked);if(s.cut)Destroy(s.cut);if(s.overlay)Destroy(s.overlay);}}
    }
}

namespace SectorCrest.FullGame
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    // All consumers expect renderer-local vertices and transform them to world exactly once.
    // Unity 6000.3 documents useScale=true as compensation, not inclusion. A tiny runtime
    // fixture also verifies the installed editor/player semantics rather than trusting a
    // parameter name or a raycast against the very same (possibly mis-scaled) mesh.
    internal static class CrestPoseCoordinates
    {
        static bool checkedEngine, compensate=true, contractOk;
        static string report="not tested";
        sealed class BindData
        {
            public Vector3[] vertices;
            public BoneWeight[] weights;
            public Matrix4x4[] bindposes;
        }
        // Immutable mesh data shared by all live instances of a prefab.
        static readonly Dictionary<Mesh,BindData> sources=new Dictionary<Mesh,BindData>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){checkedEngine=false;compensate=true;contractOk=false;report="not tested";sources.Clear();}
        static void Drop(UnityEngine.Object o)
        {
            if(!o)return;
            if(Application.isPlaying)UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Sector Crest/Hitboxes - Check pose scale")]
        static void CheckInEditor()
        {
            checkedEngine=false;CheckEngine();
            if(contractOk)Debug.Log("[SC] "+report);else Debug.LogError("[SC] "+report);
        }
#endif
        public static string ContractReport{get{CheckEngine();return report;}}
        public static bool ContractOK{get{CheckEngine();return contractOk;}}
        static void CheckEngine()
        {
            if(checkedEngine)return;
            checkedEngine=true;
            GameObject root=null;Mesh source=null,a=null,b=null;
            try
            {
                root=new GameObject("Crest - pose scale probe"){hideFlags=HideFlags.HideAndDontSave,layer=2};
                var go=new GameObject("Renderer"){hideFlags=HideFlags.HideAndDontSave};
                go.transform.SetParent(root.transform,false);
                go.transform.localRotation=Quaternion.Euler(12,21,7);
                var joint=new GameObject("Joint"){hideFlags=HideFlags.HideAndDontSave};
                joint.transform.SetParent(go.transform,false);
                var skin=go.AddComponent<SkinnedMeshRenderer>();
                skin.forceRenderingOff=true;skin.updateWhenOffscreen=true;skin.quality=SkinQuality.Bone4;
                var rest=new[]{new Vector3(.1f,.2f,.3f),new Vector3(.7f,-.2f,.1f),new Vector3(-.2f,.9f,.4f)};
                source=new Mesh{name="Crest pose contract"};source.vertices=rest;source.triangles=new[]{0,1,2};
                source.RecalculateNormals();source.RecalculateBounds();
                source.bindposes=new[]{joint.transform.worldToLocalMatrix*go.transform.localToWorldMatrix};
                var weight=new BoneWeight{boneIndex0=0,weight0=1};source.boneWeights=new[]{weight,weight,weight};
                skin.sharedMesh=source;skin.bones=new[]{joint.transform};skin.rootBone=joint.transform;
                joint.transform.localPosition=new Vector3(.13f,.08f,-.21f);joint.transform.localRotation=Quaternion.Euler(11,27,6);
                a=new Mesh();b=new Mesh();float yes=0,no=0;
                foreach(float scale in new[]{.29f,3.7f})
                {
                    root.transform.SetPositionAndRotation(new Vector3(3,-2,7),Quaternion.Euler(9,53,4));
                    root.transform.localScale=Vector3.one*scale;
                    var m=go.transform.worldToLocalMatrix*joint.transform.localToWorldMatrix*source.bindposes[0];
                    skin.BakeMesh(a,true);skin.BakeMesh(b,false);
                    var av=a.vertices;var bv=b.vertices;
                    if(av.Length!=rest.Length || bv.Length!=rest.Length)throw new InvalidOperationException("unexpected pose fixture vertex count");
                    for(int i=0;i<rest.Length;i++)
                    {
                        var expected=m.MultiplyPoint3x4(rest[i]);
                        yes=Mathf.Max(yes,(av[i]-expected).magnitude);
                        no=Mathf.Max(no,(bv[i]-expected).magnitude);
                    }
                }
                compensate=yes<=no;contractOk=Mathf.Min(yes,no)<.001f;
                if(!contractOk)compensate=true;
                report=(contractOk?"OK":"CHECK")+" scale fixture; true="+yes.ToString("F6")+", false="+no.ToString("F6")+
                    ", selected="+compensate;
                if(!contractOk)Debug.LogWarning("[SC] "+report);
            }
            catch(Exception e){compensate=true;contractOk=false;report="CHECK scale fixture: "+e.Message;Debug.LogWarning("[SC] "+report);}
            finally{if(root)root.SetActive(false);Drop(root);Drop(source);Drop(a);Drop(b);}
        }
        public static void BakeLocal(SkinnedMeshRenderer skin,Mesh target)
        {
            CheckEngine();skin.BakeMesh(target,compensate);
        }
        // Independent renderer-local skinning formula. Current enemy GLBs contain JOINTS_0 /
        // WEIGHTS_0 only (up to 4 influences), no morph targets. Used only on demand for the
        // first surface pose and explicit QA; full C# skinning is a rare recovery path.
        internal sealed class Reference
        {
            readonly SkinnedMeshRenderer skin;
            readonly Vector3[] rest;
            readonly BoneWeight[] weights;
            readonly Matrix4x4[] bind;
            readonly Transform[] bones;
            readonly Matrix4x4[] matrices;
            Vector3[] corrected;
            public bool Valid{get;}
            public Reference(SkinnedMeshRenderer renderer,Mesh source)
            {
                skin=renderer;
                if(!skin || !source || !source.isReadable || source.blendShapeCount!=0)return;
                try
                {
                    if(!sources.TryGetValue(source,out var data))
                    {
                        data=new BindData{vertices=source.vertices,weights=source.boneWeights,bindposes=source.bindposes};
                        sources.Add(source,data);
                    }
                    rest=data.vertices;weights=data.weights;bind=data.bindposes;bones=skin.bones;
                    if(rest.Length==0 || weights.Length!=rest.Length || bind.Length!=bones.Length || bones.Length==0)return;
                    foreach(var b in bones)if(!b)return;
                    matrices=new Matrix4x4[bones.Length];Valid=true;
                }catch(Exception){Valid=false;}
            }
            bool Ready()
            {
                if(!Valid || !skin)return false;
                var inverse=skin.transform.worldToLocalMatrix;
                for(int i=0;i<bones.Length;i++)
                {
                    if(!bones[i])return false;
                    matrices[i]=inverse*bones[i].localToWorldMatrix*bind[i];
                }
                return true;
            }
            void Weight(int i,float w,Vector3 p,ref Vector3 value,ref float sum)
            {
                if(w<=0 || i<0 || i>=matrices.Length)return;
                value+=matrices[i].MultiplyPoint3x4(p)*w;sum+=w;
            }
            Vector3 At(int i)
            {
                var w=weights[i];var p=rest[i];Vector3 v=default;float sum=0;
                Weight(w.boneIndex0,w.weight0,p,ref v,ref sum);
                Weight(w.boneIndex1,w.weight1,p,ref v,ref sum);
                Weight(w.boneIndex2,w.weight2,p,ref v,ref sum);
                Weight(w.boneIndex3,w.weight3,p,ref v,ref sum);
                return sum>.00001f?v/sum:p;
            }
            public float ErrorWorld(Vector3[] actual)
            {
                if(!Ready() || actual==null || actual.Length!=rest.Length)return -1;
                float max=0;int count=Mathf.Min(rest.Length,128);
                var m=skin.transform.localToWorldMatrix;
                for(int j=0;j<count;j++)
                {
                    int i=count<=1?0:(int)((long)j*(rest.Length-1)/(count-1));
                    float error=m.MultiplyVector(actual[i]-At(i)).magnitude;
                    if(float.IsNaN(error)||float.IsInfinity(error))return float.PositiveInfinity;
                    max=Mathf.Max(max,error);
                }
                return max;
            }
            public bool Correct(Mesh target)
            {
                if(!Ready() || !target || target.vertexCount!=rest.Length)return false;
                if(corrected==null)corrected=new Vector3[rest.Length];
                for(int i=0;i<rest.Length;i++)corrected[i]=At(i);
                target.vertices=corrected;target.RecalculateNormals();target.RecalculateBounds();
                return true;
            }
        }
        public static void BakeVerified(SkinnedMeshRenderer skin,Mesh target,Reference reference,ref bool verified,ref bool manual)
        {
            BakeLocal(skin,target);
            if(manual && reference!=null){reference.Correct(target);return;}
            if(verified || reference==null || !reference.Valid)return;
            verified=true;
            // Millimetre/centimetre error in WORLD space, not in unscaled model units.
            float error=reference.ErrorWorld(target.vertices);
            float tolerance=.002f+.001f*skin.bounds.size.magnitude;
            if(error>tolerance && reference.Correct(target))
            {
                manual=true;
                Debug.LogWarning("[SC] Pose snapshot mismatch ("+error.ToString("F4")+" m), using explicit bind-pose matrices: "+skin.name,skin);
            }
        }
    }
}

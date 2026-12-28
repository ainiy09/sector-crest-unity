using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // All art meshes are owned by the map. A map rebuild/disconnect also releases generated meshes.
    public sealed class CrestIndustrialDressingResources : MonoBehaviour
    {
        readonly List<Mesh> generated=new List<Mesh>();
        internal Mesh Own(Mesh mesh){generated.Add(mesh);return mesh;}
        void OnDestroy(){foreach(var mesh in generated)if(mesh)Object.Destroy(mesh);generated.Clear();}
    }

    public static partial class CrestMap
    {
        [Serializable] sealed class DressingPack {public DressingMap[] maps;}
        [Serializable] sealed class DressingMap
        {
            public int id;
            public DressingModule[] modules;
            public DressingPart[] fixedParts;
            public DressingLight[] lights;
        }
        [Serializable] sealed class DressingModule
        {
            public string kind;public float x,y,z,w,d,h;
            public DressingPart[] parts;public DressingCollider[] colliders;
        }
        [Serializable] class DressingCollider
        {
            public string name;public Vector3 p,s;public Quaternion rot;public int shape;
            public bool support; // exact authored solid surface, never a navigation island
        }
        [Serializable] sealed class DressingPart : DressingCollider
        {
            public string cat;public int color,tier;
        }
        [Serializable] sealed class DressingLight
        {
            public Vector3 p;public int color;public float range,intensity;public bool down;
        }

        // Layout data was generated once from the measured base layout. This second check protects
        // live spawn/loot/landings if an older config or a subsequent level revision differs.
        static bool CanDress(DressingModule m,float clearance)
        {
            if(m==null||m.w<=0||m.d<=0||m.h<=0||!float.IsFinite(m.x)||!float.IsFinite(m.y)||!float.IsFinite(m.z))return false;
            Rect r=R(m.x-m.w*.5f,m.z-m.d*.5f,m.x+m.w*.5f,m.z+m.d*.5f),margin=Inflate(r,clearance);
            var floors=Floors(m.y);
            for(int j=0;j<=4;j++)for(int i=0;i<=4;i++)
            {
                var point=new Vector2(Mathf.Lerp(r.xMin,r.xMax,i*.25f),Mathf.Lerp(r.yMin,r.yMax,j*.25f));bool found=false;
                foreach(var f in floors)if(point.x>=f.xMin&&point.x<=f.xMax&&point.y>=f.yMin&&point.y<=f.yMax){found=true;break;}
                if(!found)return false;
            }
            foreach(var o in Obstacles(m.y))if(margin.Overlaps(o))return false;
            foreach(var stair in m.y< -2?BasementRises:Rises)if(margin.Overlaps(stair))return false;
            if(m.y< -2)foreach(var cut in basementCuts)if(margin.Overlaps(cut))return false;
            bool Near(Vector3 point)=>Mathf.Abs(point.y-m.y)<2.4f&&margin.Contains(new Vector2(point.x,point.z));
            foreach(var p in Spawns)if(Near(p))return false;
            foreach(var p in gatedSpawns)if(Near(p))return false;
            foreach(var p in Loot)if(Near(p))return false;
            foreach(var p in StairLandings)if(Near(p))return false;
            if(Near(Start)||Near(Crucible))return false;
            return true;
        }

        static float DressingPeriod(string category)=>Mathf.Max(1f,CrestIndustrialLook.ArtPeriod(category));
        sealed class DressingBatch
        {
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Vector3> normals=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<int> triangles=new List<int>();
            readonly float period;readonly int cylinderSides;
            Vector2 uvPhase;
            public DressingBatch(float period,int cylinderSides=0){this.period=period;this.cylinderSides=cylinderSides;}
            void Face(Vector3[] q,Vector3[] n,Vector2[] tex,Vector3 p,Quaternion rotation)
            {
                int start=vertices.Count;
                for(int i=0;i<q.Length;i++)
                {
                    vertices.Add(p+rotation*q[i]);normals.Add(rotation*n[i]);uv.Add(tex[i]+uvPhase);
                }
                bool direct=Vector3.Dot(Vector3.Cross(q[1]-q[0],q[2]-q[0]),n[0])>=0;
                for(int j=1;j<q.Length-1;j++)
                {
                    triangles.Add(start);triangles.Add(start+(direct?j:j+1));triangles.Add(start+(direct?j+1:j));
                }
            }
            static Vector3 Axis(int n,float value)
            {
                var p=Vector3.zero;p[n]=value;return p;
            }
            void BoxGeometry(Vector3 at,Vector3 size,Quaternion rotation)
            {
                for(int axis=0;axis<3;axis++)
                {
                    int u=(axis+1)%3,v=(axis+2)%3;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Vector3 f=Axis(axis,size[axis]*.5f*sign),a=Axis(u,size[u]*.5f),b=Axis(v,size[v]*.5f),n=Axis(axis,sign);
                        Face(new[]{f-a-b,f+a-b,f+a+b,f-a+b},new[]{n,n,n,n},
                             new[]{Vector2.zero,new Vector2(size[u]/period,0),new Vector2(size[u]/period,size[v]/period),new Vector2(0,size[v]/period)},at,rotation);
                    }
                }
            }
            void CylinderGeometry(Vector3 at,Vector3 size,Quaternion rotation)
            {
                int count=cylinderSides>0?cylinderSides:(size.x>1f||size.z>1f?20:12);
                float rx=size.x*.5f,rz=size.z*.5f,h=size.y*.5f,circ=Mathf.PI*(rx+rz);
                for(int i=0;i<count;i++)
                {
                    float t=i*Mathf.PI*2/count,T=(i+1)*Mathf.PI*2/count;
                    Vector3 a=new Vector3(rx*Mathf.Cos(t),-h,rz*Mathf.Sin(t)),b=new Vector3(rx*Mathf.Cos(T),-h,rz*Mathf.Sin(T));
                    Vector3 A=a+Vector3.up*size.y,B=b+Vector3.up*size.y;
                    Vector3 na=new Vector3(Mathf.Cos(t)/rx,0,Mathf.Sin(t)/rz).normalized,nb=new Vector3(Mathf.Cos(T)/rx,0,Mathf.Sin(T)/rz).normalized;
                    float u=circ*i/count/period,U=circ*(i+1)/count/period,v=size.y/period;
                    Face(new[]{a,A,B,b},new[]{na,na,nb,nb},
                         new[]{new Vector2(u,0),new Vector2(u,v),new Vector2(U,v),new Vector2(U,0)},at,rotation);
                    Vector2 Tex(Vector3 p)=>new Vector2(p.x/period,p.z/period);
                    Face(new[]{new Vector3(0,h,0),B,A},new[]{Vector3.up,Vector3.up,Vector3.up},new[]{Vector2.zero,Tex(B),Tex(A)},at,rotation);
                    Face(new[]{new Vector3(0,-h,0),a,b},new[]{Vector3.down,Vector3.down,Vector3.down},new[]{Vector2.zero,Tex(a),Tex(b)},at,rotation);
                }
            }
            public void Add(DressingCollider p,bool vary=false)
            {
                if(p==null||p.s.x<=.001f||p.s.y<=.001f||p.s.z<=.001f)return;
                // Phase changes remove repetition across nearby equipment, without extra materials.
                uint hash=vary?CrestIndustrialLook.ArtHash(p.p,51):0u;
                uvPhase=vary?new Vector2((hash&255u)/255f,((hash>>8)&255u)/255f):Vector2.zero;
                if(p.shape==1)CylinderGeometry(p.p,p.s,p.rot);else BoxGeometry(p.p,p.s,p.rot);
            }
            public Mesh Build(string name,bool render)
            {
                var mesh=new Mesh{name=name,hideFlags=HideFlags.DontSave};
                if(vertices.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0,true);
                mesh.RecalculateBounds();
                if(render){mesh.RecalculateTangents();mesh.UploadMeshData(true);}
                return mesh;
            }
        }
        static void BuildDressing(string resource="DressingV2",float clearance=4.5f)
        {
            var asset=Resources.Load<TextAsset>("SectorCrest/Industrial/"+resource);
            if(!asset){Debug.LogWarning("Industrial dressing data not found: using base factory.");return;}
            DressingMap plan=null;
            try
            {
                var pack=JsonUtility.FromJson<DressingPack>(asset.text);
                if(pack?.maps!=null)foreach(var map in pack.maps)if(map!=null&&map.id==MapId){plan=map;break;}
            }
            catch(Exception e){Debug.LogWarning("Industrial dressing parse: "+e.Message);}
            if(plan==null){Debug.LogWarning("Industrial dressing map not found: using base factory.");return;}
            var owner=Root.GetComponent<CrestIndustrialDressingResources>();if(!owner)owner=Root.AddComponent<CrestIndustrialDressingResources>();
            // Material/tint/tier + 64 m spatial cell keeps geometry compact without defeating camera culling.
            var batches=new Dictionary<(string cat,int color,int tier,int x,int z),DressingBatch>();
            int parts=0,logical=0,accepted=0;
            void Register(DressingPart p,Vector3 anchor)
            {
                if(p==null)return;
                var cat=CrestIndustrialLook.ArtCategory(p.name,string.IsNullOrEmpty(p.cat)?"metal":p.cat,anchor);
                var key=(cat,p.color,p.tier,Mathf.FloorToInt(p.p.x/64),Mathf.FloorToInt(p.p.z/64));
                if(!batches.TryGetValue(key,out var batch)){batch=new DressingBatch(DressingPeriod(cat));batches.Add(key,batch);}
                batch.Add(p,cat=="Tread"||cat.StartsWith("Floor",StringComparison.Ordinal)||cat.StartsWith("Wall",StringComparison.Ordinal)||cat.StartsWith("Steel",StringComparison.Ordinal));parts++;
            }
            // Match the visible cylinder's tessellation (20 sides on large tanks, 12 on small
            // parts). Previously every unit collision mesh had only 12 sides, so large tank
            // silhouettes could be penetrated by several centimetres near the missing edges.
            Mesh roundSmall=null,roundLarge=null;
            Mesh Round(int sides)
            {
                var unit=new DressingBatch(1,sides);
                unit.Add(new DressingCollider{shape=1,p=Vector3.zero,s=Vector3.one,rot=Quaternion.identity});
                return owner.Own(unit.Build("Factory cylinder collider "+sides,false));
            }
            void Collision(DressingCollider p)
            {
                if(p==null||p.s.x<=.001f||p.s.y<=.001f||p.s.z<=.001f)return;
                var go=new GameObject("Equipment collision: "+p.name);go.transform.SetParent(geo,false);go.transform.SetPositionAndRotation(p.p,p.rot);
                if(p.shape==1)
                {
                    bool large=p.s.x>1f||p.s.z>1f;
                    if(large&&!roundLarge)roundLarge=Round(20);
                    if(!large&&!roundSmall)roundSmall=Round(12);
                    go.transform.localScale=p.s;
                    go.AddComponent<MeshCollider>().sharedMesh=large?roundLarge:roundSmall;
                }
                else go.AddComponent<BoxCollider>().size=p.s;
                // Top surfaces on tall equipment are not standalone navigation islands.
                if(p.support||p.s.y>2.6f)Unwalkable(go);
                logical++;
            }
            if(plan.modules!=null)foreach(var module in plan.modules)
            {
                if(!CanDress(module,clearance)){Debug.LogWarning($"Industrial dressing skipped near {module?.kind} {module?.x},{module?.z} (reserved route).");continue;}
                Obstacles(module.y).Add(R(module.x-module.w*.5f,module.z-module.d*.5f,module.x+module.w*.5f,module.z+module.d*.5f));
                if(module.parts!=null)foreach(var part in module.parts)Register(part,new Vector3(module.x,module.y,module.z));
                if(module.colliders!=null)foreach(var collider in module.colliders)Collision(collider);
                accepted++;
            }
            if(plan.fixedParts!=null)foreach(var part in plan.fixedParts)
            {
                if(part==null)continue;
                // A painted dash is visual only, but cannot bridge the relocated floor fissure.
                if(resource=="DressingOutdoorV3"&&part.name=="Road broken centre line"&&
                   IsNearFissure(part.p,Mathf.Max(part.s.x,part.s.z)*.5f))continue;
                Register(part,part.p);
                if(part.support)Collision(part);
            }
            foreach(var item in batches)
            {
                var key=item.Key;
                // The merged mesh already has metre-scale UVs. CrestIndustrialLook.Apply knows
                // the SC mapped prefix and assigns a shared material without cloning UV meshes.
                var mesh=owner.Own(item.Value.Build("SC mapped Factory dressing "+key.cat,true));
                if(mesh.vertexCount==0)continue;
                var go=new GameObject($"Factory decor [{key.tier}:{key.x},{key.z}] {key.cat}");go.transform.SetParent(geo,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>();
                CrestIndustrialLook.Apply(go,key.color,key.cat);
            }
            if(plan.lights!=null)foreach(var lamp in plan.lights)if(lamp!=null)
                CrestIndustrialLook.Fixture(lamp.p,lamp.color,lamp.range,lamp.intensity,lamp.down);
            Debug.Log($"Sector Crest dressing {resource} {MapId}: {accepted}/{plan.modules?.Length??0} modules, {parts} parts in {batches.Count} spatial material chunks, {logical} solid colliders");
        }
    }
}

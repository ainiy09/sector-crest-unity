using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // Transparent textured quads, spatially batched. No physics, navigation sources,
    // projectile blockers, game RNG or per-frame updates. One material/atlas.
    public sealed class CrestIndustrialWeathering : MonoBehaviour
    {
        [Serializable] internal struct Mark
        {
            public Vector3 p,u,v,n;public float w,h;public int tile;public bool wall;
            public Mark(Vector3 p,Vector3 u,Vector3 v,Vector3 n,float w,float h,int tile,bool wall)
            {this.p=p;this.u=u;this.v=v;this.n=n;this.w=w;this.h=h;this.tile=tile;this.wall=wall;}
        }
        sealed class Batch
        {
            public readonly List<Vector3> vertices=new List<Vector3>(),normals=new List<Vector3>();
            public readonly List<Vector2> uv=new List<Vector2>();
            public readonly List<int> tris=new List<int>();
            public void Add(Mark m)
            {
                int first=vertices.Count;var a=m.u*(m.w*.5f);var b=m.v*(m.h*.5f);
                vertices.Add(m.p-a-b);vertices.Add(m.p+a-b);vertices.Add(m.p+a+b);vertices.Add(m.p-a+b);
                for(int i=0;i<4;i++)normals.Add(m.n);
                // Atlas row order top-to-bottom, Unity's V grows bottom-to-top.
                float col=m.tile%4,row=m.tile/4;const float inset=.024f;
                float lo=(col+inset)/4f,hi=(col+1-inset)/4f,bottom=(1-row+inset)/2f,top=(2-row-inset)/2f;
                uv.Add(new Vector2(lo,bottom));uv.Add(new Vector2(hi,bottom));uv.Add(new Vector2(hi,top));uv.Add(new Vector2(lo,top));
                tris.Add(first);tris.Add(first+1);tris.Add(first+2);tris.Add(first);tris.Add(first+2);tris.Add(first+3);
            }
            public Mesh Build()
            {
                var mesh=new Mesh{name="SC weather detail batch",hideFlags=HideFlags.DontSave};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0,true);
                mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);return mesh;
            }
        }
        readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly List<Material> ownedMats=new List<Material>();
        internal void Build(List<Mark> marks)
        {
            var floor=CreateMaterial("FloorWeatherAtlas",false);var wall=CreateMaterial("WallWeatherAtlas",true);
            var batches=new Dictionary<(bool wall,int x,int y,int z),Batch>();
            int floorCount=0,wallCount=0;
            foreach(var m in marks)
            {
                if(m.wall?!wall:!floor)continue;
                var key=(m.wall,Mathf.FloorToInt(m.p.x/64f),Mathf.RoundToInt(m.p.y/5.5f),Mathf.FloorToInt(m.p.z/64f));
                if(!batches.TryGetValue(key,out var batch)){batch=new Batch();batches.Add(key,batch);}
                batch.Add(m);if(m.wall)wallCount++;else floorCount++;
            }
            foreach(var pair in batches)
            {
                var go=new GameObject("SC weathered surface details");go.transform.SetParent(transform,false);
                var mesh=pair.Value.Build();ownedMeshes.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=pair.Key.wall?wall:floor;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
            }
            Debug.Log($"Sector Crest weathering {CrestMap.MapId}: {floorCount} floor marks, {wallCount} wall marks, {batches.Count} batches");
        }
        Material CreateMaterial(string textureName,bool wall)
        {
            var atlas=Resources.Load<Texture2D>("SectorCrest/Industrial/"+textureName);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!atlas||!shader)return null;
            var mat=new Material(shader){name="SC "+textureName,hideFlags=HideFlags.DontSave};
            mat.SetTexture("_BaseMap",atlas);mat.SetColor("_BaseColor",new Color(1f,1f,1f,wall?.86f:.91f));
            mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);mat.SetFloat("_AlphaClip",0);
            mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);mat.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite",0);mat.SetFloat("_Cull",0);
            mat.SetFloat("_Metallic",0);mat.SetFloat("_Smoothness",wall?.14f:.29f);
            mat.DisableKeyword("_ALPHATEST_ON");mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.SetOverrideTag("RenderType","Transparent");
            mat.renderQueue=(int)RenderQueue.Transparent;mat.SetShaderPassEnabled("ShadowCaster",false);
            ownedMats.Add(mat);return mat;
        }
        void OnDestroy()
        {
            foreach(var mesh in ownedMeshes)if(mesh)Object.Destroy(mesh);
            foreach(var mat in ownedMats)if(mat)Object.Destroy(mat);
        }
    }

    public static partial class CrestMap
    {
        // Exclude the whole L-tunnel and a margin around its mouth, preserving the
        // previously approved pitch-black portal art. This is purely a visual query.
        internal static bool IsNearWeatherPortal(Vector3 point,float margin)
        {
            foreach(var gate in PortalShadeAreas)
            {
                var d=point-gate.origin;
                if(d.y< -1.5f||d.y>gate.height+1.6f)continue;
                float v=Vector3.Dot(d,gate.n),u=Vector3.Dot(d,gate.t);
                if(v< -margin||v>16.2f+margin)continue;
                if(u>=-gate.width*.5f-margin&&u<=(v<8?gate.width*.5f:gate.width*1.5f)+margin)return true;
            }
            return false;
        }
        static bool WeatherFloor(Vector3 position)
        {
            float y=position.y;var xz=new Vector2(position.x,position.z);
            bool exists=false;
            foreach(var slab in Floors(y))if(slab.Contains(xz)){exists=true;break;}
            if(!exists||IsNearWeatherPortal(position,2.1f))return false;
            if(y>=-2&&y<2)
            {
                foreach(var fissure in pendingFissures)
                    if(Inflate(FissureRect(fissure.x,fissure.y),.85f).Contains(xz))return false;
                foreach(var rise in Rises)if(Inflate(rise,.45f).Contains(xz))return false;
            }
            if(y< -2)
            {
                foreach(var rise in BasementRises)if(Inflate(rise,.45f).Contains(xz))return false;
                foreach(var cut in basementCuts)if(Inflate(cut,.45f).Contains(xz))return false;
            }
            if(y>2)foreach(var rise in Rises)if(Inflate(rise,.4f).Contains(xz))return false;
            return true;
        }
        [Serializable] sealed class WeatherPack {public WeatherMap[] maps;}
        [Serializable] sealed class WeatherMap {public int id;public CrestIndustrialWeathering.Mark[] marks;}
        static void BuildWeatheringV6(Rect ground,Rect cellar)
        {
            var asset=Resources.Load<TextAsset>("SectorCrest/Industrial/WeatheringV6");
            if(!asset){Debug.LogWarning("Sector Crest weathering resource absent; using material-only art pass.");return;}
            WeatherMap plan=null;
            try
            {
                var pack=JsonUtility.FromJson<WeatherPack>(asset.text);
                if(pack?.maps!=null)foreach(var entry in pack.maps)if(entry!=null&&entry.id==MapId){plan=entry;break;}
            }
            catch(Exception e){Debug.LogWarning("Sector Crest weathering: "+e.Message);}
            if(plan?.marks==null)return;
            var valid=new List<CrestIndustrialWeathering.Mark>(plan.marks.Length);
            int floorCount=0,wallCount=0,skipped=0;
            Physics.SyncTransforms();
            bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
            foreach(var mark in plan.marks)
            {
                if(mark.tile<0||mark.tile>7||!Finite(mark.p)||!Finite(mark.u)||!Finite(mark.v)||!Finite(mark.n)||
                    !float.IsFinite(mark.w)||!float.IsFinite(mark.h)||mark.w<=0f||mark.h<=0f||mark.w>14f||mark.h>14f)
                {skipped++;continue;}
                bool ok=true;
                if(mark.wall)
                {
                    if(wallCount>=105||IsNearWeatherPortal(mark.p,3f)||Mathf.Abs(mark.n.y)>.05f){skipped++;continue;}
                    // Validate the actual built wall surface at five locations. The static plan
                    // is conservative; later room changes safely suppress mismatched decals.
                    for(int i=0;i<5;i++)
                    {
                        Vector3 point=mark.p;
                        if(i>0)point+=mark.u*(mark.w*((i&1)==0?-.44f:.44f))+mark.v*(mark.h*(i<3?-.44f:.44f));
                        var origin=point+mark.n*.08f;
                        if(!Physics.Raycast(origin,-mark.n,out var hit,.19f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                            !hit.collider||!hit.collider.transform.IsChildOf(geo)||Vector3.Dot(hit.normal,mark.n)<.75f){ok=false;break;}
                    }
                    if(ok)wallCount++;
                }
                else
                {
                    if(floorCount>=190){skipped++;continue;}
                    for(int z=-2;z<=2&&ok;z++)for(int x=-2;x<=2;x++)
                        if(!WeatherFloor(mark.p+mark.u*(mark.w*x*.25f)+mark.v*(mark.h*z*.25f))){ok=false;break;}
                    if(ok)floorCount++;
                }
                if(ok)valid.Add(mark);else skipped++;
            }
            var weather=Root.AddComponent<CrestIndustrialWeathering>();weather.Build(valid);
            Debug.Log($"Sector Crest weathering plan {MapId}: {valid.Count}/{plan.marks.Length}, {skipped} filtered");
        }
    }
}

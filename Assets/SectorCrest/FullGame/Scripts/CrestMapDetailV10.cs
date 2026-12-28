using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // Pure render-only overlay. No new gameplay geometry, physics, lights, or RNG.
    // Called after V9 authored furnishing, only after the actual V9 plan validated.
    public sealed class CrestMapDetailV10 : MonoBehaviour
    {
        const string ResourceBase="SectorCrest/IndustrialV10/";
        static readonly string[] ResourceNames={"FoundryDetail","QuarantineDetail","CargoDetail"};
        static readonly string[] PlanHashes={
            "1af91e89626c116b5004eaf748c6439ee337a3cda310b55c64f2cb7ae7ea98a2",
            "30499288fc348c36c64a5f9fdaf7efea31b349df707716e47320ef67df7c6e85",
            "8f5c05d2a36f800e060baacf2fb3a11a575b2a03928e341f8e2d8da0cceed7a2"};
        const int MaxChunks=1024, MaxVertices=2000000, MaxTriangles=2000000;
        const int ChunkVertices=250000, ChunkIndices=750000, TintLimit=8;
        const float CullFar=60f, CullNear=48f;
        [Serializable] sealed class DetailPack {public DetailChunk[] chunks;}
        [Serializable] sealed class DetailChunk
        {
            public string name,category;
            public int color;
            public Vector3[] positions,normals;
            public Vector2[] uv;
            public int[] triangles;
        }

        // Exactly the explicit material aliases supported by the current IndustrialLook.
        static readonly HashSet<string> Categories=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
            "floor","oilfloor","oil","asphalt","floorfoundry","floorchemical","floormachine","floorworn",
            "wallpaintworn","wallspalled","wallstained","steelpainted","steelworn","steeloxidemuted",
            "portalbrick","portalfractureconcrete","portalfractureearth","portalplaster","portalmortar",
            "portaldampconcrete","portaldampconcretedeep","portalcable","portalinteriornear","portalinteriormid","portaldarkinterior",
            "wall","concrete","ceiling","plaster","rubble","metal","paintsteel","steel","pipe","rust","ruststeel","corrugated",
            "grate","tread","stairs","hazard","stripe","emissive","light","lamp","void","black"
        };
        // Group aliases for the same underlying template, not one tint pool per alias.
        static string Canonical(string category)
        {
            switch(category.ToLowerInvariant()){
                case "floor":case "oil":case "oilfloor":return "OilFloor";
                case "wall":case "ceiling":case "plaster":case "rubble":case "concrete":return "Concrete";
                case "metal":case "steel":case "pipe":case "paintsteel":return "PaintSteel";
                case "rust":case "corrugated":case "ruststeel":return "RustSteel";
                case "grate":case "stairs":case "tread":return "Tread";
                case "stripe":case "hazard":return "Hazard";
                case "emissive":case "light":case "lamp":return "Lamp";
                case "black":case "void":return "Void";
                default:return category.ToLowerInvariant();
            }
        }
        readonly List<MeshRenderer> renderers=new List<MeshRenderer>();
        readonly List<Bounds> bounds=new List<Bounds>();
        float cullAt;
        bool allVisible=true;
        static string NormalizedHash(string text)
        {
            string normalized=text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n");
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))).Replace("-","").ToLowerInvariant();
        }
        static bool Finite(float v)=>float.IsFinite(v);
        static bool Finite(Vector2 v)=>Finite(v.x)&&Finite(v.y);
        static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);

        static bool Validate(DetailPack pack,Rect planBounds,out int vertices,out int tris,out string error)
        {
            vertices=0;tris=0;error=null;
            if(pack==null||pack.chunks==null||pack.chunks.Length==0||pack.chunks.Length>MaxChunks){error="invalid chunk count";return false;}
            for(int i=0;i<pack.chunks.Length;i++)
            {
                var c=pack.chunks[i];
                if(c==null||string.IsNullOrWhiteSpace(c.name)||!Categories.Contains(c.category??"")||c.color<0||c.color>0xffffff){error="invalid metadata #"+i;return false;}
                if(c.positions==null||c.normals==null||c.uv==null||c.triangles==null){error="missing mesh arrays #"+i;return false;}
                int n=c.positions.Length,t=c.triangles.Length;
                if(n<3||n>ChunkVertices||c.normals.Length!=n||c.uv.Length!=n||t<3||t>ChunkIndices||t%3!=0){error="invalid array shape #"+i;return false;}
                if(vertices>MaxVertices-n||tris>MaxTriangles-t/3){error="map budget exceeded";return false;}
                vertices+=n;tris+=t/3;
                for(int j=0;j<n;j++)
                {
                    Vector3 p=c.positions[j],normal=c.normals[j];Vector2 tex=c.uv[j];float normalLength=normal.sqrMagnitude;
                    // Large roof/surrounding details may extend slightly outside the actual networked plan.
                    if(!Finite(p)||!Finite(normal)||!Finite(tex)||Mathf.Abs(tex.x)>10000||Mathf.Abs(tex.y)>10000||
                        normalLength<.20f||normalLength>2.25f||p.x<planBounds.xMin-12f||p.x>planBounds.xMax+12f||
                        p.z<planBounds.yMin-12f||p.z>planBounds.yMax+12f||p.y<-18f||p.y>32f){error="bad vertex/normal/bounds #"+i+":"+j;return false;}
                }
                for(int j=0;j<t;j+=3)
                {
                    int a=c.triangles[j],b=c.triangles[j+1],d=c.triangles[j+2];
                    if(a<0||a>=n||b<0||b>=n||d<0||d>=n||a==b||b==d||a==d){error="bad index #"+i+":"+j;return false;}
                }
            }
            return true;
        }

        static int Quantize(int c)
        {
            int Q(int v)=>Mathf.Clamp(Mathf.RoundToInt(v/8f)*8,0,255);
            return (Q(c>>16&255)<<16)|(Q(c>>8&255)<<8)|Q(c&255);
        }
        static int Distance(int a,int b)
        {
            int r=(a>>16&255)-(b>>16&255),g=(a>>8&255)-(b>>8&255),bl=(a&255)-(b&255);
            return r*r+g*g+bl*bl;
        }
        static int TintFor(Dictionary<string,List<int>> palettes,string category,int rgb)
        {
            string key=Canonical(category);
            if(!palettes.TryGetValue(key,out var palette)){palette=new List<int>(TintLimit);palettes.Add(key,palette);}
            // Decorative status lamps should read as restrained indicators, not room illumination.
            // Use a lower tint key; never mutate the original cached map Lamp material.
            if(key=="Lamp"){
                int Dim(int value)=>Mathf.RoundToInt(value*.58f);
                rgb=(Dim(rgb>>16&255)<<16)|(Dim(rgb>>8&255)<<8)|Dim(rgb&255);
            }
            int tint=Quantize(rgb);
            if(palette.Contains(tint))return tint;
            if(palette.Count<TintLimit){palette.Add(tint);return tint;}
            int best=palette[0],distance=Distance(best,tint);
            foreach(int candidate in palette){int d=Distance(candidate,tint);if(d<distance){best=candidate;distance=d;}}
            return best;
        }

        sealed class Batch
        {
            public string category;public int tint,vertices,indices;
            public readonly List<DetailChunk> chunks=new List<DetailChunk>();
            public void Add(DetailChunk c){chunks.Add(c);vertices+=c.positions.Length;indices+=c.triangles.Length;}
        }
        static List<Batch> BatchByCell(DetailPack pack)
        {
            var palettes=new Dictionary<string,List<int>>(StringComparer.OrdinalIgnoreCase);
            var active=new Dictionary<(string,int,int,int,int),Batch>();
            var result=new List<Batch>();
            foreach(var c in pack.chunks)
            {
                Vector3 min=c.positions[0],max=min;
                foreach(var p in c.positions){min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
                Vector3 center=(min+max)*.5f;
                string category=Canonical(c.category);
                int tint=TintFor(palettes,category,c.color);
                var key=(category,tint,Mathf.FloorToInt(center.x/32f),Mathf.RoundToInt(center.y/6f),Mathf.FloorToInt(center.z/32f));
                if(!active.TryGetValue(key,out var batch)||batch.vertices>ChunkVertices-c.positions.Length||batch.indices>ChunkIndices-c.triangles.Length)
                {
                    batch=new Batch{category=category,tint=tint};active[key]=batch;result.Add(batch);
                }
                batch.Add(c);
            }
            return result;
        }
        static bool DressingMatches()
        {
            var a=Resources.Load<TextAsset>("SectorCrest/Industrial/DressingV2");
            var b=Resources.Load<TextAsset>("SectorCrest/Industrial/DressingOutdoorV3");
            return a&&b&&NormalizedHash(a.text)=="6aa0d8319c6999b65505c9d749d6d0981eadcb840eb2e45dbdb96dec832e1b61"&&
                NormalizedHash(b.text)=="42888b4f0596b84c6d5e965ee181dda9bc41561aed91e8608d77e53c9b3593f2";
        }

        internal static void Build(int mapId,GameObject root,Transform geo,TextAsset actualPlan,Rect planBounds)
        {
            if(mapId<0||mapId>=ResourceNames.Length||!root||!geo||!actualPlan)return;
            if(geo.Find("V10 visual detail"))return;
            if(!string.Equals(NormalizedHash(actualPlan.text),PlanHashes[mapId],StringComparison.OrdinalIgnoreCase)||!DressingMatches())
            {Debug.LogWarning("Sector Crest V10 detail skipped: actual V9 plan or furnishing revision differs. Existing map remains unchanged.");return;}
            var source=Resources.Load<TextAsset>(ResourceBase+ResourceNames[mapId]);if(!source)return;
            GameObject holder=null;
            // Keep ownership transactional: no retained partial meshes on a failed overlay load.
            var pending=new List<Mesh>();
            try
            {
                var pack=JsonUtility.FromJson<DetailPack>(source.text);
                if(!Validate(pack,planBounds,out int vertices,out int tris,out string error))
                {Debug.LogWarning("Sector Crest V10 detail skipped: "+error);return;}
                var batches=BatchByCell(pack);
                holder=new GameObject("V10 visual detail");holder.SetActive(false);holder.transform.SetParent(geo,false);
                var controller=holder.AddComponent<CrestMapDetailV10>();
                int index=0;
                foreach(var batch in batches)
                {
                    var p=new Vector3[batch.vertices];var n=new Vector3[batch.vertices];var uv=new Vector2[batch.vertices];var t=new int[batch.indices];
                    int vOff=0,iOff=0;
                    foreach(var c in batch.chunks)
                    {
                        Array.Copy(c.positions,0,p,vOff,c.positions.Length);
                        Array.Copy(c.uv,0,uv,vOff,c.uv.Length);
                        for(int i=0;i<c.normals.Length;i++)n[vOff+i]=c.normals[i].normalized;
                        foreach(var tri in c.triangles)t[iOff++]=tri+vOff;
                        vOff+=c.positions.Length;
                    }
                    var mesh=new Mesh{name="SC mapped V10 "+batch.category+" "+index++};
                    pending.Add(mesh);
                    mesh.indexFormat=p.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16;
                    mesh.vertices=p;mesh.normals=n;mesh.uv=uv;mesh.triangles=t;
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                    var go=new GameObject("V10 detail "+batch.category);go.transform.SetParent(holder.transform,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=go.AddComponent<MeshRenderer>();
                    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
                    CrestIndustrialLook.Apply(go,batch.tint,batch.category);
                    if(!renderer.sharedMaterial)throw new InvalidOperationException("V10 material missing: "+batch.category);
                    controller.renderers.Add(renderer);
                    // Mesh already contains physical UVs; IndustrialLook's mapped prefix preserves them.
                    mesh.UploadMeshData(true);
                }
                holder.SetActive(true);
                foreach(var r in controller.renderers)controller.bounds.Add(r.bounds);
                var owner=root.GetComponent<CrestIndustrialDressingResources>();if(!owner)owner=root.AddComponent<CrestIndustrialDressingResources>();
                foreach(var mesh in pending)owner.Own(mesh);pending.Clear();
                CrestIndustrialLook.EnableDetailMaterialPass();
                Debug.Log($"Sector Crest V10 {ResourceNames[mapId]}: {pack.chunks.Length} source chunks in {batches.Count} renderers, {vertices} verts, {tris} tris; no lights or colliders.");
            }
            catch(Exception e)
            {
                if(holder){holder.SetActive(false);Object.Destroy(holder);}
                foreach(var mesh in pending)if(mesh)Object.Destroy(mesh);
                Debug.LogWarning("Sector Crest V10 detail skipped; original V9 preserved: "+e.Message);
            }
            finally
            {
                // Unique V10 TextAsset is no longer needed after building native mesh data.
                // Do not retain all three raw JSON packs on map changes.
                if(source)Resources.UnloadAsset(source);
            }
        }

        // Standard frustum bounds always apply. Further culling is deliberately conservative:
        // only optional decorative chunks, only one active camera, never gameplay objects.
        // Multi-camera/spectator transitions revert to complete detail visibility.
        void LateUpdate()
        {
            if(Time.unscaledTime<cullAt)return;cullAt=Time.unscaledTime+.45f;
            Camera cam=CrestPlayer.Local&&CrestPlayer.Local.view?CrestPlayer.Local.view:Camera.main;
            if(!cam||!cam.isActiveAndEnabled||Camera.allCamerasCount!=1)
            {
                if(!allVisible){foreach(var r in renderers)if(r)r.enabled=true;allVisible=true;}return;
            }
            var eye=cam.transform.position;bool visible=true;
            for(int i=0;i<renderers.Count;i++)
            {
                var r=renderers[i];if(!r)continue;
                float limit=r.enabled?CullFar:CullNear;
                bool show=bounds[i].SqrDistance(eye)<limit*limit;
                if(show!=r.enabled)r.enabled=show;
                visible&=show;
            }
            allVisible=visible;
        }
    }
}

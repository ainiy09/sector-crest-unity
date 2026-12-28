using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // Survival-only factory surfaces and practical lights; it never changes collision, navigation or gameplay state.
    public sealed class CrestIndustrialLook : MonoBehaviour
    {
        const string ResourceBase="SectorCrest/Industrial/";
        const int LampLimit=192;
        // Stationary, scene-owned fixture descriptions. They never become Unity Light
        // components; the old camera-dependent nearest-lamp switching is removed.
        readonly struct Practical
        {
            public readonly Vector3 position; public readonly Color color;
            public readonly float range,intensity; public readonly bool down;
            public Practical(Vector3 position,Color color,float range,float intensity,bool down)
            {this.position=position;this.color=color;this.range=range;this.intensity=intensity;this.down=down;}
        }
        readonly List<Practical> practicals=new List<Practical>(LampLimit);
        readonly List<Mesh> illuminationMeshes=new List<Mesh>();
        readonly List<GameObject> illuminationObjects=new List<GameObject>();
        bool illuminationBuilt;
        bool detailMaterialPass;
        static CrestIndustrialLook current;
        static readonly Dictionary<(string,int),Material> materials=new Dictionary<(string,int),Material>();
        static readonly Dictionary<string,Material> templates=new Dictionary<string,Material>();
        static readonly Dictionary<(int,Vector3Int,int,int),Mesh> meshes=new Dictionary<(int,Vector3Int,int,int),Mesh>();
        readonly List<LightState> previousLights=new List<LightState>();
        
        AmbientMode oldAmbientMode;
        Color oldAmbient,oldSky,oldEquator,oldGround,oldFogColor;
        float oldAmbientIntensity,oldReflectionIntensity,oldFogDensity,oldFogStart,oldFogEnd;
        FogMode oldFogMode;
        bool oldFog;
        struct LightState {public Light source; public float intensity; public Color color; public LightShadows shadows;}

        public static void Begin(int mapId,Transform root)
        {
            End();
            if(!root)return;
            var look=root.gameObject.AddComponent<CrestIndustrialLook>();current=look;look.Capture();
            // Readable, constant scene fill. No proximity changes or per-camera selection.
            // Muted map-specific hues are intentionally much closer to neutral than V6.
            var ambient=mapId==1?new Color(.38f,.42f,.39f):mapId==2?new Color(.38f,.40f,.43f):new Color(.43f,.40f,.37f);
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=ambient;RenderSettings.ambientIntensity=1f;RenderSettings.reflectionIntensity=.30f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.0048f;
            RenderSettings.fogColor=mapId==1?new Color(.055f,.086f,.073f):mapId==2?new Color(.047f,.066f,.093f):new Color(.093f,.075f,.058f);
            foreach(var old in look.previousLights)
            {
                if(!old.source)continue;
                // Keep only a weak, invariant scene-wide fill (no camera-relative shadow cascades).
                // All actual factory practicals use the static floor mesh below, not realtime lights.
                old.source.intensity=Mathf.Min(old.intensity,.18f);
                old.source.color=Color.Lerp(Color.white,ambient,.09f);
                old.source.shadows=LightShadows.None;
            }
        }
        void Capture()
        {
            oldAmbientMode=RenderSettings.ambientMode;oldAmbient=RenderSettings.ambientLight;
            oldSky=RenderSettings.ambientSkyColor;oldEquator=RenderSettings.ambientEquatorColor;oldGround=RenderSettings.ambientGroundColor;
            oldAmbientIntensity=RenderSettings.ambientIntensity;oldReflectionIntensity=RenderSettings.reflectionIntensity;
            oldFog=RenderSettings.fog;oldFogColor=RenderSettings.fogColor;oldFogMode=RenderSettings.fogMode;
            oldFogDensity=RenderSettings.fogDensity;oldFogStart=RenderSettings.fogStartDistance;oldFogEnd=RenderSettings.fogEndDistance;
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(light&&light.type==LightType.Directional&&light.isActiveAndEnabled&&!light.transform.IsChildOf(transform))
                    previousLights.Add(new LightState{source=light,intensity=light.intensity,color=light.color,shadows=light.shadows});
        }
        void Restore()
        {
            RenderSettings.ambientMode=oldAmbientMode;RenderSettings.ambientSkyColor=oldSky;
            RenderSettings.ambientEquatorColor=oldEquator;RenderSettings.ambientGroundColor=oldGround;RenderSettings.ambientLight=oldAmbient;
            RenderSettings.ambientIntensity=oldAmbientIntensity;RenderSettings.reflectionIntensity=oldReflectionIntensity;
            RenderSettings.fog=oldFog;RenderSettings.fogColor=oldFogColor;RenderSettings.fogMode=oldFogMode;
            RenderSettings.fogDensity=oldFogDensity;RenderSettings.fogStartDistance=oldFogStart;RenderSettings.fogEndDistance=oldFogEnd;
            foreach(var old in previousLights)if(old.source)
            {old.source.intensity=old.intensity;old.source.color=old.color;old.source.shadows=old.shadows;}
            previousLights.Clear();
            foreach(var g in illuminationObjects)if(g){g.SetActive(false);Object.Destroy(g);}
            foreach(var mesh in illuminationMeshes)if(mesh)Object.Destroy(mesh);
            illuminationObjects.Clear();illuminationMeshes.Clear();practicals.Clear();
        }
        public static void End()
        {
            var look=current;current=null;
            if(look)look.Restore();
            foreach(var m in materials.Values)if(m)Object.Destroy(m);
            foreach(var mesh in meshes.Values)if(mesh)Object.Destroy(mesh);
            materials.Clear();meshes.Clear();templates.Clear();
        }
        void OnDisable(){if(current==this)End();}
        void OnDestroy(){if(current==this)End();}

        // A static mesh multiply pass over the real textured floor, generated once.
        // This is NOT a Unity lightmap bake: it is a bounded, occlusion-tested decorative
        // light pool. No directional changes, realtime spot/point lights, Update, cameras,
        // collider, navmesh source or per-frame CPU allocations are involved.
        public static void Complete()
        {
            if(!current||current.illuminationBuilt)return;
            current.illuminationBuilt=true;current.BuildIllumination();
        }
        const float PoolStep=1.5f;
        const int PoolBatchCells=40;
        sealed class PoolBatch
        {
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Color> colors=new List<Color>();
            readonly List<int> triangles=new List<int>();
            public void Add(Vector3 p,Color a,Color b,Color c,Color d)
            {
                int i=vertices.Count;
                vertices.Add(p);vertices.Add(p+Vector3.right*PoolStep);
                vertices.Add(p+new Vector3(PoolStep,0f,PoolStep));vertices.Add(p+Vector3.forward*PoolStep);
                colors.Add(a);colors.Add(b);colors.Add(c);colors.Add(d);
                triangles.Add(i);triangles.Add(i+2);triangles.Add(i+1);
                triangles.Add(i);triangles.Add(i+3);triangles.Add(i+2);
            }
            public Mesh Build()
            {
                var mesh=new Mesh{name="SC static illumination floor",hideFlags=HideFlags.DontSave};
                if(vertices.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0,true);
                mesh.RecalculateBounds();mesh.UploadMeshData(true);return mesh;
            }
        }
        static Vector3 SamplePosition(Vector3Int p)=>new Vector3(p.x*PoolStep,p.y,p.z*PoolStep);
        bool SolidFloor(Vector3 p)
        {
            if(CrestMap.IsNearWeatherPortal(p,.15f)||CrestMap.IsNearFissure(p,.4f))return false;
            if(!Physics.Raycast(p+Vector3.up*.42f,Vector3.down,out var hit,.59f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            if(!hit.collider||!hit.collider.transform.IsChildOf(transform))return false;
            // Do not float over machine tops/ramp meshes, pierce a pit, or light the dark tunnel.
            return Mathf.Abs(hit.point.y-p.y)<.045f&&hit.normal.y>.985f;
        }
        void BuildIllumination()
        {
            var material=Resources.Load<Material>(ResourceBase+"StaticPracticalV7");
            if(!material||!material.shader||!material.shader.isSupported)
            {
                Debug.LogWarning("Sector Crest static practical overlay unavailable; constant ambient fill active.");
                return;
            }
            Physics.SyncTransforms();
            var floorOk=new Dictionary<Vector3Int,bool>();
            var energy=new Dictionary<Vector3Int,Color>();
            // Shared half-step cache avoids re-testing a neighbouring cell's edge.
            bool HalfFloor(Vector3Int sample)
            {
                if(!floorOk.TryGetValue(sample,out bool ok))
                    floorOk[sample]=ok=SolidFloor(new Vector3(sample.x*PoolStep*.5f,sample.y,sample.z*PoolStep*.5f));
                return ok;
            }
            Vector3Int HalfKey(Vector3Int cell)=>new Vector3Int(cell.x*2,cell.y,cell.z*2);
            bool Floor(Vector3Int cell)=>HalfFloor(HalfKey(cell));
            // Exact three factory floor heights; fixtures on other levels cannot leak through a slab.
            int[] levels={-6,0,5};
            foreach(var practical in practicals)
            {
                foreach(int level in levels)
                {
                    float lift=practical.position.y-level;
                    if(lift<.25f||lift>practical.range)continue;
                    float radius=Mathf.Min(10f,practical.range*.66f);
                    radius=Mathf.Min(radius,Mathf.Sqrt(Mathf.Max(0f,practical.range*practical.range-lift*lift)));
                    if(practical.down)radius=Mathf.Min(radius,lift*1.20f);
                    if(radius<1.6f)continue;
                    int x0=Mathf.CeilToInt((practical.position.x-radius)/PoolStep),x1=Mathf.FloorToInt((practical.position.x+radius)/PoolStep);
                    int z0=Mathf.CeilToInt((practical.position.z-radius)/PoolStep),z1=Mathf.FloorToInt((practical.position.z+radius)/PoolStep);
                    Color hue=Color.Lerp(Color.white,practical.color,.50f);
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                    {
                        var key=new Vector3Int(x,level,z);Vector3 p=SamplePosition(key);
                        float horizontal=(new Vector2(p.x-practical.position.x,p.z-practical.position.z)).sqrMagnitude/(radius*radius);
                        if(horizontal>=1f)continue;
                        float falloff=(1f-horizontal)*(1f-horizontal);
                        float power=Mathf.Clamp(practical.intensity*.44f,.055f,.48f)*falloff;
                        if(power<.013f||!Floor(key))continue;
                        Vector3 rayStart=p+Vector3.up*.09f,rayEnd=practical.position-Vector3.up*.08f;
                        float length=(rayEnd-rayStart).magnitude;
                        if(Physics.Linecast(rayStart,rayEnd,out var obstacle,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&obstacle.distance<length-.13f)continue;
                        energy.TryGetValue(key,out var existing);energy[key]=new Color(
                            Mathf.Min(.62f,existing.r+hue.r*power),Mathf.Min(.62f,existing.g+hue.g*power),Mathf.Min(.62f,existing.b+hue.b*power),1f);
                    }
                }
            }
            // One non-overlapping cell mesh on each plane: overlapping light pools are summed
            // and clamped once above rather than stacking transparent meshes and overbrightening.
            var cells=new HashSet<Vector3Int>();
            foreach(var key in energy.Keys)
                for(int dz=-1;dz<=0;dz++)for(int dx=-1;dx<=0;dx++)cells.Add(key+new Vector3Int(dx,0,dz));
            var batches=new Dictionary<Vector3Int,PoolBatch>();
            int quads=0;
            Color Tint(Vector3Int p)=>energy.TryGetValue(p,out var c)?c:new Color(0,0,0,1);
            foreach(var cell in cells)
            {
                var b=cell+Vector3Int.right;var c=cell+Vector3Int.right+new Vector3Int(0,0,1);var d=cell+new Vector3Int(0,0,1);
                if(!Floor(cell)||!Floor(b)||!Floor(c)||!Floor(d))continue;
                Vector3 p=SamplePosition(cell);
                // Extra mid-edge and centre probes reject smaller holes and uneven surfaces.
                var half=HalfKey(cell);
                if(!HalfFloor(half+new Vector3Int(1,0,0))||!HalfFloor(half+new Vector3Int(2,0,1))||
                   !HalfFloor(half+new Vector3Int(1,0,2))||!HalfFloor(half+new Vector3Int(0,0,1))||
                   !HalfFloor(half+new Vector3Int(1,0,1)))continue;
                var batchKey=new Vector3Int(Mathf.FloorToInt(cell.x/(float)PoolBatchCells),cell.y,Mathf.FloorToInt(cell.z/(float)PoolBatchCells));
                if(!batches.TryGetValue(batchKey,out var batch)){batch=new PoolBatch();batches.Add(batchKey,batch);}
                batch.Add(p+Vector3.up*.012f,Tint(cell),Tint(b),Tint(c),Tint(d));quads++;
            }
            foreach(var pair in batches)
            {
                var mesh=pair.Value.Build();illuminationMeshes.Add(mesh);
                var go=new GameObject("SC static practical floor light");go.transform.SetParent(transform,false);
                var filter=go.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                illuminationObjects.Add(go);
            }
            Debug.Log($"Sector Crest static illumination {CrestMap.MapId}: {practicals.Count} stationary fixtures, {quads} floor cells, {batches.Count} batches, 0 realtime factory lights.");
        }

        static string Category(string label,string requested)
        {
            var name=(label??"").ToLowerInvariant();var c=(requested??"").ToLowerInvariant();
            switch(c)
            {
                case "floor":case "oilfloor":case "oil":return "OilFloor";
                case "asphalt":return "Asphalt";
                case "floorfoundry":return "FloorFoundry";case "floorchemical":return "FloorChemical";case "floormachine":return "FloorMachine";case "floorworn":return "FloorWorn";
                case "wallpaintworn":return "WallPaintWorn";case "wallspalled":return "WallSpalled";case "wallstained":return "WallStained";
                case "steelpainted":return "SteelPainted";case "steelworn":return "SteelWorn";case "steeloxidemuted":return "SteelOxideMuted";
                case "portalbrick":return "PortalBrick";
                case "portalfractureconcrete":return "PortalFractureConcrete";
                case "portalfractureearth":return "PortalFractureEarth";
                case "portalplaster":return "PortalPlaster";
                case "portalmortar":return "PortalMortar";
                case "portaldampconcrete":return "PortalDampConcrete";
                case "portaldampconcretedeep":return "PortalDampConcreteDeep";
                case "portalcable":return "PortalCable";
                case "portalinteriornear":return "PortalInteriorNear";
                case "portalinteriormid":return "PortalInteriorMid";
                case "portaldarkinterior":return "PortalDarkInterior";
                case "wall":case "concrete":case "ceiling":case "plaster":case "rubble":return "Concrete";
                case "metal":case "paintsteel":case "steel":case "pipe":return "PaintSteel";
                case "rust":case "ruststeel":case "corrugated":return "RustSteel";
                case "grate":case "tread":case "stairs":return "Tread";
                case "hazard":case "stripe":return "Hazard";
                case "emissive":case "light":case "lamp":return "Lamp";
                case "void":case "black":return "Void";
            }
            if(name.Contains("void")||name.Contains("dark opening")||name.Contains("crack core")||name.Contains("fissure core"))return "Void";
            if(name.Contains("emissive")||name.Contains("lamp")||name.Contains("glow")||name.Contains("light tube"))return "Lamp";
            if(name.Contains("hazard")||name.Contains("safety band")||name.Contains("warning stripe")||name.Contains("chevron"))return "Hazard";
            if(name.Contains("tread")||name.Contains("grate")||name.Contains("stair")||name.Contains("catwalk")||name.Contains("gantry deck"))return "Tread";
            if(name.Contains("floor")||name.Contains("slab")||name.Contains("landing")||name.Contains("pavement"))return "OilFloor";
            if(name.Contains("wall")||name.Contains("ceiling")||name.Contains("roof")||name.Contains("rubble")||name.Contains("concrete")||name.Contains("foundation")||name.Contains("perimeter"))return "Concrete";
            if(name.Contains("vent")||name.Contains("sheet")||name.Contains("corrugated")||name.Contains("rust")||name.Contains("door"))return "RustSteel";
            return "PaintSteel";
        }
        // A stable integer hash; never consumes UnityEngine.Random or changes wave RNG.
        internal static uint ArtHash(Vector3 position,int salt=0)
        {
            unchecked
            {
                uint h=(uint)(Mathf.FloorToInt(position.x/7f)*73856093 ^ Mathf.FloorToInt(position.y/5f)*19349663 ^
                    Mathf.FloorToInt(position.z/7f)*83492791 ^ salt*1103515245 ^ CrestMap.MapId*1619);
                h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;return h^(h>>16);
            }
        }
        // Pick a material once for a machine group or wall segment, not independently
        // for its bolts. Portals and fissures retain the user-approved V4/V5 materials.
        internal static string ArtCategory(string label,string requested,Vector3 position)
        {
            string original=Category(label,requested),name=(label??"").ToLowerInvariant();
            if(original.StartsWith("Portal",StringComparison.Ordinal)||name.Contains("portal")||name.Contains("fissure")||
                name.Contains("vent shaft")||name.Contains("ingress")||name.Contains("fracture")||name.Contains("broken bay"))return original;
            uint h=ArtHash(position,17)%100u;int map=CrestMap.MapId;
            if(original=="OilFloor")
            {
                if(position.y< -2f)return "FloorWorn";
                return map==0?"FloorFoundry":map==1?"FloorChemical":"FloorMachine";
            }
            if(original=="Concrete"&&!name.Contains("roof")&&!name.Contains("ceiling")&&!name.Contains("foundation"))
            {
                if(position.y< -1.5f)return h<72?"WallStained":"WallSpalled";
                if(map==0)return h<55?"WallStained":h<85?"WallSpalled":"WallPaintWorn";
                if(map==1)return h<52?"WallStained":h<88?"WallPaintWorn":"WallSpalled";
                return h<55?"WallPaintWorn":h<84?"WallSpalled":"WallStained";
            }
            // Contact edges / rims / handles lose paint first. Existing detailed meshes
            // already have those relief parts; no new geometry or edge shader is required.
            if((original=="PaintSteel"||original=="RustSteel")&&
                (name.Contains("frame")||name.Contains("rim")||name.Contains("rib")||name.Contains("edge")||
                 name.Contains("handle")||name.Contains("bolt")||name.Contains("rail")||name.Contains("flange")||name.Contains("brace")))
                return "SteelWorn";
            if(original=="PaintSteel")return h<60?"SteelPainted":"SteelWorn";
            if(original=="RustSteel")return h<56?"SteelOxideMuted":h<85?"SteelWorn":"SteelPainted";
            return original;
        }
        internal static float ArtPeriod(string category)=>Mathf.Max(.01f,Period(Category("",category)));
        static float Period(string category)
        {
            switch(category)
            {
                case "OilFloor":return 9f;case "Asphalt":return 5f;
                case "FloorFoundry":return 8.5f;case "FloorChemical":return 7.5f;case "FloorMachine":return 8f;case "FloorWorn":return 6f;
                case "WallPaintWorn":return 3.4f;case "WallSpalled":return 3.2f;case "WallStained":return 3.8f;
                case "SteelPainted":return 2.2f;case "SteelWorn":return 2.2f;case "SteelOxideMuted":return 2.5f;
                case "Concrete":return 3.8f;
                case "PortalFractureConcrete":return 2.1f;case "PortalFractureEarth":return 1.6f;
                case "PortalBrick":return 2.6f;case "PortalPlaster":return 2.4f;case "PortalMortar":return 1.15f;
                case "PortalDampConcrete":case "PortalDampConcreteDeep":return 3.2f;case "PortalCable":return 1.15f;
                case "PortalInteriorNear":case "PortalInteriorMid":case "PortalDarkInterior":return 3.2f;
                case "PaintSteel":return 2.2f;
                case "RustSteel":return 2.5f;
                case "Tread":return 1.15f;
                case "Hazard":return 1.6f;
                default:return 0f;
            }
        }
        static Material Template(string key)
        {
            if(templates.TryGetValue(key,out var existing)&&existing)return existing;
            var asset=Resources.Load<Material>(ResourceBase+key);if(asset)templates[key]=asset;return asset;
        }
        static Material GetMaterial(string category,int tint)
        {
            var key=(category,tint&0xFFFFFF);
            if(materials.TryGetValue(key,out var cached)&&cached)return cached;
            var asset=Template(category);
            Material mat;
            if(asset)mat=new Material(asset);
            else {var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return null;mat=new Material(shader);}
            mat.name="SC Industrial "+category+" "+key.Item2.ToString("X6");
            var hue=CrestData.Color(tint);
            if(category=="Lamp")
            {
                mat.SetColor("_BaseColor",Color.Lerp(Color.white,hue,.45f));mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",hue*2.7f);
                mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            }
            else if(category=="Void"||(!asset && (category=="PortalDarkInterior"||category=="PortalInteriorMid"||category=="PortalDampConcreteDeep")))
            {
                mat.SetColor("_BaseColor",new Color(.021f,.024f,.025f));mat.SetFloat("_Smoothness",0);mat.SetFloat("_Metallic",0);
            }
            else if(category=="PortalInteriorNear"||category=="PortalInteriorMid"||category=="PortalDarkInterior")
            {
                float shade=category=="PortalInteriorNear"?.24f:category=="PortalInteriorMid"?.04f:.10f;
                mat.SetColor("_BaseColor",new Color(shade,shade,shade,1));
                mat.SetFloat("_Metallic",0);mat.SetFloat("_Smoothness",.27f);
                if(mat.HasProperty("_EmissionColor"))mat.SetColor("_EmissionColor",Color.black);
                mat.DisableKeyword("_EMISSION");
            }
            else
            {
                // Texture owns the material value. Layout tints differentiate rooms without crushing blacks.
                float amount=category=="Hazard" ? .10f : (category=="Concrete"||category=="OilFloor"||category=="Asphalt"||category.StartsWith("Floor",StringComparison.Ordinal)||category.StartsWith("Wall",StringComparison.Ordinal)) ? .22f : category.StartsWith("Portal",StringComparison.Ordinal) ? .65f : .46f;
                mat.SetColor("_BaseColor",Color.Lerp(Color.white,hue,amount));
            }
            if(current&&current.detailMaterialPass)EnhanceDetailMaterial(category,mat);
            materials[key]=mat;return mat;
        }
        // A successful V10 overlay enables a conservative PBR polish on this map's
        // existing cached *instances*. No asset .mat/texture mutation and no change to
        // portals, hazard stripes, voids, lamps, static floor lighting or gameplay.
        internal static void EnableDetailMaterialPass()
        {
            if(!current||current.detailMaterialPass)return;
            current.detailMaterialPass=true;
            foreach(var pair in materials)if(pair.Value)EnhanceDetailMaterial(pair.Key.Item1,pair.Value);
        }
        static void EnhanceDetailMaterial(string category,Material mat)
        {
            bool wall=category=="Concrete"||category.StartsWith("Wall",StringComparison.Ordinal);
            bool floor=category=="OilFloor"||category=="Asphalt"||category.StartsWith("Floor",StringComparison.Ordinal);
            bool steel=category=="PaintSteel"||category=="RustSteel"||category.StartsWith("Steel",StringComparison.Ordinal);
            if(!wall&&!floor&&!steel)return;
            // Keep a material's authored tangent-space textures and mask; strengthen only
            // when the real PBR maps exist (never invent a replacement shader or texture).
            if(!mat.HasProperty("_BumpMap")||!mat.GetTexture("_BumpMap")||!mat.HasProperty("_BaseMap")||!mat.GetTexture("_BaseMap"))return;
            float relief=wall?1.32f:floor?1.15f:1.24f;
            float smooth=wall?.86f:floor?.92f:.88f;
            float detail=category=="WallStained"?1.16f:category=="WallSpalled"?1.08f:
                category=="WallPaintWorn"?1.18f:wall?1.08f:
                category=="SteelOxideMuted"?1.14f:category=="SteelWorn"?1.11f:steel?1.06f:1.04f;
            if(mat.HasProperty("_BumpScale"))mat.SetFloat("_BumpScale",Mathf.Min(1.5f,mat.GetFloat("_BumpScale")*relief));
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",Mathf.Clamp01(mat.GetFloat("_Smoothness")*smooth));
            // Native metre-scale UVs and existing spatial offsets stay in the mesh.
            // Increase texture density slightly, consistently across the three PBR channels.
            foreach(string property in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap"})
                if(mat.HasProperty(property)&&mat.GetTexture(property))
                    mat.SetTextureScale(property,mat.GetTextureScale(property)*detail);
        }
        public static void Apply(GameObject go,int tint,string category=null)
        {
            if(!go||!current)return;
            var renderer=go.GetComponent<Renderer>();if(!renderer)return;
            var filter=go.GetComponent<MeshFilter>();
            bool mapped=filter&&filter.sharedMesh&&filter.sharedMesh.name.StartsWith("SC mapped",StringComparison.Ordinal);
            var original=Category(go.name,category);
            var kind=mapped?original:ArtCategory(go.name,category,go.transform.position);
            if(!Template(kind))
            {
                if(kind.StartsWith("Floor",StringComparison.Ordinal))kind="OilFloor";
                else if(kind.StartsWith("Wall",StringComparison.Ordinal))kind="Concrete";
                else if(kind.StartsWith("Steel",StringComparison.Ordinal))kind=kind=="SteelOxideMuted"?"RustSteel":"PaintSteel";
            } // retain V5 materials if an optional asset is missing
            var mat=GetMaterial(kind,tint);if(mat)renderer.sharedMaterial=mat;
            var period=Period(kind);if(period<=0f||mapped)return;
            if(filter&&filter.sharedMesh)
            {
                bool floor=kind=="OilFloor"||kind.StartsWith("Floor",StringComparison.Ordinal);
                bool vary=floor||kind=="Asphalt"||kind=="Tread"||kind.StartsWith("Wall",StringComparison.Ordinal)||kind.StartsWith("Steel",StringComparison.Ordinal);
                int phase=vary?(floor?FloorPhase(filter.transform.position):(int)(ArtHash(filter.transform.position,31)&15u)):-1;
                if(floor&&phase>=0)period*=.85f+.10f*(phase>>2);
                AssignPhysicalUV(filter,period,phase);
            }
        }
        // Native URP/Lit with metre-scale UVs and tangent normals: spotlight/fog/shadows remain compatible.
        // Only a render mesh copy receives new UVs. Primitive collision and baking are unchanged.
        static int FloorPhase(Vector3 position)
        {
            unchecked
            {
                int x=Mathf.FloorToInt(position.x/3.3f),y=Mathf.FloorToInt(position.y/3.3f),z=Mathf.FloorToInt(position.z/3.3f);
                return (x*73856093 ^ y*83492791 ^ z*19349663)&15;
            }
        }
        static void AssignPhysicalUV(MeshFilter filter,float period,int phase)
        {
            var source=filter.sharedMesh;if(!source||!source.isReadable||source.name.StartsWith("SC mapped"))return;
            var lossy=filter.transform.lossyScale;
            var scale=new Vector3(Mathf.Abs(lossy.x),Mathf.Abs(lossy.y),Mathf.Abs(lossy.z));
            var quantized=new Vector3Int(Mathf.RoundToInt(scale.x*100f),Mathf.RoundToInt(scale.y*100f),Mathf.RoundToInt(scale.z*100f));
            var key=(source.GetInstanceID(),quantized,Mathf.RoundToInt(period*100),phase);
            if(meshes.TryGetValue(key,out var known)&&known){filter.sharedMesh=known;return;}
            var uv=source.uv;var normals=source.normals;var tangents=source.tangents;var dims=Vector3.Scale(source.bounds.size,scale);
            if(uv.Length!=source.vertexCount||normals.Length!=uv.Length||tangents.Length!=uv.Length)return;
            bool cylinder=source.name.IndexOf("cylinder",StringComparison.OrdinalIgnoreCase)>=0;
            bool round=source.name.IndexOf("sphere",StringComparison.OrdinalIgnoreCase)>=0||source.name.IndexOf("capsule",StringComparison.OrdinalIgnoreCase)>=0;
            for(int i=0;i<uv.Length;i++)
            {
                var tangent=new Vector3(tangents[i].x,tangents[i].y,tangents[i].z).normalized;
                var bitangent=Vector3.Cross(normals[i],tangent)*tangents[i].w;
                float u=AxisLength(tangent,dims),v=AxisLength(bitangent,dims);
                if((cylinder&&Mathf.Abs(normals[i].y)<.55f)||round)
                {
                    u=Mathf.PI*(dims.x+dims.z)*.5f;v=round?Mathf.PI*dims.y*.5f:dims.y;
                }
                uv[i]=Vector2.Scale(uv[i],new Vector2(Mathf.Max(.035f,u/period),Mathf.Max(.035f,v/period)));
                if(phase>=0)uv[i]+=new Vector2(phase*.173f,(phase*7%16)*.119f);
            }
            var mesh=Object.Instantiate(source);mesh.name="SC mapped "+source.name;mesh.uv=uv;
            mesh.RecalculateTangents();mesh.hideFlags=HideFlags.DontSave;mesh.UploadMeshData(true);filter.sharedMesh=mesh;meshes[key]=mesh;
        }
        static float AxisLength(Vector3 axis,Vector3 dims)
        {return Mathf.Abs(axis.x)*dims.x+Mathf.Abs(axis.y)*dims.y+Mathf.Abs(axis.z)*dims.z;}
        public static void Fixture(Vector3 position,int color,float range=10f,float intensity=2.5f,bool downward=true)
        {Fixture(position,CrestData.Color(color),range,intensity,downward,true);}
        public static void Fixture(Vector3 position,int color,float range,float intensity,bool downward,bool showLens)
        {Fixture(position,CrestData.Color(color),range,intensity,downward,showLens);}
        public static void Fixture(Vector3 position,Color color,float range=10f,float intensity=2.5f,bool downward=true)
        {Fixture(position,color,range,intensity,downward,true);}
        public static void Fixture(Vector3 position,Color color,float range,float intensity,bool downward,bool showLens)
        {
            if(!current||current.practicals.Count>=LampLimit)return;
            float maxC=Mathf.Max(color.r,Mathf.Max(color.g,color.b)),minC=Mathf.Min(color.r,Mathf.Min(color.g,color.b));
            if(downward&&maxC-minC<.27f&&position.y>-.6f&&!CrestMap.IsNearWeatherPortal(position,2.4f))
            {
                var theme=CrestMap.MapId==0?new Color(1f,.77f,.52f):CrestMap.MapId==1?new Color(.66f,.92f,.77f):new Color(.73f,.84f,1f);
                color=Color.Lerp(color,theme,.16f);
            }
            current.practicals.Add(new Practical(position,color,Mathf.Clamp(range,2f,26f),Mathf.Max(0f,intensity),downward));
            if(!showLens)return; // Keep the static light footprint; never leave an unsupported visible lamp.
            var lens=GameObject.CreatePrimitive(PrimitiveType.Cube);lens.name="SC lamp lens";
            lens.transform.SetParent(current.transform,false);lens.transform.position=position+Vector3.up*.07f;
            lens.transform.localScale=downward?new Vector3(.9f,.09f,.19f):new Vector3(.24f,.24f,.24f);
            var collider=lens.GetComponent<Collider>();if(collider){collider.enabled=false;Object.Destroy(collider);}
            var renderer=lens.GetComponent<Renderer>();var mat=GetMaterial("Lamp",Color24(color));
            if(mat)renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        static int Color24(Color c)
        {return (Mathf.RoundToInt(Mathf.Clamp01(c.r)*255)<<16)|(Mathf.RoundToInt(Mathf.Clamp01(c.g)*255)<<8)|Mathf.RoundToInt(Mathf.Clamp01(c.b)*255);}
    }
}

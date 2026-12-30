using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.FullGame
{
    // All models are visual-only fictional artifacts. Their gameplay still belongs to the host.
    public sealed class CrestItemArt : MonoBehaviour
    {
        public const int FlightCue=230, GroundCue=231, RemoveCue=232;
        public const int Biocapsule=6, FieldNode=7, Cassette=8;
        const string ResourcePath="SectorCrest/FullGame/ItemArt/";
        static readonly string[] Names={"Rupture","Absolute","Prometheus","Singularity","Decoy","Pulse","Biocapsule","FieldNode","Cassette"};
        static readonly GameObject[] prefabs=new GameObject[Names.Length];
        static readonly bool[] checkedPrefab=new bool[Names.Length];
        static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        static readonly List<CrestItemArt> active=new List<CrestItemArt>();
        static readonly List<CrestItemArt> markers=new List<CrestItemArt>();
        static Texture2D surface;
        static Material flightTrail;
        static readonly int[] throwablePalette={0xffa64f,0x82e8ff,0xff682f,0xad83ff,0xf5d760,0x74ffce};
        static readonly bool[] warnedPrefab=new bool[Names.Length];
        TrailRenderer trail;
        static readonly float[] targetSpan={.24f,.24f,.25f,.25f,.24f,.24f,.28f,.38f,.32f};
        static readonly float[] hardCap={.28f,.28f,.28f,.28f,.28f,.28f,.35f,.48f,.39f};
        int kind;
        float start,end;
        Vector3 from,to;
        Vector3 visualRelease;
        bool localFlight;
        bool flying,marker;
        Transform art;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetArt(){for(int i=0;i<Names.Length;i++){prefabs[i]=null;checkedPrefab[i]=false;warnedPrefab[i]=false;}materials.Clear();active.Clear();markers.Clear();surface=null;if(flightTrail)Destroy(flightTrail);flightTrail=null;}
        static Color C(float r,float g,float b)=>new Color(r,g,b,1);
        static Material Palette(Material imported){
            string name=imported?imported.name:"Gunmetal fallback";
            if(materials.TryGetValue(name,out var cached)&&cached)return cached;
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader||!shader.isSupported)return imported;
            Color color=C(.20f,.22f,.24f);float metal=.55f,smooth=.52f,glow=0;
            if(name.Contains("Charcoal")){color=C(.075f,.080f,.09f);metal=.45f;smooth=.50f;}
            else if(name.Contains("Steel")){color=C(.32f,.33f,.32f);metal=.75f;smooth=.6f;}
            else if(name.Contains("OrangePaint")){color=C(.48f,.13f,.025f);metal=.55f;}
            else if(name.Contains("RedPaint")){color=C(.34f,.04f,.025f);metal=.52f;}
            else if(name.Contains("YellowPaint")){color=C(.5f,.31f,.033f);metal=.48f;}
            else if(name.Contains("TealPaint")){color=C(.018f,.19f,.23f);metal=.56f;}
            else if(name.Contains("AmberGlow")){color=C(1,.17f,.013f);glow=2.1f;}
            else if(name.Contains("IceGlow")){color=C(.11f,.58f,.86f);glow=1.05f;}
            else if(name.Contains("FireGlow")){color=C(1,.055f,.006f);glow=2;}
            else if(name.Contains("VioletGlow")){color=C(.33f,.035f,.87f);glow=1.65f;}
            else if(name.Contains("GoldGlow")){color=C(1,.53f,.035f);glow=1.7f;}
            else if(name.Contains("CyanGlow")){color=C(.012f,.71f,.83f);glow=1.8f;}
            else if(name.Contains("MintGlow")){color=C(.04f,.77f,.50f);glow=1.3f;}
            var mat=new Material(shader){name="SC Item "+name,enableInstancing=true};
            if(glow>0){metal=.2f;smooth=.76f;}
            mat.EnableKeyword("_EMISSION");
            // Dark industrial levels still need a clearly readable thrown model.
            if(mat.HasProperty("_EmissionColor"))mat.SetColor("_EmissionColor",color*(glow>0?glow:.17f));
            if(glow<=0) {
                if(!surface)surface=Resources.Load<Texture2D>(ResourcePath+"Surface");
                if(surface){if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",surface);if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",surface);}
            }
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);
            if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",metal);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smooth);
            if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smooth);
            materials[name]=mat;return mat;
        }
        static Transform MakeModel(int type,Transform parent,bool ground)
        {
            if(type<0||type>=Names.Length||!parent)return null;
            if(!checkedPrefab[type]){checkedPrefab[type]=true;prefabs[type]=Resources.Load<GameObject>(ResourcePath+Names[type]);}
            if(!prefabs[type])return FallbackModel(type,parent,ground);
            // Model geometry is fitted while inactive under a detached unit-scale root.
            // Logical pivot follows the caller and carries lifetime, never world scale.
            var pivot=new GameObject("Decorative "+Names[type]).transform;pivot.gameObject.layer=2;
            pivot.SetParent(parent,false);
            var visual=CrestMetricArt.MakeRoot(Names[type]);
            var fitting=new GameObject("Metre fitting").transform;fitting.SetParent(visual.transform,false);
            var model=Instantiate(prefabs[type],fitting,false);model.name=Names[type];
            CrestMetricArt.Sanitize(model);
            foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.SetActive(true);
            var renderers=CrestMetricArt.MeshRenderers(model);
            foreach(var renderer in renderers)
            {
                var mats=renderer.sharedMaterials;
                for(int i=0;i<mats.Length;i++)mats[i]=Palette(mats[i]);renderer.sharedMaterials=mats;
                renderer.enabled=true;
            }
            if(!CrestMetricArt.Fit(Names[type],visual.transform,fitting,renderers,targetSpan[type],hardCap[type],
                ground?CrestMetricArt.Origin.Ground:CrestMetricArt.Origin.Center))
            {Destroy(visual);Destroy(pivot.gameObject);return FallbackModel(type,parent,ground);}
            CrestMetricArt.Bind(pivot,visual.transform);
            return pivot;
        }
        static Transform FallbackModel(int type,Transform parent,bool ground)
        {
            if(!warnedPrefab[type]){warnedPrefab[type]=true;Debug.LogWarning("[SC] Missing or rejected item FBX "+Names[type]+"; using metric cosmetic token.");}
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader||!shader.isSupported)return null;
            var pivot=new GameObject("Fallback "+Names[type]);pivot.layer=2;pivot.transform.SetParent(parent,false);
            var visual=CrestMetricArt.MakeRoot("Fallback "+Names[type]);
            var fitting=new GameObject("Metre fitting");fitting.transform.SetParent(visual.transform,false);
            var tint=type<6?CrestData.Color(throwablePalette[type]):type==6?new Color(.12f,.72f,.45f):type==7?new Color(1f,.50f,.04f):new Color(1f,.2f,.04f);
            for(int i=0;i<3;i++)
            {
                var prim=GameObject.CreatePrimitive(i==0?PrimitiveType.Capsule:PrimitiveType.Cylinder);
                prim.layer=2;prim.transform.SetParent(fitting.transform,false);
                var col=prim.GetComponent<Collider>();col.enabled=false;Destroy(col);
                prim.transform.localPosition=Vector3.up*(i==0?0:i==1?-.10f:.10f);
                prim.transform.localScale=i==0?new Vector3(.16f,.18f,.16f):new Vector3(.18f,.017f,.18f);
                string key="Fallback_"+type+(i==0?"_body":"_accent");
                if(!materials.TryGetValue(key,out var mat)||!mat)
                {
                    mat=new Material(shader){name=key};
                    Color c=i==0?new Color(.19f,.20f,.22f):tint;
                    if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",c);
                    if(mat.HasProperty("_Color"))mat.SetColor("_Color",c);
                    mat.EnableKeyword("_EMISSION");
                    if(mat.HasProperty("_EmissionColor"))mat.SetColor("_EmissionColor",c*(i==0?.22f:1.75f));
                    materials[key]=mat;
                }
                var rr=prim.GetComponent<Renderer>();rr.sharedMaterial=mat;rr.shadowCastingMode=ShadowCastingMode.Off;rr.receiveShadows=false;
            }
            if(!CrestMetricArt.Fit("Fallback "+Names[type],visual.transform,fitting.transform,CrestMetricArt.MeshRenderers(fitting),
                targetSpan[type],hardCap[type],ground?CrestMetricArt.Origin.Ground:CrestMetricArt.Origin.Center))
            {Destroy(visual);Destroy(pivot);return null;}
            CrestMetricArt.Bind(pivot.transform,visual.transform);
            return pivot.transform;
        }
        void CreateFlightTrail()
        {
            if(kind>=6)return;
            if(!flightTrail)
            {
                var sh=Resources.Load<Shader>("SectorCrest/FullGame/Projectiles/CrestGranitTrail");
                if(sh&&sh.isSupported)flightTrail=new Material(sh){name="SC grenade short luminous trail"};
            }
            if(!flightTrail)return;
            // The trail also uses a unit-scale sibling, not the scaled item/session parent.
            var go=CrestMetricArt.MakeRoot("Grenade motion streak");
            CrestMetricArt.Bind(transform,go.transform);
            trail=go.AddComponent<TrailRenderer>();trail.sharedMaterial=flightTrail;trail.time=.13f;
            trail.minVertexDistance=.035f;trail.startWidth=.032f;trail.endWidth=.004f;trail.alignment=LineAlignment.View;
            var c=CrestData.Color(throwablePalette[kind]);c.a=.80f;trail.startColor=c;c.a=0;trail.endColor=c;
            trail.shadowCastingMode=ShadowCastingMode.Off;trail.receiveShadows=false;trail.emitting=true;
            trail.Clear();
        }
        Vector3 VisualRelease()
        {
            Vector3 delta=to-from;
            Vector3 direction=delta.sqrMagnitude>.00001f?delta.normalized:Vector3.forward;
            Vector3 start=from+direction*Mathf.Min(.48f,delta.magnitude*.19f)+Vector3.up*.12f;
            // Only the thrower's local first-person view gets a safe release pose. Other
            // clients keep the source near that avatar, and the same endpoint/time.
            var local=CrestPlayer.Local;
            if(local&&local.view&&(from-(local.transform.position+Vector3.up*.45f)).sqrMagnitude<.16f)
            {
                localFlight=true;var camera=local.view.transform;
                float reach=Mathf.Min(.76f,delta.magnitude*.45f);
                start=camera.position+camera.forward*reach-camera.up*.23f+camera.right*.17f;
            }
            return start;
        }
        void FlightPose(float p)
        {
            transform.position=Vector3.Lerp(visualRelease,to,p)+Vector3.up*(Mathf.Sin(Mathf.PI*p)*.78f);
            if(art){art.localRotation=Quaternion.Euler(170*p,350*p,95*p);var metric=art.GetComponent<CrestMetricArt>();if(metric){var local=CrestPlayer.Local;metric.SetCameraHidden(localFlight&&local&&local.view&&(local.view.transform.position-transform.position).sqrMagnitude<.30f*.30f);}}
        }
        public static bool Attach(int type,Transform groundAnchor)=>MakeModel(type,groundAnchor,true);
        public static bool TryShow(int cue,Vector3 a,Vector3 b,int type,float seconds,float radius)
        {
            if(cue!=FlightCue&&cue!=GroundCue&&cue!=RemoveCue)return false;
            if(type<0||type>=Names.Length||!CrestSession.Instance||!CrestSession.Instance.IsSpawned)return true;
            if(cue==RemoveCue){for(int i=markers.Count-1;i>=0;i--){var m=markers[i];if(m&&m.kind==type&&(m.to-a).sqrMagnitude<.04f)Destroy(m.gameObject);}return true;}
            if(!float.IsFinite(seconds)||seconds<=0||!float.IsFinite(a.x+a.y+a.z+b.x+b.y+b.z))return true;
            markers.RemoveAll(x=>!x);active.RemoveAll(x=>!x);
            bool ground=cue==GroundCue;
            if(ground){foreach(var marker in markers)if(marker&&marker.kind==type&&(marker.to-a).sqrMagnitude<.025f){marker.end=Time.time+Mathf.Clamp(seconds,.05f,12);return true;}}
            if(active.Count>=64)return true; // presentation load bound, never alters server logic
            var go=new GameObject("SC Cosmetic "+Names[type]);go.transform.SetParent(CrestSession.Instance.transform,false);
            go.layer=2;go.transform.position=a;
            var item=go.AddComponent<CrestItemArt>();item.kind=type;item.from=a;item.to=ground?a:b;item.start=Time.time;
            item.end=item.start+Mathf.Clamp(seconds,.05f,12);item.flying=!ground;item.marker=ground;
            item.art=MakeModel(type,go.transform,ground);
            if(!item.art){Destroy(go);return true;}
            if(item.flying){item.visualRelease=item.VisualRelease();item.FlightPose(0);item.CreateFlightTrail();}
            active.Add(item);if(ground)markers.Add(item);
            return true;
        }
        void Update(){
            if(!CrestSession.Instance||!CrestSession.Instance.Ready){Destroy(gameObject);return;}
            if(Time.time>=end)
            {
                if(flying&&trail&&trail.emitting){FlightPose(1);trail.emitting=false;if(art)art.gameObject.SetActive(false);}
                if(!flying||!trail||Time.time>=end+.13f)Destroy(gameObject);
                return;
            }
            if(marker&&!((CrestSession.Instance.Phase.Value==1||CrestSession.Instance.Phase.Value==2))){Destroy(gameObject);return;}
            if(flying){
                float p=Mathf.Clamp01((Time.time-start)/Mathf.Max(.001f,end-start));
                FlightPose(p);
            }
        }
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Sector Crest/Validate metric combat props (Play Mode)")]
        static void ValidateMetricProps()
        {
            if(!Application.isPlaying){Debug.LogWarning("[SC metric art] First enter Play Mode on the normal FullGame scene.");return;}
            var test=new GameObject("Temporary metric validation parent");
            test.transform.SetPositionAndRotation(new Vector3(19,23,31),Quaternion.Euler(21,83,12));
            test.transform.localScale=new Vector3(100,.01f,7);
            int pass=0,total=0;
            for(int type=0;type<Names.Length;type++)for(int pose=0;pose<(type<6?2:1);pose++)
            {
                bool ground=type>=6||pose==1;total++;
                var p=MakeModel(type,test.transform,ground);
                if(p)
                {
                    if(!ground)p.localRotation=Quaternion.Euler(32,71,121);
                    var metric=p.GetComponent<CrestMetricArt>();metric.Sync();
                    var rr=CrestMetricArt.MeshRenderers(metric.Visual.gameObject);
                    if(CrestMetricArt.TryWorldSize(metric.Visual,rr,out var size,out float diameter)&&diameter<=hardCap[type]+.002f)
                    {
                        pass++;Debug.Log("[SC metric art] "+Names[type]+(ground?" ground":" flight")+" size "+size.ToString("F3")+" m; any-angle cap "+diameter.ToString("F3")+" m");
                    }
                    else Debug.LogError("[SC metric art] "+Names[type]+" world bounds check failed.");
                }
            }
            CrestDeviceArt.ValidateMetricForLab(test.transform);
            CrestGranitVisual.ValidateMetricForLab(test.transform);
            SectorCrest.HookerKit.HookerVisual.ValidateMetricForLab(test.transform);
            Debug.Log("[SC metric art] Item world scale checks: "+pass+"/"+total+"; see separate device/shell results.");
            Destroy(test);
        }
#endif
        void OnDestroy(){active.Remove(this);markers.Remove(this);}
    }
}

using UnityEngine;
using UnityEngine.Rendering;
namespace SectorCrest.FullGame
{
    // Presentation only. Server supplies exact launch, velocity, contact, cloud center, range and lifetime.
    // Fixed-capacity lazy pools; no per-drop collider, rigidbody, mesh, material or light.
    public sealed class CrestCinematicAcid : MonoBehaviour
    {
        public const int FlightCap=24, BeadsPerFlight=7, SplashCap=144, PoolCap=18, MistPerPool=2;
        static CrestCinematicAcid instance;
        static readonly int TintId=Shader.PropertyToID("_CrestTint");
        static readonly int MainTexId=Shader.PropertyToID("_BaseMap");
        readonly System.Random rng=new System.Random(12054);
        readonly RaycastHit[] surfaceHits=new RaycastHit[20];
        Mesh beadMesh, planeMesh;
        Material beadMaterial, mistMaterial, decalMaterial;
        bool ready;
        class Visual
        {
            public GameObject go; public Transform tr; public MeshRenderer renderer; public MaterialPropertyBlock block;
            public void Pose(Vector3 position,Quaternion rotation,Vector3 scale,Color color)
            {
                tr.SetPositionAndRotation(position,rotation);tr.localScale=scale;
                block.SetColor(TintId,color);renderer.SetPropertyBlock(block);
                if(!go.activeSelf)go.SetActive(true);
            }
            public void Hide(){if(go && go.activeSelf)go.SetActive(false);}
        }
        class Flight
        {
            public bool active;public int id;public Vector3 from,velocity;public float start,life,seed;
            public readonly Visual[] beads=new Visual[BeadsPerFlight];
        }
        class Drop
        {
            public bool active;public Vector3 at,velocity,normal;public float start,life,size,seed;
            public Visual visual;
        }
        class Puddle
        {
            public bool active;public Vector3 at,normal;public Quaternion rotation;public float start,life,radius,seed;
            public Visual decal;public readonly Visual[] fog=new Visual[MistPerPool];
        }
        readonly Flight[] flights=new Flight[FlightCap];
        readonly Drop[] splashes=new Drop[SplashCap];
        readonly Puddle[] pools=new Puddle[PoolCap];
        float R()=>(float)rng.NextDouble();
        static float Unit01(float t)=>Mathf.Clamp01(t);
        static Vector3 Arc(Vector3 at,Vector3 velocity,float seconds)=>at+velocity*seconds+Vector3.down*(4.905f*seconds*seconds);
        static Vector3 ArcVelocity(Vector3 velocity,float seconds)=>velocity+Vector3.down*(9.81f*seconds);
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
        public static void Show(int kind,Vector3 at,Vector3 direction,int color,float seconds,float radius)
        {
            if(!CrestMap.Root || !Finite(at)||!Finite(direction)||!Finite(seconds)||!Finite(radius)||seconds<=0)return;
            if(kind!=65 && kind!=66 && !(kind==4 && color==0x9dff21))return;
            if(!instance || instance.transform.parent!=CrestMap.Root.transform)
            {
                var root=new GameObject("SC acid • pooled 3D droplets and flat decals");
                root.transform.SetParent(CrestMap.Root.transform,false);instance=root.AddComponent<CrestCinematicAcid>();
            }
            if(!instance.ready)
            {
                // The old paths are preserved for a project with an incomplete import.
                if(kind==4)CrestEffects.Show(kind,at,direction,color,seconds,radius);
                else CrestBurst.Show(kind,at,direction,color,seconds,radius);
                return;
            }
            if(kind==65)instance.Launch(color,at,direction,seconds);
            else if(kind==66)instance.Impact(color,at,direction,seconds,radius);
            else instance.AddPuddle(at,radius,seconds);
        }
        void Awake()
        {
            Shader bead=Resources.Load<Shader>("SectorCrest/FullGame/Effects/CrestAcidDrop");
            Shader mist=Resources.Load<Shader>("SectorCrest/FullGame/Effects/CrestAcidMist");
            Shader decal=Resources.Load<Shader>("SectorCrest/FullGame/Effects/CrestAcidDecal");
            Texture2D texture=Resources.Load<Texture2D>("SectorCrest/FullGame/Effects/Acid_Puddle_RGBA");
            ready=bead && mist && decal && texture && bead.isSupported && mist.isSupported && decal.isSupported;
            if(!ready){Debug.LogWarning("[SC Acid] Missing or unsupported acid assets; using legacy acid presentation.",this);return;}
            beadMaterial=new Material(bead){name="SC acid bead shared"};
            mistMaterial=new Material(mist){name="SC acid vapor shared"};
            decalMaterial=new Material(decal){name="SC acid floor shared"};
            decalMaterial.SetTexture(MainTexId,texture);
            beadMesh=MakeSphere(12,8);planeMesh=MakePlane();
            for(int i=0;i<flights.Length;i++)flights[i]=new Flight();
            for(int i=0;i<splashes.Length;i++)splashes[i]=new Drop();
            for(int i=0;i<pools.Length;i++)pools[i]=new Puddle();
        }
        Visual Get(ref Visual visual,string label,Mesh mesh,Material material)
        {
            if(visual!=null)return visual;
            var go=new GameObject(label);go.transform.SetParent(transform,false);go.SetActive(false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            visual=new Visual{go=go,tr=go.transform,renderer=renderer,block=new MaterialPropertyBlock()};return visual;
        }
        void Hide(Flight f){f.active=false;foreach(var b in f.beads)if(b!=null)b.Hide();}
        void Hide(Drop d){d.active=false;if(d.visual!=null)d.visual.Hide();}
        void Hide(Puddle p){p.active=false;if(p.decal!=null)p.decal.Hide();foreach(var v in p.fog)if(v!=null)v.Hide();}
        int FindFlight(int id)
        {
            for(int i=0;i<flights.Length;i++)if(flights[i].active && flights[i].id==id)return i;
            return -1;
        }
        void Launch(int id,Vector3 at,Vector3 velocity,float life)
        {
            int slot=FindFlight(id);float oldest=float.PositiveInfinity;
            if(slot<0)for(int i=0;i<flights.Length;i++)
            {if(!flights[i].active){slot=i;break;}if(flights[i].start<oldest){oldest=flights[i].start;slot=i;}}
            var f=flights[slot];Hide(f);f.active=true;f.id=id;f.from=at;f.velocity=velocity;f.start=Time.time;f.life=life;f.seed=R()*20;
            DrawFlight(f,0);
        }
        static Quaternion Aim(Vector3 velocity)
        {
            if(velocity.sqrMagnitude<.0001f)return Quaternion.identity;
            return Quaternion.LookRotation(velocity.normalized,Mathf.Abs(velocity.normalized.y)>.96f?Vector3.right:Vector3.up);
        }
        static Color DropTint(float x,float alpha)=>Color.Lerp(new Color(.29f,.42f,.035f,alpha),new Color(.65f,.80f,.095f,alpha),Unit01(x));
        void DrawFlight(Flight f,float t)
        {
            var headV=ArcVelocity(f.velocity,t);float speed=Mathf.Max(4f,headV.magnitude);
            for(int i=0;i<BeadsPerFlight;i++)
            {
                float dist=i==0?0:.14f+i*.13f;
                float q=t-dist/speed;
                if(q<0){if(f.beads[i]!=null)f.beads[i].Hide();continue;}
                Vector3 v=ArcVelocity(f.velocity,q), center=Arc(f.from,f.velocity,q);Quaternion rot=Aim(v);
                float seed=f.seed+i*2.15f;
                if(i>0)center+=rot*new Vector3(Mathf.Sin(seed+t*13)*.045f*i/4,Mathf.Cos(seed+t*10)*.038f*i/4,0);
                float size=i==0?.24f:i<3?.16f:.076f+(Mathf.Sin(seed)*.5f+.5f)*.037f;
                float tail=i==0?1.52f:i<3?1.35f:1.75f;
                var bead=Get(ref f.beads[i],"Acid bead",beadMesh,beadMaterial);
                bead.Pose(center,rot,new Vector3(size,size*.90f,size*tail),DropTint(i==0?.62f:.38f+(Mathf.Sin(seed)*.5f+.5f)*.36f,.93f));
            }
        }
        // Probe only local world geometry, never alters hit detection or adds a collider.
        bool Surface(Vector3 from,Vector3 direction,float reach,out RaycastHit result)
        {
            result=default;float best=reach+.001f;
            int count=Physics.RaycastNonAlloc(from,direction,surfaceHits,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var h=surfaceHits[i];if(!h.collider||h.distance>=best||h.collider.GetComponentInParent<CrestEnemy>()||h.collider.GetComponentInParent<CrestPlayer>()||h.collider.GetComponentInParent<CrestCorpsePhysics>())continue;
                result=h;best=h.distance;
            }
            return best<=reach;
        }
        void Impact(int id,Vector3 at,Vector3 velocity,float life,float radius)
        {
            int flight=FindFlight(id);if(flight>=0)Hide(flights[flight]);
            Vector3 normal=velocity.sqrMagnitude>.0001f?-velocity.normalized:Vector3.up;
            if(velocity.sqrMagnitude>.0001f && Surface(at-velocity.normalized*.14f,velocity.normalized,.3f,out var wall))normal=wall.normal;
            if(Surface(at+Vector3.up*.21f,Vector3.down,.38f,out var floor) && floor.normal.y>.65f && Mathf.Abs(floor.point.y-at.y)<.13f)normal=floor.normal;
            Quaternion orient=Quaternion.FromToRotation(Vector3.up,normal);
            int count=20;float k=Mathf.Clamp(radius*.7f,.55f,1.35f);
            for(int i=0;i<count;i++)
            {
                float theta=(i+R()*.5f)*Mathf.PI*2/count;
                var radial=orient*new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta));
                Vector3 speed=radial*((.65f+R()*3.2f)*k)+normal*(.55f+R()*1.8f);
                EmitDrop(at+normal*.037f+radial*.018f,speed,normal,life*(.48f+R()*.45f),.035f+R()*.058f);
            }
        }
        void EmitDrop(Vector3 at,Vector3 speed,Vector3 normal,float life,float size)
        {
            int slot=0;float oldest=float.PositiveInfinity;
            for(int i=0;i<splashes.Length;i++)
            {if(!splashes[i].active){slot=i;break;}if(splashes[i].start<oldest){oldest=splashes[i].start;slot=i;}}
            var d=splashes[slot];d.active=true;d.at=at;d.velocity=speed;d.normal=normal;d.start=Time.time;d.life=life;d.size=size;d.seed=R();
            DrawDrop(d,0);
        }
        void DrawDrop(Drop d,float age)
        {
            Vector3 pos=Arc(d.at,d.velocity,age),v=ArcVelocity(d.velocity,age);
            // Drops disappearing at the impact plane remain visual only, do not hit or damage anything.
            if(age>0 && Vector3.Dot(pos-d.at,d.normal)<-.012f){Hide(d);return;}
            float fade=1-Mathf.SmoothStep(0,1,Unit01((age/d.life-.58f)/.42f));float size=d.size*Mathf.Lerp(1,.42f,Unit01(age/d.life));
            var visual=Get(ref d.visual,"Acid splash bead",beadMesh,beadMaterial);
            visual.Pose(pos,Aim(v),new Vector3(size,size,size*(1.15f+Mathf.Min(1.3f,v.magnitude*.19f))),DropTint(d.seed,fade*.94f));
        }
        void AddPuddle(Vector3 at,float radius,float life)
        {
            if(radius<=0)return;
            int slot=0;float oldest=float.PositiveInfinity;
            for(int i=0;i<pools.Length;i++)
            {if(!pools[i].active){slot=i;break;}if(pools[i].start<oldest){oldest=pools[i].start;slot=i;}}
            var p=pools[slot];Hide(p);p.active=true;p.start=Time.time;p.life=life;p.radius=radius;p.seed=R()*6.283f;
            // RPC cloud origin is already the authoritative floor center; only small visual alignment is allowed.
            p.at=at+Vector3.up*.012f;p.normal=Vector3.up;
            if(Surface(at+Vector3.up*.20f,Vector3.down,.42f,out var floor) && floor.normal.y>.72f && Mathf.Abs(floor.point.y-at.y)<.16f)
            {p.normal=floor.normal;p.at=floor.point+floor.normal*.025f;}
            p.rotation=Quaternion.FromToRotation(Vector3.up,p.normal)*Quaternion.AngleAxis(R()*360,Vector3.up);
            DrawPool(p,0);
        }
        void DrawPool(Puddle p,float age)
        {
            float t=Unit01(age/p.life);
            // The authored 1024px sprite has main component radial 95th percentile ~0.349 UV;
            // 2.85*radius makes that boundary the actual existing gameplay radius. Satellite droplets may extend beyond.
            float stretch=Mathf.Lerp(.48f,1,Mathf.SmoothStep(0,1,Unit01(age/Mathf.Min(.46f,p.life*.40f))));
            float fade=1-Mathf.SmoothStep(0,1,Unit01((t-.8f)/.2f));
            float size=2.85f*p.radius*stretch;
            Get(ref p.decal,"Acid puddle (one transparent quad)",planeMesh,decalMaterial).Pose(p.at,p.rotation,new Vector3(size,1,size),new Color(1,1,1,fade));
            // Faint 3D volumetric-look mesh vapour, always only two puffs per puddle.
            // Keep ground flat; smoke is a separate atmospheric element, not part of the decal.
            for(int i=0;i<MistPerPool;i++)
            {
                float wave=Mathf.Repeat(age*.48f+i*.51f+p.seed*.23f,1);
                float a=p.seed+i*3.1f+wave*.5f;
                Vector3 offset=p.rotation*new Vector3(Mathf.Cos(a)*p.radius*.22f,0,Mathf.Sin(a)*p.radius*.22f);
                Vector3 pos=p.at+offset+Vector3.up*(.15f+wave*Mathf.Min(.65f,p.radius*.27f));
                float puff=Mathf.Min(p.radius,.83f)*Mathf.Lerp(.65f,1.26f,wave);
                float opacity=.16f*fade*Mathf.Sin(Mathf.PI*wave)*Unit01(age/.25f);
                Get(ref p.fog[i],"Acid vapor",beadMesh,mistMaterial).Pose(pos,Quaternion.identity,new Vector3(puff,puff*.72f,puff),new Color(.52f,.67f,.23f,opacity));
            }
        }
        void Update()
        {
            if(!ready)return;float now=Time.time;
            foreach(var f in flights)if(f.active){float t=now-f.start;if(t>=f.life)Hide(f);else DrawFlight(f,Mathf.Max(0,t));}
            foreach(var d in splashes)if(d.active){float t=now-d.start;if(t>=d.life)Hide(d);else DrawDrop(d,Mathf.Max(0,t));}
            foreach(var p in pools)if(p.active){float t=now-p.start;if(t>=p.life)Hide(p);else DrawPool(p,Mathf.Max(0,t));}
        }
        static Mesh MakeSphere(int longitudes,int latitudes)
        {
            int n=(longitudes+1)*(latitudes+1);var vertices=new Vector3[n];var normals=new Vector3[n];var tris=new int[longitudes*latitudes*6];int w=longitudes+1, k=0;
            for(int y=0;y<=latitudes;y++)for(int x=0;x<=longitudes;x++)
            {
                float phi=y*Mathf.PI/latitudes,theta=x*Mathf.PI*2/longitudes;
                Vector3 norm=new Vector3(Mathf.Sin(phi)*Mathf.Cos(theta),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(theta));
                int i=y*w+x;normals[i]=norm;vertices[i]=norm*.5f;
                if(x<longitudes&&y<latitudes){tris[k++]=i;tris[k++]=i+1;tris[k++]=i+w;tris[k++]=i+1;tris[k++]=i+w+1;tris[k++]=i+w;}
            }
            var mesh=new Mesh{name="SC shared acid sphere"};mesh.vertices=vertices;mesh.normals=normals;mesh.triangles=tris;mesh.RecalculateBounds();mesh.UploadMeshData(true);return mesh;
        }
        static Mesh MakePlane()
        {
            var mesh=new Mesh{name="SC acid ground flat quad"};
            mesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,-.5f),new Vector3(.5f,0,.5f)};
            mesh.normals=new[]{Vector3.up,Vector3.up,Vector3.up,Vector3.up};mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.right,Vector2.one};
            mesh.triangles=new[]{0,1,2,2,1,3};mesh.RecalculateBounds();mesh.UploadMeshData(true);return mesh;
        }
        void OnDestroy()
        {
            if(beadMesh)Destroy(beadMesh);if(planeMesh)Destroy(planeMesh);
            if(beadMaterial)Destroy(beadMaterial);if(mistMaterial)Destroy(mistMaterial);if(decalMaterial)Destroy(decalMaterial);
            if(instance==this)instance=null;
        }
    }
}

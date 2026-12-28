using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.FullGame
{
    // Cosmetic-only local explosion. The server still performs all damage, and
    // CrestCorpsePhysics/CrestGoreFx still own the real severed model fragments.
    // Lives on the current map, not on the mob (which despawns after 0.42 s).
    public sealed class CrestCinematicBomber : MonoBehaviour
    {
        const int Capacity=4;
        const int FireCount=8, SmokeCount=5, BloodCount=3;
        const float Duration=2.7f;
        static CrestCinematicBomber instance;
        static readonly int TintId=Shader.PropertyToID("_Tint"), ModeId=Shader.PropertyToID("_Mode"),
            FadeId=Shader.PropertyToID("_Fade"), PhaseId=Shader.PropertyToID("_Phase"), SeedId=Shader.PropertyToID("_Seed");
        static readonly RaycastHit[] groundHits=new RaycastHit[24];

        sealed class Lobe
        {
            public Transform t; public MeshRenderer renderer;
            public Vector3 drift, shape;
            public Quaternion rotation;
            public float size, seed, delay;
        }
        sealed class Slot
        {
            public GameObject root;
            public readonly Lobe[] fire=new Lobe[FireCount], smoke=new Lobe[SmokeCount],
                blood=new Lobe[BloodCount], pressure=new Lobe[2], dust=new Lobe[2];
            public Light flash;
            public float started=-100, radius, ground;
            public Vector3 origin;
        }
        readonly Slot[] slots=new Slot[Capacity];
        readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly List<Material> ownedMaterials=new List<Material>();
        MaterialPropertyBlock block;
        Mesh puff, shock, dustRing, sparkMesh, dropMesh, gritMesh;
        Material fireMaterial, smokeMaterial, bloodMaterial, pressureMaterial, dustMaterial;
        Material sparkMaterial, dropletMaterial, gritMaterial;
        ParticleSystem sparks,drops,grit;
        bool ready;
        int eventSequence;
        System.Random random;
        float R()=> (float)random.NextDouble();
        Vector3 Scatter()
        {
            float y=R()*2f-1, a=R()*Mathf.PI*2;
            float len=Mathf.Sqrt(Mathf.Max(0,1-y*y));return new Vector3(Mathf.Cos(a)*len,y,Mathf.Sin(a)*len);
        }

        public static bool Show(Vector3 at, Vector3 direction, int color, float seconds, float radius)
        {
            if(!CrestMap.Root || !float.IsFinite(radius) || radius<=0 ||
                !float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z))return false;
            if(!instance || instance.transform.parent!=CrestMap.Root.transform)
            {
                if(instance)Destroy(instance.gameObject);
                var go=new GameObject("Crest - cinematic bomber pool");
                go.transform.SetParent(CrestMap.Root.transform,false);
                instance=go.AddComponent<CrestCinematicBomber>();
            }
            if(!instance.ready)return false;
            instance.Play(at,radius);
            return true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPool(){instance=null;}

        void Awake()
        {
            var shader=Resources.Load<Shader>("SectorCrest/FullGame/Shaders/CrestBomberVolume");
            if(!shader)shader=Shader.Find("SectorCrest/BomberVolume");
            if(!shader || !shader.isSupported){Debug.LogWarning("[SC] CrestBomberVolume shader missing or unsupported. Using legacy blast.",this);enabled=false;return;}
            block=new MaterialPropertyBlock();
            puff=Sphere("SC Bomber irregular cloud",16,10,new Vector3(1,1,1),.16f);
            sparkMesh=Sphere("SC Bomber ember",7,5,new Vector3(.38f,1.65f,.38f),.08f);
            dropMesh=Sphere("SC Bomber liquid bead",8,5,new Vector3(.65f,1.25f,.65f),.08f);
            gritMesh=Sphere("SC Bomber grit",6,4,new Vector3(.75f,1.1f,.84f),.23f);
            shock=Ring("SC Bomber pressure front",72,false);
            dustRing=Ring("SC Bomber dust toroid",48,true);

            fireMaterial=MakeMaterial(shader,"Flame · hot turbulence",0,true);
            smokeMaterial=MakeMaterial(shader,"Smoke · dark ash",1,true);
            pressureMaterial=MakeMaterial(shader,"Pressure · air crest",2,false);
            dustMaterial=MakeMaterial(shader,"Dust · earthen",3,false);
            bloodMaterial=MakeMaterial(shader,"Blood · aerosol",1,true);
            sparkMaterial=MakeMaterial(shader,"Ember · moving mesh",4,true);
            dropletMaterial=MakeMaterial(shader,"Blood · moving mesh",5,true);
            gritMaterial=MakeMaterial(shader,"Grit · moving mesh",6,true);

            sparks=MakeSystem("Bomber · mesh embers",sparkMesh,sparkMaterial,200,.65f);
            drops=MakeSystem("Bomber · blood spray",dropMesh,dropletMaterial,260,1.15f);
            grit=MakeSystem("Bomber · ground grit",gritMesh,gritMaterial,128,1.1f);

            for(int i=0;i<Capacity;i++)
            {
                var s=slots[i]=new Slot{root=new GameObject("Bomber explosion slot "+i)};
                s.root.transform.SetParent(transform,false);
                for(int j=0;j<FireCount;j++)s.fire[j]=MakeLobe(s.root.transform,"Fire "+j,puff,fireMaterial);
                for(int j=0;j<SmokeCount;j++)s.smoke[j]=MakeLobe(s.root.transform,"Smoke "+j,puff,smokeMaterial);
                for(int j=0;j<BloodCount;j++)s.blood[j]=MakeLobe(s.root.transform,"Blood aerosol "+j,puff,bloodMaterial);
                for(int j=0;j<2;j++)
                {
                    s.pressure[j]=MakeLobe(s.root.transform,"Pressure front "+j,shock,pressureMaterial);
                    s.dust[j]=MakeLobe(s.root.transform,"Dust toroid "+j,dustRing,dustMaterial);
                }
                var lamp=new GameObject("Momentary flash");lamp.transform.SetParent(s.root.transform,false);
                s.flash=lamp.AddComponent<Light>();s.flash.type=LightType.Point;s.flash.shadows=LightShadows.None;
                s.flash.color=new Color(1,.43f,.12f);s.flash.enabled=false;
                s.root.SetActive(false);
            }
            ready=true;
        }
        Material MakeMaterial(Shader shader,string title,int mode,bool cullBack)
        {
            var mat=new Material(shader){name="SC Bomber "+title};
            mat.SetFloat(ModeId,mode);mat.SetFloat("_Cull",cullBack?2:0);
            mat.SetColor(TintId,Color.white);mat.SetFloat(FadeId,1);
            ownedMaterials.Add(mat);return mat;
        }
        Lobe MakeLobe(Transform parent,string title,Mesh mesh,Material mat)
        {
            var go=new GameObject(title);go.layer=2;
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            return new Lobe{t=go.transform,renderer=renderer};
        }
        ParticleSystem MakeSystem(string title,Mesh mesh,Material mat,int cap,float gravity)
        {
            var go=new GameObject(title);go.layer=2;go.transform.SetParent(transform,false);
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.maxParticles=cap;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=gravity;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.startLifetime=1;
            var emit=ps.emission;emit.enabled=false;var shape=ps.shape;shape.enabled=false;
            var color=ps.colorOverLifetime;color.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,.58f),new GradientAlphaKey(0,1)});
            color.color=gradient;
            var size=ps.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,.65f));
            var renderer=go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=mesh;renderer.sharedMaterial=mat;
            renderer.alignment=ParticleSystemRenderSpace.Velocity;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{
                ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV});
            ps.Play();return ps;
        }
        void Emit(ParticleSystem ps,Vector3 position,Vector3 velocity,Color tint,float size,float life)
        {
            if(ps.particleCount>=ps.main.maxParticles)return;
            var p=new ParticleSystem.EmitParams{position=position,velocity=velocity,startColor=tint,
                startSize=size,startLifetime=life,rotation=R()*360};
            ps.Emit(p,1);
        }

        static float FindFloor(Vector3 from)
        {
            int n=Physics.RaycastNonAlloc(from+Vector3.up*.25f,Vector3.down,groundHits,5,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float y=from.y-.84f,best=float.MaxValue;
            for(int i=0;i<n;i++)
            {
                var h=groundHits[i];if(!h.collider || h.normal.y<.35f || h.distance>=best ||
                    h.collider.GetComponentInParent<CrestEnemy>() ||
                    h.collider.GetComponentInParent<CrestPlayer>() ||
                    h.collider.GetComponentInParent<CrestCorpsePhysics>())continue;
                best=h.distance;y=h.point.y;
            }
            return y;
        }
        void Play(Vector3 at,float radius)
        {
            // Local cosmetic seed; never consumes UnityEngine.Random gameplay state.
            unchecked{random=new System.Random(Mathf.RoundToInt(at.x*101)*73856093 ^
                Mathf.RoundToInt(at.y*101)*19349663 ^ Mathf.RoundToInt(at.z*101)*83492791 ^ ++eventSequence);}
            Slot s=slots[0];for(int i=0;i<slots.Length;i++)
                if(!slots[i].root.activeSelf || slots[i].started<s.started){s=slots[i];if(!s.root.activeSelf)break;}
            s.root.SetActive(true);s.started=Time.time;s.radius=Mathf.Clamp(radius,.10f,32);
            s.origin=at;s.ground=FindFloor(at)+.018f;s.root.transform.position=at;
            for(int i=0;i<s.fire.Length;i++)
            {
                var l=s.fire[i];var d=Scatter();d.y=Mathf.Max(-.15f,d.y);
                l.drift=d*(.34f+R()*.17f)*s.radius;l.drift.y+=s.radius*.10f;
                l.shape=new Vector3(.88f+R()*.28f,.74f+R()*.30f,.88f+R()*.28f);
                l.size=i==0?.35f:.22f+R()*.10f;l.seed=R()*80;l.delay=i==0?0:R()*.045f;
                l.rotation=Quaternion.Euler(R()*120,R()*360,R()*80);l.renderer.enabled=true;
            }
            for(int i=0;i<s.smoke.Length;i++)
            {
                var l=s.smoke[i];var d=Scatter();d.y=Mathf.Abs(d.y);
                l.drift=d*s.radius*(.23f+R()*.18f)+Vector3.up*s.radius*.21f;
                l.shape=new Vector3(1,.75f+R()*.35f,1);
                l.size=.22f+R()*.13f;l.seed=R()*80;l.delay=.09f+R()*.13f;
                l.rotation=Quaternion.Euler(R()*180,R()*360,R()*180);l.renderer.enabled=false;
            }
            for(int i=0;i<s.blood.Length;i++)
            {
                var l=s.blood[i];var d=Scatter();d.y=Mathf.Max(.08f,d.y);
                l.drift=d*s.radius*(.42f+R()*.17f);
                l.shape=new Vector3(1,.43f+R()*.3f,1);
                l.size=.14f+R()*.1f;l.seed=R()*80;l.delay=.025f+R()*.06f;
                l.rotation=Quaternion.Euler(R()*20,R()*360,R()*20);l.renderer.enabled=false;
            }
            for(int i=0;i<2;i++)
            {
                s.pressure[i].seed=R()*80;s.pressure[i].renderer.enabled=false;
                s.dust[i].seed=R()*80;s.dust[i].renderer.enabled=false;
            }
            s.flash.transform.position=at+Vector3.up*.18f;
            s.flash.range=Mathf.Clamp(s.radius*1.9f,1,20);s.flash.intensity=5;s.flash.enabled=true;
            // Keep actual body fragments in CrestCorpsePhysics. These are only liquid, ember and dust.
            for(int i=0;i<44;i++)
            {
                var d=Scatter();d.y=Mathf.Abs(d.y)*.8f+.1f;
                Emit(sparks,at+d*.1f,d*(5+R()*12)*Mathf.Clamp(s.radius/5,.35f,2),
                    Color.Lerp(new Color(1,.22f,.035f),new Color(1,.86f,.42f),R()),.045f+R()*.095f,.28f+R()*.7f);
            }
            for(int i=0;i<58;i++)
            {
                var d=Scatter();d.y=Mathf.Max(-.17f,d.y)+.16f;
                Emit(drops,at+d*.15f,d*(4+R()*10)*Mathf.Clamp(s.radius/5,.35f,2),
                    Color.Lerp(new Color(.29f,.015f,.012f),new Color(.72f,.06f,.034f),R()),.037f+R()*.062f,.24f+R()*.65f);
            }
            for(int i=0;i<28;i++)
            {
                float a=R()*Mathf.PI*2;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var origin=new Vector3(at.x,s.ground+.04f,at.z)+d*(.08f+R()*.5f);
                Emit(grit,origin,d*(3+R()*7)+Vector3.up*(1+R()*3),new Color(.46f,.34f,.23f),.035f+R()*.07f,.25f+R()*.52f);
            }
            Animate(s,0);
        }
        void Paint(Lobe l, Color tint,float fade,float phase)
        {
            l.renderer.enabled=fade>.003f;
            if(!l.renderer.enabled)return;
            block.Clear();block.SetColor(TintId,tint);block.SetFloat(FadeId,fade);
            block.SetFloat(PhaseId,phase);block.SetFloat(SeedId,l.seed);
            l.renderer.SetPropertyBlock(block);
        }
        void MoveLobe(Lobe l,Vector3 center,float radius,float t,float drift,float rise)
        {
            l.t.SetPositionAndRotation(center+l.drift*drift+Vector3.up*rise,l.rotation);
            l.t.localScale=l.shape*(radius*l.size*t);
        }
        static float Ease(float x)=>1-Mathf.Pow(1-Mathf.Clamp01(x),2);
        static float Window(float t,float fadeIn,float fadeOut)
        {return Mathf.SmoothStep(0,1,Mathf.Clamp01(t/fadeIn))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-fadeOut)/(1-fadeOut))));}

        void Animate(Slot s,float age)
        {
            float r=s.radius;
            for(int i=0;i<s.fire.Length;i++)
            {
                var l=s.fire[i];float t=(age-l.delay)/(.54f+i*.014f);
                if(t<0 || t>=1){l.renderer.enabled=false;continue;}
                                float opacity=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,1,t)))*.65f;
                if(CrestPlayer.Local && CrestPlayer.Local.view)
                    opacity*=Mathf.Lerp(.30f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.1f,5.5f,Vector3.Distance(CrestPlayer.Local.view.transform.position,s.origin))));
                float expansion=.23f+1.12f*Ease(t);MoveLobe(l,s.origin,r,expansion,.24f*Ease(t),r*.025f*t);
                Paint(l,Color.Lerp(new Color(1.25f,.76f,.19f),new Color(.95f,.23f,.028f),t),
                    opacity,t);
            }
            for(int i=0;i<s.smoke.Length;i++)
            {
                var l=s.smoke[i];float t=(age-l.delay)/(2.15f+i*.055f);
                if(t<0 || t>=1){l.renderer.enabled=false;continue;}
                MoveLobe(l,s.origin,r,.42f+1.45f*Ease(t),Ease(t)*.95f,r*.04f*t);
                Paint(l,Color.Lerp(new Color(.24f,.16f,.12f),new Color(.15f,.145f,.14f),t),
                    Window(t,.12f,.58f)*.65f,t);
            }
            for(int i=0;i<s.blood.Length;i++)
            {
                var l=s.blood[i];float t=(age-l.delay)/(.75f+i*.13f);
                if(t<0 || t>=1){l.renderer.enabled=false;continue;}
                MoveLobe(l,s.origin,r,.45f+1.2f*Ease(t),Ease(t)*.82f,0);
                Paint(l,new Color(.38f,.024f,.018f),Window(t,.09f,.48f)*.66f,t);
            }
            // Two independent meshed air fronts. The outer main front reaches the
            // supplied player blast radius at 0.42 s, then vanishes rather than damaging beyond it.
            for(int i=0;i<2;i++)
            {
                var l=s.pressure[i];float delay=i==0?0:.085f;float t=(age-delay)/.42f;
                float dissipate=Mathf.Clamp01((age-delay-.34f)/.22f);
                if(t<0 || age-delay>.56f){l.renderer.enabled=false;continue;}
                float reach=Mathf.Lerp(r*.085f,r,Mathf.Clamp01(t))*(i==0?1:.91f);
                l.t.position=new Vector3(s.origin.x,s.ground+.015f,s.origin.z);
                l.t.rotation=Quaternion.Euler(0,l.seed*10,0);
                l.t.localScale=new Vector3(reach,r*.66f*(i==0?1:.73f),reach);
                Paint(l,i==0?new Color(.96f,.86f,.67f):new Color(.80f,.76f,.63f),
                    (.67f-i*.24f)*(1-Mathf.SmoothStep(0,1,dissipate))*Mathf.Clamp01(t*14),t);
            }
            // Low dusty toroids linger after pressure dissipates; dust alone can
            // spread to the larger legacy NPC AoE visual envelope, with no collision.
            for(int i=0;i<2;i++)
            {
                var l=s.dust[i];float delay=.035f+i*.09f,t=(age-delay)/(1.22f+i*.19f);
                if(t<0 || t>=1){l.renderer.enabled=false;continue;}
                float reach=r*Mathf.Lerp(.11f,i==0?1.06f:1.26f,Ease(t));
                l.t.position=new Vector3(s.origin.x,s.ground+.005f,s.origin.z);
                l.t.rotation=Quaternion.Euler(0,l.seed*10,0);
                l.t.localScale=new Vector3(reach,r*(.27f+.32f*t),reach);
                Paint(l,i==0?new Color(.56f,.40f,.25f):new Color(.39f,.30f,.23f),Window(t,.09f,.55f)*(.66f-i*.20f),t);
            }
            s.flash.intensity=5*Mathf.Exp(-age*28);s.flash.enabled=age<.23f && s.flash.intensity>.075f;
        }
        void Update()
        {
            if(!ready)return;
            foreach(var s in slots)
            {
                if(!s.root.activeSelf)continue;
                float age=Time.time-s.started;
                if(age>=Duration){s.flash.enabled=false;s.root.SetActive(false);continue;}
                Animate(s,age);
            }
        }
        // Low-poly sphere shell, deliberately uneven silhouettes; mesh colors
        // supply white for non-particle paths. No generated textures or colliders.
        Mesh Sphere(string name,int seg,int rows,Vector3 stretch,float lump)
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var tri=new List<int>();
            for(int row=0;row<=rows;row++)
            {
                float v=row/(float)rows,t=v*Mathf.PI;
                for(int j=0;j<=seg;j++)
                {
                    float u=j/(float)seg,a=u*Mathf.PI*2;
                    var p=new Vector3(Mathf.Sin(t)*Mathf.Cos(a),Mathf.Cos(t),Mathf.Sin(t)*Mathf.Sin(a));
                    float wobble=1+lump*(Mathf.Sin(p.x*7.7f+p.y*5.1f+p.z*2.8f)*.6f+Mathf.Sin(p.z*8.6f-p.x*3.1f+p.y*2.7f)*.4f);
                    vertices.Add(Vector3.Scale(p,stretch)*wobble);uv.Add(new Vector2(u,v));colors.Add(Color.white);
                }
            }
            for(int row=0;row<rows;row++)for(int j=0;j<seg;j++)
            {
                int a=row*(seg+1)+j,b=a+seg+1;
                // Outward winding along sphere longitude then latitude.
                tri.Add(a);tri.Add(a+1);tri.Add(b);tri.Add(a+1);tri.Add(b+1);tri.Add(b);
            }
            return MakeMesh(name,vertices,uv,colors,tri);
        }
        Mesh Ring(string name,int seg,bool powder)
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var tri=new List<int>();
            Vector2[] cross=powder?new[]{new Vector2(.64f,.018f),new Vector2(.78f,.11f),
                new Vector2(.88f,.30f),new Vector2(.96f,.23f),new Vector2(1,.035f),
                new Vector2(.89f,.015f),new Vector2(.64f,.018f)}:
                new[]{new Vector2(.77f,.025f),new Vector2(.88f,.095f),new Vector2(.97f,.18f),
                new Vector2(1,.13f),new Vector2(.98f,.055f),new Vector2(.90f,.014f),new Vector2(.77f,.025f)};
            int stride=cross.Length;
            for(int i=0;i<=seg;i++)
            {
                float u=i/(float)seg,a=u*Mathf.PI*2;
                float wobble=1+(powder?.034f:.012f)*(Mathf.Sin(a*7)+.42f*Mathf.Sin(a*13+.2f));
                for(int j=0;j<stride;j++)
                {
                    float r=Mathf.Min(1,cross[j].x*wobble),h=cross[j].y*(1+.18f*Mathf.Sin(a*9+j*.21f));
                    v.Add(new Vector3(Mathf.Cos(a)*r,h,Mathf.Sin(a)*r));uv.Add(new Vector2(u,j/(float)(stride-1)));colors.Add(Color.white);
                }
            }
            for(int i=0;i<seg;i++)for(int j=0;j<stride-1;j++)
            {
                int a=i*stride+j,b=a+stride;tri.Add(a);tri.Add(b);tri.Add(a+1);tri.Add(a+1);tri.Add(b);tri.Add(b+1);
            }
            return MakeMesh(name,v,uv,colors,tri);
        }
        Mesh MakeMesh(string name,List<Vector3> v,List<Vector2> uv,List<Color> colors,List<int> tri)
        {
            var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();ownedMeshes.Add(mesh);return mesh;
        }
        void OnDestroy()
        {
            foreach(var m in ownedMaterials)if(m)Destroy(m);
            foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);
            if(instance==this)instance=null;
        }
    }
}

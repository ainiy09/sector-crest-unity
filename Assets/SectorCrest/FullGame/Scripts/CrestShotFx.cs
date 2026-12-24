using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.FullGame
{
    // Eye candy only. Damage, hit tests, projectile transforms and ammunition stay on the server.
    [DefaultExecutionOrder(110)]
    public sealed class CrestShotFx : MonoBehaviour
    {
        const int Capacity=192;
        const string ShaderPath="SectorCrest/FullGame/CrestShotVolume";
        static readonly int TintId=Shader.PropertyToID("_CrestTint"), MainTexId=Shader.PropertyToID("_MainTex");
        static CrestShotFx instance;
        static readonly RaycastHit[] blockers=new RaycastHit[24];
        static readonly float[] flashZ={0f,.16f,.38f,.76f,1f};
        static readonly float[] flashR={.23f,.72f,1f,.33f,0f};
        static readonly float[] lineZ={0f,.12f,.86f,1f};
        static readonly float[] lineR={0f,1f,.56f,0f};
        static readonly float[] puffZ={0f,.10f,.30f,.50f,.70f,.90f,1f};
        static readonly float[] puffR={0f,.60f,.91f,1f,.91f,.60f,0f};
        static readonly float[] alphaCore={.85f,.95f,1f,.60f,.10f};
        static readonly float[] alphaLine={.15f,.95f,1f,.06f};
        static readonly float[] alphaPuff={.09f,.52f,.87f,.95f,.87f,.52f,.09f};

        enum Style { Pistol, Shotgun, Rapid, Heavy, Grenade, Flame, Ice, Plasma, Chain, Rail }
        readonly struct Profile
        {
            public readonly Style style;
            public readonly float radius,length,seconds,trace;
            public readonly int sparks;
            public readonly Color tint;
            public Profile(Style style,float radius,float length,float seconds,float trace,int sparks,Color tint)
            {this.style=style;this.radius=radius;this.length=length;this.seconds=seconds;this.trace=trace;this.sparks=sparks;this.tint=tint;}
        }
        static readonly Color Amber=new Color(1f,.51f,.12f), White=new Color(1f,.94f,.7f);
        static Profile For(int index)
        {
            switch(CrestData.WeaponIds[index])
            {
                case "iskra": return new Profile(Style.Pistol,.047f,.24f,.050f,.0045f,4,Amber);
                case "grom": return new Profile(Style.Shotgun,.115f,.37f,.077f,.006f,9,new Color(1f,.39f,.08f));
                case "vihr": return new Profile(Style.Heavy,.071f,.30f,.045f,.009f,4,new Color(.97f,.925f,.545f));
                case "impuls": return new Profile(Style.Rapid,.069f,.31f,.060f,.011f,5,new Color(.396f,.89f,.98f));
                case "razlom": return new Profile(Style.Heavy,.087f,.43f,.079f,.012f,6,new Color(.97f,.59f,1f));
                case "shmel": return new Profile(Style.Rapid,.048f,.26f,.047f,.007f,4,new Color(1f,.84f,.46f));
                case "granit": return new Profile(Style.Grenade,.112f,.38f,.132f,0f,6,new Color(1f,.443f,.32f));
                case "peklo": return new Profile(Style.Flame,.089f,.54f,.125f,0,0,new Color(1f,.28f,.035f));
                case "kriostaz": return new Profile(Style.Ice,.092f,.37f,.106f,.013f,8,new Color(.43f,.83f,1f));
                case "plazmator": return new Profile(Style.Plasma,.106f,.41f,.112f,.021f,6,new Color(.87f,.29f,1f));
                case "grozovoy-kontur": return new Profile(Style.Chain,.065f,.29f,.081f,.012f,6,new Color(.486f,1f,.675f));
                case "relsa": return new Profile(Style.Rail,.077f,.55f,.110f,.016f,4,new Color(.565f,.97f,.82f));
                default: return new Profile(Style.Pistol,.055f,.29f,.055f,.008f,4,Amber);
            }
        }

        sealed class Volume
        {
            public Transform t;
            public GameObject go;
            public MeshRenderer renderer;
            public MeshFilter filter;
            public MaterialPropertyBlock block;
            public Light light;
            public Vector3 start, end, size, sizeEnd;
            public Quaternion rotation;
            public Color color;
            public float born,life,fall,spin,travel,glow;
        }

        Volume[] slots;
        Material material;
        Mesh flashMesh, beamMesh, cloudMesh, splinterMesh, ringMesh, helixMesh, domeMesh;
        const int SprayCap=72, BeamCap=8;
        Material sprayMaterial;
        SpraySlot[] sprays;
        BeamSlot[] beams;
        int sprayCursor;
        int cursor;

        static CrestShotFx Get()
        {
            if(instance) return instance;
            if(Application.isBatchMode && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return null;
            Shader shader=Resources.Load<Shader>(ShaderPath);
            if(!shader || !shader.isSupported) return null;
            instance=new GameObject("Crest pooled muzzle volumes").AddComponent<CrestShotFx>();
            instance.material=new Material(shader){name="Shared Crest shot volume"};
            instance.slots=new Volume[Capacity];
            instance.sprays=new SpraySlot[SprayCap]; instance.beams=new BeamSlot[BeamCap];
            var sprayShader=Resources.Load<Shader>("SectorCrest/FullGame/WeaponVFX/CrestShotSpray");
            if(sprayShader && sprayShader.isSupported)instance.sprayMaterial=new Material(sprayShader){name="Shared cross-plane weapon spray"};
            instance.flashMesh=Lathe("Star plume",12,flashZ,flashR,alphaCore,.20f);
            instance.beamMesh=Lathe("Tapered trace",8,lineZ,lineR,alphaLine,0);
            instance.cloudMesh=Lathe("Cloud volume",10,puffZ,puffR,alphaPuff,.085f);
            instance.splinterMesh=Lathe("Octahedral shard",4,lineZ,lineR,alphaLine,0);
            instance.ringMesh=Ring(); instance.helixMesh=Helix();
            instance.domeMesh=Lathe("Frost half dome",24,new[]{0f,.26f,.50f,.71f,.87f,.966f,1f},new[]{1f,.966f,.866f,.704f,.493f,.26f,0f},new[]{.75f,.63f,.50f,.38f,.25f,.19f,.15f},0);
            return instance;
        }

        static Mesh Lathe(string name,int sides,float[] along,float[] radii,float[] opacity,float uneven)
        {
            int rows=along.Length;
            var vertices=new Vector3[sides*rows];
            var colors=new Color[vertices.Length];
            var indices=new int[sides*(rows-1)*6];
            for(int z=0;z<rows;z++)for(int s=0;s<sides;s++)
            {
                float angle=(s+.12f*z)*2f*Mathf.PI/sides;
                float r=radii[z]*(1+uneven*((s&1)==0?1f:-1f));
                vertices[z*sides+s]=new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,along[z]);
                colors[z*sides+s]=new Color(1,1,1,opacity[z]);
            }
            int at=0;
            for(int z=0;z<rows-1;z++)for(int s=0;s<sides;s++)
            {
                int a=z*sides+s, b=z*sides+(s+1)%sides, c=a+sides,d=b+sides;
                indices[at++]=a;indices[at++]=b;indices[at++]=d;
                indices[at++]=a;indices[at++]=d;indices[at++]=c;
            }
            var mesh=new Mesh{name=name,vertices=vertices,colors=colors,triangles=indices};
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        Volume Next(Mesh mesh,int layer)
        {
            int ix=-1;
            for(int i=0;i<Capacity;i++)
            {
                int k=(cursor+i)%Capacity;
                if(slots[k]==null || !slots[k].go.activeSelf){ ix=k;break; }
            }
            if(ix<0)ix=cursor;
            cursor=(ix+1)%Capacity;
            var v=slots[ix];
            if(v==null)
            {
                var go=new GameObject("ShotVolume");
                go.transform.SetParent(transform,false);
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var filter=go.AddComponent<MeshFilter>();
                v=slots[ix]=new Volume{go=go,t=go.transform,renderer=renderer,filter=filter,block=new MaterialPropertyBlock()};
            }
            v.go.layer=layer;
            v.go.SetActive(true);
            v.filter.sharedMesh=mesh;
            v.glow=0;
            if(v.light)v.light.enabled=false;
            return v;
        }

        void Emit(Mesh mesh,int layer,Vector3 start,Vector3 end,Vector3 dir,Vector3 size,Vector3 sizeEnd,
            Color tint,float life,float fall=0,float spin=0,float travel=1,float glow=0)
        {
            if(dir.sqrMagnitude<.00001f)dir=Vector3.forward;
            var v=Next(mesh,layer);
            v.start=start;v.end=end;v.rotation=Quaternion.FromToRotation(Vector3.forward,dir.normalized);
            v.size=size;v.sizeEnd=sizeEnd;v.color=tint;v.life=life;v.born=Time.time;v.fall=fall;v.spin=spin;v.travel=travel;v.glow=glow;
            if(glow>0)
            {
                if(!v.light)v.light=v.go.AddComponent<Light>();
                v.light.type=LightType.Point;
                v.light.shadows=LightShadows.None;
                v.light.range=2.1f;
                v.light.color=new Color(Mathf.Min(1,tint.r),Mathf.Min(1,tint.g),Mathf.Min(1,tint.b));
                v.light.renderMode=LightRenderMode.ForceVertex;
                v.light.enabled=true;
            }
            Draw(v,0);
        }

        static Color Tone(Color c,float energy,float opacity) => new Color(c.r*energy,c.g*energy,c.b*energy,opacity);

        void Draw(Volume v,float t)
        {
            float a=1-t;
            float k=v.travel==1?t:Mathf.Pow(t,v.travel);
            v.t.SetPositionAndRotation(Vector3.Lerp(v.start,v.end,k)-Vector3.up*v.fall*t*t,
                v.rotation*Quaternion.AngleAxis(v.spin*t,Vector3.forward));
            v.t.localScale=Vector3.Lerp(v.size,v.sizeEnd,t);
            var col=v.color;
            col.a*= a*a*(3-2*a);
            v.block.SetColor(TintId,col);
            v.renderer.SetPropertyBlock(v.block);
            if(v.light && v.glow>0){v.light.intensity=v.glow*a*a;v.light.enabled=t<.72f;}
        }

        void LateUpdate()
        {
            if(slots==null)return;
            foreach(var v in slots)
            {
                if(v==null || !v.go.activeSelf)continue;
                float t=(Time.time-v.born)/v.life;
                if(t>=1){if(v.light)v.light.enabled=false;v.go.SetActive(false);}
                else Draw(v,Mathf.Max(0,t));
            }
            TickSprays(); TickBeams();
        }

        void OnDestroy()
        {
            if(instance==this)instance=null;
            if(material)Destroy(material);
            if(flashMesh)Destroy(flashMesh);
            if(beamMesh)Destroy(beamMesh);
            if(cloudMesh)Destroy(cloudMesh);
            if(splinterMesh)Destroy(splinterMesh);
            if(ringMesh)Destroy(ringMesh); if(helixMesh)Destroy(helixMesh); if(domeMesh)Destroy(domeMesh);
            if(sprayMaterial)Destroy(sprayMaterial);
            if(sprayAssets!=null)foreach(var a in sprayAssets)if(a!=null && a.mesh)Destroy(a.mesh);
        }

        static float Noise(int n)
        {
            // Cosmetic PRNG local to the emitter: never consumes UnityEngine.Random (host gameplay).
            unchecked
            {
                uint x=(uint)n+0x9e3779b9u;
                x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; x^=x>>16;
                return (x & 65535u)/65535f;
            }
        }

        static Vector3 Cone(Vector3 aim,int seed,float cone)
        {
            float angle=Noise(seed)*Mathf.PI*2;
            float r=Mathf.Sqrt(Noise(seed+7))*cone;
            return Quaternion.FromToRotation(Vector3.forward,aim)*new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,1).normalized;
        }

        public static void Burst(int index,Transform muzzle,Vector3 aim,Transform shooter)
        {
            if(!muzzle || (uint)index>=CrestData.WeaponIds.Length || aim.sqrMagnitude<.01f)return;
            var fx=Get();
            aim.Normalize();
            // The very first flash points out of the model's muzzle. World effects and traces
            // still converge along the direction/endpoint accepted by the host.
            Vector3 axis=Vector3.Dot(muzzle.forward,aim)>.69f ? muzzle.forward : aim;
            var p=For(index);
            if(fx)fx.SprayAt(CrestData.WeaponIds[index],muzzle.position,axis,muzzle.gameObject.layer,p.length,p.radius*2.35f,p.seconds*1.25f,1f);
            if(CrestData.WeaponIds[index]=="iskra" && CrestIskraFx.Burst(muzzle,aim,shooter))return;
            if(!fx)return;
            fx.BurstAt(p,CrestData.Weapon(index),muzzle.position,
                muzzle.gameObject.layer,aim,axis,shooter);
        }

        void BurstAt(Profile p,J config,Vector3 at,int layer,Vector3 aim,Vector3 axis,Transform shooter)
        {
            int seed=Time.frameCount*997+cursor*181;
            float radius=p.radius*(.88f+.22f*Noise(seed));
            Vector3 shape=new Vector3(radius,radius,p.length);
            bool flame=p.style==Style.Flame;
            float energy=flame?1.38f:2.55f;
            Emit(flashMesh,layer,at,at+axis*.045f,axis,shape,shape*1.14f,Tone(p.tint,energy,.70f),p.seconds,
                spin:Noise(seed+2)*57f,glow:flame?.08f:.65f);
            Emit(beamMesh,layer,at,at+axis*.029f,axis,shape*.51f,shape*.75f,
                Tone(Color.Lerp(p.tint,White,.58f),energy,.93f),p.seconds*.73f);
            if(flame){Flame(config,p,at,layer,aim,shooter,seed);return;}
            for(int i=0;i<p.sparks;i++)
            {
                int n=seed+i*47;
                float spread=p.style==Style.Shotgun?.52f:p.style==Style.Chain?.68f:.31f;
                Vector3 ray=Cone(aim,n+4,spread);
                float dist=p.length*(1.1f+2.25f*Noise(n+9));
                float width=.008f+radius*.075f*Noise(n+12);
                Vector3 sliver=new Vector3(width,width,.058f+.12f*Noise(n+23));
                bool crystal=p.style==Style.Ice;
                Emit(splinterMesh,layer,at,at+ray*dist,ray,sliver,sliver*(crystal?.62f:.42f),
                    Tone(Color.Lerp(p.tint,White,Noise(n+1)*.52f),crystal?1.5f:2.05f,.85f),
                    .085f+Noise(n+17)*.105f,fall:crystal?.08f:.02f,spin:40+Noise(n+2)*120,travel:.70f);
            }
            int clouds=p.style==Style.Grenade?5:p.style==Style.Shotgun || p.style==Style.Ice?3:1;
            for(int i=0;i<clouds;i++)
            {
                int n=seed+i*101;
                var ray=Cone(aim,n,.23f);
                var smoke=new Vector3(radius*.52f,radius*.61f,p.length*.52f);
                var vapor=p.style==Style.Ice?new Color(.44f,.67f,.85f):new Color(.32f,.28f,.27f);
                Emit(cloudMesh,layer,at+aim*.025f,at+ray*p.length*(1.2f+.8f*Noise(n+3))+Vector3.up*.12f,
                     ray,smoke,smoke*2.7f,Tone(vapor,1f,clouds==1?.22f:.30f),.17f+Noise(n+11)*.19f,spin:Noise(n+29)*90,travel:.68f);
            }
        }

        static float WallRange(Vector3 at,Vector3 aim,float reach,Transform shooter)
        {
            int count=Physics.RaycastNonAlloc(at,aim,blockers,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float max=reach;
            for(int i=0;i<count;i++)
            {
                var h=blockers[i];if(!h.collider)continue;
                var t=h.collider.transform;
                if((shooter && t.IsChildOf(shooter)) || h.collider.GetComponentInParent<CrestEnemy>() ||
                    h.collider.GetComponentInParent<CrestPlayer>())continue;
                max=Mathf.Min(max,Mathf.Max(.035f,h.distance-.05f));
            }
            return max;
        }

        void Flame(J config,Profile p,Vector3 at,int layer,Vector3 aim,Transform shooter,int salt)
        {
            float range=Mathf.Clamp(config["range"].F(7.6f),.3f,12);
            int count=range>5?9:6;
            for(int i=0;i<count;i++)
            {
                int seed=salt+i*121;
                float t=(i+1f)/count;
                var ray=Cone(aim,seed,.11f*t);
                float extent=WallRange(at,ray,range*(.25f+.75f*t)*(.80f+.18f*Noise(seed+44)),shooter);
                if(extent<.08f)continue;
                Vector3 start=at+ray*Mathf.Min(.045f,extent*.2f);
                Vector3 end=at+ray*extent;
                var fresh=new Vector3(.075f,.070f,.28f);
                float w=(.14f+.26f*t)*Mathf.Clamp01(extent*.65f);
                var old=new Vector3(w,w,Mathf.Min(.88f+.32f*t,extent*.40f));
                Color tint=Color.Lerp(new Color(1f,.82f,.24f),new Color(.74f,.17f,.033f),t);
                Emit(cloudMesh,layer,start,end-ray*old.z,ray,fresh,old,
                     Tone(tint,1.22f,.62f-.21f*t),.11f+.27f*t,fall:-.12f*t,spin:Noise(seed+16)*150,travel:.61f);
                // Texture is an auxiliary layer on the existing short-range volume, not a ray.
                if(i==count/3 || i==count-1)SprayAt("peklo",at+ray*Mathf.Max(.035f,extent*.62f),ray,layer,Mathf.Min(old.z,extent*.33f),w*1.7f,.12f+.10f*t,.40f);
            }
            float smokeRange=WallRange(at,aim,range*.63f,shooter);
            if(smokeRange>.24f)
                Emit(cloudMesh,layer,at,at+aim*smokeRange*.75f+Vector3.up*.19f,aim,
                    new Vector3(.08f,.08f,.14f),new Vector3(.34f,.38f,Mathf.Min(smokeRange*.21f,.61f)),
                    new Color(.25f,.19f,.17f,.20f),.42f,spin:82,travel:.62f);
        }

        // Cosmetic lines use the host's actual endpoints. Primary shots still use the same gameplay RPC.
        public static void Trace(int index,Transform muzzle,Vector3 end)
        {
            if(!muzzle || (uint)index>=CrestData.WeaponIds.Length)return;
            var fx=Get();if(!fx)return;
            Profile p=For(index); if(p.trace<=0)return;
            Vector3 at=muzzle.position,delta=end-at;
            float d=delta.magnitude;
            if(d<=.045f || !float.IsFinite(d))return;
            fx.TraceAt(CrestData.WeaponIds[index],p,at,end,delta/d,d,muzzle.gameObject.layer);
        }

        void Segment(Vector3 a,Vector3 b,float width,Color tint,float seconds,int layer=0)
        {
            Vector3 d=b-a; float length=d.magnitude;if(length<.012f || !float.IsFinite(length))return;
            var size=new Vector3(width,width,length);
            Emit(beamMesh,layer,a,a,d,size,new Vector3(width*.37f,width*.37f,length),tint,Mathf.Clamp(seconds,.025f,.6f));
        }
        void Traveling(Vector3 at,Vector3 end,Vector3 aim,float length,float width,Color tint,float seconds,int layer,Mesh mesh=null,float spin=0)
        {
            float d=Vector3.Distance(at,end); if(d<.015f)return;
            length=Mathf.Clamp(length,.006f,d); var shape=new Vector3(width,width,length);
            Emit(mesh?mesh:beamMesh,layer,at,end-aim*length,aim,shape,shape,tint,seconds,spin:spin);
        }
        void Rail(Vector3 at,Vector3 end,Color tint,float width,float seconds,int layer)
        {
            Vector3 delta=end-at;float d=delta.magnitude;if(d<.04f || !float.IsFinite(d))return;
            Vector3 aim=delta/d;
            Segment(at,end,width,Tone(tint,2.1f,.9f),seconds,layer);
            int count=Mathf.Clamp(Mathf.CeilToInt(d/6f),1,5);
            for(int i=1;i<=count;i++)
            {
                Vector3 pos=Vector3.Lerp(at,end,i/(float)(count+1));float r=Mathf.Clamp(width*5,.07f,.19f);
                Emit(ringMesh,layer,pos,pos,aim,new Vector3(r,r,r*.75f),new Vector3(r*2.2f,r*2.2f,r),Tone(tint,1.4f,.42f),seconds*1.25f);
            }
        }
        void ArcBetween(Vector3 at,Vector3 end,Color tint,float width,float seconds,int layer=0)
        {
            Vector3 delta=end-at;float distance=delta.magnitude;if(distance<=.045f||!float.IsFinite(distance))return;
            Vector3 aim=delta/distance;Vector3 preceding=at;
            int salt=Time.frameCount*917+cursor*193;
            int segments=Mathf.Clamp(Mathf.CeilToInt(distance/.55f),2,8);
            for(int i=1;i<=segments;i++)
            {
                Vector3 next=Vector3.Lerp(at,end,i/(float)segments);
                if(i<segments)next+=(Cone(aim,salt+i*47,.74f)-aim)*Mathf.Min(.26f,distance*.06f)*Mathf.Sin(Mathf.PI*i/segments);
                Segment(preceding,next,width,Tone(tint,1.8f,.86f),seconds,layer);
                preceding=next;
            }
        }
        public static void Chain(Vector3 a,Vector3 b)
        {var f=Get();if(f)f.ArcBetween(a,b,new Color(.486f,1f,.675f),.019f,.135f);}
        void TraceAt(string id,Profile p,Vector3 at,Vector3 end,Vector3 aim,float d,int layer)
        {
            float seconds=Mathf.Clamp(d/245f,.065f,.21f);
            var tint=Tone(p.tint,1.9f,.89f);
            switch(id)
            {
                case "relsa": Rail(at,end,p.tint,.014f,.15f,layer); return;
                case "grozovoy-kontur": ArcBetween(at,end,p.tint,.016f,.105f,layer); return;
                case "iskra": Traveling(at,end,aim,Mathf.Min(d,.58f),.0045f,tint,seconds,layer); return;
                case "shmel": Traveling(at,end,aim,Mathf.Min(d,.31f),.006f,tint,seconds*.82f,layer); return;
                case "vihr": Traveling(at,end,aim,Mathf.Min(d,1.2f),.009f,tint,seconds*.92f,layer); return;
                case "grom": Traveling(at,end,aim,Mathf.Min(d,.46f),.004f,tint,seconds*.82f,layer); return;
                case "impuls":
                    // Each segment travels within the accepted span; the cyan gaps are visual only.
                    for(int i=0;i<4;i++)
                    {
                        float offset=d<.7f?d*.10f*i:.16f*i;
                        if(offset>.65f*d)break;
                        Vector3 finish=end-aim*offset;
                        Traveling(at,finish,aim,Mathf.Min(d*.15f,.10f),i==0?.010f:.006f,Tone(p.tint,1.85f,.88f-i*.12f),seconds,layer);
                    }
                    return;
                case "razlom":
                    Traveling(at,end,aim,Mathf.Min(d,1.5f),.019f,tint,seconds,layer);
                    Traveling(at,end,aim,Mathf.Min(d,1.5f),.033f,Tone(p.tint,1.65f,.7f),seconds,layer,helixMesh,200f);return;
                case "plazmator":
                    Traveling(at,end,aim,Mathf.Min(d,1.3f),.038f,Tone(p.tint,1.8f,.62f),seconds*1.25f,layer,cloudMesh);
                    Traveling(at,end,aim,Mathf.Min(d,.24f),.055f,Tone(Color.Lerp(p.tint,Color.white,.63f),2.4f,.91f),seconds*1.25f,layer,flashMesh);
                    return;
                case "kriostaz":
                    // Crystalline fragments and mist, no conventional bullet trace.
                    float l=Mathf.Min(d,.75f);
                    Traveling(at,end,aim,l,.035f,Tone(p.tint,1.1f,.42f),seconds*1.4f,layer,cloudMesh);
                    Traveling(at,end,aim,Mathf.Min(d,.09f),.035f,Tone(p.tint,1.4f,.81f),seconds*1.4f,layer,splinterMesh,145f);
                    return;
            }
        }
        static Mesh Ring()
        {
            const int n=28,m=5;var v=new Vector3[n*m];var c=new Color[v.Length];var tr=new int[n*m*6];int t=0;
            for(int i=0;i<n;i++)for(int j=0;j<m;j++)
            {float a=i*2*Mathf.PI/n,b=j*2*Mathf.PI/m;float r=1+.09f*Mathf.Cos(b);int k=i*m+j;v[k]=new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,.09f*Mathf.Sin(b));c[k]=new Color(1,1,1,.65f);int a1=((i+1)%n)*m+j,b1=((i+1)%n)*m+(j+1)%m,c1=i*m+(j+1)%m;tr[t++]=k;tr[t++]=a1;tr[t++]=c1;tr[t++]=c1;tr[t++]=a1;tr[t++]=b1;}
            var mesh=new Mesh{name="Shot pressure ring",vertices=v,triangles=tr,colors=c};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh Helix()
        {
            const int n=32,m=5;var v=new Vector3[2*(n+1)*m];var c=new Color[v.Length];var tr=new int[2*n*m*6];int t=0;
            for(int strand=0;strand<2;strand++)for(int i=0;i<=n;i++)for(int j=0;j<m;j++)
            {float z=i/(float)n,a=z*6*Mathf.PI+strand*Mathf.PI,b=j*2*Mathf.PI/m;float radius=.24f+.76f*Mathf.Sin(Mathf.PI*z);float r=radius+.08f*Mathf.Cos(b);int k=(strand*(n+1)+i)*m+j;v[k]=new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,z+.016f*Mathf.Sin(b));c[k]=new Color(1,1,1,.65f*Mathf.Sin(Mathf.PI*z));if(i==n)continue;int a1=k+m,b1=(strand*(n+1)+i+1)*m+(j+1)%m,c1=(strand*(n+1)+i)*m+(j+1)%m;tr[t++]=k;tr[t++]=a1;tr[t++]=c1;tr[t++]=c1;tr[t++]=a1;tr[t++]=b1;}
            var mesh=new Mesh{name="Two intertwined ion strands",vertices=v,triangles=tr,colors=c};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        // Approved alpha sprites: two crossed, spatial planes share the same texture and exact UV origin.
        sealed class SpraySpec
        {
            public readonly string name;public readonly float x,y,extent,height;
            public SpraySpec(string n,float x,float y,float extent,float height){name=n;this.x=x;this.y=y;this.extent=extent;this.height=height;}
        }
        static readonly SpraySpec[] spraySpecs={
            new SpraySpec("iskra_A",0.24219f,0.4707f,0.335935f,0.175781f),
            new SpraySpec("iskra_B",0.30078f,0.4707f,0.369142f,0.261719f),
            new SpraySpec("shmel_A",0.23438f,0.47656f,0.410151f,0.255859f),
            new SpraySpec("shmel_B",0.28516f,0.47461f,0.507809f,0.191406f),
            new SpraySpec("impuls_A",0.20508f,0.47656f,0.593748f,0.335938f),
            new SpraySpec("razlom_A",0.20117f,0.47656f,0.625002f,0.390625f),
            new SpraySpec("vihr_A",0.23828f,0.5293f,0.505861f,0.351562f),
            new SpraySpec("vihr_B",0.26367f,0.50586f,0.531252f,0.345703f),
            new SpraySpec("grom_A",0.20703f,0.52148f,0.623048f,0.447266f),
            new SpraySpec("grom_B",0.22656f,0.50781f,0.603518f,0.498047f),
            new SpraySpec("relsa_A",0.21094f,0.51953f,0.593747f,0.283203f),
            new SpraySpec("granit_A",0.20898f,0.52148f,0.599614f,0.318359f),
            new SpraySpec("granit_B",0.24023f,0.50781f,0.582036f,0.314453f),
            new SpraySpec("peklo_A",0.19141f,0.55273f,0.666012f,0.376953f),
            new SpraySpec("peklo_B",0.20703f,0.52148f,0.658204f,0.390625f),
            new SpraySpec("plazmator_A",0.19531f,0.55469f,0.656253f,0.455078f),
            new SpraySpec("plazmator_B",0.23047f,0.52148f,0.617186f,0.373047f),
            new SpraySpec("kriostaz_A",0.19727f,0.55664f,0.64648f,0.412109f),
            new SpraySpec("kriostaz_B",0.21875f,0.52734f,0.642578f,0.419922f),
            new SpraySpec("grozovoy-kontur_A",0.19141f,0.55664f,0.630856f,0.416016f),
        };
        sealed class SprayAsset { public Texture2D texture; public Mesh mesh; }
        SprayAsset[] sprayAssets;
        sealed class SpraySlot
        {
            public GameObject go; public Transform t; public MeshRenderer renderer; public MeshFilter filter;public MaterialPropertyBlock block;
            public Vector3 size;public float born,life,opacity; public Texture2D texture;
        }
        static Mesh SprayCross(float px,float py)
        {
            var uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1),new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};
            var v=new Vector3[8];var c=new Color[8];for(int i=0;i<8;i++){float z=uv[i].x-px,h=uv[i].y-py;v[i]=i<4?new Vector3(0,h,z):new Vector3(h,0,z);c[i]=new Color(1,1,1,.62f);}
            var m=new Mesh{name="Pivoted crossed spray",vertices=v,uv=uv,colors=c,triangles=new[]{0,1,2,0,2,3,4,5,6,4,6,7}};m.RecalculateBounds();return m;
        }
        void SprayAt(string id,Vector3 at,Vector3 aim,int layer,float length,float width,float seconds,float opacity)
        {
            if(!sprayMaterial || aim.sqrMagnitude<.001f || length<=0 || width<=0)return;
            int a=-1,b=-1;for(int i=0;i<spraySpecs.Length;i++){var n=spraySpecs[i].name;if(n==id+"_A")a=i;else if(n==id+"_B")b=i;}if(a<0)return;
            int index=b>=0 && (sprayCursor&1)!=0?b:a;
            if(sprayAssets==null)sprayAssets=new SprayAsset[spraySpecs.Length];
            var spec=spraySpecs[index];var asset=sprayAssets[index];
            if(asset==null){var texture=Resources.Load<Texture2D>("SectorCrest/FullGame/WeaponVFX/Sprites/"+spec.name);if(!texture)return;asset=sprayAssets[index]=new SprayAsset{texture=texture,mesh=SprayCross(spec.x,spec.y)};}
            int chosen=-1;for(int i=0;i<SprayCap;i++){int j=(sprayCursor+i)%SprayCap;if(sprays[j]==null || !sprays[j].go.activeSelf){chosen=j;break;}}
            if(chosen<0)chosen=sprayCursor;sprayCursor=(chosen+1)%SprayCap;
            var v=sprays[chosen];if(v==null)
            {
                var go=new GameObject("Pooled spatial spray");go.transform.SetParent(transform,false);var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=sprayMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                v=sprays[chosen]=new SpraySlot{go=go,t=go.transform,renderer=renderer,filter=go.AddComponent<MeshFilter>(),block=new MaterialPropertyBlock()};
            }
            v.go.layer=layer;v.go.SetActive(true);v.filter.sharedMesh=asset.mesh;v.texture=asset.texture;v.born=Time.time;v.life=Mathf.Clamp(seconds,.025f,.6f);v.opacity=opacity;
            v.t.SetPositionAndRotation(at,Quaternion.FromToRotation(Vector3.forward,aim.normalized));
            float transverse=width/Mathf.Max(.06f,spec.height);v.size=new Vector3(transverse,transverse,length/Mathf.Max(.06f,spec.extent));DrawSpray(v,0);
        }
        void DrawSpray(SpraySlot v,float age)
        {
            v.t.localScale=v.size*Mathf.Lerp(1f,1.22f,age);v.block.Clear();v.block.SetTexture(MainTexId,v.texture);v.block.SetColor(TintId,new Color(1.05f,1.05f,1.05f,v.opacity*(1-age)*(1-age)));v.renderer.SetPropertyBlock(v.block);
        }
        void TickSprays()
        {
            if(sprays==null)return;foreach(var v in sprays){if(v==null || !v.go.activeSelf)continue;float t=(Time.time-v.born)/v.life;if(t>=1)v.go.SetActive(false);else DrawSpray(v,Mathf.Max(0,t));}
        }

        // Continuous Plasmator presentation: one renewable slot per host-supplied source key.
        sealed class BeamSlot
        {
            public int key; public bool active;public float until,life,phase,width;public GameObject go;public Transform[] t;public MeshRenderer[] renderer;public MaterialPropertyBlock block;
        }
        BeamSlot Beam(int key)
        {
            int index=-1;float oldest=float.PositiveInfinity;
            for(int i=0;i<BeamCap;i++){var x=beams[i];if(x!=null && x.active && x.key==key)return x;if(x==null || !x.active){index=i;oldest=float.NegativeInfinity;}else if(x.until<oldest){oldest=x.until;index=i;}}
            if(index<0)return null;
            var v=beams[index];if(v==null)
            {
                var root=new GameObject("Pooled continuous plasma beam");root.transform.SetParent(transform,false);v=beams[index]=new BeamSlot{go=root,t=new Transform[3],renderer=new MeshRenderer[3],block=new MaterialPropertyBlock()};
                for(int i=0;i<3;i++){var go=new GameObject("Beam layer");go.transform.SetParent(root.transform,false);v.t[i]=go.transform;var mf=go.AddComponent<MeshFilter>();mf.sharedMesh=i==2?helixMesh:beamMesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;v.renderer[i]=r;}
            }
            v.key=key;v.active=true;v.go.SetActive(true);return v;
        }
        void RenewBeam(int key,Vector3 a,Vector3 b,float seconds,float width)
        {
            Vector3 delta=b-a;float d=delta.magnitude;if(d<.03f || !float.IsFinite(d))return;
            var v=Beam(key);if(v==null)return;v.active=true;v.life=Mathf.Clamp(seconds,.055f,.35f);v.until=Time.time+v.life;v.width=Mathf.Clamp(width,.018f,.15f);
            Quaternion rotation=Quaternion.FromToRotation(Vector3.forward,delta/d);v.go.transform.SetPositionAndRotation(a,rotation);
            for(int i=0;i<3;i++){v.t[i].localPosition=Vector3.zero;v.t[i].localScale=new Vector3(v.width*(i==0?.38f:i==1?1.5f:2.4f),v.width*(i==0?.38f:i==1?1.5f:2.4f),d);}
            DrawBeam(v,1);
        }
        void DrawBeam(BeamSlot v,float fade)
        {
            v.t[2].localRotation=Quaternion.AngleAxis(Time.time*450f,Vector3.forward);
            for(int i=0;i<3;i++){Color c=i==0?new Color(2.4f,1.9f,3f,.96f):i==1?new Color(1.25f,.39f,2.2f,.62f):new Color(1.5f,.64f,2.7f,.74f);c.a*=fade;v.block.Clear();v.block.SetColor(TintId,c);v.renderer[i].SetPropertyBlock(v.block);}
        }
        void TickBeams()
        {
            if(beams==null)return;foreach(var v in beams){if(v==null || !v.active)continue;float remaining=v.until-Time.time;if(remaining<=0){v.active=false;v.go.SetActive(false);continue;}DrawBeam(v,Mathf.Clamp01(remaining/Mathf.Min(.055f,v.life)));}
        }
        public static void Secondary(int kind,Vector3 a,Vector3 b,int color,float seconds,float radius)
        {
            if(kind<190||kind>196)return;var fx=Get();if(!fx)return;fx.SecondaryAt(kind,a,b,color,seconds,radius);
        }
        void SecondaryAt(int kind,Vector3 a,Vector3 b,int color,float seconds,float radius)
        {
            if(!float.IsFinite(seconds)||!float.IsFinite(radius)||seconds<=0)return;
            float r=Mathf.Clamp(radius,.018f,14f),life=Mathf.Clamp(seconds,.03f,12f);var tint=CrestData.Color(color);
            switch(kind)
            {
                case 190:case 196:
                    SprayAt("relsa",a,b,0,Mathf.Min(r,.36f),Mathf.Min(r*.5f,.12f),life,.69f);
                    return;
                case 191: Rail(a,b,tint,Mathf.Max(.026f,r),Mathf.Min(life,.45f),0);return;
                case 193: ArcBetween(a,b,tint,Mathf.Max(.019f,r),Mathf.Min(life,.45f));return;
                case 194: RenewBeam(color,a,b,life,r);return;
                case 192:
                case 195:
                    // These meshes represent the host-confirmed field radius and lifetime. Both are decorative.
                    var size=new Vector3(r,r,Mathf.Min(r*.6f,1.8f));
                    Emit(domeMesh,0,a,a,Vector3.up,size,size,Tone(tint,1.2f,kind==192?.12f:.065f),life);
                    var boundary=new Vector3(r*.915f,r*.915f,.42f);
                    Emit(ringMesh,0,a+Vector3.up*.055f,a+Vector3.up*.055f,Vector3.up,boundary,boundary,Tone(tint,1.65f,.52f),life);
                    return;
            }
        }
    }
}

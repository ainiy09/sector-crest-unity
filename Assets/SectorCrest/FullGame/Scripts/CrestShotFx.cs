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
        static readonly int TintId=Shader.PropertyToID("_CrestTint");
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
                case "vihr": return new Profile(Style.Rapid,.056f,.22f,.039f,.007f,3,new Color(1f,.62f,.22f));
                case "impuls": return new Profile(Style.Rapid,.069f,.31f,.060f,.011f,5,new Color(.15f,.74f,1f));
                case "razlom": return new Profile(Style.Heavy,.087f,.43f,.079f,.012f,6,new Color(1f,.38f,.10f));
                case "shmel": return new Profile(Style.Heavy,.078f,.49f,.077f,.010f,7,new Color(1f,.67f,.18f));
                case "granit": return new Profile(Style.Grenade,.112f,.38f,.132f,.010f,6,new Color(1f,.35f,.08f));
                case "peklo": return new Profile(Style.Flame,.089f,.54f,.125f,0,0,new Color(1f,.28f,.035f));
                case "kriostaz": return new Profile(Style.Ice,.092f,.37f,.106f,.013f,8,new Color(.43f,.83f,1f));
                case "plazmator": return new Profile(Style.Plasma,.106f,.41f,.112f,.021f,6,new Color(.87f,.29f,1f));
                case "grozovoy-kontur": return new Profile(Style.Chain,.065f,.29f,.081f,.012f,6,new Color(.18f,1f,.58f));
                case "relsa": return new Profile(Style.Rail,.077f,.55f,.110f,.016f,4,new Color(.53f,.76f,1f));
                default: return new Profile(Style.Pistol,.055f,.29f,.055f,.008f,4,Amber);
            }
        }

        sealed class Volume
        {
            public Transform t;
            public GameObject go;
            public MeshRenderer renderer;
            public MeshFilter filter;
            public readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
            public Light light;
            public Vector3 start, end, size, sizeEnd;
            public Quaternion rotation;
            public Color color;
            public float born,life,fall,spin,travel,glow;
        }

        Volume[] slots;
        Material material;
        Mesh flashMesh, beamMesh, cloudMesh, splinterMesh;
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
            instance.flashMesh=Lathe("Star plume",12,flashZ,flashR,alphaCore,.20f);
            instance.beamMesh=Lathe("Tapered trace",8,lineZ,lineR,alphaLine,0);
            instance.cloudMesh=Lathe("Cloud volume",10,puffZ,puffR,alphaPuff,.085f);
            instance.splinterMesh=Lathe("Octahedral shard",4,lineZ,lineR,alphaLine,0);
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
                v=slots[ix]=new Volume{go=go,t=go.transform,renderer=renderer,filter=filter};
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
        }

        void OnDestroy()
        {
            if(instance==this)instance=null;
            if(material)Destroy(material);
            if(flashMesh)Destroy(flashMesh);
            if(beamMesh)Destroy(beamMesh);
            if(cloudMesh)Destroy(cloudMesh);
            if(splinterMesh)Destroy(splinterMesh);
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
            if(CrestData.WeaponIds[index]=="iskra" && CrestIskraFx.Burst(muzzle,aim,shooter))return;
            var fx=Get();if(!fx)return;
            aim.Normalize();
            // The very first flash points out of the model's muzzle. World effects and traces
            // still converge along the direction/endpoint accepted by the host.
            Vector3 axis=Vector3.Dot(muzzle.forward,aim)>.69f ? muzzle.forward : aim;
            fx.BurstAt(For(index),CrestData.Weapon(index),muzzle.position,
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
            }
            float smokeRange=WallRange(at,aim,range*.63f,shooter);
            if(smokeRange>.24f)
                Emit(cloudMesh,layer,at,at+aim*smokeRange*.75f+Vector3.up*.19f,aim,
                    new Vector3(.08f,.08f,.14f),new Vector3(.34f,.38f,Mathf.Min(smokeRange*.21f,.61f)),
                    new Color(.25f,.19f,.17f,.20f),.42f,spin:82,travel:.62f);
        }

        // Client-side view line converges on the authoritative endpoint; never substitutes for the raycast.
        public static void Trace(int index,Transform muzzle,Vector3 end)
        {
            if(!muzzle || (uint)index>=CrestData.WeaponIds.Length)return;
            var fx=Get();if(!fx)return;
            Profile p=For(index); if(p.trace<=0)return;
            Vector3 at=muzzle.position,delta=end-at;
            float d=delta.magnitude;
            if(d<=.045f || !float.IsFinite(d))return;
            fx.TraceAt(p,at,end,delta/d,d,muzzle.gameObject.layer);
        }

        void TraceAt(Profile p,Vector3 at,Vector3 end,Vector3 aim,float distance,int layer)
        {
            if(p.style==Style.Rail || p.style==Style.Chain)
            {
                Emit(beamMesh,layer,at,at,aim,new Vector3(p.trace,p.trace,distance),
                    new Vector3(p.trace*.32f,p.trace*.32f,distance),Tone(p.tint,1.9f,.83f),
                    p.style==Style.Rail?.142f:.087f);
                if(p.style==Style.Chain && distance>1.3f)
                {
                    Vector3 a=at;
                    int salt=Time.frameCount*917+cursor*193;
                    for(int i=1;i<=5;i++)
                    {
                        Vector3 b=Vector3.Lerp(at,end,i*.2f);
                        if(i<5)b+=(Cone(aim,salt+i*47,.74f)-aim)*Mathf.Min(.46f,distance*.06f);
                        Vector3 span=b-a;
                        Emit(beamMesh,layer,a,a,span,new Vector3(.022f,.022f,span.magnitude),
                            new Vector3(.009f,.009f,span.magnitude),Tone(p.tint,1.68f,.57f),.10f,spin:0);
                        a=b;
                    }
                }
                return;
            }
            float l=Mathf.Min(distance*.7f,p.style==Style.Plasma?1.5f:p.style==Style.Shotgun?.76f:1.55f);
            Vector3 size=new Vector3(p.trace,p.trace,l);
            Emit(beamMesh,layer,at,end-aim*l,aim,size,size,
                Tone(Color.Lerp(p.tint,White,.17f),p.style==Style.Plasma?2f:1.6f,.87f),
                Mathf.Clamp(distance/(p.style==Style.Plasma?95:295),.047f,.22f));
        }
    }
}

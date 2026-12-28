using UnityEngine;
namespace SectorCrest.FullGame
{
    public class CrestEffects:MonoBehaviour
    {
        public static Material Template;
        static Material lineMaterial;static int stains;
        int kind,color;float end,duration,radius,start;Vector3 at,velocity;bool gravity;LineRenderer line;Renderer surface;Material ownedSurfaceMaterial;
        Vector3 launchOffset;Transform launchVisual,shotOwner;
        static readonly RaycastHit[] projectileHits=new RaycastHit[8];
        static Material Transparent(int color, int style, Texture texture=null)
        {
            // Generated Effects.mat is opaque. Never clone it for line/particle/volume FX.
            var shader=Resources.Load<Shader>("SectorCrest/FullGame/CrestLegacySafeVfx");
            if(!shader||!shader.isSupported)return null; // skip cosmetic FX, never reveal an opaque fallback
            var m=new Material(shader){name="SC legacy transparent "+style};
            m.SetColor("_Color",CrestData.Color(color,style==0?1f:.65f));
            m.SetFloat("_Style",style);
            m.SetFloat("_DstBlend",(float)(style==1?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.One));
            if(texture)m.mainTexture=texture;
            return m;
        }
        static void Configure(Renderer rr)
        {
            rr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            rr.receiveShadows=false;rr.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            rr.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        public static void Show(int kind,Vector3 at,Vector3 direction,int color,float seconds,float radius)
        {
            if(CrestClassVfx.TryThrowable(kind,at,color,seconds,radius))return;
            if(kind==7)
            {
                for(int i=0;i<8;i++){var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name="Bomber debris";part.transform.position=at+Random.insideUnitSphere*0.3f;part.transform.localScale=Vector3.one*Random.Range(0.12f,0.25f);part.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(color);var body=part.AddComponent<Rigidbody>();body.AddForce((Random.insideUnitSphere+Vector3.up)*Random.Range(3,7),ForceMode.Impulse);body.AddTorque(Random.insideUnitSphere*6,ForceMode.Impulse);if(CrestSession.Instance)part.transform.SetParent(CrestSession.Instance.transform);Object.Destroy(part,4);}
                return;
            }
            if(kind==5 && stains>55)return;
            var go=new GameObject("Effect");if(CrestSession.Instance)go.transform.SetParent(CrestSession.Instance.transform);go.transform.position=at;var fx=go.AddComponent<CrestEffects>();fx.kind=kind;fx.at=at;fx.start=Time.time;fx.duration=Mathf.Max(0.03f,seconds);fx.end=Time.time+fx.duration;fx.radius=radius;fx.color=color;
            if(kind==0 || kind==3 || kind==6)
            {
                if(!lineMaterial)lineMaterial=Transparent(0xffffff,0);if(!lineMaterial){fx.enabled=false;Destroy(go);return;}fx.line=go.AddComponent<LineRenderer>();fx.line.sharedMaterial=lineMaterial;Configure(fx.line);fx.line.startColor=fx.line.endColor=CrestData.Color(color);fx.line.startWidth=fx.line.endWidth=kind==0?radius:0.065f;fx.line.useWorldSpace=true;
                if(kind==0){fx.line.positionCount=2;fx.line.SetPosition(0,at);fx.line.SetPosition(1,direction);}else{fx.line.positionCount=49;fx.line.loop=true;fx.Ring(kind==6?radius:0.1f);}
            }
            else if(kind==5 || kind==4)
            {
                stains++;fx.kind=kind;
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);var quadCollider=quad.GetComponent<Collider>();quadCollider.enabled=false;Destroy(quadCollider);quad.transform.SetParent(go.transform,false);quad.transform.localScale=Vector3.one*radius*2;
                if(kind==4){quad.transform.rotation=Quaternion.Euler(90,Random.Range(0,360),0);go.transform.position=new Vector3(at.x,at.y+0.04f,at.z);}
                else if(CrestPlayer.Local)quad.transform.LookAt(CrestPlayer.Local.view.transform);
                var texture=Resources.Load<Texture2D>("SectorCrest/FullGame/Effects/dirt_0"+Random.Range(1,4));fx.surface=quad.GetComponent<Renderer>();fx.ownedSurfaceMaterial=Transparent(color,1,texture);if(!fx.ownedSurfaceMaterial){fx.surface.enabled=false;fx.enabled=false;Destroy(go);return;}fx.ownedSurfaceMaterial.name="Crest transient surface";fx.surface.sharedMaterial=fx.ownedSurfaceMaterial;Configure(fx.surface);
            }
            else
            {
                var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);var sphereCollider=sphere.GetComponent<Collider>();sphereCollider.enabled=false;Destroy(sphereCollider);sphere.transform.SetParent(go.transform,false);sphere.transform.localScale=Vector3.one*radius;fx.surface=sphere.GetComponent<Renderer>();fx.ownedSurfaceMaterial=Transparent(color,2);if(!fx.ownedSurfaceMaterial){fx.surface.enabled=false;fx.enabled=false;Destroy(go);return;}fx.ownedSurfaceMaterial.name="Crest transient surface";fx.surface.sharedMaterial=fx.ownedSurfaceMaterial;Configure(fx.surface);
            }
        }
        public static void Projectile(Vector3 at,Vector3 velocity,int color,float life,bool gravity)
        {Projectile(at,velocity,color,life,gravity,Vector3.zero,null);}
        public static void Projectile(Vector3 at,Vector3 velocity,int color,float life,bool gravity,Vector3 muzzleOffset,Transform ignore)
        {
            var o=new GameObject("Projectile visual path");
            if(CrestSession.Instance)o.transform.SetParent(CrestSession.Instance.transform);
            o.transform.SetPositionAndRotation(at,Quaternion.identity);
            var shell=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var col=shell.GetComponent<Collider>();col.enabled=false;Destroy(col);
            shell.name="3D launch shell";shell.transform.SetParent(o.transform,false);
            shell.transform.localPosition=muzzleOffset;
            shell.transform.localScale=new Vector3(.099f,.119f,.099f);
            shell.transform.rotation=Quaternion.FromToRotation(Vector3.up,velocity.normalized);
            shell.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(color);
            var fx=o.AddComponent<CrestEffects>();
            fx.kind=10;fx.velocity=velocity;fx.gravity=gravity;fx.start=Time.time;fx.end=Time.time+life;
            fx.launchOffset=muzzleOffset;fx.launchVisual=shell.transform;fx.shotOwner=ignore;
        }
        void Ring(float r){for(int i=0;i<49;i++){float angle=i*Mathf.PI*2/48;line.SetPosition(i,at+new Vector3(Mathf.Cos(angle)*r,0.07f,Mathf.Sin(angle)*r));}}
        void Update()
        {
            if(Time.time>=end){Destroy(gameObject);return;}
            float p=Mathf.Clamp01((Time.time-start)/Mathf.Max(0.01f,duration));
            if(kind==10)
            {
                float dt=Time.deltaTime;
                Vector3 delta=velocity*dt;
                if(gravity){var dv=Vector3.down*9.81f*dt;delta+=dv*(.5f*dt);velocity+=dv;}
                if(delta.sqrMagnitude>0.0000001f)
                {
                    int hits=Physics.RaycastNonAlloc(transform.position,delta.normalized,projectileHits,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<hits;i++)if(projectileHits[i].collider && (!shotOwner || !projectileHits[i].transform.IsChildOf(shotOwner)))
                    {Destroy(gameObject);return;}
                }
                transform.position+=delta;
                float align=Mathf.SmoothStep(0,1,(Time.time-start)/.092f);
                if(launchVisual)
                {
                    launchVisual.localPosition=Vector3.Lerp(launchOffset,Vector3.zero,align);
                    if(velocity.sqrMagnitude>.00001f)launchVisual.rotation=Quaternion.FromToRotation(Vector3.up,velocity.normalized);
                }
            }
            else if(kind==3){Ring(Mathf.Lerp(0.05f,radius,p));line.startColor=line.endColor=CrestData.Color(color,1-p);}
            else if(kind==6){var c=CrestData.Color(color,0.52f+0.35f*Mathf.Sin(Time.time*18));line.startColor=line.endColor=c;}
            else if(ownedSurfaceMaterial){var c=ownedSurfaceMaterial.color;c.a=(kind==4?0.65f:0.75f)*(1-p);ownedSurfaceMaterial.color=c;}
        }
        void OnDestroy(){if(kind==4 || kind==5)stains=Mathf.Max(0,stains-1);if(ownedSurfaceMaterial)Destroy(ownedSurfaceMaterial);}
    }
}

using UnityEngine;
namespace SectorCrest.FullGame
{
    public class CrestEffects:MonoBehaviour
    {
        public static Material Template;
        static Material lineMaterial;static int stains;
        int kind,color;float end,duration,radius,start;Vector3 at,velocity;bool gravity;LineRenderer line;Renderer surface;
        static Material Transparent(int color,Texture texture=null)
        {
            var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default");var m=Template?new Material(Template):new Material(shader);m.color=CrestData.Color(color,0.65f);
            if(m.HasProperty("_Surface"))m.SetFloat("_Surface",1);if(m.HasProperty("_SrcBlend"))m.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);if(m.HasProperty("_DstBlend"))m.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);if(m.HasProperty("_ZWrite"))m.SetFloat("_ZWrite",0);if(m.HasProperty("_Cull"))m.SetFloat("_Cull",0);m.renderQueue=3000;if(texture)m.mainTexture=texture;return m;
        }
        public static void Show(int kind,Vector3 at,Vector3 direction,int color,float seconds,float radius)
        {
            if(kind==7)
            {
                for(int i=0;i<8;i++){var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name="Bomber debris";part.transform.position=at+Random.insideUnitSphere*0.3f;part.transform.localScale=Vector3.one*Random.Range(0.12f,0.25f);part.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(color);var body=part.AddComponent<Rigidbody>();body.AddForce((Random.insideUnitSphere+Vector3.up)*Random.Range(3,7),ForceMode.Impulse);body.AddTorque(Random.insideUnitSphere*6,ForceMode.Impulse);if(CrestSession.Instance)part.transform.SetParent(CrestSession.Instance.transform);Object.Destroy(part,4);}
                return;
            }
            if(kind==5 && stains>55)return;
            var go=new GameObject("Effect");if(CrestSession.Instance)go.transform.SetParent(CrestSession.Instance.transform);go.transform.position=at;var fx=go.AddComponent<CrestEffects>();fx.kind=kind;fx.at=at;fx.start=Time.time;fx.duration=Mathf.Max(0.03f,seconds);fx.end=Time.time+fx.duration;fx.radius=radius;fx.color=color;
            if(kind==0 || kind==3 || kind==6)
            {
                fx.line=go.AddComponent<LineRenderer>();if(!lineMaterial)lineMaterial=Transparent(0xffffff);fx.line.sharedMaterial=lineMaterial;fx.line.startColor=fx.line.endColor=CrestData.Color(color);fx.line.startWidth=fx.line.endWidth=kind==0?radius:0.065f;fx.line.useWorldSpace=true;
                if(kind==0){fx.line.positionCount=2;fx.line.SetPosition(0,at);fx.line.SetPosition(1,direction);}else{fx.line.positionCount=49;fx.line.loop=true;fx.Ring(kind==6?radius:0.1f);}
            }
            else if(kind==5 || kind==4)
            {
                stains++;fx.kind=kind;
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);Destroy(quad.GetComponent<Collider>());quad.transform.SetParent(go.transform,false);quad.transform.localScale=Vector3.one*radius*2;
                if(kind==4){quad.transform.rotation=Quaternion.Euler(90,Random.Range(0,360),0);go.transform.position=new Vector3(at.x,Mathf.Max(0.04f,at.y+0.04f),at.z);}
                else if(CrestPlayer.Local)quad.transform.LookAt(CrestPlayer.Local.view.transform);
                var texture=Resources.Load<Texture2D>("SectorCrest/FullGame/Effects/dirt_0"+Random.Range(1,4));fx.surface=quad.GetComponent<Renderer>();fx.surface.material=Transparent(color,texture);
            }
            else
            {
                var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);Destroy(sphere.GetComponent<Collider>());sphere.transform.SetParent(go.transform,false);sphere.transform.localScale=Vector3.one*radius;fx.surface=sphere.GetComponent<Renderer>();fx.surface.material=Transparent(color);
            }
        }
        public static void Projectile(Vector3 at,Vector3 velocity,int color,float life,bool gravity)
        {var o=GameObject.CreatePrimitive(PrimitiveType.Sphere);Destroy(o.GetComponent<Collider>());o.name="Projectile visual";if(CrestSession.Instance)o.transform.SetParent(CrestSession.Instance.transform);o.transform.position=at;o.transform.localScale=Vector3.one*0.16f;o.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(color);var fx=o.AddComponent<CrestEffects>();fx.kind=10;fx.velocity=velocity;fx.gravity=gravity;fx.end=Time.time+life;}
        void Ring(float r){for(int i=0;i<49;i++){float angle=i*Mathf.PI*2/48;line.SetPosition(i,at+new Vector3(Mathf.Cos(angle)*r,0.07f,Mathf.Sin(angle)*r));}}
        void Update()
        {
            if(Time.time>=end){Destroy(gameObject);return;}
            float p=Mathf.Clamp01((Time.time-start)/Mathf.Max(0.01f,duration));
            if(kind==10){if(gravity)velocity+=Vector3.down*9.81f*Time.deltaTime;Vector3 delta=velocity*Time.deltaTime;if(Physics.Raycast(transform.position,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore)){Destroy(gameObject);return;}transform.position+=delta;}
            else if(kind==3)Ring(Mathf.Lerp(0.05f,radius,p));
            else if(kind==6){var c=CrestData.Color(color,0.4f+0.4f*Mathf.Sin(Time.time*18));line.startColor=line.endColor=c;}
            else if(surface){var c=surface.material.color;c.a=(kind==4?0.65f:0.75f)*(1-p);surface.material.color=c;}
        }
        void OnDestroy(){if(kind==4 || kind==5)stains=Mathf.Max(0,stains-1);if(surface && surface.sharedMaterial)Destroy(surface.sharedMaterial);}
    }
}

using UnityEngine;
using UnityEngine.Rendering;
namespace SectorCrest.FullGame
{
    // Short, decorative sprites and shell props. No rigidbodies, colliders, damage or hit tests.
    public sealed class CrestIskraFx:MonoBehaviour
    {
        static Material fire,smoke,brass;
        Transform flare,haze,shell;
        MeshRenderer flareRenderer,hazeRenderer;
        Light glow;
        MaterialPropertyBlock block;
        Vector3 start,forward,right,up;
        float born,turn;
        bool local;
        static bool Prepare()
        {
            if(fire)return true;
            var shader=Resources.Load<Shader>(CrestIskraView.Path+"IskraFlame");
            var texture=Resources.Load<Texture2D>(CrestIskraView.Path+"IskraFlameTexture");
            if(!shader||!texture||!shader.isSupported)return false;
            fire=new Material(shader){name="Iskra V4 flame"};fire.SetTexture("_MainTex",texture);fire.SetFloat("_DstBlend",(float)BlendMode.One);
            smoke=new Material(shader){name="Iskra V4 haze"};smoke.SetTexture("_MainTex",texture);smoke.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            var lit=Shader.Find("Universal Render Pipeline/Lit");if(!lit)lit=Shader.Find("Standard");
            if(lit){brass=new Material(lit){name="Iskra V4 decorative shell"};brass.color=new Color(.65f,.34f,.09f);brass.SetFloat("_Metallic",.8f);brass.SetFloat("_Smoothness",.52f);}
            return true;
        }
        static Transform Prop(PrimitiveType type,Transform parent,int layer,Material mat,out MeshRenderer renderer)
        {
            var go=GameObject.CreatePrimitive(type);go.transform.SetParent(parent,false);go.layer=layer;
            var c=go.GetComponent<Collider>();if(c){c.enabled=false;Destroy(c);}
            renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            return go.transform;
        }
        public static bool Burst(Transform marker,Vector3 direction,Transform shooter)
        {
            if(!marker||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||!Prepare())return false;
            var go=new GameObject("Iskra V4 decorative shot");go.layer=marker.gameObject.layer;
            var fx=go.AddComponent<CrestIskraFx>();
            fx.born=Time.time;fx.start=marker.position;fx.forward=direction.sqrMagnitude>.001f?direction.normalized:marker.forward;
            fx.right=marker.right;fx.up=marker.up;fx.turn=Random.Range(-24f,24f);fx.block=new MaterialPropertyBlock();
            fx.local=shooter && CrestPlayer.Local && shooter==CrestPlayer.Local.transform;
            fx.flare=Prop(PrimitiveType.Quad,go.transform,go.layer,fire,out fx.flareRenderer);
            fx.haze=Prop(PrimitiveType.Quad,go.transform,go.layer,smoke,out fx.hazeRenderer);
            if(brass){fx.shell=Prop(PrimitiveType.Cylinder,go.transform,go.layer,brass,out _);fx.shell.localScale=new Vector3(.012f,.012f,.012f);}
            fx.glow=go.AddComponent<Light>();fx.glow.type=LightType.Point;fx.glow.color=new Color(1,.48f,.16f);fx.glow.range=1.35f;fx.glow.shadows=LightShadows.None;go.transform.position=fx.start;
            fx.Draw(0);return true;
        }
        void Tint(MeshRenderer r,Color color){if(!r)return;block.Clear();block.SetColor("_Tint",color);r.SetPropertyBlock(block);}
        void Draw(float t)
        {
            var cam=Camera.main;Quaternion face=cam?Quaternion.LookRotation(cam.transform.forward,cam.transform.up):Quaternion.LookRotation(forward,Vector3.up);
            float flash=Mathf.Clamp01(1-t/.065f);
            flare.gameObject.SetActive(flash>0);
            flare.SetPositionAndRotation(start+forward*(.035f+t*.42f),face*Quaternion.Euler(0,0,turn));
            flare.localScale=new Vector3(.28f+.24f*t,.23f+.2f*t,1);
            Tint(flareRenderer,new Color(1.45f,1.13f,.87f,flash));
            glow.enabled=flash>0;glow.intensity=2.2f*flash*flash;
            float age=Mathf.Clamp01(t/.34f),fade=Mathf.Sin(age*Mathf.PI)*.17f;
            haze.gameObject.SetActive(age<1);haze.SetPositionAndRotation(start+forward*(.045f+t*.16f)+up*t*.12f,face*Quaternion.Euler(0,0,-turn));
            haze.localScale=new Vector3(.1f+age*.22f,.13f+age*.18f,1);
            Tint(hazeRenderer,new Color(.17f,.19f,.22f,fade));
            if(shell)
            {
                // Screen-readable decorative tumble; independent from collision and game physics.
                shell.position=start-forward*.085f+right*(.018f+t*.53f)+up*(.02f+t*.38f-t*t*.85f);
                shell.rotation=Quaternion.LookRotation(forward,up)*Quaternion.Euler(t*570,t*380,t*640);
            }
        }
        void Update(){float t=Time.time-born;if(t>=.85f){Destroy(gameObject);return;}Draw(t);}
    }
}


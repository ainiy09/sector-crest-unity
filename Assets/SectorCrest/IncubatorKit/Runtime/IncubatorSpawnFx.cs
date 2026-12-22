using UnityEngine;
using UnityEngine.Rendering;
namespace SectorCrest.IncubatorKit
{
 public sealed class IncubatorSpawnFx:MonoBehaviour
 {
  Transform root,container,modelRoot; GameObject[] cocoons=new GameObject[3]; Transform[,] rings=new Transform[3,3]; Transform[,] sparks=new Transform[3,12];
  Material egg,glow; Mesh torus; float start,overrideTime=-1; int mode;
  public bool Initialize(GameObject model)
  {
   if(container)Destroy(container.gameObject);
   modelRoot=model.transform;root=modelRoot; foreach(var t in model.GetComponentsInChildren<Transform>(true))if(t.name=="Inc_Root"){root=t;break;}
   var shader=Shader.Find("Universal Render Pipeline/Lit"); if(!shader)shader=Shader.Find("Standard");
   if(!shader)return false;
   egg=new Material(shader);egg.color=new Color(.18f,.09f,.025f); if(egg.HasProperty("_EmissionColor")){egg.EnableKeyword("_EMISSION");egg.SetColor("_EmissionColor",new Color(.6f,.2f,.015f));}
   var fx=Resources.Load<Shader>("IncubatorAmberFx");if(!fx)return false;glow=new Material(fx);glow.SetColor("_Tint",new Color(2.4f,1.05f,.04f,.7f));
   container=new GameObject("IncubatorFX").transform;container.SetParent(transform,false);
   torus=BuildTorus();
   for(int i=0;i<3;i++)
   {
    cocoons[i]=Primitive(PrimitiveType.Sphere,container,egg,"Cocoon");
    for(int j=0;j<3;j++)
    { var o=new GameObject("Amber wave");o.transform.SetParent(container,false);o.AddComponent<MeshFilter>().sharedMesh=torus;var mr=o.AddComponent<MeshRenderer>();mr.sharedMaterial=glow;mr.shadowCastingMode=ShadowCastingMode.Off;rings[i,j]=o.transform; }
    for(int j=0;j<12;j++)sparks[i,j]=Primitive(PrimitiveType.Cube,container,glow,"Amber spore").transform;
   }
   StopFx();return true;
  }
  GameObject Primitive(PrimitiveType t,Transform par,Material m,string n)
  {var o=GameObject.CreatePrimitive(t);o.name=n;o.transform.SetParent(par,false);var c=o.GetComponent<Collider>();if(c){c.enabled=false;Destroy(c);}o.GetComponent<Renderer>().sharedMaterial=m;return o;}
  static Mesh BuildTorus(){const int n=48,k=6;var v=new Vector3[(n+1)*k];var tri=new int[n*k*6];int t=0;for(int a=0;a<=n;a++){float h=a*Mathf.PI*2/n;var r=new Vector3(Mathf.Cos(h),0,Mathf.Sin(h));for(int b=0;b<k;b++){float z=b*2*Mathf.PI/k;int i=a*k+b;v[i]=r*(1+.04f*Mathf.Cos(z))+Vector3.up*.04f*Mathf.Sin(z);if(a<n){int j=a*k+(b+1)%k;tri[t++]=i;tri[t++]=i+k;tri[t++]=j;tri[t++]=j;tri[t++]=i+k;tri[t++]=j+k;}}}var m=new Mesh();m.vertices=v;m.triangles=tri;m.RecalculateBounds();return m;}
  void Begin(int m){if(!container)return;mode=m;start=Time.time;overrideTime=-1;container.gameObject.SetActive(true);}
  public void PlayLay()=>Begin(1); public void PlayHatch()=>Begin(2); public void PlayMulti()=>Begin(3); public void PlayTransition()=>Begin(4);
  public void SetPreviewTime(float t)=>overrideTime=Mathf.Max(0,t);
  public void StopFx(){mode=0;if(container)container.gameObject.SetActive(false);}
  void LateUpdate()
  {
   if(mode==0||!root)return;float t=overrideTime>=0?overrideTime:Time.time-start;float duration=mode==1?2.15f:mode==2?1.4f:mode==3?2.1f:2.5f;if(t>=duration){StopFx();return;}
   int count=mode>=3?3:1;
   for(int i=0;i<3;i++)
   {
    bool active=i<count;float u=Mathf.Clamp01((t-i*.12f)/duration);
    Vector3 pos=root.position-root.up*1.1f-root.forward*(1.55f+i*.12f)+root.right*((i-1)*.92f*(count==1?0:1));
    pos.y=modelRoot.position.y;
    float size=mode==2?Mathf.Lerp(.48f,.05f,Mathf.Clamp01((u-.35f)/.5f)):Mathf.Lerp(.06f,.46f,Mathf.SmoothStep(0,1,u*2));
    cocoons[i].SetActive(active&&mode!=4);cocoons[i].transform.SetPositionAndRotation(pos+Vector3.up*(size*.75f),root.rotation);cocoons[i].transform.localScale=new Vector3(size,size*1.5f,size);
    for(int j=0;j<3;j++){var r=rings[i,j];r.gameObject.SetActive(active);float p=Mathf.Repeat(u*1.8f+j*.333f,1);r.SetPositionAndRotation(pos+root.up*(.08f+p*.55f),root.rotation);r.localScale=Vector3.one*(.25f+1.15f*p);}
    for(int j=0;j<12;j++){var s=sparks[i,j];s.gameObject.SetActive(active);float q=Mathf.Repeat(j*.381966f+u*1.8f,1);float ang=j*2.399963f+t*1.4f;float radius=.24f+.75f*q;s.position=pos+root.up*(.2f+1.1f*q)+(root.right*Mathf.Cos(ang)+root.forward*Mathf.Sin(ang))*radius;s.rotation=Quaternion.Euler(j*43,t*70,j*21);s.localScale=Vector3.one*(.05f*(1-q)+.012f);}
   }
  }
  void OnDisable()=>StopFx(); void OnDestroy(){if(egg)Destroy(egg);if(glow)Destroy(glow);if(torus)Destroy(torus);}
 }
}

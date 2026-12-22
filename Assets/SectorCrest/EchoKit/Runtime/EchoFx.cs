using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace SectorCrest.EchoKit
{
 public sealed class EchoFx:MonoBehaviour
 {
  GameObject model; SkinnedMeshRenderer skin; Mesh baked; Material mat;
  GameObject[] ghosts; MeshRenderer[] renderers; MaterialPropertyBlock block;
  Vector3[][] routes, demoRoutes; float start, preview=-1; int mode; bool hasBake;
  public bool Initialize(GameObject target)
  {
   if(ghosts!=null)return model==target;
   model=target;if(!model)return false;skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
   var shader=Resources.Load<Shader>("EchoGhost");if(!skin||!shader)return false;
   baked=new Mesh(){name="Echo spectral pose"};mat=new Material(shader);block=new MaterialPropertyBlock();
   ghosts=new GameObject[3];renderers=new MeshRenderer[3];
   for(int i=0;i<3;i++){var g=new GameObject("Spectral Echo "+i);ghosts[i]=g;g.transform.SetParent(transform,false);
    g.AddComponent<MeshFilter>().sharedMesh=baked;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;renderers[i]=r;g.SetActive(false);}
   return true;
  }
  // Accept world-space waypoints in historical order (caller supplies recorded player routes).
  // Preview fallback is deliberately synthetic; no damage or gameplay movement.
  public void SetRoutes(Vector3[][] samples){routes=samples;}
  public void PlayCast(){Begin(1);}
  public void PlayMulti(){Begin(2);}
  public void PlayTransition(){Begin(3);}
  void Begin(int kind){StopFx();if(ghosts==null)return;demoRoutes=new Vector3[3][];for(int i=0;i<3;i++){Vector3 p=model.transform.position;float x=(i-1)*3.3f;demoRoutes[i]=new[]{p+new Vector3(x,0,1.3f),p+new Vector3(x+1.2f,0,3f),p+new Vector3(x-.7f,0,5f)};}mode=kind;start=Time.time;preview=-1;hasBake=false;}
  public void SetPreviewTime(float t){preview=Mathf.Max(0,t);}
  public void StopFx(){mode=0;if(ghosts!=null)foreach(var g in ghosts)if(g)g.SetActive(false);}
  Vector3[] Route(int i)
  {
   if(routes!=null&&i<routes.Length&&routes[i]!=null&&routes[i].Length>1)return routes[i];
   return demoRoutes[i];
  }
  Vector3 GhostScale(Transform g){var a=skin.transform.lossyScale;var b=g.parent.lossyScale;return new Vector3(a.x/Mathf.Max(.0001f,Mathf.Abs(b.x)),a.y/Mathf.Max(.0001f,Mathf.Abs(b.y)),a.z/Mathf.Max(.0001f,Mathf.Abs(b.z)));}
  void LateUpdate()
  {
   if(mode==0||ghosts==null||!skin)return;float t=preview>=0?preview:Time.time-start;
   float end=mode==1?1.8f:2.4f,release=mode==1?.95f:mode==2?.95f:1.35f;
   if(t>=end){StopFx();return;}
   int count=mode==1?1:3;
   if(!hasBake){skin.BakeMesh(baked);hasBake=true;}
   for(int i=0;i<count;i++)
   {
    float lag=mode==2?i*.19f:0;float begin=release+lag;
    var g=ghosts[i];var r=Route(i);float u=Mathf.Clamp01((t-begin)/(end-begin));
    if(t<begin){g.SetActive(true);g.transform.SetPositionAndRotation(skin.transform.position + Vector3.up*.03f,skin.transform.rotation);g.transform.localScale=GhostScale(g.transform);block.SetColor("_Tint",new Color(.75f,.15f,1.8f,.12f*Mathf.Clamp01(t/release)));renderers[i].SetPropertyBlock(block);continue;}
    g.SetActive(true);float pos=u*(r.Length-1);int idx=Mathf.Min(r.Length-2,Mathf.FloorToInt(pos));
    Vector3 point=Vector3.Lerp(r[idx],r[idx+1],pos-idx);
    // BakeMesh vertices are local to the source SkinnedMeshRenderer.
    g.transform.position=point+(skin.transform.position-model.transform.position);
    Vector3 tangent=r[idx+1]-r[idx]; tangent.y=0;
    Quaternion orient=tangent.sqrMagnitude>.0001f?Quaternion.LookRotation(tangent):model.transform.rotation;
    g.transform.rotation=orient*Quaternion.Inverse(model.transform.rotation)*skin.transform.rotation;
    g.transform.localScale=GhostScale(g.transform);
    float alpha=.65f*Mathf.SmoothStep(0,1,Mathf.Clamp01((t-begin)/.12f))*(1-u*.85f);
    block.SetColor("_Tint",new Color(.75f, .15f+i*.12f, 1.8f,alpha));renderers[i].SetPropertyBlock(block);
   }
  }
  void OnDisable(){StopFx();}
  void OnDestroy(){if(ghosts!=null)foreach(var g in ghosts)if(g)Destroy(g);if(baked)Destroy(baked);if(mat)Destroy(mat);}
 }
}

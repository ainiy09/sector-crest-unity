using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace SectorCrest.FullGame
{
    // One shared cosmetic renderer, no colliders, damage, lights, or per-enemy materials.
    // It follows the replicated Burning flag and finished visual pose, not local fire hits.
    [DefaultExecutionOrder(500)]
    public sealed class CrestBurnVisual : MonoBehaviour
    {
        const int Capacity=40, FlamePerActor=7, SmokePerActor=2, EmberPerActor=7;
        static CrestBurnVisual current;
        readonly CrestEnemy[] actors=new CrestEnemy[Capacity];
        readonly float[] distances=new float[Capacity];
        readonly Matrix4x4[] flames=new Matrix4x4[Capacity*FlamePerActor];
        readonly Matrix4x4[] smoke=new Matrix4x4[Capacity*SmokePerActor];
        readonly Matrix4x4[] embers=new Matrix4x4[Capacity*EmberPerActor];
        Mesh flameMesh,smokeMesh,emberMesh;
        Material flameMaterial,smokeMaterial,emberMaterial;
        bool ready;
        public static void Ensure()
        {
            if(Application.isBatchMode && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            var root=CrestMap.Root;
            if(!root)return;
            if(current && current.transform.parent==root.transform)return;
            if(current){Destroy(current.gameObject);current=null;}
            var go=new GameObject("SC shared burning enemies");go.transform.SetParent(root.transform,false);
            current=go.AddComponent<CrestBurnVisual>();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPool(){current=null;}
        void Awake()
        {
            var shader=Resources.Load<Shader>("SectorCrest/FullGame/CrestBurnBodyVolume");
            if(!shader || !shader.isSupported){Debug.LogWarning("[SC] Burn body volume shader unavailable.",this);return;}
            flameMaterial=MakeMaterial(shader,"Burn body - flame",0);
            smokeMaterial=MakeMaterial(shader,"Burn body - smoke",1);
            emberMaterial=MakeMaterial(shader,"Burn body - embers",2);
            // Rounded, asymmetric 3D forms. Object-space y=0 starts at the source;
            // the upper end tapers into the ascending turbulent flame.
            flameMesh=Lathe("Rising flame volume",12,new[]{0f,.12f,.33f,.57f,.78f,.94f,1f},new[]{.30f,.74f,1f,.77f,.48f,.19f,.01f},.12f);
            smokeMesh=Lathe("Smoke puff volume",10,new[]{0f,.12f,.28f,.5f,.72f,.88f,1f},new[]{.02f,.55f,.9f,1f,.91f,.56f,.02f},.14f);
            emberMesh=Lathe("Ember shard",5,new[]{0f,.30f,.62f,1f},new[]{.01f,.82f,1f,.01f},.08f);
            ready=true;
        }
        static Material MakeMaterial(Shader s,string n,int mode)
        {
            var m=new Material(s){name=n,enableInstancing=true};m.SetFloat("_Mode",mode);return m;
        }
        static Mesh Lathe(string name,int sides,float[] height,float[] radius,float warp)
        {
            var points=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            for(int y=0;y<height.Length;y++)for(int x=0;x<=sides;x++)
            {float a=2*Mathf.PI*x/sides;float r=radius[y]*(1+warp*Mathf.Sin(a*3+height[y]*9));points.Add(new Vector3(r*Mathf.Cos(a),height[y],r*Mathf.Sin(a)));uv.Add(new Vector2(x/(float)sides,height[y]));}
            for(int y=0;y<height.Length-1;y++)for(int x=0;x<sides;x++)
            {int a=y*(sides+1)+x,b=a+sides+1;tris.Add(a);tris.Add(b);tris.Add(a+1);tris.Add(a+1);tris.Add(b);tris.Add(b+1);}
            var mesh=new Mesh{name=name};mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            // Vertex shader introduces a small lateral bend; retain adequate culling bounds.
            mesh.bounds=new Bounds(new Vector3(0,.5f,0),new Vector3(2.6f,1.35f,2.6f));mesh.UploadMeshData(true);return mesh;
        }
        static float Unit(int n)
        {
            unchecked{uint a=(uint)n;a^=a>>16;a*=2246822519u;a^=a>>13;a*=3266489917u;a^=a>>16;return (a&0xffffff)/16777216f;}
        }
        static Vector3 MixAnchor(int i,Vector3 mid,Vector3 left,Vector3 right)=>i%3==0?mid:i%3==1?left:right;
        void LateUpdate()
        {
            if(!ready || !CrestMap.Root)return;
            // Limit overlapping transparent surfaces to nearby enemies. With instancing,
            // at most 280+80+280 volumes are submitted in three draw calls.
            Camera cam=CrestPhysicsLab.Current && CrestPhysicsLab.Current.cam?CrestPhysicsLab.Current.cam:
                CrestPlayer.Local && CrestPlayer.Local.view?CrestPlayer.Local.view:Camera.main;
            if(!cam)return;
            Vector3 eye=cam.transform.position;int chosen=0;int max=SystemInfo.supportsInstancing?Capacity:8;
            foreach(var actor in CrestEnemy.All)
            {
                if(!actor || !actor.Alive || !actor.Burning.Value)continue;
                float dist=(eye-actor.transform.position).sqrMagnitude;if(dist>72f*72f)continue;
                int i=chosen;
                if(i==max){i=max-1;if(dist>=distances[i])continue;}
                else chosen++;
                while(i>0 && dist<distances[i-1]){actors[i]=actors[i-1];distances[i]=distances[i-1];i--;}
                actors[i]=actor;distances[i]=dist;
            }
            int f=0,s=0,e=0;float now=Time.time;
            for(int a=0;a<chosen;a++)
            {
                var actor=actors[a];if(!actor || !actor.Alive || !actor.Burning.Value)continue;
                float h=Mathf.Max(.35f,actor.Height),scale=Mathf.Clamp(h/1.9f,.46f,1.6f);
                Vector3 center=actor.transform.position+Vector3.up*h*.06f;
                Vector3 left=center-actor.transform.right*h*.15f,right=center+actor.transform.right*h*.15f;
                var appearance=actor.GetComponent<CrestEnemyAppearance>();
                // Preserve fallback for procedural or absent model; otherwise current sampled joints.
                if(appearance && appearance.BurnAnchors(out var m,out var l,out var r)){center=m;left=l;right=r;}
                int seed=unchecked((int)actor.NetworkObjectId*689+11);
                // Burning remains localized around the body rather than covering the whole silhouette.
                for(int j=0;j<FlamePerActor;j++)
                {
                    int n=seed+j*131;float life=.55f+Unit(n+1)*.32f;
                    float p=Mathf.Repeat(now/life+Unit(n+2),1f);float w=(.10f+Unit(n+3)*.10f)*scale;
                    float rise=(.38f+Unit(n+4)*.36f)*scale;float appear=Mathf.Clamp01(p*7)*(1-Mathf.SmoothStep(0,1,(p-.66f)/.34f));
                    if(appear<.04f)continue;
                    float theta=Unit(n+5)*Mathf.PI*2;Vector3 side=new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta));
                    Vector3 origin=MixAnchor(j,center,left,right)+side*scale*(.13f+Unit(n+6)*.12f)+Vector3.up*scale*(.04f+p*.24f);
                    Quaternion tilt=Quaternion.Euler(Mathf.Sin(now*8+j)*12,Unit(n+7)*360,Mathf.Cos(now*7+j)*13);
                    flames[f++]=Matrix4x4.TRS(origin,tilt,new Vector3(w*appear,rise*appear,w*appear));
                }
                for(int j=0;j<SmokePerActor;j++)
                {
                    int n=seed+1907+j*67;float p=Mathf.Repeat(now/(1.3f+Unit(n+1)*.34f)+Unit(n+2),1f),appear=Mathf.Sin(p*Mathf.PI);
                    if(appear<.035f)continue;
                    Vector3 pos=center+Vector3.up*scale*(.35f+p*.77f)+actor.transform.right*scale*.20f*Mathf.Sin(now*1.6f+n);
                    float w=scale*(.13f+p*.19f)*appear;
                    smoke[s++]=Matrix4x4.TRS(pos,Quaternion.Euler(0,now*29+Unit(n+4)*360,10),new Vector3(w,w*2.35f,w));
                }
                for(int j=0;j<EmberPerActor;j++)
                {
                    int n=seed+3907+j*71;float p=Mathf.Repeat(now/(.65f+Unit(n+1)*.48f)+Unit(n+2),1f);
                    float appear=Mathf.Sin(p*Mathf.PI);if(appear<.04f)continue;
                    float angle=Unit(n+3)*Mathf.PI*2;
                    Vector3 pos=MixAnchor(j,center,left,right)+scale*(Vector3.up*(.08f+p*.83f)+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.13f+p*.22f));
                    float emberRadius=(.012f+Unit(n+4)*.016f)*scale*appear;
                    embers[e++]=Matrix4x4.TRS(pos,Quaternion.Euler(now*90,Unit(n+5)*360,j*38),new Vector3(emberRadius,emberRadius*2.5f,emberRadius));
                }
            }
            // Smoke first, then emissive flame and sparks. Shared materials, no per-renderer MPBs.
            Draw(smokeMesh,smokeMaterial,smoke,s);Draw(flameMesh,flameMaterial,flames,f);Draw(emberMesh,emberMaterial,embers,e);
            for(int a=0;a<chosen;a++)actors[a]=null;
        }
        void Draw(Mesh mesh,Material mat,Matrix4x4[] matrices,int count)
        {
            if(count<=0)return;
            if(SystemInfo.supportsInstancing)Graphics.DrawMeshInstanced(mesh,0,mat,matrices,count,null,ShadowCastingMode.Off,false,0,null,LightProbeUsage.Off,null);
            else for(int i=0;i<count;i++)Graphics.DrawMesh(mesh,matrices[i],mat,0,null,0,null,ShadowCastingMode.Off,false,null,LightProbeUsage.Off,null);
        }
        void OnDestroy()
        {
            if(current==this)current=null;
            if(flameMesh)Destroy(flameMesh);if(smokeMesh)Destroy(smokeMesh);if(emberMesh)Destroy(emberMesh);
            if(flameMaterial)Destroy(flameMaterial);if(smokeMaterial)Destroy(smokeMaterial);if(emberMaterial)Destroy(emberMaterial);
        }
    }
}

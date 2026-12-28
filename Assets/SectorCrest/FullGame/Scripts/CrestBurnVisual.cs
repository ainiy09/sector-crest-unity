using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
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
        Texture3D volumeNoise;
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
            // Tiny shared periodic 3D turbulence texture; no per-enemy materials or textures.
            // RX 570 / D3D11 supports this format. The octaves are deterministic and tileable.
            if(!SystemInfo.supports3DTextures){Debug.LogWarning("[SC] Burn volume needs 3D texture support.",this);return;}
            volumeNoise=BuildNoise();
            flameMaterial=MakeMaterial(shader,"Burn body - turbulent flame",0,3008);
            smokeMaterial=MakeMaterial(shader,"Burn body - rising smoke",1,3006);
            emberMaterial=MakeMaterial(shader,"Burn body - ember sparks",2,3010);
            flameMesh=VolumeBox("Flame ray volume");
            smokeMesh=VolumeBox("Smoke ray volume");
            // Only the tiny embers retain a mesh; flames/smoke are density integrated inside a box.
            emberMesh=Lathe("Ember shard",5,new[]{0f,.30f,.62f,1f},new[]{.01f,.82f,1f,.01f},.08f);
            ready=true;
        }
        Material MakeMaterial(Shader s,string n,int mode,int queue)
        {
            var m=new Material(s){name=n,enableInstancing=true,renderQueue=queue};
            m.SetFloat("_Mode",mode);m.SetTexture("_NoiseTex",volumeNoise);return m;
        }
        // Six flat closed faces / 12 triangles. Geometry only provides the raymarch entry point.
        static Mesh VolumeBox(string name)
        {
            var v=new[]{new Vector3(-1,0,-1),new Vector3(1,0,-1),new Vector3(1,1,-1),new Vector3(-1,1,-1),
                new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,1,1),new Vector3(-1,1,1)};
            var t=new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,4,7,0,7,3,1,2,6,1,6,5,0,1,5,0,5,4,3,7,6,3,6,2};
            var mesh=new Mesh{name=name,vertices=v,triangles=t};
            mesh.uv=new Vector2[v.Length];mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);return mesh;
        }
        static float NoiseCorner(int x,int y,int z,int cells,int seed)
        {
            // Periodic integer lattice, local and independent of gameplay Random state.
            x%=cells;y%=cells;z%=cells;
            return Unit(unchecked(seed+x*73856093+y*19349663+z*83492791));
        }
        static float Smooth(float v)=>v*v*(3f-2f*v);
        static float ValueNoise(float x,float y,float z,int cells,int seed)
        {
            x*=cells;y*=cells;z*=cells;int a=(int)x,b=(int)y,c=(int)z;
            float u=Smooth(x-a),v=Smooth(y-b),w=Smooth(z-c);
            float l=Mathf.Lerp(Mathf.Lerp(NoiseCorner(a,b,c,cells,seed),NoiseCorner(a+1,b,c,cells,seed),u),
                Mathf.Lerp(NoiseCorner(a,b+1,c,cells,seed),NoiseCorner(a+1,b+1,c,cells,seed),u),v);
            float h=Mathf.Lerp(Mathf.Lerp(NoiseCorner(a,b,c+1,cells,seed),NoiseCorner(a+1,b,c+1,cells,seed),u),
                Mathf.Lerp(NoiseCorner(a,b+1,c+1,cells,seed),NoiseCorner(a+1,b+1,c+1,cells,seed),u),v);
            return Mathf.Lerp(l,h,w);
        }
        static Texture3D BuildNoise()
        {
            const int size=32;var tex=new Texture3D(size,size,size,GraphicsFormat.R8G8B8A8_UNorm,TextureCreationFlags.None)
                {name="SC shared periodic volume noise",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            var colors=new Color[size*size*size];int i=0;
            for(int z=0;z<size;z++)for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float a=x/(float)size,b=y/(float)size,c=z/(float)size;
                float coarse=ValueNoise(a,b,c,4,4173),medium=ValueNoise(a,b,c,8,99321),fine=ValueNoise(a,b,c,16,81371);
                colors[i++]=new Color(coarse*.78f+medium*.22f,medium*.70f+fine*.30f,ValueNoise(a,b,c,4,82713),1f);
            }
            tex.SetPixels(colors);tex.Apply(false,true);return tex;
        }
        static Mesh Lathe(string name,int sides,float[] height,float[] radius,float warp)
        {
            var points=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            for(int y=0;y<height.Length;y++)for(int x=0;x<=sides;x++)
            {float a=2*Mathf.PI*x/sides;float r=radius[y]*(1+warp*Mathf.Sin(a*3+height[y]*9));points.Add(new Vector3(r*Mathf.Cos(a),height[y],r*Mathf.Sin(a)));uv.Add(new Vector2(x/(float)sides,height[y]));}
            for(int y=0;y<height.Length-1;y++)for(int x=0;x<sides;x++)
            {int a=y*(sides+1)+x,b=a+sides+1;tris.Add(a);tris.Add(b);tris.Add(a+1);tris.Add(a+1);tris.Add(b);tris.Add(b+1);}
            var mesh=new Mesh{name=name};mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            // Stable culling bounds for the tiny spark geometry.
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
                // Cosmetic distance LOD: keep full density on close enemies, but avoid
                // overdraw for the horde across a large arena. The replicated flag is untouched.
                bool far=distances[a]>45f*45f,mid=distances[a]>25f*25f;
                int flameCount=far?2:mid?4:FlamePerActor,smokeCount=far?0:mid?1:SmokePerActor;
                int emberCount=far?1:mid?3:EmberPerActor;
                // Long, narrow density plumes attached to the posed chest/shoulders.
                // The shader splits the tips and advances turbulence upward; don't grow or shrink
                // the entire mesh to zero each cycle (that made the old fire look like bubbles).
                for(int j=0;j<flameCount;j++)
                {
                    int n=seed+j*131;float theta=Unit(n+5)*Mathf.PI*2;
                    Vector3 side=actor.transform.right*Mathf.Cos(theta)+actor.transform.forward*Mathf.Sin(theta);
                    float pulse=.91f+.09f*Mathf.Sin(now*(3.3f+Unit(n+1)*1.8f)+Unit(n+2)*6.283185f);
                    float w=(.13f+Unit(n+3)*.10f)*scale;
                    float rise=(.50f+Unit(n+4)*.43f)*scale;
                    // Sample upper torso, shoulders and lower chest; severed/crawling actors retain
                    // the fitted visual anchor from BurnAnchors. No contact with damage colliders.
                    Vector3 anchor=j==0?left:j==1?right:center;
                    // Front chest and lower flanks help fire cling to the body rather than
                    // rising as two disconnected shoulder torches.
                    if(j==2 || j==3)side=(actor.transform.forward+side*.35f).normalized;
                    float low=actor.Crawling?0f:j==3?-.20f:j==4 || j==5?-.28f:0f;
                    Vector3 origin=anchor+side*scale*(.065f+Unit(n+6)*.11f)+Vector3.up*scale*(low+.02f);
                    Quaternion tilt=Quaternion.Euler(Mathf.Sin(now*2.7f+j)*7,Unit(n+7)*360,Mathf.Cos(now*2.3f+j)*8);
                    flames[f++]=Matrix4x4.TRS(origin,tilt,new Vector3(w*pulse,rise*pulse,w*pulse));
                }
                for(int j=0;j<smokeCount;j++)
                {
                    int n=seed+1907+j*67;
                    float drift=Mathf.Sin(now*.84f+Unit(n+1)*6.283185f);
                    Vector3 pos=MixAnchor(j,center,left,right)+Vector3.up*scale*(.40f+j*.14f)
                        +actor.transform.right*scale*.075f*drift;
                    float w=scale*(.19f+Unit(n+2)*.12f);
                    smoke[s++]=Matrix4x4.TRS(pos,Quaternion.Euler(0,Unit(n+4)*360,drift*5),new Vector3(w,scale*(.72f+j*.18f),w));
                }
                for(int j=0;j<emberCount;j++)
                {
                    int n=seed+3907+j*71;float p=Mathf.Repeat(now/(.70f+Unit(n+1)*.52f)+Unit(n+2),1f);
                    float appear=Mathf.Clamp01(p*8f)*(1-Mathf.SmoothStep(0,1,(p-.58f)/.42f));if(appear<.09f)continue;
                    float angle=Unit(n+3)*Mathf.PI*2;
                    Vector3 pos=MixAnchor(j,center,left,right)+scale*(Vector3.up*(.08f+p*.92f)+
                        (actor.transform.right*Mathf.Cos(angle)+actor.transform.forward*Mathf.Sin(angle))*(.08f+p*.20f));
                    float emberRadius=(.004f+Unit(n+4)*.008f)*scale*Mathf.Sqrt(appear);
                    embers[e++]=Matrix4x4.TRS(pos,Quaternion.Euler(now*65,Unit(n+5)*360,j*38),
                        new Vector3(emberRadius,emberRadius*(2.5f+2f*Unit(n+6)),emberRadius));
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
            if(volumeNoise)Destroy(volumeNoise);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace SectorCrest.FullGame
{
    // One bounded, client-side arena pool. Only visual particles/stains; no agents,
    // rigidbodies, gameplay RNG or new RPCs. The wound anchor is attached to the rig.
    public sealed class CrestGoreFx : MonoBehaviour
    {
        const int Capacity=960,StainCapacity=112,JetCapacity=40,RaysPerFrame=56,StainSides=13;
        struct Drop{public Vector3 p,v;public float life,max,width;public bool stain;public Color color;}
        struct Stain{public Vector3 p,n,u,v;public float life,max,radius,seed;public Color color;}
        struct Jet{public Transform anchor;public float life,wait,strength,radius;}
        static CrestGoreFx pool;
        static Material tissue,blood,stainMat;
        readonly Drop[] drops=new Drop[Capacity];
        readonly Stain[] stains=new Stain[StainCapacity];
        readonly Jet[] jets=new Jet[JetCapacity];
        readonly Vector3[] verts=new Vector3[Capacity*6];
        readonly Color[] colors=new Color[Capacity*6];
        readonly int[] indices=new int[Capacity*24];
        readonly Vector3[] sverts=new Vector3[StainCapacity*(StainSides*2+1)];
        readonly Vector3[] snormals=new Vector3[StainCapacity*(StainSides*2+1)];
        readonly Color[] scolors=new Color[StainCapacity*(StainSides*2+1)];
        readonly int[] sindices=new int[StainCapacity*StainSides*9];
        readonly RaycastHit[] rayHits=new RaycastHit[8];
        readonly System.Random random=new System.Random(21811);
        int dropCursor,stainCursor,jetCursor,rayStart;float stainTick;bool stainDirty;Mesh dropMesh,stainMesh;Renderer dropSurface,stainSurface;
        float R()=>(float)random.NextDouble();
        static Shader VolumeShader()
        {
            var shader=Resources.Load<Shader>("SectorCrest/FullGame/CrestBloodVolume");
            return shader?shader:Shader.Find("SectorCrest/BloodVolume");
        }
        static Material MakeMaterial(string name,bool alpha,float gloss)
        {
            var shader=VolumeShader();if(!shader)return CrestMap.Material(0x9a1020);
            var material=new Material(shader){name=name};material.SetFloat("_Gloss",gloss);
            material.SetFloat("_SrcBlend",(float)(alpha?BlendMode.SrcAlpha:BlendMode.One));
            material.SetFloat("_DstBlend",(float)(alpha?BlendMode.OneMinusSrcAlpha:BlendMode.Zero));
            material.SetFloat("_ZWrite",alpha?0:1);material.renderQueue=alpha?3001:2000;
            return material;
        }
        public static Material TissueMaterial
        {get{if(!tissue)tissue=MakeMaterial("Crest • wound tissue",false,.72f);return tissue;}}
        static CrestGoreFx Get()
        {
            if(!CrestMap.Root)return null;
            if(!pool || pool.transform.parent!=CrestMap.Root.transform)
            {
                var root=new GameObject("Crest • pooled blood volumes");root.layer=2;
                root.transform.SetParent(CrestMap.Root.transform,true);
                pool=root.AddComponent<CrestGoreFx>();
            }
            pool.enabled=true;return pool;
        }
        public static void ClearAll()
        {
            if(!pool)return;
            System.Array.Clear(pool.drops,0,pool.drops.Length);
            System.Array.Clear(pool.stains,0,pool.stains.Length);
            for(int i=0;i<pool.jets.Length;i++)
                if(pool.jets[i].anchor){Destroy(pool.jets[i].anchor.gameObject);pool.jets[i]=default;}
            pool.dropMesh.Clear();pool.stainMesh.Clear();pool.dropSurface.enabled=pool.stainSurface.enabled=false;
            pool.enabled=false;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPool(){pool=null;tissue=null;blood=null;stainMat=null;}
        public static void Impact(Vector3 point,Vector3 direction,float energy,bool strong)
        {
            var p=Get();if(!p)return;
            float e=Mathf.Clamp(energy,.3f,2f);
            // One impact RPC already reaches every client. This local effect is not
            // networked separately. Budget remains constant even for pellet spam.
            int count=Mathf.Clamp(Mathf.RoundToInt(e*8)+(strong?10:4),6,26);
            Vector3 axis=direction.sqrMagnitude>.0001f?direction.normalized:Vector3.up;
            p.Burst(point,-axis,e,count,.7f, false);
        }
        // The newly severed anatomical contour supplies world position, outward axis
        // and radius. A temporary anchor on the surviving bone follows every pose.
        public static void Sever(Transform bone,Vector3 point,Vector3 normal,float radius,float strength=1f)
        {
            var p=Get();if(!p)return;
            radius=Mathf.Clamp(radius,.018f,.35f);
            normal=normal.sqrMagnitude>.00001f?normal.normalized:Vector3.up;
            float scale=Mathf.Clamp(radius/.09f,.65f,1.8f)*strength;
            p.Burst(point+normal*.018f,normal,scale,Mathf.Clamp(Mathf.RoundToInt(27+scale*13),28,52),1.2f,true,radius);
            if(!bone)return;
            ref var jet=ref p.jets[p.jetCursor];
            if(jet.anchor)Destroy(jet.anchor.gameObject);
            var go=new GameObject("Crest • bleeding stump anchor");go.layer=2;
            go.transform.SetPositionAndRotation(point,Quaternion.LookRotation(normal));
            go.transform.SetParent(bone,true);
            jet=new Jet{anchor=go.transform,life=1.65f+.55f*scale,wait=.07f,strength=scale,radius=radius};
            p.jetCursor=(p.jetCursor+1)%JetCapacity;
        }
        public static void Fragment(Vector3 point,Vector3 normal,float radius)
        {
            var p=Get();if(!p)return;
            p.Burst(point,normal,Mathf.Clamp(radius/.11f,.55f,1.5f),12,.8f,true,radius);
        }
        void Awake()
        {
            if(!blood)blood=MakeMaterial("Crest • blood droplets",false,.83f);
            if(!stainMat)stainMat=MakeMaterial("Crest • wall and floor stains",true,.28f);
            dropMesh=new Mesh{name="Crest • blood mesh"};dropMesh.MarkDynamic();
            stainMesh=new Mesh{name="Crest • stain mesh"};stainMesh.MarkDynamic();
            var a=new GameObject("Blood beads and arcs");a.layer=2;a.transform.SetParent(transform,false);
            var b=new GameObject("Blood splats");b.layer=2;b.transform.SetParent(transform,false);
            dropSurface=InitSurface(a,dropMesh,blood);stainSurface=InitSurface(b,stainMesh,stainMat);
            int[] face={0,2,3,0,3,4,0,4,5,0,5,2,1,3,2,1,4,3,1,5,4,1,2,5};
            for(int i=0;i<Capacity;i++)for(int k=0;k<face.Length;k++)indices[i*24+k]=i*6+face[k];
            for(int i=0;i<StainCapacity;i++)
            {
                int p=i*(2*StainSides+1),t=i*StainSides*9;
                for(int s=0;s<StainSides;s++)
                {
                    int q=p+1+s,next=p+1+(s+1)%StainSides,outer=q+StainSides,outerNext=next+StainSides;
                    int j=t+s*9;
                    sindices[j]=p;sindices[j+1]=q;sindices[j+2]=next;
                    sindices[j+3]=q;sindices[j+4]=outer;sindices[j+5]=next;
                    sindices[j+6]=next;sindices[j+7]=outer;sindices[j+8]=outerNext;
                }
            }
        }
        static Renderer InitSurface(GameObject go,Mesh mesh,Material mat)
        {
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var surface=go.AddComponent<MeshRenderer>();surface.sharedMaterial=mat;
            surface.shadowCastingMode=ShadowCastingMode.Off;surface.receiveShadows=false;surface.enabled=false;
            return surface;
        }
        void Burst(Vector3 at,Vector3 axis,float scale,int count,float lifeFactor,bool sever,float radius=.025f)
        {
            enabled=true;
            axis=axis.sqrMagnitude>.00001f?axis.normalized:Vector3.up;
            var right=Vector3.Cross(axis,Mathf.Abs(axis.y)>.93f?Vector3.right:Vector3.up).normalized;
            var up=Vector3.Cross(axis,right);
            for(int i=0;i<count;i++)
            {
                float a=R()*Mathf.PI*2,t=Mathf.Sqrt(R());
                Vector3 spread=(right*Mathf.Cos(a)+up*Mathf.Sin(a))*t;
                float speed=(1.65f+R()*5.2f)*Mathf.Sqrt(scale)*(sever?1.18f:1f);
                var dir=(axis*(.83f+R()*.38f)+spread*(sever?.72f:1.04f)+Vector3.up*.16f).normalized;
                float w=(.005f+R()*.016f)*Mathf.Sqrt(scale)*(sever?1.28f:1f);
                float life=(.25f+R()*.58f)*lifeFactor;
                drops[dropCursor]=new Drop{
                    p=at+spread*(sever?Mathf.Clamp(radius*.31f,.012f,.065f):.008f),v=dir*speed,life=life,max=life,width=w,
                    stain=i%3==0 || (sever && i%4==0),
                    color=Color.Lerp(new Color(.19f,.012f,.02f),new Color(.67f,.06f,.045f),R())
                };
                dropCursor=(dropCursor+1)%Capacity;
            }
        }
        bool SurfaceHit(Vector3 point,Vector3 delta,out RaycastHit hit)
        {
            hit=default;float best=delta.magnitude;
            if(best<1e-5f)return false;
            int n=Physics.RaycastNonAlloc(point,delta/best,rayHits,best,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool found=false;
            for(int i=0;i<n;i++)
            {
                var candidate=rayHits[i];var c=candidate.collider;
                if(!c || candidate.distance>best || c.attachedRigidbody || c.GetComponentInParent<CrestEnemy>() || c.GetComponentInParent<CrestPlayer>())continue;
                hit=candidate;best=candidate.distance;found=true;
            }
            return found;
        }
        void Mark(RaycastHit hit,float width,Vector3 velocity,Color color)
        {
            var n=hit.normal.normalized;
            Vector3 axis=Vector3.ProjectOnPlane(velocity,n);
            if(axis.sqrMagnitude<.001f)axis=Vector3.Cross(n,Mathf.Abs(n.y)>.8f?Vector3.right:Vector3.up);
            axis.Normalize();
            float life=13+R()*7;
            stains[stainCursor]=new Stain{
                p=hit.point+n*.006f,n=n,u=axis,v=Vector3.Cross(n,axis).normalized,
                life=life,max=life,radius=Mathf.Clamp(width*(3+R()*4),.021f,.20f),seed=R()*99,
                color=Color.Lerp(color,new Color(.16f,.012f,.02f),.46f)
            };
            stainCursor=(stainCursor+1)%StainCapacity;stainDirty=true;
        }
        void LateUpdate()
        {
            float dt=Mathf.Min(Time.deltaTime,.06f);int liveJets=0;
            for(int i=0;i<jets.Length;i++)
            {
                ref var j=ref jets[i];if(!j.anchor){j=default;continue;}
                j.life-=dt;j.wait-=dt;
                if(j.life<=0){Destroy(j.anchor.gameObject);j=default;continue;}
                liveJets++;
                if(j.wait<=0)
                {
                    float fade=Mathf.Clamp01(j.life/1.1f);
                    j.wait=.18f+R()*.10f+(1-fade)*.13f;
                    Vector3 at=j.anchor.position,dir=j.anchor.forward;
                    Burst(at+dir*.012f,dir,j.strength*(.22f+.78f*fade),Mathf.RoundToInt(3+fade*5),.72f,true,j.radius);
                }
            }
            int rays=0;
            for(int n=0;n<drops.Length;n++)
            {
                int i=(n+rayStart)%drops.Length;ref var d=ref drops[i];if(d.life<=0)continue;
                d.life-=dt;
                if(d.life<=0)continue;
                d.v+=Physics.gravity*(dt*.9f);d.v*=1-dt*.24f;
                Vector3 delta=d.v*dt;
                if(d.stain && rays<RaysPerFrame)
                {
                    rays++;if(SurfaceHit(d.p,delta,out var hit)){Mark(hit,d.width,d.v,d.color);d.life=0;continue;}
                }
                d.p+=delta;
            }
            rayStart=(rayStart+137)%drops.Length;
            int active=0;
            var matrix=transform.worldToLocalMatrix;
            for(int i=0;i<drops.Length;i++)
            {
                ref var d=ref drops[i];if(d.life<=0)continue;
                float width=d.width*Mathf.Lerp(.48f,1,Mathf.Clamp01(d.life/.17f));
                Vector3 axis=d.v.sqrMagnitude>.001f?d.v.normalized:Vector3.up;
                Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.92f?Vector3.right:Vector3.up).normalized*width;
                Vector3 v=Vector3.Cross(axis,u).normalized*width;
                float len=width*(1.55f+Mathf.Min(4,d.v.magnitude*.36f));
                int p=active++*6;
                verts[p]=matrix.MultiplyPoint3x4(d.p+axis*width);verts[p+1]=matrix.MultiplyPoint3x4(d.p-axis*len);
                verts[p+2]=matrix.MultiplyPoint3x4(d.p+u);verts[p+3]=matrix.MultiplyPoint3x4(d.p+v);
                verts[p+4]=matrix.MultiplyPoint3x4(d.p-u);verts[p+5]=matrix.MultiplyPoint3x4(d.p-v);
                for(int k=0;k<6;k++)colors[p+k]=d.color;
            }
            dropSurface.enabled=active>0;
            if(active>0)
            {
                dropMesh.Clear();dropMesh.SetVertices(verts,0,active*6);dropMesh.SetColors(colors,0,active*6);
                dropMesh.SetTriangles(indices,0,active*24,0,true);dropMesh.RecalculateNormals();
            }
            int marks=0;stainTick-=dt;bool refresh=stainDirty || stainTick<=0;
            for(int i=0;i<stains.Length;i++)
            {
                ref var s=ref stains[i];if(s.life<=0)continue;
                s.life-=dt;if(s.life<=0)continue;
                int p=marks++*(2*StainSides+1);
                if(!refresh)continue;
                float alpha=.88f*Mathf.Clamp01(s.life/3f);
                Vector3 normal=matrix.MultiplyVector(s.n).normalized;
                sverts[p]=matrix.MultiplyPoint3x4(s.p);snormals[p]=normal;scolors[p]=new Color(s.color.r*.78f,s.color.g*.8f,s.color.b*.8f,alpha);
                for(int j=0;j<StainSides;j++)
                {
                    float a=j*Mathf.PI*2/StainSides;
                    float r=s.radius*(.82f+.23f*Mathf.Sin(j*2.39996f+s.seed)+.12f*Mathf.Sin(j*4.77f+s.seed));
                    Vector3 off=(s.u*Mathf.Cos(a)*1.24f+s.v*Mathf.Sin(a)*.78f)*r;
                    int q=p+1+j,outer=q+StainSides;
                    sverts[q]=matrix.MultiplyPoint3x4(s.p+off*.62f);sverts[outer]=matrix.MultiplyPoint3x4(s.p+off);
                    snormals[q]=snormals[outer]=normal;
                    scolors[q]=new Color(s.color.r,s.color.g,s.color.b,alpha*.8f);
                    scolors[outer]=new Color(s.color.r,s.color.g,s.color.b,0);
                }
            }
            stainSurface.enabled=marks>0;
            if(refresh)
            {
                stainTick=.1f;stainDirty=false;
            }
            if(marks>0 && refresh)
            {
                stainMesh.Clear();int count=marks*(2*StainSides+1);
                stainMesh.SetVertices(sverts,0,count);stainMesh.SetNormals(snormals,0,count);stainMesh.SetColors(scolors,0,count);
                stainMesh.SetTriangles(sindices,0,marks*StainSides*9,0,true);
            }
            // Stop updating when the entire pool is idle.
            if(active==0 && marks==0 && liveJets==0)enabled=false;
        }
        void OnDestroy()
        {
            foreach(var j in jets)if(j.anchor)Destroy(j.anchor.gameObject);
            if(dropMesh)Destroy(dropMesh);if(stainMesh)Destroy(stainMesh);if(pool==this)pool=null;
        }
    }
}

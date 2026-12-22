using UnityEngine;
namespace SectorCrest.FullGame
{
    // One dynamic mesh for the entire arena. No colliders, gameplay RNG or per-hit objects.
    public sealed class CrestImpactSpray:MonoBehaviour
    {
        const int Capacity=384;
        struct Drop { public Vector3 point,velocity; public float life,width; }
        static CrestImpactSpray pool;
        readonly Drop[] drops=new Drop[Capacity];
        readonly Vector3[] vertices=new Vector3[Capacity*3];
        readonly int[] indices=new int[Capacity*6];
        readonly System.Random random=new System.Random(628);
        int cursor;
        Mesh mesh;
        MeshRenderer surface;
        public static void Emit(Vector3 point,Vector3 direction,float energy,bool strong)
        {
            if(!CrestMap.Root)return;
            CrestGoreFx.Impact(point,direction,energy,strong);
            if(!pool || pool.transform.parent!=CrestMap.Root.transform){
                var root=new GameObject("Crest • Impact spray");
                root.transform.SetParent(CrestMap.Root.transform,true);
                pool=root.AddComponent<CrestImpactSpray>();
            }
            pool.Burst(point,direction,energy,strong);
        }
        void Awake()
        {
            mesh=new Mesh{name="Crest droplets"};mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            surface=gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial=CrestMap.Material(0xb20c20);
            surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.receiveShadows=false;
            for(int i=0;i<Capacity;i++){
                int p=3*i,t=6*i;
                indices[t]=indices[t+3]=p;
                indices[t+1]=indices[t+5]=p+1;
                indices[t+2]=indices[t+4]=p+2;
            }
        }
        float R()=> (float)random.NextDouble();
        void Burst(Vector3 point,Vector3 direction,float energy,bool strong)
        {
            enabled=true;
            int n=Mathf.Clamp(Mathf.RoundToInt(energy*7)+(strong?9:2),4,22);
            for(int i=0;i<n;i++){
                var scatter=new Vector3(R()-.5f,R()-.32f,R()-.5f);
                var axis=direction*(i%3==0?.86f:-.48f);
                drops[cursor]=new Drop{
                    point=point,velocity=(axis+scatter)*(1.6f+R()*3.4f)*Mathf.Clamp(energy,.65f,1.45f),
                    life=.13f+R()*.23f,width=(.007f+R()*.015f)*(strong?1.35f:1)
                };
                cursor=(cursor+1)%Capacity;
            }
        }
        void LateUpdate()
        {
            int active=0;float dt=Time.deltaTime;
            for(int i=0;i<Capacity;i++){
                ref Drop d=ref drops[i];
                if(d.life<=0)continue;
                d.life-=dt;
                d.velocity.y-=dt*10.8f;
                d.point+=d.velocity*dt;
                Vector3 side=Vector3.Cross(d.velocity,Mathf.Abs(d.velocity.y)>1?Vector3.right:Vector3.up).normalized*d.width*Mathf.Clamp01(d.life*12);
                int p=3*active++;
                vertices[p]=d.point-side;vertices[p+1]=d.point+side;
                vertices[p+2]=d.point-d.velocity*(.01f+d.width*.6f);
            }
            surface.enabled=active>0;
            if(active==0){enabled=false;return;}
            mesh.Clear();
            mesh.SetVertices(vertices,0,active*3);
            mesh.SetTriangles(indices,0,active*6,0,true);
            mesh.RecalculateNormals();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(pool==this)pool=null;}
    }
}

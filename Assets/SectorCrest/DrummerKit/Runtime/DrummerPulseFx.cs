using UnityEngine;
namespace SectorCrest.DrummerKit
{
    [DisallowMultipleComponent]
    public sealed class DrummerPulseFx : MonoBehaviour
    {
        const int Capacity=6,Seg=64;
        sealed class Ring{public GameObject go;public MaterialPropertyBlock block;public MeshRenderer renderer;public float born,duration,radius;public Color color;}
        Ring[] rings;Mesh mesh;Material shared;int cursor;
        void Ensure()
        {
            if(rings!=null)return;
            var shader=Shader.Find("SectorCrest/DrummerPulse");if(!shader){Debug.LogError("DrummerPulse shader missing",this);return;}
            shared=new Material(shader){name="Drummer pulse runtime"};
            // Low 3D bevelled annulus, no billboard. Two radii and a top crest.
            var v=new Vector3[Seg*3];var tr=new int[Seg*12];
            for(int i=0;i<Seg;i++)
            {
                float a=i*2*Mathf.PI/Seg;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                v[i*3]=d*.91f;v[i*3+1]=d*.966f+Vector3.up*.03f;v[i*3+2]=d;
                int p=i*3,n=((i+1)%Seg)*3;int k=i*12;
                tr[k]=p;tr[k+1]=n;tr[k+2]=p+1;tr[k+3]=p+1;tr[k+4]=n;tr[k+5]=n+1;tr[k+6]=p+1;tr[k+7]=n+1;tr[k+8]=p+2;tr[k+9]=p+2;tr[k+10]=n+1;tr[k+11]=n+2;
            }
            mesh=new Mesh{name="Drummer expanding annulus"};mesh.vertices=v;mesh.triangles=tr;mesh.RecalculateBounds();mesh.RecalculateNormals();
            rings=new Ring[Capacity];for(int i=0;i<Capacity;i++)
            {
                var go=new GameObject("Acoustic pulse "+(i+1));go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var rr=go.AddComponent<MeshRenderer>();rr.sharedMaterial=shared;rr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;rr.receiveShadows=false;
                go.SetActive(false);rings[i]=new Ring{go=go,renderer=rr,block=new MaterialPropertyBlock()};
            }
        }
        // Radius and origin in world metres. Caller supplies a resolved floor position. No damage applied here.
        public void Emit(Vector3 floorOrigin,float radius,int variant,float duration=.42f)
        {
            if(radius<=0)return;Ensure();if(rings==null)return;var r=rings[cursor++%Capacity];
            r.born=Time.unscaledTime;r.duration=Mathf.Max(.08f,duration);r.radius=radius;r.color=variant==1?new Color(.14f,.68f,1f,.88f):new Color(1f,.51f,.12f,.8f);
            r.block.SetColor("_Tint",r.color);r.renderer.SetPropertyBlock(r.block);r.go.transform.SetPositionAndRotation(floorOrigin+Vector3.up*.025f,Quaternion.identity);r.go.transform.localScale=Vector3.one*.035f;r.go.SetActive(true);
        }
        public void Clear(){if(rings!=null)foreach(var r in rings)if(r.go)r.go.SetActive(false);}
        void Update()
        {
            if(rings==null)return;
            foreach(var r in rings)
            {
                if(!r.go.activeSelf)continue;float t=(Time.unscaledTime-r.born)/r.duration;
                if(t>=1){r.go.SetActive(false);continue;}
                float radial=Mathf.Lerp(.04f,r.radius,Mathf.Clamp01(t));
                // Avoid inheriting character scale: this component belongs to an unscaled scene/world object.
                r.go.transform.localScale=new Vector3(radial,Mathf.Lerp(.5f,.14f,t),radial);
                var c=r.color;c.a*=Mathf.Pow(1-t,.72f);r.block.SetColor("_Tint",c);r.renderer.SetPropertyBlock(r.block);
            }
        }
        void OnDestroy(){if(rings!=null)foreach(var r in rings)if(r.go)Destroy(r.go);if(mesh)Destroy(mesh);if(shared)Destroy(shared);}
    }
}

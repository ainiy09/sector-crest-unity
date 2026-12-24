using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.RelayKit {
    // Pure visual effect. Gameplay/damage/event timing remains host authority.
    [DisallowMultipleComponent]
    public sealed class RelayFx : MonoBehaviour {
        [SerializeField] Transform[] linkedAllies = Array.Empty<Transform>();
        public float pulseRadius = 5f;
        Transform core, left, right, back;
        GameObject fxRoot;
        Material material;
        Mesh ringMesh, sphereMesh;
        Renderer coreRing, coreGlow;
        readonly Renderer[] shieldRings = new Renderer[3];
        readonly Renderer[] moduleRings = new Renderer[3];
        readonly Renderer[] pulses = new Renderer[2];
        readonly List<Renderer> links = new List<Renderer>();
        MaterialPropertyBlock block;
        static readonly int ColorId=Shader.PropertyToID("_Color");
        static readonly Color Blue = new Color(.15f,.72f,1f,1);
        static readonly Color Gold = new Color(1f,.40f,.07f,1);
        public void SetTargets(Transform[] allies) { linkedAllies=allies??Array.Empty<Transform>(); }
        public bool Initialize(GameObject model) {
            if(fxRoot) return true;
            if(!model) return false;
            var spine=RelayHitboxes.FindBone(model.transform,"mixamorig:Spine2");
            var l=RelayHitboxes.FindBone(model.transform,"mixamorig:LeftArm");
            var r=RelayHitboxes.FindBone(model.transform,"mixamorig:RightArm");
            if(!spine||!l||!r) return false;
            bool mir=model.GetComponent<RelayHitboxes>()?.MirrorX??true;
            core=Anchor(spine,"RelayCoreAnchor", new Vector3((mir?-1f:1f)*.00839f,.07493f,.22870f));
            left=Anchor(l,"RelayLeftAnchor",new Vector3((mir?-1f:1f)*(-.27825f),-.04545f,.12730f));
            right=Anchor(r,"RelayRightAnchor",new Vector3((mir?-1f:1f)*.26802f,.01834f,.15775f));
            back=Anchor(spine,"RelayBackAnchor",new Vector3((mir?-1f:1f)*(-.13544f),.73331f,-.44772f));
            Shader shader=Resources.Load<Shader>("RelayEnergy"); if(!shader)shader=Shader.Find("SectorCrest/RelayEnergy");
            if (!shader) return false;
            material=new Material(shader){name="Relay energy runtime"};
            block=new MaterialPropertyBlock();
            fxRoot=new GameObject("RelayFx_runtime");fxRoot.transform.SetParent(transform,false);
            ringMesh=Torus(48,8,.95f,.032f);sphereMesh=SphereWire(18,30);
            coreRing=Shape("Core coil",ringMesh);
            coreGlow=Shape("Core light",sphereMesh);
            for (int i=0;i<3;i++) {
                shieldRings[i]=Shape("Shield cage "+i,ringMesh);
                moduleRings[i]=Shape("Relay module glow "+i,ringMesh);
            }
            for(int i=0;i<2;i++) pulses[i]=Shape("Pulse ring "+i,ringMesh);
            HideAll();return true;
        }
        static Transform Anchor(Transform parent,string name,Vector3 position) {
            var existing=parent.Find(name);
            if(existing){existing.localPosition=position;return existing;}
            var go=new GameObject(name); go.transform.SetParent(parent,false);go.transform.localPosition=position;return go.transform;
        }
        Renderer Shape(string name,Mesh mesh) {
            var go=new GameObject(name);go.transform.SetParent(fxRoot.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            return renderer;
        }
        void Show(Renderer renderer,Vector3 center,Quaternion rotation,Vector3 scale,Color color,float alpha) {
            if(!renderer)return;
            renderer.gameObject.SetActive(alpha>.001f);
            renderer.transform.SetPositionAndRotation(center,rotation);
            Vector3 parentScale=renderer.transform.parent.lossyScale;
            renderer.transform.localScale=new Vector3(scale.x/Mathf.Max(.0001f,Mathf.Abs(parentScale.x)),scale.y/Mathf.Max(.0001f,Mathf.Abs(parentScale.y)),scale.z/Mathf.Max(.0001f,Mathf.Abs(parentScale.z)));
            color.a=Mathf.Clamp01(alpha);block.Clear();block.SetColor(ColorId,color);renderer.SetPropertyBlock(block);
        }
        void HideAll() {
            if(!fxRoot)return;
            foreach(Transform child in fxRoot.transform) child.gameObject.SetActive(false);
        }
        // Public API for imported clip clock (seconds, clamped). No damage, movement or target-selection logic.
        public void Sample(string clip,float time) {
            if(!fxRoot && !Initialize(gameObject))return;
            HideAll();
            bool phase2=clip.IndexOf("Phase2",StringComparison.OrdinalIgnoreCase)>=0 ||clip.IndexOf("DualPulse",StringComparison.OrdinalIgnoreCase)>=0||clip.IndexOf("Transition",StringComparison.OrdinalIgnoreCase)>=0;
            Color color=phase2?Gold:Blue;
            float intensity=.16f+Mathf.Sin(time*4f)*.055f;
            float shield=0,beam=0,pulse1=-1f,pulse2=-1f;
            if(clip=="SC_RelayCharge") intensity=.25f+.75f*Mathf.Clamp01(time/.90f);
            else if(clip=="SC_RelayCast") { intensity=1f-Mathf.SmoothStep(0f,.7f,Mathf.Clamp01(time/1.25f));beam=Mathf.Clamp01((time-.35f)/.12f)*Mathf.Clamp01((1.25f-time)/.25f); }
            else if(clip=="SC_RelayShield") { shield=.6f;intensity=.8f;beam=.45f; }
            else if(clip=="SC_RelayPulse") {pulse1=(time-.69f)/.72f;intensity=Mathf.Clamp01(time/.69f)*Mathf.Clamp01((1.65f-time)/.4f);}
            else if(clip=="SC_RelayDualPulse") {pulse1=(time-.54f)/.60f;pulse2=(time-1.26f)/.60f;intensity=.8f;}
            else if(clip=="SC_RelayTransition") {shield=Mathf.Sin(Mathf.PI*Mathf.Clamp01(time/2.5f))*.75f;pulse1=(time-1.86f)/.5f;intensity=.9f;}
            else if(clip=="SC_RelayDeath") intensity*=Mathf.Clamp01(1-time/1.55f);
            else if(clip=="SC_RelayHit"||clip=="SC_RelayStagger") intensity=.22f+.4f*Mathf.Abs(Mathf.Sin(time*35));
            float scale=transform.lossyScale.x;
            Show(coreRing,core.position,core.rotation*Quaternion.Euler(90,0,45*time),Vector3.one*.19f*scale,color,.70f*intensity);
            Show(coreGlow,core.position,Quaternion.identity,Vector3.one*(.08f+.055f*intensity)*scale,color,.24f*intensity);
            Transform[] anchors={left,right,back};
            for(int i=0;i<3;i++) Show(moduleRings[i],anchors[i].position,anchors[i].rotation*Quaternion.Euler(0,0,(i%2==0?1:-1)*60f*time),Vector3.one*.17f*scale,color,intensity*.50f);
            if(shield>0f) {
                Vector3 center=transform.position+Vector3.up*1.50f*scale;
                for(int i=0;i<3;i++) Show(shieldRings[i],center,Quaternion.Euler(42+i*60,time*20+i*60,0),new Vector3(1.40f,1.40f,1.75f)*scale,color,.28f*shield);
            }
            SamplePulse(pulses[0],pulse1,color);SamplePulse(pulses[1],pulse2,color);
            if(beam>.001f && linkedAllies!=null) {
                int n=0;
                foreach(var target in linkedAllies) {
                    if(!target||target==transform)continue;
                    if(n>=8)break; // bounded visual links
                    while(links.Count<=n)links.Add(NewLink());
                    Renderer link=links[n];Vector3 a=core.position,b=target.position+Vector3.up*.9f,d=b-a;
                    if(d.sqrMagnitude>1e-5f)Show(link,(a+b)*.5f,Quaternion.FromToRotation(Vector3.up,d.normalized),new Vector3(.045f,d.magnitude*.5f,.045f),color,beam*.65f);
                    n++;
                }
            }
        }
        void SamplePulse(Renderer r,float progress,Color color) {
            if(progress<0f||progress>1f)return;
            float radius=Mathf.Lerp(.48f,pulseRadius,progress);
            Show(r,transform.position+Vector3.up*.10f,Quaternion.identity,new Vector3(radius,Mathf.Max(.08f,radius*.07f),radius),color,(1-progress)*.7f);
        }
        Renderer NewLink() {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name="Relay link";go.transform.SetParent(fxRoot.transform,false);
            var col=go.GetComponent<Collider>();if(col) {col.enabled=false;Destroy(col);}
            var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;return renderer;
        }
        public void StopFx(){HideAll();}
        static Mesh Torus(int sides,int bands,float radius,float tube) {
            var v=new Vector3[sides*bands];var tri=new int[sides*bands*6];
            for(int i=0;i<sides;i++) {float a=2*Mathf.PI*i/sides;for(int k=0;k<bands;k++) {
                float b=2*Mathf.PI*k/bands;float r=radius+tube*Mathf.Cos(b);
                int ix=i*bands+k;v[ix]=new Vector3(Mathf.Cos(a)*r,tube*Mathf.Sin(b),Mathf.Sin(a)*r);
                int j=((i+1)%sides)*bands+k,n=i*bands+(k+1)%bands,o=((i+1)%sides)*bands+(k+1)%bands;
                int q=ix*6;tri[q]=ix;tri[q+1]=j;tri[q+2]=n;tri[q+3]=j;tri[q+4]=o;tri[q+5]=n;
            }}
            var mesh=new Mesh{name="Relay torus"};mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh SphereWire(int rings,int sides) {
            Vector3[] v=new Vector3[(rings+1)*sides];int[] tri=new int[rings*sides*6];int t=0;
            for(int i=0;i<=rings;i++) {float a=Mathf.PI*i/rings;for(int k=0;k<sides;k++) {
                float b=2*Mathf.PI*k/sides;v[i*sides+k]=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                if(i==rings)continue;int x=i*sides+k,y=i*sides+(k+1)%sides,z=(i+1)*sides+k,w=(i+1)*sides+(k+1)%sides;
                tri[t++]=x;tri[t++]=z;tri[t++]=y;tri[t++]=y;tri[t++]=z;tri[t++]=w;
            }}
            var mesh=new Mesh{name="Relay core sphere"};mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        void OnDestroy() {
            if(fxRoot)Destroy(fxRoot);if(material)Destroy(material);if(ringMesh)Destroy(ringMesh);if(sphereMesh)Destroy(sphereMesh);
        }
    }
}

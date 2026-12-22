using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.PoleKit
{
    /// <summary>Cosmetic, mesh-only magnetic field. No damage, projectiles or physics forces.</summary>
    [DisallowMultipleComponent]
    public sealed class PoleMagneticFx : MonoBehaviour
    {
        [Range(.5f, 4f)] public float intensity = 1.6f;
        [Tooltip("Field length in units of elbow-to-wrist bone length.")]
        [Range(2f, 10f)] public float reach = 6f;
        public bool IsPlaying => mode != Mode.None;
        enum Mode { None, Pull, Push, Dual, Transition }
        Mode mode;
        float start;
        float previewTime=-1f;
        Transform model;
        Field blue, red;
        Material material;
        Mesh ringMesh, beadMesh, arrowMesh, spiralMesh, shellMesh;
        MaterialPropertyBlock block;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        sealed class Part
        {
            public Transform t;
            public MeshRenderer renderer;
        }
        sealed class Field
        {
            public Transform elbow, wrist, root;
            public Part[] rings, beads, arrows, spirals;
            public Part shell;
            public Color color;
            public float initialLength;
        }
        Transform FindBone(Transform t, string bone)
        {
            if (t.name == bone) return t;
            foreach (Transform child in t)
            {
                Transform result = FindBone(child, bone);
                if (result != null) return result;
            }
            return null;
        }
        public bool Initialize(GameObject target)
        {
            Release();
            if (target == null) return false;
            model = target.transform;
            Transform be = FindBone(model, "Bone_005");
            Transform bw = FindBone(model, "Bone_004");
            Transform re = FindBone(model, "Bone_009");
            Transform rw = FindBone(model, "Bone_008");
            if (be == null || bw == null || re == null || rw == null)
            {
                Debug.LogWarning("Pole Magnetic FX: arm bones not found.", this);
                return false;
            }
            Shader shader = Resources.Load<Shader>("PoleMagneticFx");
            if (shader == null) shader = Shader.Find("SectorCrest/PoleMagneticFx");
            if (shader == null) { Debug.LogWarning("PoleMagneticFx shader missing.", this); return false; }
            material = new Material(shader) { name = "Pole Magnetic FX (runtime)" };
            block = new MaterialPropertyBlock();
            ringMesh = Tube(false);
            spiralMesh = Tube(true);
            shellMesh = Shell();
            beadMesh = Diamond();
            arrowMesh = Arrow();
            SetWhite(ringMesh);SetWhite(spiralMesh);SetWhite(beadMesh);SetWhite(arrowMesh);
            blue = Build(be,bw,new Color(.06f,.58f,1f));
            red = Build(re,rw,new Color(1f,.12f,.035f));
            StopFx();
            return true;
        }
        Field Build(Transform elbow, Transform wrist, Color color)
        {
            var f = new Field { elbow = elbow, wrist = wrist, color = color, initialLength = Vector3.Distance(elbow.position,wrist.position) };
            var container = new GameObject("PoleFx_" + elbow.name);
            f.root = container.transform;
            f.root.SetParent(transform,false);
            f.rings = BuildParts(f.root, ringMesh, 5, "Flux Ring");
            f.beads = BuildParts(f.root, beadMesh, 16, "Ion");
            f.arrows = BuildParts(f.root, arrowMesh, 6, "Directional Chevron");
            f.spirals = BuildParts(f.root, spiralMesh, 2, "Flux Helix");
            f.shell = BuildParts(f.root, shellMesh, 1, "Flux Envelope")[0];
            f.root.gameObject.SetActive(false);
            return f;
        }
        Part[] BuildParts(Transform root, Mesh mesh, int count, string label)
        {
            Part[] set = new Part[count];
            for (int i=0;i<count;i++)
            {
                var go = new GameObject(label + " " + i);
                go.transform.SetParent(root,false);
                var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh=mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial=material;
                mr.shadowCastingMode=ShadowCastingMode.Off; mr.receiveShadows=false;
                mr.lightProbeUsage=LightProbeUsage.Off; mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                set[i] = new Part { t=go.transform, renderer=mr };
            }
            return set;
        }
        public void PlayPull() => Begin(Mode.Pull);
        public void PlayPush() => Begin(Mode.Push);
        public void PlayDual() => Begin(Mode.Dual);
        public void PlayTransition() => Begin(Mode.Transition);
        void Begin(Mode next)
        {
            if (blue == null || red == null) return;
            mode=next; start=Time.time; previewTime=-1f;
            blue.root.gameObject.SetActive(next != Mode.Push);
            red.root.gameObject.SetActive(next != Mode.Pull);
        }
        /// <summary>Optional test-stand override: drive the field from the sampled clip time.</summary>
        public void SetPreviewTime(float seconds) { previewTime=Mathf.Max(0f,seconds); }
        public void StopFx()
        {
            mode=Mode.None;
            if (blue != null && blue.root != null) blue.root.gameObject.SetActive(false);
            if (red != null && red.root != null) red.root.gameObject.SetActive(false);
        }
        void LateUpdate()
        {
            if (!IsPlaying) return;
            if (model == null || blue.elbow == null || blue.wrist == null || red.elbow == null || red.wrist == null) { StopFx(); return; }
            float t=previewTime>=0f?previewTime:Time.time-start;
            float duration = mode==Mode.Pull?1.7f:mode==Mode.Push?1.65f:mode==Mode.Dual?2.32f:2.4f;
            if (t >= duration) { StopFx(); return; }
            if (mode == Mode.Pull) Draw(blue,t,1.04f,duration,true,false);
            else if (mode == Mode.Push) Draw(red,t,1f,duration,false,false);
            else if (mode == Mode.Dual) { Draw(blue,t,1.08f,duration,true,false); Draw(red,t,1.32f,duration,false,false); }
            else { Draw(blue,t,1.46f,duration,true,true); Draw(red,t,1.46f,duration,false,true); }
        }
        void Draw(Field f,float time,float release,float end,bool inward,bool transition)
        {
            Vector3 axis = f.wrist.position - f.elbow.position;
            float unit = Mathf.Max(.01f,axis.magnitude);
            if (axis.sqrMagnitude < 1e-6f) return;
            axis /= unit;
            // Rings on the original mesh are between elbow and wrist; follow their midpoint.
            Vector3 origin = Vector3.Lerp(f.elbow.position,f.wrist.position,.58f);
            Quaternion orientation=Quaternion.LookRotation(axis,model.up);
            Vector3 right=orientation*Vector3.right, up=orientation*Vector3.up;
            float charge=Mathf.Clamp01(time/release);
            bool fired=time>=release;
            float after=Mathf.Clamp01((time-release)/(end-release));
            float fade=fired ? Mathf.Pow(1f-after,1.4f) : Mathf.SmoothStep(0f,1f,Mathf.Clamp01(time/.18f));
            float radius=.57f*unit;
            float length=unit*reach*(transition?.55f:1f);
            float strength = fade * (fired ? 1f : .45f + charge*.45f);
            // Subtle translucent 3D envelope underneath the wavefronts.
            Pose(f.shell,origin,orientation,new Vector3(radius,radius,length*(fired?1f:.3f+.55f*charge)),f.color,strength*.055f);
            // Inner ring hugs actual mesh, with four propagating wavefronts.
            Pose(f.rings[0],origin,orientation,Vector3.one*radius*(1f+.07f*Mathf.Sin(time*20f)),f.color,strength);
            for (int i=1;i<f.rings.Length;i++)
            {
                float p=Mathf.Repeat(i*.23f+(fired?after*1.6f:time*.55f),1f);
                if (inward) p=1f-p;
                float z=(.13f+p*.92f)*length*(fired?1f:.3f+.55f*charge);
                float r=radius*(.86f+p*1.25f);
                Pose(f.rings[i],origin+axis*z,orientation,Vector3.one*r,f.color,strength*(.25f+.55f*Mathf.Sin(Mathf.PI*p)));
            }
            for (int i=0;i<f.beads.Length;i++)
            {
                float p=Mathf.Repeat(i*.618034f + time*(fired?1.65f:.85f),1f);
                if(inward)p=1f-p;
                float angle=i*2.399963f + time*(inward?4f:-4f);
                float r=radius*(.72f+1.6f*p);
                Vector3 pos=origin+axis*(length*p*(fired?1f:.23f+.62f*charge)) +(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*r;
                float sz=unit*(.028f+.04f*(1f-p));
                Pose(f.beads[i],pos,orientation*Quaternion.AngleAxis(angle*Mathf.Rad2Deg,Vector3.forward),new Vector3(sz,sz,sz*2.8f),f.color,strength*.8f);
            }
            for (int i=0;i<f.arrows.Length;i++)
            {
                float p=Mathf.Repeat((i/6f)+time*(fired?1.4f:.62f),1f); if(inward)p=1f-p;
                float angle=i*2.0944f+time*.9f;
                Vector3 radial=right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                Vector3 direction=inward?-axis:axis;
                Vector3 pos=origin+axis*length*p*(fired?1f:.32f+.4f*charge) + radial*radius*(.7f+p);
                float sz=unit*.22f;
                Pose(f.arrows[i],pos,Quaternion.LookRotation(direction,radial),new Vector3(sz,sz,sz*1.2f),f.color,strength*.8f);
            }
            for(int i=0;i<f.spirals.Length;i++)
            {
                var rot=orientation*Quaternion.AngleAxis(i*180f+time*(inward?-150f:150f),Vector3.forward);
                Pose(f.spirals[i],origin,rot,new Vector3(radius,radius,length*(fired?1f:.25f+.6f*charge)),f.color,strength*.25f);
            }
        }
        void Pose(Part part,Vector3 pos,Quaternion rot,Vector3 scale,Color color,float alpha)
        {
            part.t.SetPositionAndRotation(pos,rot);
            Vector3 parentScale=part.t.parent.lossyScale;
            part.t.localScale=new Vector3(scale.x/Mathf.Max(.0001f,Mathf.Abs(parentScale.x)),scale.y/Mathf.Max(.0001f,Mathf.Abs(parentScale.y)),scale.z/Mathf.Max(.0001f,Mathf.Abs(parentScale.z)));
            Color tint=color*intensity; tint.a=Mathf.Clamp01(alpha);
            block.SetColor(Tint,tint); part.renderer.SetPropertyBlock(block);
        }
        // Torus and tapered helix are true tubes with round cross-section, no billboard.
        static Mesh Tube(bool helix)
        {
            const int segments=64,sides=7;
            var vertices=new Vector3[(segments+1)*sides];
            var indices=new int[segments*sides*6]; int k=0;
            for(int i=0;i<=segments;i++)
            {
                float u=i/(float)segments;
                float a=u*Mathf.PI*2f*(helix?1.6f:1f);
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0f);
                Vector3 center=radial*(helix?.8f+.9f*u:1f)+Vector3.forward*(helix?u:0f);
                float width=helix?.025f:.036f;
                for(int s=0;s<sides;s++)
                {
                    float angle=s*Mathf.PI*2f/sides;
                    vertices[i*sides+s]=center+width*(radial*Mathf.Cos(angle)+Vector3.forward*Mathf.Sin(angle));
                    if(i==segments)continue;
                    int c=i*sides+s,n=i*sides+(s+1)%sides;
                    indices[k++]=c;indices[k++]=c+sides;indices[k++]=n;
                    indices[k++]=n;indices[k++]=c+sides;indices[k++]=n+sides;
                }
            }
            var m=new Mesh { name=helix?"Pole Flux Helix":"Pole Flux Torus" };
            m.vertices=vertices;m.triangles=indices;m.RecalculateBounds(); return m;
        }
        static void SetWhite(Mesh mesh)
        { var colors=new Color[mesh.vertexCount];for(int i=0;i<colors.Length;i++) colors[i]=Color.white;mesh.colors=colors; }
        static Mesh Shell()
        {
            const int around=32,along=12;
            var vertices=new Vector3[(along+1)*around];
            var colors=new Color[vertices.Length];
            var tris=new int[along*around*6];int k=0;
            for(int i=0;i<=along;i++)
            {
                float u=i/(float)along;float radius=.83f+1.15f*u;
                float fade=Mathf.Sin(Mathf.PI*u);
                for(int n=0;n<around;n++)
                {
                    float a=n*Mathf.PI*2f/around;int c=i*around+n;
                    vertices[c]=new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,u);
                    colors[c]=new Color(1,1,1,fade*(.65f+.35f*Mathf.Cos(a*6f+u*5f)));
                    if(i==along)continue;int next=i*around+(n+1)%around;
                    tris[k++]=c;tris[k++]=c+around;tris[k++]=next;
                    tris[k++]=next;tris[k++]=c+around;tris[k++]=next+around;
                }
            }
            var mesh=new Mesh{name="Pole Translucent Flux Envelope"};mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=tris;mesh.RecalculateBounds();return mesh;
        }
        static Mesh Diamond()
        {
            var m=new Mesh {name="Pole Ion Crystal"};
            m.vertices=new [] { Vector3.forward,Vector3.back,Vector3.up,Vector3.right,Vector3.down,Vector3.left };
            m.triangles=new [] {0,2,3,0,3,4,0,4,5,0,5,2,1,3,2,1,4,3,1,5,4,1,2,5};
            m.RecalculateBounds();return m;
        }
        static Mesh Arrow()
        {
            var v=new [] {new Vector3(0,0,1),new Vector3(-.5f,-.2f,0),new Vector3(-.5f,.2f,0),new Vector3(.5f,.2f,0),new Vector3(.5f,-.2f,0),new Vector3(0,0,-.55f)};
            var m=new Mesh {name="Pole Direction Crystal"};m.vertices=v;
            m.triangles=new [] {0,1,2,0,2,3,0,3,4,0,4,1,5,2,1,5,3,2,5,4,3,5,1,4};m.RecalculateBounds();return m;
        }
        void OnDisable() => StopFx();
        void OnDestroy() => Release();
        void Release()
        {
            StopFx();
            if (blue != null && blue.root != null) DestroySafe(blue.root.gameObject);
            if (red != null && red.root != null) DestroySafe(red.root.gameObject);
            blue=red=null;
            DestroySafe(material);DestroySafe(ringMesh);DestroySafe(spiralMesh);DestroySafe(beadMesh);DestroySafe(arrowMesh);DestroySafe(shellMesh);
            material=null;ringMesh=spiralMesh=beadMesh=arrowMesh=shellMesh=null;model=null;
        }
        static void DestroySafe(Object obj)
        {
            if(obj==null)return;
            if(Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
    }
}

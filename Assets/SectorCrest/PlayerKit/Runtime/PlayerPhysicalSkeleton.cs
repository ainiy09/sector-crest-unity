using System;
using System.Collections.Generic;
using UnityEngine;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit
{
    // All shapes are derived from the exact authored GLB's bone-local geometry.
    // Animated avatars have NO enabled gameplay colliders here. Physics starts only after death.
    public sealed class PlayerPhysicalSkeleton : MonoBehaviour
    {
        [Serializable] public sealed class Shape {public string name,bone,kind,parentBone;public float mass;public float[] vertices;public int[] triangles;}
        [Serializable] public sealed class Profile {public Shape[] shapes;}
        sealed class Part
        {
            public Shape shape;public Transform bone,proxy;public MeshCollider collider;public Mesh mesh,wireMesh;public Renderer wire;public Rigidbody body;
        }
        readonly List<Part> parts=new List<Part>();
        readonly Dictionary<Transform,Rigidbody> bodies=new Dictionary<Transform,Rigidbody>();
        readonly HashSet<Collider> ignored=new HashSet<Collider>();
        readonly Dictionary<Transform,float> weights=new Dictionary<Transform,float>();
        Material wireMaterial;
        bool ragdoll,wireVisible;
        float nextIgnore;
        public bool Active=>ragdoll;
        public int Count=>parts.Count;
        public int Bodies=>bodies.Count;
        static string Normal(string n)=>n.Replace("mixamorig","").Replace(":","").Replace("_","");
        public static Transform Find(Transform root,string n)
        {
            string key=Normal(n);foreach(var t in root.GetComponentsInChildren<Transform>(true))if(Normal(t.name)==key)return t;return null;
        }
        static readonly string[] required={"Hips","Spine1","Spine2","Head","LeftArm","LeftForeArm","LeftHand","RightArm","RightForeArm","RightHand","LeftUpLeg","LeftLeg","LeftFoot","RightUpLeg","RightLeg","RightFoot"};
        public void Build(TextAsset data)
        {
            if(parts.Count>0)throw new InvalidOperationException("Player physical skeleton already built.");
            var profile=data?JsonUtility.FromJson<Profile>(data.text):null;
            if(profile?.shapes==null || profile.shapes.Length<15)throw new InvalidOperationException("Player collision profile missing.");
            foreach(var key in required)if(!Find(transform,key))throw new InvalidOperationException("Missing player bone "+key);
            // Validate all entries before adding anything.
            var seen=new HashSet<Transform>();foreach(var s in profile.shapes)
            {
                var t=Find(transform,s.bone);if(!t || !seen.Add(t))throw new InvalidOperationException("Missing or repeated player hull bone: "+s.bone);
                if(s.vertices==null || s.vertices.Length<12 || s.vertices.Length%3!=0 || s.triangles==null || s.triangles.Length<12 || s.triangles.Length%3!=0 || s.triangles.Length/3>255)throw new InvalidOperationException("Invalid convex shape: "+s.name);
                foreach(int i in s.triangles)if(i<0||i>=s.vertices.Length/3)throw new InvalidOperationException("Invalid index: "+s.name);
            }
            foreach(var key in required)if(!seen.Contains(Find(transform,key)))throw new InvalidOperationException("Missing collider for "+key);
            foreach(var s in profile.shapes)
            {
                var bone=Find(transform,s.bone);
                var go=new GameObject("PlayerShape_"+s.name);go.layer=2;go.transform.SetParent(bone,false);
                var v=new Vector3[s.vertices.Length/3];for(int i=0;i<v.Length;i++)v[i]=new Vector3(-s.vertices[i*3],s.vertices[i*3+1],s.vertices[i*3+2]);
                int[] tri=(int[])s.triangles.Clone();for(int i=0;i<tri.Length;i+=3){int j=tri[i+1];tri[i+1]=tri[i+2];tri[i+2]=j;}
                var mesh=new Mesh{name="PlayerPhysical_"+s.name};mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateBounds();mesh.RecalculateNormals();
                var col=go.AddComponent<MeshCollider>();col.sharedMesh=mesh;col.convex=true;col.enabled=false;col.isTrigger=false;
                parts.Add(new Part{shape=s,bone=bone,proxy=go.transform,collider=col,mesh=mesh});
            }
        }
        static float MassWeight(string n)
        {
            if(n=="Hips")return 20;if(n=="Spine1")return 12;if(n=="Spine2")return 22;if(n=="Head")return 7;if(n=="Neck")return 2;
            if(n.EndsWith("ForeArm"))return 3;if(n.EndsWith("Arm"))return 4;if(n.EndsWith("Hand"))return 1.5f;
            if(n.EndsWith("UpLeg"))return 8;if(n.EndsWith("Leg"))return 4;return 1.5f;
        }
        public void Begin(Vector3 velocity)
        {
            if(ragdoll)return;
            if(parts.Count==0)throw new InvalidOperationException("Build player physics first.");
            ragdoll=true;
            var inModel=new HashSet<Transform>();foreach(var p in parts)inModel.Add(p.bone);
            // Create bodies first. A skin bone and its shape retain local/world pose.
            float total=0;foreach(var p in parts)
            {
                string key=Normal(p.shape.bone);float m=MassWeight(key);total+=m;weights[p.bone]=m;
                var rb=p.bone.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=true;
                rb.mass=m;rb.linearDamping=.28f;rb.angularDamping=1.6f;rb.maxAngularVelocity=6f;rb.maxDepenetrationVelocity=1.6f;
                rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;rb.solverIterations=12;rb.solverVelocityIterations=4;
                p.bone.gameObject.layer=2;bodies[p.bone]=rb;p.body=rb;
            }
            foreach(var p in parts)
            {
                p.body.mass=75f*weights[p.bone]/Mathf.Max(total,.001f);
                var parent=p.bone.parent;while(parent&&!bodies.ContainsKey(parent))parent=parent.parent;
                if(!parent)continue;
                var joint=p.bone.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=bodies[parent];joint.autoConfigureConnectedAnchor=false;
                joint.anchor=Vector3.zero;joint.connectedAnchor=parent.InverseTransformPoint(p.bone.position);
                string key=Normal(p.shape.bone);bool hinge=key.EndsWith("ForeArm")||(key.EndsWith("Leg")&&!key.EndsWith("UpLeg"));
                Transform distal=null;foreach(var other in parts)if(other.bone.parent==p.bone){distal=other.bone;break;}
                Vector3 v1=p.bone.position-parent.position, v2=distal?distal.position-p.bone.position:transform.up;
                Vector3 flex=Vector3.Cross(v1,v2).normalized;
                if(flex.sqrMagnitude<.1f)flex=transform.right;
                if(!hinge)flex=v2.normalized;
                if(flex.sqrMagnitude<.1f)flex=transform.right;
                Vector3 axis=p.bone.InverseTransformDirection(flex).normalized;
                Vector3 swing=Vector3.ProjectOnPlane(p.bone.InverseTransformDirection(transform.up),axis).normalized;
                if(swing.sqrMagnitude<.1f)swing=Vector3.ProjectOnPlane(Vector3.forward,axis).normalized;
                joint.axis=axis;joint.swingAxis=swing;
                joint.enableCollision=false;joint.enablePreprocessing=false;joint.enableProjection=true;
                joint.projectionDistance=.035f;joint.projectionAngle=12;
                float lo=hinge?-80:key=="Head"?-40:-28, hi=hinge?48:key=="Head"?40:28;
                joint.lowTwistLimit=new SoftJointLimit{limit=lo};joint.highTwistLimit=new SoftJointLimit{limit=hi};
                float sweep=hinge?8:key.EndsWith("Hand")||key.EndsWith("Foot")?23:key=="Spine1"||key=="Spine2"?18:48;
                joint.swing1Limit=new SoftJointLimit{limit=sweep};joint.swing2Limit=new SoftJointLimit{limit=hinge?8:sweep*.76f};
            }
            foreach(var p in parts)p.collider.enabled=true;
            for(int i=0;i<parts.Count;i++)for(int j=i+1;j<parts.Count;j++)Physics.IgnoreCollision(parts[i].collider,parts[j].collider);
            IgnoreLive();CrestCorpsePhysics.IgnoreNewActor(gameObject);Physics.SyncTransforms();
            foreach(var p in parts){p.body.isKinematic=false;p.body.linearVelocity=Vector3.ClampMagnitude(velocity,5f)*.65f;}
        }
        void IgnoreLive()
        {
            foreach(var player in CrestPlayer.All)if(player)IgnoreActor(player.gameObject);
            foreach(var enemy in CrestEnemy.All)if(enemy)IgnoreActor(enemy.gameObject);
        }
        void IgnoreActor(GameObject actor)
        {
            foreach(var c in actor.GetComponentsInChildren<Collider>(true))if(c&&c.enabled&&!ignored.Contains(c)&&!c.transform.IsChildOf(transform))
            {
                foreach(var p in parts)if(p.collider.enabled)Physics.IgnoreCollision(p.collider,c);ignored.Add(c);
            }
        }
        void FixedUpdate(){if(ragdoll&&Time.time>=nextIgnore){nextIgnore=Time.time+.2f;ignored.RemoveWhere(c=>!c);IgnoreLive();}}
        static Color ZoneColor(Shape shape)
        {
            string n=Normal(shape.bone);
            if(n=="Head"||n=="Neck")return new Color(1,.32f,.22f);
            if(n.EndsWith("Arm")||n.EndsWith("Hand"))return new Color(1,.68f,.18f);
            if(n.EndsWith("Leg")||n.EndsWith("Foot"))return new Color(.26f,1,.5f);
            return new Color(.15f,.78f,1);
        }
        public void ShowHitboxes(bool show)
        {
            if(wireVisible==show)return;wireVisible=show;
            foreach(var p in parts)
            {
                if(!p.wire&&show)
                {
                    if(!wireMaterial)
                    {
                        var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color");
                        if(!shader)return;
                        wireMaterial=new Material(shader){name="Player Hull Wire"};
                    }
                    var vertices=p.mesh.vertices;var t=p.mesh.triangles;var edges=new HashSet<(int,int)>();
                    for(int i=0;i<t.Length;i+=3)for(int e=0;e<3;e++){int a=t[i+e],b=t[i+(e+1)%3];edges.Add(a<b?(a,b):(b,a));}
                    var indices=new List<int>();foreach(var edge in edges){indices.Add(edge.Item1);indices.Add(edge.Item2);}
                    p.wireMesh=new Mesh{name="PlayerWire_"+p.shape.name};p.wireMesh.vertices=vertices;p.wireMesh.SetIndices(indices,MeshTopology.Lines,0);p.wireMesh.RecalculateBounds();
                    var f=p.proxy.gameObject.AddComponent<MeshFilter>();f.sharedMesh=p.wireMesh;var r=p.proxy.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=wireMaterial;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;var block=new MaterialPropertyBlock();
                    block.SetColor("_BaseColor",ZoneColor(p.shape));block.SetColor("_Color",ZoneColor(p.shape));r.SetPropertyBlock(block);p.wire=r;
                }
                if(p.wire)p.wire.enabled=show;
            }
        }
        void OnDestroy(){foreach(var p in parts){if(p.mesh)Destroy(p.mesh);if(p.wireMesh)Destroy(p.wireMesh);}if(wireMaterial)Destroy(wireMaterial);}
    }
}

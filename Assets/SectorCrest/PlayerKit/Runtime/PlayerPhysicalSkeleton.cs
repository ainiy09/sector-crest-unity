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
        [Serializable] public sealed class Shape {public string name,bone,kind,parentBone;public float mass,massShare,twistLimit,swing1Limit,swing2Limit;public float[] vertices;public int[] triangles;}
        [Serializable] public sealed class Profile {public Shape[] shapes;}
        sealed class Part
        {
            public Shape shape;public Transform bone,proxy,physical;public MeshCollider collider,physicalCollider;public Mesh mesh,wireMesh,physicalMesh;public Renderer wire;public Rigidbody body;
            public Part parent;
            public Vector3 lastLocalPosition,relativeVelocity,relativeAngular;
            public Quaternion lastLocalRotation;
            public int depth;
            public bool poseReady;
        }
        readonly List<Part> parts=new List<Part>();
        readonly Dictionary<Transform,Rigidbody> bodies=new Dictionary<Transform,Rigidbody>();
        readonly HashSet<Collider> ignored=new HashSet<Collider>();
        readonly Dictionary<Transform,float> weights=new Dictionary<Transform,float>();
        Material wireMaterial;
        GameObject physicsRoot;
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
                int depth=0;for(var t=bone;t&&t!=transform;t=t.parent)depth++;
                parts.Add(new Part{shape=s,bone=bone,proxy=go.transform,collider=col,mesh=mesh,depth=depth});
            }
            // Synchronize original rig in parent-before-child order from independent world-space bodies.
            parts.Sort((a,b)=>a.depth.CompareTo(b.depth));
            var map=new Dictionary<Transform,Part>();foreach(var p in parts)map[p.bone]=p;
            foreach(var p in parts){var t=p.bone.parent;while(t&&!map.ContainsKey(t))t=t.parent;if(t)p.parent=map[t];}
        }
        static float MassWeight(string n)
        {
            if(n=="Hips")return 20;if(n=="Spine1")return 12;if(n=="Spine2")return 22;if(n=="Head")return 7;if(n=="Neck")return 2;
            if(n.EndsWith("ForeArm"))return 3;if(n.EndsWith("Arm"))return 4;if(n.EndsWith("Hand"))return 1.5f;
            if(n.EndsWith("UpLeg"))return 8;if(n.EndsWith("Leg"))return 4;return 1.5f;
        }
        // Save sampled bone motion relative to the avatar, not the actor's translation.
        // On death the physics bodies inherit the currently visible pose plus bounded residual motion.
        public void CapturePose(float dt)
        {
            if(ragdoll||dt<=.0001f)return;
            Quaternion inv=Quaternion.Inverse(transform.rotation);
            foreach(var p in parts)
            {
                Vector3 pos=transform.InverseTransformPoint(p.bone.position);
                Quaternion rot=inv*p.bone.rotation;
                if(p.poseReady)
                {
                    p.relativeVelocity=Vector3.ClampMagnitude(transform.TransformVector((pos-p.lastLocalPosition)/dt),2.5f);
                    Quaternion delta=rot*Quaternion.Inverse(p.lastLocalRotation);
                    if(delta.w<0)delta=new Quaternion(-delta.x,-delta.y,-delta.z,-delta.w);
                    delta.ToAngleAxis(out float angle,out Vector3 axis);
                    p.relativeAngular=axis.sqrMagnitude>.0001f&&float.IsFinite(angle)
                        ?Vector3.ClampMagnitude(transform.TransformDirection(axis.normalized)*(angle*Mathf.Deg2Rad/dt),5f):Vector3.zero;
                }
                p.lastLocalPosition=pos;p.lastLocalRotation=rot;p.poseReady=true;
            }
        }
        public bool Begin(Vector3 velocity,bool backwards=false)
        {
            if(ragdoll)return true;
            if(parts.Count<16)return false;
            try
            {
                // A flat, unit-scale hierarchy is critical. Nested dynamic rigidbodies must not
                // inherit their parent's simulation transform through the skin hierarchy.
                physicsRoot=new GameObject("Player corpse physics");physicsRoot.layer=2;
                physicsRoot.transform.SetPositionAndRotation(transform.position,Quaternion.identity);
                float total=0;
                foreach(var p in parts)
                {
                    string key=Normal(p.shape.bone);
                    float m=p.shape.massShare>0?75f*p.shape.massShare:MassWeight(key);total+=m;weights[p.bone]=m;
                    var go=new GameObject("Ragdoll_"+key);go.layer=2;
                    go.transform.SetParent(physicsRoot.transform,false);
                    go.transform.SetPositionAndRotation(p.bone.position,p.bone.rotation);
                    p.physical=go.transform;
                    // Bake the precise bone-local hull into the physical frame, including imported
                    // model scale/reflection. The collider is never on a scaled Rigidbody.
                    var local=p.mesh.vertices;var v=new Vector3[local.Length];
                    Quaternion inv=Quaternion.Inverse(p.bone.rotation);
                    for(int i=0;i<v.Length;i++)v[i]=inv*(p.bone.TransformPoint(local[i])-p.bone.position);
                    var tri=(int[])p.mesh.triangles.Clone();
                    if(p.bone.localToWorldMatrix.determinant<0)
                        for(int i=0;i<tri.Length;i+=3){int j=tri[i+1];tri[i+1]=tri[i+2];tri[i+2]=j;}
                    p.physicalMesh=new Mesh{name="CorpseHull_"+key};p.physicalMesh.vertices=v;p.physicalMesh.triangles=tri;
                    p.physicalMesh.RecalculateBounds();p.physicalMesh.RecalculateNormals();
                    var rb=go.AddComponent<Rigidbody>();p.body=rb;bodies[p.bone]=rb;
                    rb.isKinematic=true;rb.useGravity=true;rb.mass=m;
                    rb.linearDamping=.26f;rb.angularDamping=1.5f;rb.maxAngularVelocity=7f;rb.maxDepenetrationVelocity=2f;
                    rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                    rb.solverIterations=12;rb.solverVelocityIterations=6;
                    var col=go.AddComponent<MeshCollider>();p.physicalCollider=col;col.sharedMesh=p.physicalMesh;col.convex=true;col.contactOffset=.015f;col.enabled=false;
                    p.collider.enabled=false;
                }
                foreach(var p in parts)
                {
                    p.body.mass=75f*weights[p.bone]/Mathf.Max(total,.001f);
                    if(p.parent==null)continue;
                    var joint=p.physical.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody=p.parent.body;joint.autoConfigureConnectedAnchor=false;
                    joint.anchor=Vector3.zero;joint.connectedAnchor=p.parent.physical.InverseTransformPoint(p.physical.position);
                    string key=Normal(p.shape.bone);
                    bool hinge=key.EndsWith("ForeArm")||(key.EndsWith("Leg")&&!key.EndsWith("UpLeg"));
                    Part distal=parts.Find(q=>q.parent==p);
                    Vector3 incoming=p.physical.position-p.parent.physical.position;
                    Vector3 outgoing=distal!=null?distal.physical.position-p.physical.position:transform.up;
                    Vector3 flex=Vector3.Cross(incoming,outgoing).normalized;
                    if(!hinge)flex=outgoing.normalized;
                    if(flex.sqrMagnitude<.1f)flex=transform.right;
                    Vector3 axis=p.physical.InverseTransformDirection(flex).normalized;
                    Vector3 swing=Vector3.ProjectOnPlane(p.physical.InverseTransformDirection(transform.up),axis).normalized;
                    if(swing.sqrMagnitude<.1f)swing=Vector3.ProjectOnPlane(Vector3.forward,axis).normalized;
                    if(swing.sqrMagnitude<.1f)swing=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
                    joint.axis=axis;joint.swingAxis=swing;
                    joint.enableCollision=false;joint.enablePreprocessing=false;joint.enableProjection=true;
                    joint.projectionDistance=.035f;joint.projectionAngle=10;
                    float bent=Vector3.Angle(incoming,outgoing);
                    float twist=p.shape.twistLimit>0?Mathf.Clamp(p.shape.twistLimit,5,75):(key=="Head"?40:28);
                    float lo=hinge?-Mathf.Clamp(bent+6,6,130):-twist;
                    float hi=hinge?Mathf.Clamp((key.EndsWith("ForeArm")?145:125)-bent,6,125):twist;
                    joint.lowTwistLimit=new SoftJointLimit{limit=lo};joint.highTwistLimit=new SoftJointLimit{limit=hi};
                    float sweep1=hinge?7:p.shape.swing1Limit>0?Mathf.Clamp(p.shape.swing1Limit,5,75):30;
                    float sweep2=hinge?7:p.shape.swing2Limit>0?Mathf.Clamp(p.shape.swing2Limit,5,75):25;
                    joint.swing1Limit=new SoftJointLimit{limit=sweep1};joint.swing2Limit=new SoftJointLimit{limit=sweep2};
                }
                foreach(var p in parts)p.physicalCollider.enabled=true;
                Physics.SyncTransforms();
                // Adjacent and initially penetrating hulls must not explode apart. Other
                // nonadjacent limbs can make passive contacts with one another.
                for(int i=0;i<parts.Count;i++)for(int j=i+1;j<parts.Count;j++)
                {
                    Part a=parts[i],b=parts[j];
                    bool adjacent=a.parent==b||b.parent==a;
                    bool overlapping=Physics.ComputePenetration(a.physicalCollider,a.physical.position,a.physical.rotation,
                        b.physicalCollider,b.physical.position,b.physical.rotation,out _,out _);
                    if(adjacent||overlapping)Physics.IgnoreCollision(a.physicalCollider,b.physicalCollider);
                }
                IgnoreLive();CrestCorpsePhysics.IgnoreNewActor(physicsRoot);
                // Mild imbalance makes a stationary body collapse naturally. Preserve existing
                // movement and limb phase; no scripted fall pose or animation duration.
                Vector3 inherited=Vector3.ClampMagnitude(velocity,7f)*.78f;
                Vector3 bias=(backwards?-transform.forward:transform.forward)*.32f;
                foreach(var p in parts)
                {
                    p.body.isKinematic=false;
                    p.body.linearVelocity=inherited+bias+p.relativeVelocity*.32f;
                    p.body.angularVelocity=p.relativeAngular*.32f;
                    string key=Normal(p.shape.bone);
                    if(key=="Hips"||key=="Spine2")
                        p.body.angularVelocity+=transform.right*(backwards?-.55f:.55f);
                }
                ragdoll=true;
                foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))r.updateWhenOffscreen=true;
                return true;
            }
            catch(Exception e)
            {
                Debug.LogError("Player ragdoll setup: "+e.Message,this);ReleaseBodies();return false;
            }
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
                foreach(var p in parts)if(p.physicalCollider&&p.physicalCollider.enabled)Physics.IgnoreCollision(p.physicalCollider,c);ignored.Add(c);
            }
        }
        void FixedUpdate(){if(ragdoll&&Time.time>=nextIgnore){nextIgnore=Time.time+.2f;ignored.RemoveWhere(c=>!c);IgnoreLive();}}
        void LateUpdate()
        {
            if(!ragdoll)return;
            // Each body transform is the interpolated world pose from PhysX. The original skeleton
            // remains a regular transform hierarchy. Apply parent-first once after simulation.
            foreach(var p in parts)if(p.physical&&p.bone)p.bone.SetPositionAndRotation(p.physical.position,p.physical.rotation);
        }
        void ReleaseBodies()
        {
            ragdoll=false;
            foreach(var p in parts)
            {
                if(p.physicalCollider)p.physicalCollider.enabled=false;
                if(p.body)p.body.isKinematic=true;
                if(p.physicalMesh)Destroy(p.physicalMesh);
                p.physicalMesh=null;p.physicalCollider=null;p.body=null;p.physical=null;
            }
            if(physicsRoot)Destroy(physicsRoot);physicsRoot=null;bodies.Clear();weights.Clear();ignored.Clear();
        }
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
        void OnDestroy(){ReleaseBodies();foreach(var p in parts){if(p.mesh)Destroy(p.mesh);if(p.wireMesh)Destroy(p.wireMesh);}if(wireMaterial)Destroy(wireMaterial);}
    }
}

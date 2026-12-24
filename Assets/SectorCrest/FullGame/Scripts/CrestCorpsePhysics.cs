using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Client-side presentation only: no NetworkObjects, gameplay damage, or living AI physics.
    public class CrestCorpsePhysics : MonoBehaviour
    {
        static readonly List<CrestCorpsePhysics> active=new List<CrestCorpsePhysics>();
        readonly Dictionary<Transform,Rigidbody> bodies=new Dictionary<Transform,Rigidbody>();
        readonly Dictionary<Transform,float> weights=new Dictionary<Transform,float>();
        readonly List<Collider> shapes=new List<Collider>();readonly List<Mesh> ownedMeshes=new List<Mesh>();
        Transform model;string actorId;float height,totalMass;J settings;
        Vector3 contact;float power;int missing;
        public static void ClearAll(){foreach(var body in active)if(body)Destroy(body.gameObject);active.Clear();}
        public string Report()
        {
            float sum=0,y=0;
            foreach(var rb in bodies.Values)if(rb){sum+=rb.mass;y+=rb.mass*rb.worldCenterOfMass.y;}
            return $"Физика • {bodies.Count} тел • центр масс {y/Mathf.Max(sum,.001f):F2} м";
        }
        public string profile;public bool shredded;
        public void Begin(Transform source,string id,float actorHeight,Vector3 direction,bool explosive,bool head,Vector3 momentum,Vector3 hitPoint,float damage,int mask,Dictionary<Transform,Vector3> jointMotion,Vector3 accumulated=default)
        {
            bank=accumulated;contact=hitPoint;power=Mathf.Clamp(Mathf.Sqrt(damage/39f),.55f,2.1f);missing=mask;model=source;actorId=id;height=actorHeight;settings=CrestData.Load("config/physics.json");
            totalMass=id=="runner"?settings["runnerMass"].F(28):id=="brute"?settings["bruteMass"].F(180):settings["mass"].F(55);
            totalMass=Mathf.Clamp(CrestPace.Weight(profile??id),10,500);
            if(id=="bomber"||shredded)BuildFragments();else BuildRagdoll();
            float weightSum=0;foreach(float weight in weights.Values)weightSum+=weight;
            foreach(var pair in bodies)pair.Value.mass=totalMass*weights[pair.Key]/Mathf.Max(.001f,weightSum);
            for(int i=0;i<shapes.Count;i++)for(int j=i+1;j<shapes.Count;j++)Physics.IgnoreCollision(shapes[i],shapes[j]);
            // Avoid pushing live agents or the character controller from decorative physics.
            foreach(var actor in CrestEnemy.All)if(actor)IgnoreActor(actor.gameObject);
            foreach(var player in CrestPlayer.All)if(player)IgnoreActor(player.gameObject);
            Physics.SyncTransforms();
            foreach(var pair in bodies)
            {
                jointMotion.TryGetValue(pair.Key,out var residual);
                pair.Value.linearVelocity=momentum*(actorId=="brute"?.18f:direction.sqrMagnitude>.01f?.32f:.86f)+Vector3.ClampMagnitude(residual,2.4f)*.45f;
            }
            ApplyImpulse(direction,explosive,head);
            active.RemoveAll(item=>!item);active.Add(this);
            int cap=Mathf.Clamp(settings["maxCorpses"].I(12),1,30);
            while(active.Count>cap){var oldest=active[0];active.RemoveAt(0);if(oldest)Destroy(oldest.gameObject);}
            Destroy(gameObject,Mathf.Clamp(settings["lifetime"].F(8),1,30));
        }
        public static void IgnoreNewActor(GameObject actor)
        {if(active.Count==0)return;
            var colliders=actor.GetComponentsInChildren<Collider>(true);
            foreach(var corpse in active)if(corpse)corpse.IgnoreShapes(colliders);}
        void IgnoreActor(GameObject actor)=>IgnoreShapes(actor.GetComponentsInChildren<Collider>(true));
        void IgnoreShapes(Collider[] colliders)
        {foreach(var other in colliders)if(other && other.enabled)foreach(var shape in shapes)if(shape)Physics.IgnoreCollision(shape,other);}
        Transform Find(string name)
        {
            foreach(var item in model.GetComponentsInChildren<Transform>(true))
                if(item.name.Replace("mixamorig","").Replace(":","")==name)return item;
            return null;
        }
        static float ScaleOf(Transform bone)
        {var s=bone.lossyScale;return Mathf.Max(.0001f,Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z));}
        Rigidbody Body(Transform bone,float weight)
        {
            if(bodies.TryGetValue(bone,out var existing))return existing;
            var body=bone.gameObject.AddComponent<Rigidbody>();body.useGravity=true;body.isKinematic=false;
            body.linearDamping=Mathf.Max(0,settings["linearDamping"].F(.15f));body.angularDamping=Mathf.Max(0,settings["angularDamping"].F(1.4f));
            body.interpolation=RigidbodyInterpolation.Interpolate;
            body.maxAngularVelocity=Mathf.Clamp(settings["maxAngularVelocity"].F(12),1,actorId=="brute"?4f:actorId=="bomber"?20f:7f);body.maxDepenetrationVelocity=2;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.solverIterations=8;body.solverVelocityIterations=2;
            bodies.Add(bone,body);weights.Add(bone,weight);return body;
        }
        void Segment(Transform bone,Transform end,float radius,float weight)
        {
            if(!bone || bodies.ContainsKey(bone))return;Body(bone,weight);
            Vector3 a=bone.position,b=end?end.position:a+transform.up*height*.10f;
            Vector3 delta=b-a;if(delta.sqrMagnitude<.0004f)delta=transform.up*height*.08f;
            var shape=new GameObject("CorpseShape");shape.layer=2;shape.transform.SetParent(bone,false);
            shape.transform.position=a+delta*.5f;shape.transform.rotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
            float factor=ScaleOf(shape.transform);var capsule=shape.AddComponent<CapsuleCollider>();capsule.direction=1;
            capsule.radius=radius/factor;capsule.height=Mathf.Max(delta.magnitude+radius*.8f,radius*2)/factor;shapes.Add(capsule);
        }
        // The Hooker is SmartRig (Bone_000…067), with two legs, three independent arms
        // and a heavy launcher. It must not enter the generic creature fallback (one body).
        bool HookerRagdoll()
        {
            if(actorId!="hook")return false;
            var pelvis=Find("Bone_000");var waist=Find("Bone_002");
            var chest=Find("Bone_001");var upper=Find("Bone_009");
            if(!pelvis || !waist || !chest || !upper)return false;
            Segment(pelvis,waist,height*.085f,20);
            Segment(chest,upper,height*.082f,13);
            Segment(upper,Find("Bone_016"),height*.105f,19);
            if((missing&2)==0)Segment(Find("Bone_016"),Find("Bone_014"),height*.056f,6);
            // The original mesh has a small welded seam between its two left hands.
            // A common shoulder Rigidbody preserves this seam during ragdoll, while both
            // arms follow their actual sampled pose. If severed, the surviving arm is free.
            if((missing&((1<<2)|(1<<17)))==0 && Find("Bone_012"))
            {
                var shoulder=Find("Bone_012");Body(shoulder,15);
                HookerPairedArm(shoulder,"Bone_020","Bone_019","Bone_026");
                HookerPairedArm(shoulder,"Bone_022","Bone_021","Bone_027");
            }
            else
            {
                HookerArm("Bone_020","Bone_019","Bone_026",2,4.5f);
                HookerArm("Bone_022","Bone_021","Bone_027",17,4.5f);
            }
            HookerArm("Bone_024","Bone_023","Bone_028",3,4.5f);
            HookerLeg("Bone_008","Bone_007","Bone_006",4);
            HookerLeg("Bone_005","Bone_004","Bone_003",5);
            // The launcher follows the torso, not an independently dangling physics body.
            // Attach its collider to the upper torso rigidbody; no extra animated joints.
            var mount=Find("Bone_025");var reel=Find("Bone_035");var outlet=Find("Bone_036");
            if(mount && reel)HookerCollider(upper,mount.position,reel.position,height*.082f);
            if(reel && outlet)HookerCollider(upper,reel.position,outlet.position,height*.058f);
            return true;
        }
        void HookerPairedArm(Transform body,string upper,string fore,string hand)
        {
            var a=Find(upper);var b=Find(fore);var c=Find(hand);
            if(a && b)HookerCollider(body,a.position,b.position,height*.036f);
            if(b && c)HookerCollider(body,b.position,c.position,height*.028f);
            if(c){Vector3 aim=b?(c.position-b.position).normalized:-transform.up;
                HookerCollider(body,c.position,c.position+aim*height*.072f,height*.025f);}
        }
        void HookerArm(string upper,string fore,string hand,int zone,float weight)
        {
            if((missing&(1<<zone))!=0)return;
            var a=Find(upper);var b=Find(fore);var c=Find(hand);
            Segment(a,b,height*.036f,weight);Segment(b,c,height*.028f,weight*.72f);
            // A hand collider is short (the numeric terminal finger's tail is not anatomical).
            if(c){Body(c,1.3f);Vector3 aim=b?(c.position-b.position).normalized:-transform.up;
                HookerCollider(c,c.position,c.position+aim*height*.072f,height*.025f);}
        }
        void HookerLeg(string upper,string shin,string foot,int zone)
        {
            if((missing&(1<<zone))!=0)return;
            var a=Find(upper);var b=Find(shin);var c=Find(foot);
            Segment(a,b,height*.048f,10);Segment(b,c,height*.041f,7);
            if(c)
            {
                Body(c,2); // Plant real soles. SmartRig terminal-foot tail points under the floor.
                Vector3 sole=c.position-transform.up*height*.033f;
                HookerCollider(c,sole-transform.forward*height*.025f,sole+transform.forward*height*.075f,height*.032f);
            }
        }
        void HookerCollider(Transform body,Vector3 start,Vector3 finish,float radius)
        {
            if(!body || !bodies.ContainsKey(body))return;
            var delta=finish-start;
            if(delta.sqrMagnitude<.00001f)delta=transform.up*radius;
            var go=new GameObject("HookerCorpseShape");go.layer=2;
            go.transform.SetParent(body,false);go.transform.position=(start+finish)*.5f;
            go.transform.rotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
            float scale=ScaleOf(go.transform);var cap=go.AddComponent<CapsuleCollider>();cap.direction=1;
            cap.radius=radius/scale;cap.height=Mathf.Max(delta.magnitude+radius*2,radius*2)/scale;
            shapes.Add(cap);
        }
        void BuildRagdoll()
        {
            var pelvis=Find("Hips");
            if(HookerRagdoll()){}
            else if(pelvis)
            {
                var chest=Find("Spine2")??Find("Spine1")??Find("Spine");
                Segment(pelvis,chest,height*.085f,22);Segment(chest,Find("Neck"),height*.09f,24);
                if((missing&2)==0)Segment(Find("Head"),Find("HeadTop_End"),height*.075f,8);
                foreach(string side in new[]{"Left","Right"})
                {
                    bool left=side=="Left";
                    if((missing&(left?4:8))==0)
                    {
                        Segment(Find(side+"Arm"),Find(side+"ForeArm"),height*.032f,5);
                        Segment(Find(side+"ForeArm"),Find(side+"Hand"),height*.027f,3);
                    }
                    if((missing&(left?16:32))==0)
                    {
                        Segment(Find(side+"UpLeg"),Find(side+"Leg"),height*.045f,10);
                        Segment(Find(side+"Leg"),Find(side+"Foot"),height*.033f,6);
                        Segment(Find(side+"Foot"),Find(side+"ToeBase"),height*.030f,2);
                    }
                }
            }
            else
            {
                var central=Find("Bone_000")??model;Body(central,40);
                var boxObject=new GameObject("CorpseBodyShape");boxObject.layer=2;boxObject.transform.SetParent(central,false);
                Bounds measured=new Bounds(model.parent.InverseTransformPoint(transform.position+Vector3.up*height*.52f),new Vector3(.43f,.58f,.39f)*height/ScaleOf(model.parent));
                var frame=model.parent;boxObject.transform.position=frame.TransformPoint(measured.center);boxObject.transform.rotation=transform.rotation;
                var worldSize=Vector3.Scale(measured.size,Abs(frame.lossyScale));
                if(actorId=="biohead")worldSize=new Vector3(height*.48f,height*.50f,height*.45f);
                var box=boxObject.AddComponent<BoxCollider>();box.size=worldSize/ScaleOf(boxObject.transform);shapes.Add(box);
                var data=CrestData.Enemy(System.Array.IndexOf(CrestData.MobIds,actorId));
                int legIndex=9;foreach(var chain in data["skeleton"]["legs"].Items)
                {if((missing&(1<<legIndex++))!=0)continue;var first=Find(chain[0].S());if(first)Segment(first,Find(chain[1].S()),height*.025f,5);}
                if(actorId=="biohead")
                {if((missing&64)==0)Segment(Find("Bone_004"),Find("Bone_003"),height*.025f,4);if((missing&128)==0)Segment(Find("Bone_002"),Find("Bone_001"),height*.025f,4);}
                foreach(string limbName in new[]{"sk-part-legLeft","sk-part-legRight","sk-part-armLeft","sk-part-armRight"})
                {int bit=limbName.EndsWith("armLeft")?2:limbName.EndsWith("armRight")?3:limbName.EndsWith("legLeft")?4:5;
                if((missing&(1<<bit))!=0)continue;
                var limb=Find(limbName);if(limb)Segment(limb,limb.Find(bit<4?"sk-elbow":"sk-knee"),height*.035f,5);}
            }
            // All bodies exist before looking up parents, so joints cannot attach to the wrong segment.
            foreach(var pair in bodies)
            {
                var ancestor=pair.Key.parent;while(ancestor && !bodies.ContainsKey(ancestor))ancestor=ancestor.parent;
                if(!ancestor)continue;
                var joint=pair.Key.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=bodies[ancestor];joint.autoConfigureConnectedAnchor=false;
                joint.anchor=Vector3.zero;joint.connectedAnchor=ancestor.InverseTransformPoint(pair.Key.position);
                bool knee=pair.Key.name.EndsWith("Leg") && !pair.Key.name.EndsWith("UpLeg");
                bool elbow=pair.Key.name.EndsWith("ForeArm");
                if(actorId=="hook")
                {
                    knee=pair.Key.name=="Bone_004" || pair.Key.name=="Bone_007";
                    elbow=pair.Key.name=="Bone_019" || pair.Key.name=="Bone_023" || pair.Key.name=="Bone_021";
                }
                bool hinge=knee || elbow;
                Vector3 hingeAxis=knee?transform.right:-transform.right;
                joint.axis=pair.Key.InverseTransformDirection(hingeAxis).normalized;
                joint.swingAxis=pair.Key.InverseTransformDirection(transform.up).normalized;joint.enablePreprocessing=false;joint.enableProjection=true;
                joint.projectionDistance=.04f;joint.projectionAngle=12;
                joint.lowTwistLimit=new SoftJointLimit{limit=hinge?-72:-22};joint.highTwistLimit=new SoftJointLimit{limit=hinge?(actorId=="hook"?65:36):24};
                joint.swing1Limit=new SoftJointLimit{limit=hinge?9:48};joint.swing2Limit=new SoftJointLimit{limit=hinge?7:33};
            }
        }
        static Vector3 Abs(Vector3 vector)=>new Vector3(Mathf.Abs(vector.x),Mathf.Abs(vector.y),Mathf.Abs(vector.z));
        int Region(Vector3 point)
        {
            if(point.y>height*.79f)return 1;
            if(point.y>height*.40f && Mathf.Abs(point.x)>height*.18f)return point.x<0?2:3;
            if(point.y<height*.44f)return point.x<0?4:5;
            return 0;
        }
        void BuildFragments()
        {
            // Cut the posed surface into spatial regions. No model or texture is generated on disk.
            int created=0;var fragmentCenters=new List<(Transform piece,Vector3 center)>();
            var priorCaps=new List<SkinnedMeshRenderer>();
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!renderer.sharedMesh)continue;
                if(renderer.gameObject.name=="Crest - wound surface"){priorCaps.Add(renderer);continue;}
                var baked=new Mesh();CrestPoseCoordinates.BakeLocal(renderer,baked);
                var vertices=baked.vertices;var uv=baked.uv;var normals=baked.normals;
                var toLocal=transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
                for(int index=0;index<vertices.Length;index++)vertices[index]=toLocal.MultiplyPoint3x4(vertices[index]);
                int[][] cutTriangles=new int[baked.subMeshCount][],cutRegions=new int[baked.subMeshCount][];
                for(int s=0;s<baked.subMeshCount;s++)
                {
                    var tr=cutTriangles[s]=baked.GetTriangles(s);var reg=cutRegions[s]=new int[tr.Length/3];
                    for(int i=0;i<tr.Length;i+=3)reg[i/3]=Region((vertices[tr[i]]+vertices[tr[i+1]]+vertices[tr[i+2]])/3);
                }
                var weld=CrestWoundGeometry.Weld(vertices);
                for(int region=0;region<6;region++)
                {
                    var remap=new Dictionary<int,int>();var points=new List<Vector3>();var texcoords=new List<Vector2>();var faceNormals=new List<Vector3>();
                    var submeshes=new List<int[]>();
                    for(int submesh=0;submesh<baked.subMeshCount;submesh++)
                    {
                        var triangles=cutTriangles[submesh];var selected=new List<int>();
                        for(int tri=0;tri<triangles.Length;tri+=3)
                        {
                            if(cutRegions[submesh][tri/3]!=region)continue;
                            for(int corner=0;corner<3;corner++)
                            {
                                int original=triangles[tri+corner];
                                if(!remap.TryGetValue(original,out var compact))
                                {compact=points.Count;remap.Add(original,compact);points.Add(vertices[original]);texcoords.Add(uv.Length>original?uv[original]:Vector2.zero);faceNormals.Add(normals.Length>original?toLocal.MultiplyVector(normals[original]).normalized:Vector3.up);}
                                selected.Add(compact);
                            }
                        }
                        submeshes.Add(selected.ToArray());
                    }
                    if(points.Count<3)continue;
                    var bounds=new Bounds(points[0],Vector3.zero);foreach(var point in points)bounds.Encapsulate(point);
                    for(int v=0;v<points.Count;v++)points[v]-=bounds.center;
                    var mesh=new Mesh{name="Bomber corpse fragment",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(points);mesh.SetNormals(faceNormals);mesh.SetUVs(0,texcoords);mesh.subMeshCount=submeshes.Count;
                    for(int submesh=0;submesh<submeshes.Count;submesh++)mesh.SetTriangles(submeshes[submesh],submesh);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();ownedMeshes.Add(mesh);
                    var piece=new GameObject("BomberFragment_"+region);piece.layer=2;piece.transform.SetParent(transform,false);piece.transform.localPosition=bounds.center;
                    piece.AddComponent<MeshFilter>().sharedMesh=mesh;piece.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                    fragmentCenters.Add((piece.transform,bounds.center));
                    var cap=CrestWoundGeometry.Build(vertices,cutTriangles,cutRegions,z=>z==region,weld);
                    if(cap!=null)
                    {
                        var wound=cap.Make(vertices,bounds.center);ownedMeshes.Add(wound);
                        var cover=new GameObject("Crest - closed explosion fragment");cover.layer=2;cover.transform.SetParent(piece.transform,false);
                        cover.AddComponent<MeshFilter>().sharedMesh=wound;
                        var r=cover.AddComponent<MeshRenderer>();r.sharedMaterial=CrestGoreFx.TissueMaterial;
                        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        CrestGoreFx.Fragment(transform.TransformPoint(cap.Center(vertices)),transform.TransformDirection(cap.Normal(vertices)),cap.Radius(vertices)*ScaleOf(transform));
                    }
                    var collider=piece.AddComponent<BoxCollider>();collider.size=new Vector3(Mathf.Max(.04f,bounds.size.x*.85f),Mathf.Max(.04f,bounds.size.y*.85f),Mathf.Max(.04f,bounds.size.z*.85f));shapes.Add(collider);Body(piece.transform,Mathf.Max(.1f,bounds.size.sqrMagnitude));created++;
                }
                Destroy(baked);
            }
            if(created>0)
            {
                // Already severed surfaces still belong to the closest actual
                // explosion fragment; never turn a wound cap into its own Rigidbody.
                foreach(var cap in priorCaps)
                {
                    if(!cap || !cap.sharedMesh)continue;
                    var baked=new Mesh();CrestPoseCoordinates.BakeLocal(cap,baked);
                    Vector3[] v=baked.vertices;if(v.Length==0){Destroy(baked);continue;}
                    var matrix=transform.worldToLocalMatrix*cap.transform.localToWorldMatrix;
                    Vector3 center=Vector3.zero;
                    for(int i=0;i<v.Length;i++){v[i]=matrix.MultiplyPoint3x4(v[i]);center+=v[i];}
                    center/=v.Length;float best=float.MaxValue;Transform parent=null;Vector3 origin=default;
                    foreach(var f in fragmentCenters)
                    {
                        float d=(f.center-center).sqrMagnitude;if(d<best){best=d;parent=f.piece;origin=f.center;}
                    }
                    if(!parent){Destroy(baked);continue;}
                    for(int i=0;i<v.Length;i++)v[i]-=origin;
                    baked.vertices=v;baked.RecalculateNormals();baked.RecalculateBounds();ownedMeshes.Add(baked);
                    var go=new GameObject("Crest - inherited wound");go.layer=2;go.transform.SetParent(parent,false);
                    go.AddComponent<MeshFilter>().sharedMesh=baked;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=CrestGoreFx.TissueMaterial;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                model.gameObject.SetActive(false);
            }else BuildRagdoll();
        }
        Vector3 bank;
        public void ApplyImpulse(Vector3 direction,bool explosive,bool head)
        {
            if(settings==null)return;bool heavy=actorId=="brute" && CrestPace.Kick(profile??actorId)==0;bool burst=actorId=="bomber"||shredded;
            float strength=heavy?0:settings[explosive || burst?"explosionImpulse":"shotImpulse"].F(explosive || burst?180:90);
            strength*=CrestPace.Kick(profile??actorId)*(explosive?1.55f:1);
            if(CrestPhysicsLab.Current)strength*=CrestPhysicsLab.Current.impulse;
            Vector3 shot=direction.normalized;
            float combo=Mathf.Clamp01((bank.magnitude-.9f)/2.25f);
            if(!heavy && !burst){
                if(bank.sqrMagnitude>.01f)shot=(shot+bank*.55f).normalized;
                if(explosive){
                    shot.y=Mathf.Max(.55f,shot.y+.45f);
                    strength*=1.65f;
                }
                strength*=1+combo*1.38f;
            }
            if(!burst && !explosive && shot.sqrMagnitude>.01f)
            {
                // Add loft, especially for shots travelling down from a standing shooter.
                shot.y=Mathf.Max(.22f,shot.y+.25f);
                strength*=head?2.65f:2.25f;
            }
            Vector3 force=shot.normalized*strength*power;
            if(!burst)force=Vector3.ClampMagnitude(force,totalMass*((actorId=="runner"?8.5f:6f)+combo*3.5f+(explosive?7:0)));
            Vector3 center=Vector3.zero;
            foreach(var part in bodies.Values)center+=part.worldCenterOfMass*(part.mass/totalMass);
            Vector3 spin=Vector3.Cross(contact-center,force.normalized);
            if(explosive)spin+=Vector3.Cross(Vector3.up,shot)*.65f;
            spin=Vector3.ClampMagnitude(spin*(explosive?5.8f:3.4f),explosive?4.8f:2.7f);
            Rigidbody nearest=null;float best=float.MaxValue;
            foreach(var rb in bodies.Values)
            {
                float distance=(rb.worldCenterOfMass-contact).sqrMagnitude;
                if(distance<best){nearest=rb;best=distance;}
                float share=rb.mass/totalMass;
                if(burst)
                {
                    Vector3 radial=(rb.worldCenterOfMass-transform.position-Vector3.up*height*.5f).normalized;
                    rb.AddForce((radial+Vector3.up*.48f)*strength*share+force*.3f*share,ForceMode.Impulse);
                    rb.AddTorque(Vector3.Cross(radial,transform.forward)*rb.mass*.23f,ForceMode.Impulse);
                }
                else {
                    rb.AddForce(force*(explosive?.8f:.84f)*share,ForceMode.Impulse);
                    if(!heavy && force.sqrMagnitude>.001f){
                        rb.angularVelocity+=spin;
                        rb.linearVelocity+=Vector3.ClampMagnitude(Vector3.Cross(spin,rb.worldCenterOfMass-center),3.2f);
                    }
                }
            }
            if(nearest && !burst)
            {
                var lever=Vector3.ClampMagnitude(contact-nearest.worldCenterOfMass,height*.12f);
                var local=Vector3.ClampMagnitude(force*(explosive?.2f:.16f),nearest.mass*3.5f);
                nearest.AddForceAtPosition(local,nearest.worldCenterOfMass+lever,ForceMode.Impulse);
                if(heavy || force.sqrMagnitude<.01f)nearest.AddTorque(transform.right*nearest.mass*.18f,ForceMode.Impulse);
            }
        }
        void OnDestroy(){active.Remove(this);foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);}
    }
}

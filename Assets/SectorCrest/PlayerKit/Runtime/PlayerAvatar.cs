using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.PlayerKit
{
    // Character presentation only. The existing network actor remains responsible for position and gameplay.
    public sealed class PlayerAvatar : MonoBehaviour
    {
        public struct PoseState
        {
            public Vector3 localVelocity;
            public float pitch,turn;
            public bool grounded,sprint,crouch,aiming,climb,pulled,dash,preview;
        }
        public GameObject Model{get;private set;}
        public PlayerPhysicalSkeleton PhysicsRig{get;private set;}
        public string CurrentClip{get;private set;}
        public float LeftGripError=>grip!=null?grip.LeftError:0;
        public float RightGripError=>grip!=null?grip.RightError:0;
        public bool IsDead=>dead;
        public bool HasRagdoll=>PhysicsRig && PhysicsRig.Active;
        public bool Detachable=>grip!=null && grip.Detachable;
        PlayerMotionAssets assets;GameObject animRoot;Transform spineBone,chestBone,hipsBone;
        Transform[] bones;Quaternion[] blendR,baseR,mixR;Vector3[] blendP,baseP,mixP;bool[] upper;
        Renderer[] renderers;ShadowCastingMode[] shadowModes;
        float gait,clock,stageAt,transition=1,actionTime,actionLength,mixWeight,fireWeight,stance=.5f;
        Vector3 visualVelocity,previousVisualVelocity,visualAcceleration;
        float smoothedTurn,leanPitch,leanRoll,cadence; bool motionInitialized;
        FootContact[] feet;readonly RaycastHit[] groundHits=new RaycastHit[12];
        string action,stage="";
        bool dead,air,landing,first=true,everAttached;
        PlayerHeldVisual grip;Transform mount;
        public void Build(PlayerMotionAssets data,float height)
        {
            assets=data;if(!assets||!assets.model)throw new InvalidOperationException("Player motion assets missing.");
            Model=Instantiate(data.model,transform,false);Model.name="AnimatedPlayer";
            foreach(var a in Model.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in Model.GetComponentsInChildren<Animation>(true))a.enabled=false;
            foreach(var c in Model.GetComponentsInChildren<Collider>(true))c.enabled=false;
            Model.transform.localPosition=Vector3.zero;Model.transform.localRotation=Quaternion.identity;
            // Keep the original rig proportions, measured authored height is 1.83 m.
            Model.transform.localScale=Vector3.one*Mathf.Max(.1f,height/Mathf.Max(.1f,assets.modelHeight));
            var ar=string.IsNullOrEmpty(data.animationRootPath)?Model.transform:Model.transform.Find(data.animationRootPath);
            if(!ar)throw new InvalidOperationException("Animation binding path missing.");animRoot=ar.gameObject;
            bones=Model.GetComponentsInChildren<Transform>(true);
            blendR=new Quaternion[bones.Length];baseR=new Quaternion[bones.Length];mixR=new Quaternion[bones.Length];
            blendP=new Vector3[bones.Length];baseP=new Vector3[bones.Length];mixP=new Vector3[bones.Length];upper=new bool[bones.Length];
            hipsBone=PlayerPhysicalSkeleton.Find(Model.transform,"Hips");spineBone=PlayerPhysicalSkeleton.Find(Model.transform,"Spine");chestBone=PlayerPhysicalSkeleton.Find(Model.transform,"Spine2");
            for(int i=0;i<bones.Length;i++)upper[i]=spineBone && (bones[i]==spineBone || bones[i].IsChildOf(spineBone));
            renderers=Model.GetComponentsInChildren<Renderer>(true);shadowModes=new ShadowCastingMode[renderers.Length];
            for(int i=0;i<renderers.Length;i++)shadowModes[i]=renderers[i].shadowCastingMode;
            PhysicsRig=Model.AddComponent<PlayerPhysicalSkeleton>();PhysicsRig.Build(assets.hitboxes);
            var idle=assets.Find("Idle");if(!idle)throw new InvalidOperationException("Idle missing.");idle.SampleAnimation(animRoot,0);
            var aim=assets.Find("Aim");if(aim)aim.SampleAnimation(animRoot,0);
            grip=new PlayerHeldVisual(Model.transform);idle.SampleAnimation(animRoot,0);
            feet=new[]{new FootContact(Model.transform,"Left"),new FootContact(Model.transform,"Right")};CurrentClip="";
        }
        public void SetRenderMode(bool shadowOnly)
        {
            if(renderers==null)return;
            for(int i=0;i<renderers.Length;i++)if(renderers[i])
                renderers[i].shadowCastingMode=shadowOnly?ShadowCastingMode.ShadowsOnly:shadowModes[i];
        }
        public void AttachWeapon(Transform externalMount,int weapon)
        {
            if(dead||grip==null||!externalMount)return;
            bool switching=everAttached;everAttached=true;
            mount=externalMount;grip.Attach(mount,weapon);if(!grip.AuthoredEquip)DoAction(switching?"Switch":"Equip",.58f);
        }
        public void DetachWeapon(){if(grip!=null)grip.Release();mount=null;}
        public void DoAction(string name,float seconds)
        {
            if(dead||!assets||!assets.Find(name))return;
            if(action=="GetUp"&&name!="GetUp")return;
            if(action=="Reload" && name!="Reload" && name!="Switch" && name!="GetUp")return;
            action=name;actionTime=0;actionLength=Mathf.Max(.12f,seconds);
        }
        public void StopAction(string name){if(action==name)action=null;}
        public void PulseFire(){fireWeight=1;}
        public void SetReload(float normalized,bool empty){if(grip!=null)grip.SetReload(normalized,empty);}
        public void ShowHitboxes(bool show){if(PhysicsRig)PhysicsRig.ShowHitboxes(show);}
        public void Kill(Vector3 velocity,bool backwards=false)
        {
            if(dead||!Model)return;
            dead=true;action=null;DetachWeapon();
            // The currently sampled (moving/crouched/airborne) skeleton is the starting pose.
            // Start the dynamic fall immediately; never play Down/Death as a lead-in.
            Model.transform.SetParent(null,true);
            if(PhysicsRig&&PhysicsRig.Begin(velocity,backwards))CurrentClip="Ragdoll (physics)";
            else
            {
                // Failure fallback only: do not leave a standing statue if a hull cannot be made.
                CurrentClip="Ragdoll unavailable (fallback)";
                Sample("Downed",0,false);
            }
        }
        void Change(string value)
        {
            if(stage==value)return;stage=value;stageAt=0;transition=first?1:0;first=false;
            for(int i=0;i<bones.Length;i++){blendR[i]=bones[i].localRotation;blendP[i]=bones[i].localPosition;}
        }
        void RestoreMixed()
        {
            for(int i=0;i<bones.Length;i++){bones[i].localRotation=mixR[i];bones[i].localPosition=mixP[i];}
        }
        void AddPose(string name,float f,float weight)
        {
            if(weight<.003f)return;
            var a=assets.Find(name)??assets.Find("Idle");if(!a)return;
            a.SampleAnimation(animRoot,a.length*Mathf.Clamp01(f));
            float k=weight/(mixWeight+weight);
            for(int i=0;i<bones.Length;i++)
            {
                mixR[i]=mixWeight<=0?bones[i].localRotation:Quaternion.Slerp(mixR[i],bones[i].localRotation,k);
                mixP[i]=mixWeight<=0?bones[i].localPosition:Vector3.Lerp(mixP[i],bones[i].localPosition,k);
            }
            mixWeight+=weight;
        }
        static readonly string[] walk={"WalkForward","WalkBackward","StrafeLeft","StrafeRight"};
        static readonly string[] run={"RunForward","RunBackward","RunLeft","RunRight"};
        static readonly string[] duck={"CrouchForward","CrouchBackward","CrouchLeft","CrouchRight"};
        void Directional(PoseState s,float dt)
        {
            Vector2 v=new Vector2(visualVelocity.x,visualVelocity.z);float speed=v.magnitude;
            float moving=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.85f,speed));
            float x=Mathf.Abs(v.x),z=Mathf.Abs(v.y),sum=x+z;
            float side=sum>.001f?x/sum:0,straight=1-side;
            int a=v.y>=0?0:1,b=v.x>=0?3:2;
            float runMix=s.crouch?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.4f,4.7f,speed));
            float sprintMix=!s.crouch&&s.sprint&&a==0?Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.5f,6.6f,speed)):0;
            string w1=s.crouch?duck[a]:walk[a],w2=s.crouch?duck[b]:walk[b];
            string r1=run[a],r2=run[b];
            float cycle=(straight*(1-runMix)*assets.Stride(w1)+side*(1-runMix)*assets.Stride(w2)+
                straight*runMix*((1-sprintMix)*assets.Stride(r1)+sprintMix*assets.Stride("Sprint"))+side*runMix*assets.Stride(r2));
            float scaledCycle=cycle*Model.transform.lossyScale.y;
            float requestedCadence=Mathf.Clamp(speed/Mathf.Max(.2f,scaledCycle),0,3.3f);
            cadence=Mathf.Lerp(cadence,requestedCadence,1-Mathf.Exp(-15*dt));
            // Gait is continuous through changes of speed and direction. Never restart a clip at each input.
            gait=Mathf.Repeat(gait+dt*cadence,1);
            stance=straight*(1-runMix)*assets.Stance(w1)+side*(1-runMix)*assets.Stance(w2)+
                straight*runMix*((1-sprintMix)*assets.Stance(r1)+sprintMix*assets.Stance("Sprint"))+side*runMix*assets.Stance(r2);
            mixWeight=0;
            string idle=s.crouch?"CrouchIdle":"Idle";
            var idleClip=assets.Find(idle);float idlePhase=Mathf.Repeat(clock/Mathf.Max(.2f,idleClip?idleClip.length:1),1);
            if(speed<.35f&&!s.crouch&&Mathf.Abs(smoothedTurn)>45&&assets.Find(smoothedTurn>0?"TurnRight":"TurnLeft"))
            {
                string turn=smoothedTurn>0?"TurnRight":"TurnLeft";
                var t=assets.Find(turn);float k=Mathf.Clamp01(Mathf.Abs(smoothedTurn)/160);
                AddPose(idle,idlePhase,1-k);AddPose(turn,Mathf.Repeat(clock/Mathf.Max(.1f,t.length),1),k);
                CurrentClip=turn;
            }
            else
            {
                AddPose(idle,idlePhase,1-moving);
                AddPose(w1,gait,moving*straight*(1-runMix));
                AddPose(w2,gait,moving*side*(1-runMix));
                AddPose(r1,gait,moving*straight*runMix*(1-sprintMix));
                AddPose(r2,gait,moving*side*runMix);
                AddPose("Sprint",gait,moving*straight*runMix*sprintMix);
                CurrentClip=moving<.15f?idle:(sprintMix>.5f&&straight>.5f?"Sprint":runMix>.5f?(straight>=side?r1:r2):(straight>=side?w1:w2));
            }
            if(mixWeight<=0)AddPose(idle,0,1);RestoreMixed();
        }
        public void Tick(PoseState s,float dt)
        {
            if(!Model||dead||HasRagdoll)return;
            dt=Mathf.Clamp(dt,0,.1f);clock+=dt;
            // Presentation-only acceleration filter; never influences the authoritative player's movement.
            Vector3 desired=new Vector3(s.localVelocity.x,0,s.localVelocity.z);
            if(!motionInitialized){visualVelocity=desired;previousVisualVelocity=desired;motionInitialized=true;}
            float rate=desired.sqrMagnitude>visualVelocity.sqrMagnitude?10f:14f;
            visualVelocity=Vector3.Lerp(visualVelocity,desired,1-Mathf.Exp(-rate*dt));
            Vector3 acc=dt>.0001f?Vector3.ClampMagnitude((visualVelocity-previousVisualVelocity)/dt,25):Vector3.zero;
            visualAcceleration=Vector3.Lerp(visualAcceleration,acc,1-Mathf.Exp(-9*dt));
            previousVisualVelocity=visualVelocity;
            smoothedTurn=Mathf.Lerp(smoothedTurn,Mathf.Clamp(s.turn,-300,300),1-Mathf.Exp(-9*dt));
            bool groundedMotion=s.grounded&&!s.climb&&!s.pulled&&!s.dash;
            float targetPitch=groundedMotion?Mathf.Clamp(visualVelocity.z*.55f+visualAcceleration.z*.18f,-4f,6f):0;
            float targetRoll=groundedMotion?Mathf.Clamp(-visualVelocity.x*.55f-visualAcceleration.x*.18f-smoothedTurn*.018f,-7f,7f):0;
            leanPitch=Mathf.Lerp(leanPitch,targetPitch,1-Mathf.Exp(-8*dt));
            leanRoll=Mathf.Lerp(leanRoll,targetRoll,1-Mathf.Exp(-8*dt));
            string next=s.climb&&assets.Find("Climb")?"Climb":s.pulled?"Pulled":s.dash&&assets.Find("Sprint")?"SprintSpecial":null;
            if(next==null)
            {
                if(!s.grounded)
                {
                    if(!air){air=true;landing=false;next="JumpStart";}
                    else next=stage=="JumpStart"&&stageAt<Mathf.Min(.24f,assets.Length("JumpStart"))?"JumpStart":"JumpAir";
                }
                else
                {
                    if(air){air=false;landing=true;next="JumpLand";}
                    else if(landing&&stage=="JumpLand"&&stageAt<Mathf.Min(.28f,assets.Length("JumpLand")))next="JumpLand";
                    else
                    {
                        landing=false;bool slow=new Vector2(s.localVelocity.x,s.localVelocity.z).sqrMagnitude<.6f;
                        if(slow&&s.crouch&&assets.Find("CrouchEnter")&&(stage=="Ground"||stage=="CrouchExit"||stage=="CrouchEnter"&&stageAt<assets.Length("CrouchEnter")))next="CrouchEnter";
                        else if(slow&&!s.crouch&&assets.Find("CrouchExit")&&(stage=="Crouch"||stage=="CrouchEnter"||stage=="CrouchExit"&&stageAt<assets.Length("CrouchExit")))next="CrouchExit";
                        else next=s.crouch?"Crouch":"Ground";
                    }
                }
            }
            else{air=false;landing=false;}
            Change(next);stageAt+=dt;
            if(next=="Ground"||next=="Crouch")Directional(s,dt);
            else
            {
                CurrentClip=next=="SprintSpecial"?"Sprint":next;
                if(next=="Pulled")
                {
                    Sample("CrouchIdle",stageAt,true);
                    if(spineBone)spineBone.rotation=Quaternion.AngleAxis(-10,transform.right)*spineBone.rotation;
                }
                else Sample(CurrentClip,stageAt,next=="Climb"||next=="SprintSpecial"||next=="JumpAir");
            }
            ApplyTransition(dt,next=="JumpStart"||next=="JumpLand"?.15f:.27f);
            if(next=="Ground"||next=="Crouch")
            {
                // Hip takes the weight while shoulders/head lag behind. Do not rotate the entire collider/root.
                if(hipsBone)hipsBone.rotation=Quaternion.AngleAxis(leanPitch*.20f,transform.right)*
                    Quaternion.AngleAxis(leanRoll*.22f,transform.forward)*hipsBone.rotation;
                if(spineBone)spineBone.rotation=Quaternion.AngleAxis(leanPitch*.58f,transform.right)*
                    Quaternion.AngleAxis(leanRoll*.62f,transform.forward)*spineBone.rotation;
                if(chestBone)chestBone.rotation=Quaternion.AngleAxis(-leanPitch*.18f,transform.right)*
                    Quaternion.AngleAxis(-leanRoll*.20f,transform.forward)*chestBone.rotation;
            }
            if(feet!=null)for(int i=0;i<feet.Length;i++)
                StabilizeFoot(feet[i],Mathf.Repeat(gait+i*.5f,1),!s.preview&&(next=="Ground"||next=="Crouch")&&visualVelocity.sqrMagnitude>.25f&&transition>.5f,dt);
            // Recovery is visual only, but completes before the prop is presented.
            if(action!=null)
            {
                var a=assets.Find(action);actionTime+=dt;float f=Mathf.Clamp01(actionTime/actionLength);
                if(a)
                {
                    for(int i=0;i<bones.Length;i++){baseR[i]=bones[i].localRotation;baseP[i]=bones[i].localPosition;}
                    a.SampleAnimation(animRoot,a.length*f);
                    float w=Mathf.SmoothStep(0,1,Mathf.Min(1,Mathf.Min(f/.16f,(1-f)/.18f)));
                    bool full=action=="GetUp"&&s.grounded&&s.localVelocity.sqrMagnitude<.3f;
                    for(int i=0;i<bones.Length;i++)
                    {
                        float k=upper[i]||full?w:0;
                        bones[i].localRotation=Quaternion.Slerp(baseR[i],bones[i].localRotation,k);
                        bones[i].localPosition=Vector3.Lerp(baseP[i],bones[i].localPosition,k);
                    }
                }
                if(f>=1)action=null;
            }
            float pulse=fireWeight;if(pulse>.001f&&action!="Reload"){if(chestBone)chestBone.rotation=Quaternion.AngleAxis(-pulse*1.6f,transform.right)*chestBone.rotation;}fireWeight=Mathf.MoveTowards(fireWeight,0,dt*7);
            float action01=action==null?0:Mathf.Clamp01(actionTime/actionLength);
            if(mount&&grip!=null)grip.Tick(transform.rotation,s.pitch,pulse,s.aiming,s.sprint,s.climb,s.pulled,action,action01,dt,gait,groundedMotion?Mathf.Clamp01(visualVelocity.magnitude/4.7f):0);
            if(PhysicsRig)PhysicsRig.CapturePose(dt);
        }
        sealed class FootContact
        {
            public Transform upper,knee,ankle,toe;public Vector3 anchor,correction;public float groundOffset;public bool planted,wasInStance;
            public FootContact(Transform root,string side)
            {
                upper=PlayerPhysicalSkeleton.Find(root,side+"UpLeg");knee=PlayerPhysicalSkeleton.Find(root,side+"Leg");ankle=PlayerPhysicalSkeleton.Find(root,side+"Foot");toe=PlayerPhysicalSkeleton.Find(root,side+"ToeBase");
            }
        }
        void StabilizeFoot(FootContact foot,float phase,bool active,float dt)
        {
            if(!foot.upper||!foot.knee||!foot.ankle)return;
            bool inStance=active&&phase<stance;
            Vector3 raw=foot.ankle.position;
            // Preserve authored heel-to-toe roll: constrain the sole in the ground plane,
            // not the ankle to a hard-coded height.
            Vector3 contact=foot.toe?Vector3.Lerp(raw,foot.toe.position,.72f):raw;
            if(!inStance){foot.planted=false;foot.wasInStance=false;}
            if(inStance&&!foot.wasInStance)
            {
                foot.anchor=contact;foot.planted=true;foot.wasInStance=true;foot.groundOffset=0;
                int count=Physics.RaycastNonAlloc(raw+Vector3.up*.25f,Vector3.down,groundHits,.65f,~0,QueryTriggerInteraction.Ignore);
                float best=float.PositiveInfinity;
                for(int i=0;i<count;i++)
                {
                    var h=groundHits[i];if(!h.collider||h.collider.transform.IsChildOf(transform.root)||h.collider.gameObject.layer==2||h.normal.y<.55f||h.distance>=best)continue;
                    best=h.distance;foot.groundOffset=Mathf.Clamp(h.point.y-transform.position.y,-.11f,.11f);
                }
            }
            Vector3 correction=Vector3.zero;
            if(inStance&&foot.planted)
            {
                Vector3 delta=foot.anchor-contact;delta.y=foot.groundOffset;
                // Release without a discontinuity on rapid reversals or network snaps.
                if(delta.sqrMagnitude>.10f)foot.planted=false;
                else
                {
                    float fade=Mathf.SmoothStep(0,1,Mathf.Min(1,Mathf.Min(phase/.10f,(stance-phase)/.10f)));
                    correction=Vector3.ClampMagnitude(delta,.17f)*fade;
                }
            }
            foot.correction=active?Vector3.Lerp(foot.correction,correction,1-Mathf.Exp(-25*dt)):Vector3.zero;
            if(foot.correction.sqrMagnitude<.000001f)return;
            Vector3 target=raw+foot.correction;
            Vector3 a=foot.upper.position,b=foot.knee.position,c=foot.ankle.position;
            float l1=Vector3.Distance(a,b),l2=Vector3.Distance(b,c);
            Vector3 axis=target-a;float d=axis.magnitude;if(d<.02f||l1<.02f||l2<.02f)return;axis/=d;
            if(d>l1+l2-.003f){foot.planted=false;foot.correction*=.75f;d=l1+l2-.003f;}
            d=Mathf.Clamp(d,Mathf.Abs(l1-l2)+.003f,l1+l2-.003f);
            Vector3 pole=Vector3.ProjectOnPlane(b-a,axis).normalized;
            if(pole.sqrMagnitude<.1f)return;
            float along=(l1*l1-l2*l2+d*d)/(2*d);float hgt=Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
            Vector3 newKnee=a+axis*along+pole*hgt;Quaternion ankleRotation=foot.ankle.rotation;
            foot.upper.rotation=Quaternion.FromToRotation(b-a,newKnee-a)*foot.upper.rotation;
            foot.knee.rotation=Quaternion.FromToRotation(foot.ankle.position-foot.knee.position,a+axis*d-foot.knee.position)*foot.knee.rotation;
            foot.ankle.rotation=ankleRotation;
        }
        void ApplyTransition(float dt,float dur)
        {
            if(transition>=1)return;transition=Mathf.Min(1,transition+dt/dur);float w=Mathf.SmoothStep(0,1,transition);
            for(int i=0;i<bones.Length;i++)
            {bones[i].localRotation=Quaternion.Slerp(blendR[i],bones[i].localRotation,w);bones[i].localPosition=Vector3.Lerp(blendP[i],bones[i].localPosition,w);}
        }
        void Sample(string name,float t,bool loop)
        {
            var a=assets.Find(name)??assets.Find("Idle");if(!a)return;
            a.SampleAnimation(animRoot,loop?Mathf.Repeat(t,Mathf.Max(.01f,a.length)):Mathf.Min(t,a.length));
        }
        void OnDestroy(){if(grip!=null)grip.Release();if(Model)Destroy(Model);}
    }
}

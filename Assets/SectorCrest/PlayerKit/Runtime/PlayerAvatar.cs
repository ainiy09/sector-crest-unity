using System;
using System.Collections.Generic;
using UnityEngine;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit
{
    // Purely graphical animation; root movement and damage remain with CrestPlayer.
    public sealed class PlayerAvatar : MonoBehaviour
    {
        public struct PoseState {public Vector3 localVelocity;public float pitch;public bool grounded,sprint,crouch;}
        public GameObject Model{get;private set;}
        public PlayerPhysicalSkeleton PhysicsRig{get;private set;}
        public string CurrentClip{get;private set;}
        public float LeftGripError=>grip!=null?grip.LeftError:0;
        public bool IsDead=>dead;
        public bool HasRagdoll=>PhysicsRig && PhysicsRig.Active;
        public bool Detachable=>grip!=null && grip.Detachable;
        PlayerMotionAssets assets;GameObject animRoot;
        Transform[] bones;Quaternion[] blendR,baseR;Vector3[] blendP,baseP;bool[] upper;
        float phase,transition,actionTime,actionLength,deathTime;string action;
        bool dead,air,landing,first=true;Vector3 deathVelocity;
        PlayerHeldVisual grip;Transform mount;
        public void Build(PlayerMotionAssets data,float height)
        {
            assets=data;if(!assets||!assets.model)throw new InvalidOperationException("Player motion assets missing.");
            Model=Instantiate(data.model,transform,false);Model.name="AnimatedPlayer";
            foreach(var a in Model.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in Model.GetComponentsInChildren<Animation>(true))a.enabled=false;
            foreach(var c in Model.GetComponentsInChildren<Collider>(true))c.enabled=false;
            Model.transform.localPosition=Vector3.zero;Model.transform.localRotation=Quaternion.identity;Model.transform.localScale=Vector3.one*Mathf.Max(.1f,height/1.90f);
            var ar=string.IsNullOrEmpty(data.animationRootPath)?Model.transform:Model.transform.Find(data.animationRootPath);
            if(!ar)throw new InvalidOperationException("Animation binding path missing.");animRoot=ar.gameObject;
            bones=Model.GetComponentsInChildren<Transform>(true);
            blendR=new Quaternion[bones.Length];baseR=new Quaternion[bones.Length];blendP=new Vector3[bones.Length];baseP=new Vector3[bones.Length];upper=new bool[bones.Length];
            Transform spine=PlayerPhysicalSkeleton.Find(Model.transform,"Spine1");
            for(int i=0;i<bones.Length;i++)upper[i]=spine && (bones[i]==spine || bones[i].IsChildOf(spine));
            PhysicsRig=Model.AddComponent<PlayerPhysicalSkeleton>();PhysicsRig.Build(assets.hitboxes);
            var idle=assets.Find("Idle");if(!idle)throw new InvalidOperationException("Idle missing.");idle.SampleAnimation(animRoot,0);
            grip=new PlayerHeldVisual(Model.transform);CurrentClip="";
        }
        public void AttachWeapon(Transform externalMount,int weapon)
        {
            if(dead||grip==null||!externalMount)return;
            mount=externalMount;grip.Attach(mount,weapon);DoAction("Switch",.35f);
        }
        public void DetachWeapon(){if(grip!=null)grip.Release();mount=null;}
        public void DoAction(string name,float seconds)
        {
            if(dead||!assets||!assets.Find(name))return;
            action=name;actionTime=0;actionLength=Mathf.Max(.12f,seconds);
        }
        public void SetReload(float normalized,bool empty){if(grip!=null)grip.SetReload(normalized,empty);}
        public void ShowHitboxes(bool show){if(PhysicsRig)PhysicsRig.ShowHitboxes(show);}
        public void Kill(Vector3 velocity,bool backwards=false)
        {
            if(dead)return;dead=true;deathTime=0;deathVelocity=velocity;action=null;DetachWeapon();Change(backwards?"DeathBack":"DeathFront");
        }
        void Change(string clip)
        {
            if(CurrentClip==clip)return;CurrentClip=clip;phase=0;transition=first?1:0;first=false;
            for(int i=0;i<bones.Length;i++){blendR[i]=bones[i].localRotation;blendP[i]=bones[i].localPosition;}
        }
        string Locomotion(PoseState s,float dt)
        {
            if(!s.grounded){if(!air){air=true;landing=false;return "JumpStart";}return CurrentClip=="JumpStart"&&phase<.22f?"JumpStart":"JumpAir";}
            if(air){air=false;landing=true;return "JumpLand";}
            if(landing&&phase<.25f)return "JumpLand";landing=false;
            Vector3 v=s.localVelocity;v.y=0;float m=v.magnitude;
            if(m<.13f)return s.crouch?"CrouchIdle":"Idle";
            bool side=Mathf.Abs(v.x)>Mathf.Abs(v.z);string d=side?(v.x>0?"Right":"Left"):(v.z>=0?"Forward":"Backward");
            if(s.crouch)return "Crouch"+d;
            if(s.sprint&&d=="Forward")return "Sprint";
            if(m>3.1f)return "Run"+d;
            return side?"Strafe"+d:"Walk"+d;
        }
        public void Tick(PoseState s,float dt)
        {
            if(!Model||HasRagdoll)return;
            if(dead)
            {
                phase+=dt;deathTime+=dt;Sample(CurrentClip,phase,false);
                if(deathTime>.45f)
                {
                    Model.transform.SetParent(null,true);PhysicsRig.Begin(deathVelocity);
                }
                return;
            }
            string clip=Locomotion(s,dt);Change(clip);
            float horizontal=new Vector2(s.localVelocity.x,s.localVelocity.z).magnitude;
            phase+=dt*(clip.StartsWith("Walk")||clip.StartsWith("Run")||clip.StartsWith("Strafe")?Mathf.Clamp(horizontal/(clip.StartsWith("Run")?5f:2.2f),.55f,1.8f):1);
            bool once=clip=="JumpStart"||clip=="JumpLand";Sample(clip,phase,!once);
            if(transition<1)
            {
                transition=Mathf.Min(1,transition+dt/.13f);
                for(int i=0;i<bones.Length;i++){bones[i].localRotation=Quaternion.Slerp(blendR[i],bones[i].localRotation,transition); bones[i].localPosition=Vector3.Lerp(blendP[i],bones[i].localPosition,transition);}
            }
            if(action!=null)
            {
                var a=assets.Find(action);actionTime+=dt;float f=Mathf.Clamp01(actionTime/actionLength);
                if(a)
                {
                    for(int i=0;i<bones.Length;i++){baseR[i]=bones[i].localRotation;baseP[i]=bones[i].localPosition;}
                    a.SampleAnimation(animRoot,a.length*f);
                    float w=Mathf.Min(1,Mathf.Min(f/.12f,(1-f)/.12f));
                    for(int i=0;i<bones.Length;i++){bones[i].localRotation=Quaternion.Slerp(baseR[i],bones[i].localRotation,upper[i]?w:0);bones[i].localPosition=Vector3.Lerp(baseP[i],bones[i].localPosition,upper[i]?w:0);}
                }
                if(f>=1)action=null;
            }
            if(mount&&grip!=null)grip.Tick(transform.rotation,s.pitch,action=="Fire"?Mathf.Sin(Mathf.Clamp01(actionTime/actionLength)*Mathf.PI):0);
        }
        void Sample(string name,float t,bool loop)
        {
            var a=assets.Find(name)??assets.Find("Idle");if(!a)return;
            a.SampleAnimation(animRoot,loop?Mathf.Repeat(t,Mathf.Max(.01f,a.length)):Mathf.Min(t,a.length));
        }
        void OnDestroy(){if(grip!=null)grip.Release();if(Model)Destroy(Model);}
    }
}

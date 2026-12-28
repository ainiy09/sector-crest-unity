using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using SectorCrest.PlayerKit;

namespace SectorCrest.FullGame
{
    // Owner-written presentation data. Gameplay simulation stays on the existing actor.
    public partial class CrestPlayer
    {
        public readonly NetworkVariable<Vector3> MotionVelocity=new NetworkVariable<Vector3>(Vector3.zero,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<float> MotionPitch=new NetworkVariable<float>(0,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<byte> MotionFlags=new NetworkVariable<byte>(1,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Owner);
        public const float MotionCrouchRatio=.78f;
        public const int MotionGrounded=1, MotionSprint=2, MotionCrouch=4, MotionAim=8, MotionClimb=16, MotionPulled=32, MotionDash=64;
        public float MotionStandingHeight {get;private set;}=1.8f;
        public Vector3 MotionFeet {get;private set;}=new Vector3(0,-.9f,0);
        Vector3 standingCenter,standingEye,lastMotionPosition;
        Vector3 measuredVelocity;
        float standingStep,nextMotionSend;
        bool motionCrouching,motionSprint,motionReady;
        PlayerRemoteAvatar motionVisual;
        readonly Collider[] crouchHits=new Collider[48];

        void InitMotionPresentation()
        {
            if(!cc)return;
            MotionStandingHeight=cc.height;standingCenter=cc.center;standingStep=cc.stepOffset;
            MotionFeet=standingCenter-Vector3.up*MotionStandingHeight*.5f;
            if(view)standingEye=view.transform.localPosition;
            lastMotionPosition=transform.position;measuredVelocity=Vector3.zero;nextMotionSend=0;motionReady=true;
            if(IsClient){motionVisual=GetComponent<PlayerRemoteAvatar>();if(!motionVisual)motionVisual=gameObject.AddComponent<PlayerRemoteAvatar>();motionVisual.Bind(this);}
        }
        void DisposeMotionPresentation()
        {
            motionReady=false;
            if(motionVisual)motionVisual.Unbind();
            motionVisual=null;
        }
        void TickMotionPresentation()
        {
            if(!motionReady||!IsSpawned||!cc)return;
            if(!IsOwner)
            {
                bool crouched=Alive&&(MotionFlags.Value&MotionCrouch)!=0;
                float remoteHeight=crouched?Mathf.Max(cc.radius*2+.05f,MotionStandingHeight*MotionCrouchRatio):MotionStandingHeight;
                if(Mathf.Abs(cc.height-remoteHeight)>.001f){cc.height=remoteHeight;cc.center=MotionFeet+Vector3.up*remoteHeight*.5f;}
                return;
            }
            float dt=Time.deltaTime;Vector3 delta=transform.position-lastMotionPosition;lastMotionPosition=transform.position;
            if(dt>.0001f)
            {
                Vector3 raw=delta.sqrMagnitude>9?Vector3.zero:Vector3.ClampMagnitude(delta/dt,18);
                measuredVelocity=Vector3.Lerp(measuredVelocity,raw,1-Mathf.Exp(-23*dt));
                if(raw.sqrMagnitude<.0004f && measuredVelocity.sqrMagnitude<.0144f)measuredVelocity=Vector3.zero;
            }
            if(Time.unscaledTime<nextMotionSend)return;
            nextMotionSend=Time.unscaledTime+1f/15f;
            Vector3 local=transform.InverseTransformDirection(measuredVelocity);
            if(!Alive)local=Vector3.zero;
            byte flags=(byte)((cc.enabled&&cc.isGrounded?MotionGrounded:0)|(motionSprint&&!motionCrouching&&new Vector2(local.x,local.z).sqrMagnitude>.6f?MotionSprint:0)|(motionCrouching?MotionCrouch:0)|(IsAiming?MotionAim:0)|(rung>=0?MotionClimb:0)|(IsHookCaptured?MotionPulled:0)|(Survival&&Time.time<dashEnd?MotionDash:0));
            if((local-MotionVelocity.Value).sqrMagnitude>.0025f)MotionVelocity.Value=local;
            if(Mathf.Abs(pitch-MotionPitch.Value)>.6f)MotionPitch.Value=pitch;
            if(flags!=MotionFlags.Value)MotionFlags.Value=flags;
        }
        bool CanStandMotion()
        {
            // Test only the additional upper capsule region. Ignore this actor and triggers.
            float radius=Mathf.Max(.08f,cc.radius-.025f);
            Vector3 top=transform.TransformPoint(standingCenter+Vector3.up*(MotionStandingHeight*.5f-radius));
            Vector3 currentTop=transform.TransformPoint(cc.center+Vector3.up*(cc.height*.5f-radius));
            int n=Physics.OverlapCapsuleNonAlloc(currentTop,top,radius,crouchHits,~0,QueryTriggerInteraction.Ignore);
            if(n>=crouchHits.Length)return false;
            for(int i=0;i<n;i++){var c=crouchHits[i];if(c && c.enabled&&!c.transform.IsChildOf(transform)&&c.gameObject.layer!=2)return false;}
            return true;
        }
        void SetCrouchMotion(bool value,bool force=false)
        {
            if(!motionReady||!cc||!IsOwner||motionCrouching==value)return;
            if(!value&&!force&&!CanStandMotion())return;
            motionCrouching=value;
            float height=value?Mathf.Max(cc.radius*2+.05f,MotionStandingHeight*MotionCrouchRatio):MotionStandingHeight;
            cc.height=height;cc.center=MotionFeet+Vector3.up*height*.5f;
            cc.stepOffset=value?Mathf.Min(.21f,standingStep):standingStep;
        }
        void UpdateCrouchMotion(Keyboard k)
        {
            bool want=(k.leftCtrlKey.isPressed||k.rightCtrlKey.isPressed||k.cKey.isPressed) && !IsHookCaptured && rung<0;
            SetCrouchMotion(want);
            motionSprint=k.leftShiftKey.isPressed&&!motionCrouching;
        }
        void UpdateMotionCamera()
        {
            if(!motionReady||!view||!IsOwner)return;
            Vector3 target=standingEye+(motionCrouching?Vector3.down*(MotionStandingHeight-cc.height):Vector3.zero);
            view.transform.localPosition=Vector3.Lerp(view.transform.localPosition,target,1-Mathf.Exp(-15*Time.deltaTime));
        }
        void ResetCrouchMotion(){SetCrouchMotion(false,true);motionSprint=false;if(view&&motionReady)view.transform.localPosition=standingEye;}
        public bool MotionIsCrouching=>motionCrouching;
        public bool MotionHasAvatar=>motionVisual&&motionVisual.HasAvatar;
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        public void MotionInteractRpc(){if(motionVisual)motionVisual.NotifyInteract();}
        void MotionShot(int index){if(motionVisual)motionVisual.NotifyShot(index);}
    }
}

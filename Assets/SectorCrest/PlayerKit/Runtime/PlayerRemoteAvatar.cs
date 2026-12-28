using UnityEngine;
using SectorCrest.FullGame;

namespace SectorCrest.PlayerKit
{
    // Attached automatically by CrestPlayer on each client, independent of regenerated prefab.
    // Older prefab-installed adapters become this same component, not a second NetworkBehaviour.
    [DefaultExecutionOrder(110)]
    [DisallowMultipleComponent]
    public sealed class PlayerRemoteAvatar : MonoBehaviour
    {
        public PlayerMotionAssets assets;
        CrestPlayer actor;PlayerAvatar avatar;Transform currentMount;CrestClassModuleVisual classModule;
        float reloadAt,lastHp,previousYaw,turnSpeed,deathAt;
        bool reloadWas,empty,failed,ready,wasAlive;
        int selected=-1;
        Vector3 velocity,bodyPos,bodyScale;
        float pitch;bool originalRenderer;
        public bool HasAvatar=>avatar&&avatar.Model&&!failed;

        public void Bind(CrestPlayer value)
        {
            if(ready&&actor==value)return;
            actor=value;if(!assets)assets=PlayerMotionAssets.Load();
            if(actor.body){originalRenderer=actor.body.enabled;bodyPos=actor.body.transform.localPosition;bodyScale=actor.body.transform.localScale;}
            previousYaw=transform.eulerAngles.y;lastHp=actor.HP.Value;wasAlive=actor.Alive;ready=true;failed=false;
        }
        public void Unbind()
        {
            Clean();RestoreBody();ready=false;actor=null;
        }
        void RestoreBody()
        {
            if(!actor||!actor.body)return;
            actor.body.transform.localPosition=bodyPos;actor.body.transform.localScale=bodyScale;
            actor.body.enabled=actor.Alive&&!actor.IsOwner;
        }
        void ApplyProxy(bool crouch)
        {
            if(!actor.body||actor.IsOwner)return;
            // Keep the existing body collider. Only its stance height changes along with the owner capsule.
            float ratio=crouch?CrestPlayer.MotionCrouchRatio:1;
            var t=actor.body.transform;
            t.localScale=new Vector3(bodyScale.x,bodyScale.y*ratio,bodyScale.z);
            t.localPosition=bodyPos+Vector3.down*(actor.MotionStandingHeight*(1-ratio)*.5f);
        }
        bool Make()
        {
            if(!assets||!assets.model||!assets.Find("Idle")||failed)return false;
            var go=new GameObject("ThirdPersonVisual");go.transform.SetParent(transform,false);
            go.transform.localPosition=actor.MotionFeet;
            try
            {
                avatar=go.AddComponent<PlayerAvatar>();avatar.Build(assets,actor.MotionStandingHeight);
                classModule=go.AddComponent<CrestClassModuleVisual>();classModule.Bind(avatar.Model);
                if(actor.IsOwner&&actor.Alive)avatar.SetRenderMode(true);
                if(actor.body)actor.body.enabled=false;
                return true;
            }
            catch(System.Exception e)
            {
                Debug.LogError("PlayerKit: "+e.Message,this);
                Destroy(go);avatar=null;failed=true;RestoreBody();return false;
            }
        }
        public void NotifyInteract()
        {
            if(HasAvatar&&!avatar.IsDead&&!actor.Reloading.Value)avatar.DoAction("Interact",.65f);
        }
        public void NotifyShot(int index)
        {
            if(HasAvatar&&!avatar.IsDead&&selected==index&&!actor.IsOwner&&!actor.Reloading.Value)avatar.PulseFire();
        }
        void LateUpdate()
        {
            if(!ready||!actor||!actor.IsSpawned)return;
            bool alive=actor.Alive;byte flags=actor.MotionFlags.Value;bool crouch=(flags&CrestPlayer.MotionCrouch)!=0;
            ApplyProxy(crouch&&alive);
            // Owner sees only first-person arms; the live avatar provides its shadow. On incapacitation
            // the actual full-body corpse is visible. No duplicate capsule renderer.
            if(alive&&avatar&&avatar.IsDead){Clean();velocity=Vector3.zero;}
            if(!avatar&&!Make())return;
            if(classModule)classModule.Apply(actor.Survival?actor.Role.Value:-1,alive&&actor.IsOwner);
            if(actor.body)actor.body.enabled=false;
            if(!alive&&!avatar.IsDead)
            {
                avatar.SetRenderMode(false);
                avatar.Kill(transform.TransformDirection(velocity),velocity.z<-.2f);
                deathAt=Time.time; 
            }
            bool rising=alive&&!wasAlive;if(rising)avatar.SetRenderMode(actor.IsOwner);
            if(alive)
            {
                int index=Mathf.Clamp(actor.Selected.Value,0,CrestData.WeaponIds.Length-1);
                var m=transform.Find("WeaponAppearance"); // remote-only mount, never first-person camera child.
                if(!actor.IsOwner&&m&&m.gameObject.activeInHierarchy&&(m!=currentMount||index!=selected))
                {
                    currentMount=m;selected=index;avatar.AttachWeapon(m,index);
                    reloadWas=false;
                }
                int ammo=actor.Magazines.Count>index?actor.Magazines[index]:0;
                if(actor.Reloading.Value&&!reloadWas)
                {
                    reloadAt=Time.time;empty=ammo==0;
                    avatar.DoAction("Reload",actor.ReloadSeconds);
                }
                if(!actor.Reloading.Value && reloadWas)avatar.StopAction("Reload");
                float hp=actor.HP.Value;
                if(hp<lastHp&&!actor.Reloading.Value)avatar.DoAction("HitFront",.25f);
                avatar.SetReload(actor.Reloading.Value?Mathf.Clamp01((Time.time-reloadAt)/Mathf.Max(.1f,actor.ReloadSeconds)):-1,empty);
                reloadWas=actor.Reloading.Value;lastHp=hp;
                if(rising&&actor.Survival&&Vector3.Distance(transform.position,actor.FallenAt.Value)<3)avatar.DoAction("GetUp",assets.Length("GetUp"));
            }
            float dt=Time.deltaTime;
            velocity=Vector3.Lerp(velocity,actor.MotionVelocity.Value,1-Mathf.Exp(-16*dt));
            pitch=Mathf.LerpAngle(pitch,actor.MotionPitch.Value,1-Mathf.Exp(-18*dt));
            float yaw=transform.eulerAngles.y;
            float measuredTurn=dt>.0001f?Mathf.Clamp(Mathf.DeltaAngle(previousYaw,yaw)/dt,-360,360):0;
            turnSpeed=Mathf.Lerp(turnSpeed,measuredTurn,1-Mathf.Exp(-12*dt));previousYaw=yaw;
            avatar.Tick(new PlayerAvatar.PoseState{localVelocity=velocity,pitch=pitch,turn=turnSpeed,
                grounded=(flags&CrestPlayer.MotionGrounded)!=0,sprint=(flags&CrestPlayer.MotionSprint)!=0,crouch=crouch,
                aiming=(flags&CrestPlayer.MotionAim)!=0,climb=(flags&CrestPlayer.MotionClimb)!=0,
                pulled=(flags&CrestPlayer.MotionPulled)!=0,dash=(flags&CrestPlayer.MotionDash)!=0},dt);
            wasAlive=alive;
        }
        void Clean()
        {
            if(avatar){Destroy(avatar.gameObject);avatar=null;}classModule=null;currentMount=null;selected=-1;reloadWas=false;
        }
        void OnDestroy(){Clean();RestoreBody();}
    }
}

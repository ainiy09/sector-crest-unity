using UnityEngine;
using Unity.Netcode;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit
{
    // Installed explicitly in existing Player.prefab. Visual state only; no damage or movement authority.
    [DefaultExecutionOrder(110)]
    public sealed class PlayerRemoteAvatar : NetworkBehaviour
    {
        public PlayerMotionAssets assets;
        readonly NetworkVariable<Vector3> visualVelocity=new NetworkVariable<Vector3>(Vector3.zero,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> visualPitch=new NetworkVariable<float>(0,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> visualFlags=new NetworkVariable<byte>(1,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Owner);
        CrestPlayer actor;CharacterController cc;PlayerAvatar avatar;Transform currentMount;
        float nextSend,reloadAt;bool reloadWas,empty,crouching,failed;int selected=-1,previousAmmo=-1;float lastHp=100;bool originalRenderer;
        public void SetCrouchFromController(bool crouched){if(IsOwner)crouching=crouched;}
        public override void OnNetworkSpawn()
        {
            actor=GetComponent<CrestPlayer>();cc=GetComponent<CharacterController>();originalRenderer=actor&&actor.body&&actor.body.enabled;
            if(!assets)assets=PlayerMotionAssets.Load();
        }
        void LateUpdate()
        {
            if(!IsSpawned||!actor||!cc||!assets)return;
            if(IsOwner)
            {
                if(Time.unscaledTime>=nextSend)
                {
                    nextSend=Time.unscaledTime+.10f;Vector3 v=transform.InverseTransformDirection(cc.velocity);
                    visualVelocity.Value=Vector3.ClampMagnitude(v,15);visualPitch.Value=actor.view?Mathf.Clamp(Mathf.DeltaAngle(0,actor.view.transform.localEulerAngles.x),-85,85):0;
                    visualFlags.Value=(byte)((cc.isGrounded?1:0)|(new Vector2(v.x,v.z).magnitude>6?2:0)|(crouching?4:0));
                }
                return;
            }
            if(failed)return;
            if(actor.Alive&&avatar&&avatar.IsDead)Clean();
            if(actor.Alive&&!avatar)
            {
                var go=new GameObject("ThirdPersonVisual");go.transform.SetParent(transform,false);go.transform.localPosition=cc.center-Vector3.up*cc.height*.5f;
                try{avatar=go.AddComponent<PlayerAvatar>();avatar.Build(assets,cc.height);if(actor.body)actor.body.enabled=false;}
                catch(System.Exception e){Debug.LogError("PlayerKit: "+e.Message,this);Destroy(go);avatar=null;failed=true;return;}
            }
            if(!avatar)return;
            Vector3 vel=visualVelocity.Value;float hp=actor.HP.Value;
            if(!actor.Alive&&!avatar.IsDead)avatar.Kill(transform.TransformDirection(vel),vel.z<-.2f);
            if(!avatar.IsDead)
            {
                if(actor.body)actor.body.enabled=false;
                int index=Mathf.Clamp(actor.Selected.Value,0,CrestData.WeaponIds.Length-1);
                var m=transform.Find("WeaponAppearance");
                if(m&&m.gameObject.activeInHierarchy&&(m!=currentMount||index!=selected))
                {currentMount=m;selected=index;avatar.AttachWeapon(m,index);previousAmmo=-1;}
                int ammo=actor.Magazines.Count>index?actor.Magazines[index]:-1;
                if(actor.Reloading.Value&&!reloadWas){reloadAt=Time.time;empty=ammo==0;avatar.DoAction("Reload",actor.ReloadSeconds);}
                if(!actor.Reloading.Value&&previousAmmo>=0&&ammo>=0&&ammo<previousAmmo&&!reloadWas)avatar.DoAction("Fire",.15f);
                if(hp<lastHp&&!actor.Reloading.Value)avatar.DoAction("HitFront",.25f);
                avatar.SetReload(actor.Reloading.Value?Mathf.Clamp01((Time.time-reloadAt)/Mathf.Max(.1f,actor.ReloadSeconds)):-1,empty);
                previousAmmo=ammo;reloadWas=actor.Reloading.Value;lastHp=hp;
            }
            byte flags=visualFlags.Value;
            avatar.Tick(new PlayerAvatar.PoseState{localVelocity=vel,pitch=visualPitch.Value,grounded=(flags&1)!=0,sprint=(flags&2)!=0,crouch=(flags&4)!=0},Time.deltaTime);
        }
        void Clean(){if(avatar){Destroy(avatar.gameObject);avatar=null;}currentMount=null;selected=-1;previousAmmo=-1;reloadWas=false;}
        public override void OnNetworkDespawn(){Clean();if(actor&&actor.body&&!IsOwner)actor.body.enabled=originalRenderer;base.OnNetworkDespawn();}
    }
}

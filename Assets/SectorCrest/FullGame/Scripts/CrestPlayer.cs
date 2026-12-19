using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
namespace SectorCrest.FullGame
{
    public class CrestPlayer : NetworkBehaviour
    {
        public static readonly List<CrestPlayer> All=new List<CrestPlayer>();
        public static CrestPlayer Local;
        public Camera view;public AudioListener listener;public Renderer body;public Transform weapon;
        public SectorCrest.ClipPlayer iskraClips;public Transform muzzle;
        public NetworkVariable<float> HP=new NetworkVariable<float>(100),Armor=new NetworkVariable<float>(0);
        public NetworkVariable<int> Selected=new NetworkVariable<int>(0),Owned=new NetworkVariable<int>(1),AmmoMode=new NetworkVariable<int>(0),PushCharges=new NetworkVariable<int>(0),BlastCharges=new NetworkVariable<int>(0);
        public NetworkVariable<bool> Reloading=new NetworkVariable<bool>(false);
        public NetworkList<int> Magazines,Reserves,Levels;
        void Awake(){Magazines=new NetworkList<int>();Reserves=new NetworkList<int>();Levels=new NetworkList<int>();}
        CharacterController cc;AudioSource sound;Light flash;float fallAt;float pitch,vertical,fireAt,droneAt,respawnAt,stumbleUntil,reloadVisualAt,shotUntil;bool previousReload,emptyReload;int reloadCues;int visualWeapon=-1;Vector3 externalVelocity;
        public bool Alive=>IsSpawned && HP.Value>0;
        public J Gun=>CrestData.Weapon(Selected.Value);
        public int Level(int index)=>Levels.Count>index?Levels[index]:0;
        public int Capacity(int index)=>Mathf.CeilToInt(CrestData.Weapon(index)["magazine"].I()*(1+Level(2)*CrestData.Upgrade(2)["perLevel"].F()));
        public float MaxHP=>CrestData.Player["maxHp"].F(100)+Level(0)*CrestData.Upgrade(0)["perLevel"].F();
        public float MaxArmor=>CrestData.Player["maxArmor"].F(100)+Level(1)*CrestData.Upgrade(1)["perLevel"].F();
        public float ReloadSeconds=>Gun["reloadTime"].F(1)*(1-Level(3)*CrestData.Upgrade(3)["perLevel"].F());
        public override void OnNetworkSpawn()
        {
            All.Add(this);CrestCorpsePhysics.IgnoreNewActor(gameObject);flash=weapon?weapon.GetComponentInChildren<Light>(true):null;cc=GetComponent<CharacterController>();cc.enabled=IsOwner;view.gameObject.SetActive(IsOwner);listener.enabled=IsOwner;
            if(body){body.enabled=!IsOwner;var col=body.GetComponent<Collider>();if(col)col.enabled=!IsOwner;}
            sound=gameObject.AddComponent<AudioSource>();sound.playOnAwake=false;sound.spatialBlend=IsOwner?0:1;sound.maxDistance=60;
            if(IsServer)
            {
                int starter=Mathf.Max(0,System.Array.IndexOf(CrestData.WeaponIds,CrestData.Player["startWeapon"].S("iskra")));Selected.Value=starter;Owned.Value=1<<starter;
                for(int i=0;i<CrestData.WeaponIds.Length;i++){Magazines.Add(i==starter?CrestData.Weapon(i)["magazine"].I():0);Reserves.Add(i==starter?CrestData.Weapon(i)["reserve"].I():0);}for(int i=0;i<8;i++)Levels.Add(0);HP.Value=CrestData.Player["hp"].F(100);Armor.Value=CrestData.Player["armor"].F();
                if(CrestSession.Instance && CrestSession.Instance.Campaign)CrestCampaignSave.RestorePlayer(this);
            }
            if(IsOwner){Local=this;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        }
        public override void OnNetworkDespawn(){All.Remove(this);if(Local==this){Local=null;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
        void Update()
        {
            if(!IsSpawned || !CrestSession.Instance || !CrestSession.Instance.Ready)return;
            if(IsServer)
            {
                if(!Alive && Time.time>=respawnAt){HP.Value=MaxHP;Armor.Value=0;Magazines[Selected.Value]=Capacity(Selected.Value);Reserves[Selected.Value]=Mathf.Max(Reserves[Selected.Value],Gun["reserve"].I()/2);TeleportRpc(CrestMap.Start+Vector3.right*(OwnerClientId%4)*1.2f);}
                if(Alive && Level(4)>0 && Time.time>=droneAt)
                {
                    droneAt=Time.time+Mathf.Max(0.25f,1.3f-Level(4)*0.09f);var target=CrestEnemy.Nearest(transform.position,12+Level(4)*2);
                    if(target && CrestCombat.Visible(transform.position+Vector3.up,target.transform.position,this.transform)){target.Hurt(20*(1+Level(4)*0.25f),target.transform.position-transform.position,false,false);CrestSession.Instance.Line(transform.position+Vector3.up,target.transform.position,0x83aaff);}
                }
            }
            if(!IsOwner)return;
            Presentation();if(flash)flash.enabled=Time.time<shotUntil-0.09f;var k=Keyboard.current;var m=Mouse.current;if(k==null || m==null)return;
            if(k.escapeKey.wasPressedThisFrame){bool locked=Cursor.lockState==CursorLockMode.Locked;Cursor.lockState=locked?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=locked;}
            if(Cursor.lockState!=CursorLockMode.Locked){if(m.leftButton.wasPressedThisFrame && m.position.ReadValue().y<Screen.height-140){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}return;}
            if(!Alive)return;
            var look=m.delta.ReadValue()*0.10f;transform.Rotate(0,look.x,0);pitch=Mathf.Clamp(pitch-look.y,-85,85);view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Vector2 move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));move=Vector2.ClampMagnitude(move,1);
            bool ladder=false;
            foreach(var l in CrestMap.Ladders)
            {
                var p=transform.position;float distance=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(l.bottom.x,l.bottom.z));
                if(distance>0.85f || p.y<l.bottom.y-0.1f || p.y>l.top.y+1.6f)continue;
                if(k.spaceKey.wasPressedThisFrame){externalVelocity=(l.exit-l.top).normalized*CrestData.Player["ladderPushSpeed"].F(4.65f);vertical=2.15f;break;}
                float direction=move.y*(pitch>35?-1:1);cc.Move((Vector3.up*direction*CrestData.Player["ladderSpeed"].F(5.2f)+new Vector3(l.bottom.x-p.x,0,l.bottom.z-p.z)*4)*Time.deltaTime);vertical=0;ladder=true;
                if(transform.position.y>=l.top.y+0.9f && direction>0)SetPosition(l.exit+Vector3.up);if(transform.position.y<=1 && direction<0)ladder=false;break;
            }
            if(!ladder)
            {
                if(cc.isGrounded && vertical<0)vertical=-2;
                if(cc.isGrounded && k.spaceKey.wasPressedThisFrame)vertical=Mathf.Sqrt(2*CrestData.Player["gravity"].F(11.5f)*CrestData.Player["jumpHeight"].F(1.89f));
                vertical-=CrestData.Player["gravity"].F(11.5f)*Time.deltaTime;
                float speed=CrestData.Player[k.leftShiftKey.isPressed?"runSpeed":"walkSpeed"].F(5.2f)*(1+Level(6)*CrestData.Upgrade(6)["perLevel"].F());if(Time.time<stumbleUntil)speed*=0.35f;
                cc.Move((transform.right*move.x*speed+transform.forward*move.y*speed+Vector3.up*vertical+externalVelocity)*Time.deltaTime);
            }
            externalVelocity=Vector3.MoveTowards(externalVelocity,Vector3.zero,20*Time.deltaTime);
            if(transform.position.y<-12 && Time.time>=fallAt){fallAt=Time.time+0.5f;FallRpc();}
            if(k.rKey.wasPressedThisFrame)ReloadRpc();if(k.qKey.wasPressedThisFrame)AmmoModeRpc();
            float wheel=m.scroll.ReadValue().y;if(wheel!=0)CycleRpc(wheel>0?1:-1);
            Key[] numberKeys={Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6,Key.Digit7,Key.Digit8,Key.Digit9,Key.Digit0};for(int i=0;i<numberKeys.Length;i++)if(k[numberKeys[i]].wasPressedThisFrame)SelectRpc(i);
            if(k.eKey.wasPressedThisFrame)InteractRpc();
            if(m.leftButton.isPressed && Time.time>=fireAt && !Reloading.Value && Magazines.Count>Selected.Value && Magazines[Selected.Value]>0){fireAt=Time.time+Gun["shotInterval"].F(0.2f);FireRpc(view.transform.forward);}
        }
        void Presentation()
        {
            var appearance=GetComponent<CrestWeaponAppearance>();bool restored=appearance && appearance.Ready;
            if(!restored && (!weapon || !iskraClips))return;
            int selected=Selected.Value;bool iskra=selected==0;
            // Keep the old 0.3 view only until the explicit visual-library setup has completed.
            if(!restored && visualWeapon!=selected){visualWeapon=selected;iskraClips.Sample("Idle",0);}
            if(Reloading.Value && !previousReload){reloadVisualAt=Time.time;emptyReload=Magazines[selected]==0;reloadCues=0;if(!restored)iskraClips.Play(Magazines[selected]==0?"ReloadEmpty":"Reload",false,ReloadSeconds,true);}
            if(Reloading.Value && selected==0)
            {
                float phase=(Time.time-reloadVisualAt)/Mathf.Max(0.01f,ReloadSeconds);float[] times={0.13f,0.76f,0.82f,0.9f};string[] clips={"v611-mag-out","v611-mag-in","v611-bolt-back","v611-bolt-release"};
                for(int i=0;i<4;i++)if((reloadCues&(1<<i))==0 && phase>=times[i]){reloadCues|=1<<i;if(i<2 || emptyReload){var clip=Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/weapons/iskra/"+clips[i]);if(clip)sound.PlayOneShot(clip,0.6f);}}
            }
            if(!restored && previousReload && !Reloading.Value)iskraClips.Sample("Idle",0);
            previousReload=Reloading.Value;
            if(!restored && !Reloading.Value && Time.time>shotUntil){if(Magazines.Count>selected && Magazines[selected]==0)iskraClips.Sample("FireEmpty",1);else iskraClips.Sample("Idle",0);}
        }
        public void Hurt(float damage,bool enemyDamage=true)
        {
            if(!IsServer || !Alive)return;if(enemyDamage && CrestSession.Instance)damage*=CrestSession.Instance.Difficulty["damage"].F(1);damage*=1-Level(7)*CrestData.Upgrade(7)["perLevel"].F();float absorb=Mathf.Min(Armor.Value,damage*CrestData.Player["armorAbsorbFraction"].F(0.65f));Armor.Value-=absorb;HP.Value=Mathf.Max(0,HP.Value-damage+absorb);
            if(HP.Value<=0){StopAllCoroutines();Reloading.Value=false;respawnAt=Time.time+CrestData.Load("config/network.json")["respawnSeconds"].F(4);}
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void FallRpc(){if(transform.position.y<-10)Hurt(99999);}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void SelectRpc(int index){Select(index);}
        void Select(int index)
        {if(!Alive || index<0 || index>=CrestData.WeaponIds.Length || (Owned.Value&(1<<index))==0)return;StopAllCoroutines();Reloading.Value=false;Selected.Value=index;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void CycleRpc(int step)
        {for(int i=1;i<=CrestData.WeaponIds.Length;i++){int index=(Selected.Value+step*i+CrestData.WeaponIds.Length*2)%CrestData.WeaponIds.Length;if((Owned.Value&(1<<index))!=0){Select(index);return;}}}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void AmmoModeRpc(){AmmoMode.Value=(AmmoMode.Value+1)%3;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void InteractRpc(){if(Alive)CrestSession.Instance.Interact(this);}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void ReloadRpc(){if(Alive && !Reloading.Value && Magazines[Selected.Value]<Capacity(Selected.Value) && Reserves[Selected.Value]>0)StartCoroutine(Reload());}
        IEnumerator Reload(){Reloading.Value=true;int index=Selected.Value;yield return new WaitForSeconds(ReloadSeconds);if(!Alive)yield break;int add=Mathf.Min(Capacity(index)-Magazines[index],Reserves[index]);Magazines[index]+=add;Reserves[index]-=add;Reloading.Value=false;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void FireRpc(Vector3 direction)
        {
            if(!Alive || Reloading.Value || Magazines[Selected.Value]<=0 || Time.time<serverFireAt || !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.z) || direction.sqrMagnitude<0.5f)return;
            direction.Normalize();serverFireAt=Time.time+Gun["shotInterval"].F(0.2f);Magazines[Selected.Value]--;int charge=0;
            if(AmmoMode.Value==1 && PushCharges.Value>0){PushCharges.Value--;charge=1;}if(AmmoMode.Value==2 && BlastCharges.Value>0){BlastCharges.Value--;charge=2;}
            CrestCombat.Fire(this,transform.position+Vector3.up*0.65f,direction,charge);
            ShotRpc(Selected.Value,Magazines[Selected.Value]==0);
        }
        float serverFireAt;
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]void ShotRpc(int index,bool lastRound)
        {
            var appearance=GetComponent<CrestWeaponAppearance>();if(appearance && appearance.Ready)appearance.Fire(lastRound);
            if(IsOwner && (!appearance || !appearance.Ready) && iskraClips){iskraClips.Play(lastRound?"FireEmpty":"Fire",false,0.14f,true);shotUntil=Time.time+0.14f;}
            var clip=CrestAudio.Shot(index);
            if(clip)sound.PlayOneShot(clip,0.6f);
        }
        [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]public void ImpulseRpc(Vector3 impulse,float slow=0){externalVelocity+=impulse;stumbleUntil=Mathf.Max(stumbleUntil,Time.time+slow);}
        [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]public void TeleportRpc(Vector3 position){SetPosition(position);pitch=0;vertical=0;}
        void SetPosition(Vector3 position){cc.enabled=false;transform.position=position;cc.enabled=true;GetComponent<SectorCrest.OwnerNetworkTransform>().Teleport(position,transform.rotation,transform.localScale);}
        public bool Collect(int kind,int index)
        {
            if(!IsServer || !Alive)return false;
            switch(kind)
            {
                case 1:if(HP.Value>=MaxHP)return false;HP.Value=Mathf.Min(MaxHP,HP.Value+35);return true;
                case 2:if(Armor.Value>=MaxArmor)return false;Armor.Value=Mathf.Min(MaxArmor,Armor.Value+40);return true;
                case 3:Reserves[Selected.Value]=Mathf.Min(Gun["reserve"].I()*2,Reserves[Selected.Value]+Capacity(Selected.Value)*3);return true;
                case 4:StopAllCoroutines();Reloading.Value=false;index=Mathf.Clamp(index,0,CrestData.WeaponIds.Length-1);Owned.Value|=1<<index;Magazines[index]=Capacity(index);Reserves[index]=Mathf.Min(CrestData.Weapon(index)["reserve"].I()*2,Reserves[index]+CrestData.Weapon(index)["reserve"].I());Selected.Value=index;return true;
                case 5:if(index<0 || index>=8 || Level(index)>=CrestData.Upgrade(index)["max"].I())return false;Levels[index]++;if(index==0)HP.Value=Mathf.Min(MaxHP,HP.Value+CrestData.Upgrade(index)["perLevel"].F());if(index==1)Armor.Value=Mathf.Min(MaxArmor,Armor.Value+CrestData.Upgrade(index)["perLevel"].F());if(index==2){int add=Mathf.Min(Capacity(Selected.Value)-Magazines[Selected.Value],Reserves[Selected.Value]);Magazines[Selected.Value]+=add;Reserves[Selected.Value]-=add;}return true;
                case 6:PushCharges.Value=Mathf.Min(CrestData.Load("config/ammo/push.json")["maxCharges"].I(36),PushCharges.Value+CrestData.Load("config/ammo/push.json")["count"].I(18));return true;
                case 7:BlastCharges.Value=Mathf.Min(CrestData.Load("config/ammo/blast.json")["maxCharges"].I(24),BlastCharges.Value+CrestData.Load("config/ammo/blast.json")["count"].I(12));return true;
            }return false;
        }
    }
}

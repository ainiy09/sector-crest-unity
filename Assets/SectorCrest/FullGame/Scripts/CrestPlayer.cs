using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
namespace SectorCrest.FullGame
{
    public partial class CrestPlayer : NetworkBehaviour
    {
        public static readonly List<CrestPlayer> All=new List<CrestPlayer>();
        public static CrestPlayer Local;
        public NetworkVariable<int> Frags=new NetworkVariable<int>(0),Deaths=new NetworkVariable<int>(0);
        public NetworkVariable<float> Dealt=new NetworkVariable<float>(0);
        public Camera view;public AudioListener listener;public Renderer body;public Transform weapon;
        public SectorCrest.ClipPlayer iskraClips;public Transform muzzle;
        public NetworkVariable<float> HP=new NetworkVariable<float>(100),Armor=new NetworkVariable<float>(0);
        public NetworkVariable<double> RespawnProtectedUntil=new NetworkVariable<double>(0);
        public float RespawnProtectionSeconds=>Unity.Netcode.NetworkManager.Singleton?Mathf.Max(0,(float)(RespawnProtectedUntil.Value-Unity.Netcode.NetworkManager.Singleton.ServerTime.Time)):0;
        public NetworkVariable<int> Selected=new NetworkVariable<int>(0),Owned=new NetworkVariable<int>(1),AmmoMode=new NetworkVariable<int>(0),PushCharges=new NetworkVariable<int>(0),BlastCharges=new NetworkVariable<int>(0);
        public NetworkVariable<bool> Reloading=new NetworkVariable<bool>(false);
        // Server owns the battery; send only whole-percent changes, not a float each frame.
        public NetworkVariable<bool> FlashlightOn=new NetworkVariable<bool>(false);
        public NetworkVariable<byte> FlashlightPercent=new NetworkVariable<byte>(100);
        public NetworkVariable<float> FlashlightPitch=new NetworkVariable<float>(0);
        const float FlashlightDrainSeconds=90f,FlashlightRechargeSeconds=120f;
        const float FlashlightMinCharge=.05f,FlashlightPitchInterval=.125f;
        double flashlightCharge=1;
        float flashlightNextToggle,flashlightNextPitch,flashlightServerNextPitch,flashlightLastPitch,flashlightVisualPitch;
        Light flashlight;
        void TickFlashlight()
        {
            if(!Alive && FlashlightOn.Value)FlashlightOn.Value=false;
            flashlightCharge=System.Math.Max(0d,System.Math.Min(1d,flashlightCharge+(FlashlightOn.Value?-1d/FlashlightDrainSeconds:1d/FlashlightRechargeSeconds)*Time.deltaTime));
            if(flashlightCharge<1e-8 && FlashlightOn.Value){flashlightCharge=0;FlashlightOn.Value=false;}
            int wholePercent=(int)System.Math.Floor(flashlightCharge*100d+1e-6);
            byte percent=(byte)Mathf.Clamp(FlashlightOn.Value?Mathf.Max(1,wholePercent):wholePercent,0,100);
            if(FlashlightPercent.Value!=percent)FlashlightPercent.Value=percent;
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        void ToggleFlashlightRpc(float aimPitch)
        {
            if(!Alive || !CrestSession.Instance || !CrestSession.Instance.Ready || Time.unscaledTime<flashlightNextToggle)return;
            flashlightNextToggle=Time.unscaledTime+.15f;
            if(FlashlightOn.Value){FlashlightOn.Value=false;return;}
            if(flashlightCharge+1e-8<FlashlightMinCharge || !float.IsFinite(aimPitch))return;
            FlashlightPitch.Value=Mathf.Clamp(aimPitch,-85f,85f);
            FlashlightOn.Value=true;
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        void FlashlightAimRpc(float aimPitch)
        {
            if(!Alive || !FlashlightOn.Value || !float.IsFinite(aimPitch) || Time.unscaledTime<flashlightServerNextPitch)return;
            flashlightServerNextPitch=Time.unscaledTime+.08f;
            FlashlightPitch.Value=Mathf.Clamp(aimPitch,-85f,85f);
        }
        void FlashlightInput(Keyboard keyboard)
        {
            if(keyboard.fKey.wasPressedThisFrame)ToggleFlashlightRpc(pitch);
            if(FlashlightOn.Value && Time.unscaledTime>=flashlightNextPitch)
            {
                flashlightNextPitch=Time.unscaledTime+FlashlightPitchInterval;
                if(Mathf.Abs(pitch-flashlightLastPitch)>=1f || Mathf.Abs(pitch-FlashlightPitch.Value)>=1f)
                {flashlightLastPitch=pitch;FlashlightAimRpc(pitch);}
            }
        }
        void LateUpdate()
        {
            TickMotionPresentation();UpdateMotionCamera();
            bool active=IsSpawned && IsClient && Alive && CrestSession.Instance && CrestSession.Instance.Ready && FlashlightOn.Value && view;
            if(!active){if(flashlight)flashlight.enabled=false;return;}
            if(!flashlight)
            {
                var lamp=new GameObject("Player flashlight");lamp.transform.SetParent(transform,false);
                flashlight=lamp.AddComponent<Light>();flashlight.enabled=false;
                flashlight.type=LightType.Spot;flashlight.color=new Color(.94f,.97f,1f);
                flashlight.range=20f;flashlight.spotAngle=68f;flashlight.innerSpotAngle=32f;flashlight.intensity=18f;
                // At most four spotlights in a match; hard shadows, URP controls the shadow atlas.
                flashlight.shadows=LightShadows.Hard;flashlight.shadowResolution=UnityEngine.Rendering.LightShadowResolution.Low;
                flashlight.shadowBias=.08f;flashlight.shadowNormalBias=.20f;
                flashlight.shadowNearPlane=.06f;flashlightVisualPitch=FlashlightPitch.Value;
            }
            Quaternion rotation;
            if(IsOwner)rotation=view.transform.rotation;
            else
            {
                flashlightVisualPitch=Mathf.LerpAngle(flashlightVisualPitch,FlashlightPitch.Value,1f-Mathf.Exp(-16f*Time.deltaTime));
                rotation=transform.rotation*Quaternion.Euler(flashlightVisualPitch,0,0);
            }
            flashlight.transform.SetPositionAndRotation(view.transform.position+rotation*new Vector3(0,.12f,.22f),rotation);
            // Fade only at the very end; the nominal runtime remains 90 seconds.
            flashlight.intensity=18f*Mathf.Lerp(.30f,1f,Mathf.Clamp01(FlashlightPercent.Value/8f));
            flashlight.enabled=true;
        }
        public NetworkList<int> Magazines,Reserves,Levels;
        void Awake(){Magazines=new NetworkList<int>();Reserves=new NetworkList<int>();Levels=new NetworkList<int>();}
        CharacterController cc;AudioSource sound;Light flash;float fallAt;float pitch,vertical,fireAt,droneAt,respawnAt,stumbleUntil,reloadVisualAt,shotUntil;bool previousReload,emptyReload;int reloadCues;
        static readonly string[] reloadParts={"release","out","seat","check"};
        float[] audioMarks;
        [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]
        public void PickupSoundRpc(int kind){
            string item=kind==1?"medkit":kind==2?"armor":kind==4?"weapon":kind==5?null:"ammo";
            if(item!=null)CrestSoundBank.Play("pickup_"+item,transform.position,.42f,true);
        }
        int visualWeapon=-1;Vector3 externalVelocity;
        public bool Alive=>IsSpawned && HP.Value>0;
        // Presentation only; server verifies secondary requests independently.
        public bool IsAiming {get;private set;}
        public float SecondaryCharge01 {get;private set;}
        public bool SecondaryBusy=>clientSecondarySlot>=0;
        int clientSecondarySlot=-1,serverSecondarySlot=-1;
        float clientSecondaryStarted,clientSecondaryNext,serverSecondaryStarted,serverSecondaryLease,serverSecondaryNext;
        Vector3 serverSecondaryDirection;
        readonly Dictionary<int,float> secondaryReadyAt=new Dictionary<int,float>();
        bool SecondaryReady(int slot)=>!secondaryReadyAt.TryGetValue(slot,out float ready) || Time.time>=ready;
        bool serverBeamStarted;
        const byte SecondaryPress=0,SecondaryHold=1,SecondaryRelease=2,SecondaryCancel=3;
        static string WeaponId(int slot)=>slot>=0 && slot<CrestData.WeaponIds.Length?CrestData.WeaponIds[slot]:"";
        static bool AdsWeapon(string id)=>id=="iskra" || id=="shmel" || id=="impuls" || id=="razlom" || id=="vihr" || id=="relsa";
        static bool HoldSecondary(string id)=>id=="relsa" || id=="plazmator";
        static bool TapSecondary(string id)=>id=="grom" || id=="kriostaz" || id=="grozovoy-kontur" || id=="granit";
        static bool ValidAim(Vector3 d)=>float.IsFinite(d.x) && float.IsFinite(d.y) && float.IsFinite(d.z) && d.sqrMagnitude>.5f && d.sqrMagnitude<2f;
        bool ValidSecondarySlot(int slot)=>IsServer && Alive && (!Survival||TalentCombatPhase) && !Reloading.Value && slot==Selected.Value && slot>=0 && slot<CrestData.WeaponIds.Length && slot<Magazines.Count && (Owned.Value&(1<<slot))!=0;
        J Secondary(int slot)=>CrestData.Weapon(slot)["secondary"];
        static int Cost(J data)=>Mathf.Clamp(data["cost"].I(2),1,12);
        void CancelServerSecondary(){if(IsServer && serverBeamStarted)serverFireAt=Mathf.Max(serverFireAt,Time.time+.35f);serverSecondarySlot=-1;serverBeamStarted=false;}
        void CancelLocalSecondary()
        {
            IsAiming=false;SecondaryCharge01=0;
            if(clientSecondarySlot<0)return;
            int slot=clientSecondarySlot;clientSecondarySlot=-1;
            if(IsSpawned && IsOwner)SecondaryInputRpc(slot,SecondaryCancel,Vector3.zero);
        }
        void UpdateLocalSecondary(Mouse m,bool cancel)
        {
            int slot=Selected.Value;string id=WeaponId(slot);
            IsAiming=!cancel && !Reloading.Value && AdsWeapon(id) && m.rightButton.isPressed;
            if(cancel || Reloading.Value){CancelLocalSecondary();return;}
            if(clientSecondarySlot>=0 && clientSecondarySlot!=slot)CancelLocalSecondary();
            if(m.rightButton.wasPressedThisFrame && (HoldSecondary(id) || TapSecondary(id)) && clientSecondarySlot<0)
            {
                if(HoldSecondary(id) && slot<Magazines.Count && Magazines[slot]>=Cost(Secondary(slot))){clientSecondarySlot=slot;clientSecondaryStarted=Time.time;clientSecondaryNext=Time.unscaledTime+.10f;}
                SecondaryInputRpc(slot,SecondaryPress,view.transform.forward);
            }
            if(clientSecondarySlot<0){SecondaryCharge01=0;return;}
            if(!m.rightButton.isPressed)
            {
                int released=clientSecondarySlot;clientSecondarySlot=-1;SecondaryCharge01=0;
                SecondaryInputRpc(released,SecondaryRelease,view.transform.forward);return;
            }
            SecondaryCharge01=Mathf.Clamp01((Time.time-clientSecondaryStarted)/Mathf.Max(.08f,Secondary(slot)["chargeSeconds"].F(.6f)));
            if(Time.unscaledTime>=clientSecondaryNext){clientSecondaryNext=Time.unscaledTime+.10f;SecondaryInputRpc(slot,SecondaryHold,view.transform.forward);}
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        void SecondaryInputRpc(int slot,byte command,Vector3 direction)
        {
            if(command==SecondaryCancel){if(serverSecondarySlot==slot)CancelServerSecondary();return;}
            if(!ValidSecondarySlot(slot) || !ValidAim(direction)){if(serverSecondarySlot==slot)CancelServerSecondary();return;}
            string id=WeaponId(slot);var cfg=Secondary(slot);int cost=Cost(cfg);
            if(command==SecondaryPress)
            {
                if(serverSecondarySlot>=0 || Time.time<serverFireAt || !SecondaryReady(slot) || Magazines[slot]<cost)return;
                if(TapSecondary(id)){FireSecondaryTap(slot,id,direction.normalized,cfg);return;}
                if(!HoldSecondary(id))return;
                serverSecondarySlot=slot;serverSecondaryStarted=Time.time;serverSecondaryLease=Time.unscaledTime+.50f;serverSecondaryNext=Time.time;
                serverSecondaryDirection=direction.normalized;serverBeamStarted=false;return;
            }
            if(serverSecondarySlot!=slot)return;
            if(Time.unscaledTime>serverSecondaryLease){CancelServerSecondary();return;}
            if(command==SecondaryHold)
            {serverSecondaryDirection=direction.normalized;serverSecondaryLease=Time.unscaledTime+.50f;return;}
            if(command==SecondaryRelease)
            {
                float held=Time.time-serverSecondaryStarted;CancelServerSecondary();
                if(id=="relsa" && held>=cfg["chargeSeconds"].F(.65f) && Time.time>=serverFireAt && Magazines[slot]>=cost)
                    FireSecondaryTap(slot,id,direction.normalized,cfg);
            }
        }
        void TickSecondary()
        {
            int slot=serverSecondarySlot;if(slot<0)return;
            if(!ValidSecondarySlot(slot) || Time.unscaledTime>serverSecondaryLease){CancelServerSecondary();return;}
            string id=WeaponId(slot);var cfg=Secondary(slot);int cost=Cost(cfg);
            if(Magazines[slot]<cost){CancelServerSecondary();return;}
            if(Time.time<serverSecondaryNext)return;
            Vector3 at=transform.position+Vector3.up*.65f;
            if(id=="relsa")
            {
                serverSecondaryNext=Time.time+.10f;
                CrestSession.Instance.Effect(196,at,serverSecondaryDirection,0x90f7d0,.14f,.35f);return;
            }
            if(id!="plazmator"){CancelServerSecondary();return;}
            if(Time.time-serverSecondaryStarted<cfg["chargeSeconds"].F(.22f))return;
            if(Time.time<serverFireAt)return;
            float tick=Mathf.Clamp(cfg["tickSeconds"].F(.14f),.08f,.50f);serverSecondaryNext=Time.time+tick;serverFireAt=serverSecondaryNext;
            Magazines[slot]-=cost;autoAt=Time.time+.20f;
            Vector3 end;byte surface;Vector3 contact;Bloom(false);TalentBeginAttack(false);
            try{end=CrestCombat.SecondaryBeam(this,at,serverSecondaryDirection,cfg,out surface,out contact);}finally{TalentEndAttack();}
            if(!serverBeamStarted)
            {serverBeamStarted=true;ShotRpc(slot,Magazines[slot]==0,serverSecondaryDirection,System.Array.Empty<Vector3>(),surface,contact,6);}
            CrestSession.Instance.Effect(194,at,end,unchecked((int)NetworkObjectId),tick+.055f,.04f);
            if(Magazines[slot]<cost){serverFireAt=Time.time+Mathf.Max(tick,cfg["cooldown"].F(.35f));CancelServerSecondary();}
        }
        void FireSecondaryTap(int slot,string id,Vector3 direction,J cfg)
        {
            int cost=Cost(cfg);if(!ValidSecondarySlot(slot) || Magazines[slot]<cost || Time.time<serverFireAt || !SecondaryReady(slot))return;
            Bloom(AdsWeapon(id));Magazines[slot]-=cost;float cd=Mathf.Max(.15f,cfg["cooldown"].F(1f));secondaryReadyAt[slot]=Time.time+cd;
            // Long utility cooldowns do not disable ordinary fire or switching to the other weapon.
            serverFireAt=Time.time+Mathf.Max(Gun["shotInterval"].F(.2f),id=="grom" || id=="relsa"?cd:.36f);autoAt=Time.time+.20f;
            Vector3 from=transform.position+Vector3.up*.65f;Vector3[] endpoints=System.Array.Empty<Vector3>();byte surface=0;Vector3 contact=from;int mode=0;
            TalentBeginAttack(false);try{switch(id)
            {
                case "grom":
                    mode=1;var a=CrestCombat.Fire(this,from,direction,0,out surface,out contact);
                    var b=CrestCombat.Fire(this,from,direction,0,out byte secondSurface,out Vector3 secondContact);
                    endpoints=new Vector3[a.Length+b.Length];System.Array.Copy(a,endpoints,a.Length);System.Array.Copy(b,0,endpoints,a.Length,b.Length);
                    if(surface==0){surface=secondSurface;contact=secondContact;}break;
                case "relsa":
                    mode=2;endpoints=CrestCombat.Fire(this,from,direction,0,out surface,out contact,cfg["damageScale"].F(1.7f));
                    if(endpoints.Length>0)CrestSession.Instance.Effect(191,from,endpoints[0],0x90f7d0,.22f,.04f);break;
                case "kriostaz":
                    mode=3;CrestSecondaryZone.Spawn(this,CrestSecondaryZone.GroundPoint(transform.position),true,cfg,0);break;
                case "grozovoy-kontur":
                    mode=4;CrestCombat.SecondaryStorm(this,from,cfg);break;
                case "granit":
                    mode=5;endpoints=CrestCombat.Fire(this,from,direction,0,out surface,out contact,1,true);break;
            }
            }finally{TalentEndAttack();}
            ShotRpc(slot,Magazines[slot]==0,direction,endpoints,surface,contact,mode);
        }
        // Capture belongs to the server. No owner RPC can change it; camera/weapon
        // controls remain available while movement input and jumping are suppressed.
        public NetworkVariable<ulong> HookCaptor=new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<Vector3> HookAnchor=new NetworkVariable<Vector3>(Vector3.zero);
        public NetworkVariable<float> HookPullSpeed=new NetworkVariable<float>(6.65f);
        public NetworkVariable<float> HookStopDistance=new NetworkVariable<float>(1.55f);
        public bool IsHookCaptured=>IsSpawned && HookCaptor.Value!=ulong.MaxValue;
        public ulong HookCapturerId=>HookCaptor.Value;
        internal bool TryHookCapture(CrestEnemy enemy,float speed,float stopDistance)
        {
            if(!IsServer || !Alive || !enemy || !enemy.Alive || IsHookCaptured)return false;
            HookPullSpeed.Value=Mathf.Max(.1f,speed);
            HookStopDistance.Value=Mathf.Max(.65f,stopDistance);
            HookAnchor.Value=enemy.transform.position;
            HookCaptor.Value=enemy.NetworkObjectId;
            return true;
        }
        internal void RefreshHookAnchor(CrestEnemy enemy)
        {
            if(IsServer && IsSpawned && enemy && HookCaptor.Value==enemy.NetworkObjectId)
                HookAnchor.Value=enemy.transform.position;
        }
        internal void ReleaseHook(CrestEnemy enemy)
        {
            if(IsServer && IsSpawned && enemy && HookCaptor.Value==enemy.NetworkObjectId)
                HookCaptor.Value=ulong.MaxValue;
        }
        internal void HookCapsule(out Vector3 a,out Vector3 b,out float radius)
        {
            var c=cc?cc:GetComponent<CharacterController>();
            if(!c){a=transform.position+Vector3.down*.5f;b=transform.position+Vector3.up*.5f;radius=.34f;return;}
            Vector3 scale=transform.lossyScale;
            radius=c.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float half=Mathf.Max(0,c.height*.5f*Mathf.Abs(scale.y)-radius);
            Vector3 center=c.transform.TransformPoint(c.center);
            a=center-c.transform.up*half;b=center+c.transform.up*half;
        }
        void ApplyHookPull()
        {
            if(!cc || !cc.enabled)return;
            rung=-1;transfer=0;LadderHint=null;externalVelocity=Vector3.zero;
            if(cc.isGrounded)vertical=-2;
            else vertical=Mathf.Min(0,vertical)-CrestData.Player["gravity"].F(11.5f)*1.78f*Time.deltaTime;
            Vector3 delta=Vector3.ProjectOnPlane(HookAnchor.Value-transform.position,Vector3.up);
            float travel=Mathf.Min(Mathf.Max(0,delta.magnitude-HookStopDistance.Value),HookPullSpeed.Value*Time.deltaTime);
            cc.Move((delta.sqrMagnitude>.00001f?delta.normalized*travel:Vector3.zero)+Vector3.up*vertical*Time.deltaTime);
        }

        public J Gun=>CrestData.Weapon(Selected.Value);
        public int Level(int index)=>Levels.Count>index?Levels[index]:0;
        public int Capacity(int index)=>Mathf.CeilToInt(CrestData.Weapon(index)["magazine"].I()*(1+Level(2)*CrestData.Upgrade(2)["perLevel"].F())*(Survival&&Role.Value==0?1+.06f*Talent(1,0):1));
        public float MaxHP=>(Survival?healthBase[Mathf.Clamp(Role.Value,0,5)]:CrestData.Player["maxHp"].F(100))+Level(0)*CrestData.Upgrade(0)["perLevel"].F()+(Survival?(Role.Value==0?8*Talent(2,0):Role.Value==1?10*Talent(0,1):0):0);
        public float MaxArmor=>(Survival?armorMax[Mathf.Clamp(Role.Value,0,5)]:CrestData.Player["maxArmor"].F(100))+Level(1)*CrestData.Upgrade(1)["perLevel"].F()+(Survival&&Role.Value==1?15*Talent(0,0):0);
        public float ReloadSeconds=>Gun["reloadTime"].F(1)*(Survival?Mathf.Max(1f/1.75f,(1-Level(3)*CrestData.Upgrade(3)["perLevel"].F())/(Role.Value==0?1.10f+.02f*Momentum:1)):1-Level(3)*CrestData.Upgrade(3)["perLevel"].F());
        public override void OnNetworkSpawn()
        {
            All.Add(this);CrestCorpsePhysics.IgnoreNewActor(gameObject);flash=weapon?weapon.GetComponentInChildren<Light>(true):null;if(flash)flash.enabled=false;cc=GetComponent<CharacterController>();cc.enabled=IsOwner;view.gameObject.SetActive(IsOwner);listener.enabled=IsOwner;
            if(body){body.enabled=!IsOwner;var col=body.GetComponent<Collider>();if(col)col.enabled=!IsOwner;}
            sound=gameObject.AddComponent<AudioSource>();sound.playOnAwake=false;sound.spatialBlend=IsOwner?0:1;sound.maxDistance=60;
            if(IsServer)
            {
                if(Survival)TalentValidate();
                flashlightCharge=1d;FlashlightOn.Value=false;FlashlightPercent.Value=100;FlashlightPitch.Value=0;
                flashlightNextToggle=flashlightServerNextPitch=0;
                int starter=Mathf.Max(0,System.Array.IndexOf(CrestData.WeaponIds,CrestData.Player["startWeapon"].S("iskra")));Selected.Value=starter;Owned.Value=1<<starter;
                for(int i=0;i<CrestData.WeaponIds.Length;i++){Magazines.Add(i==starter?Capacity(i):0);Reserves.Add(i==starter?CrestData.Weapon(i)["reserve"].I():0);}for(int i=0;i<8;i++)Levels.Add(0);HP.Value=CrestData.Player["hp"].F(100);Armor.Value=CrestData.Player["armor"].F();
                if(CrestSession.Instance && CrestSession.Instance.Campaign)CrestCampaignSave.RestorePlayer(this);
            }
            if(IsServer && Survival){InitRole(Mathf.Clamp(Role.Value,0,5));fieldInitialized=true;}
            if(IsOwner){Local=this;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
            InitMotionPresentation();
        }
        public override void OnNetworkDespawn(){DisposeMotionPresentation();if(flashlight){flashlight.enabled=false;Destroy(flashlight.gameObject);flashlight=null;}clientSecondarySlot=-1;IsAiming=false;SecondaryCharge01=0;CancelServerSecondary();All.Remove(this);if(Local==this){Local=null;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
        bool audioReload;
        float audioStart;
        int audioIndex;
        void SyncReloadAudio(){
            int selected=Selected.Value;
            if(!Reloading.Value || !Alive){audioReload=false;return;}
            if(selected<0 || selected>=CrestData.WeaponIds.Length || Magazines.Count<=selected)return;
            if(!audioReload || audioIndex!=selected){
                audioReload=true;audioIndex=selected;audioStart=Time.time;reloadCues=0;
                audioMarks=CrestReloadMotion.For(CrestData.WeaponIds[selected]).AudioMarks();
            }
            if(Reloading.Value && audioMarks!=null)
            {
                float phase=(Time.time-audioStart)/Mathf.Max(0.01f,ReloadSeconds);float[] times=audioMarks;string[] clips={"v611-mag-out","v611-mag-in","v611-bolt-back","v611-bolt-release"};
                for(int i=0;i<4;i++)if((reloadCues&(1<<i))==0 && phase>=times[i]){reloadCues|=1<<i;if(!CrestSoundBank.Play(CrestData.WeaponIds[selected]+"_reload_"+reloadParts[i],transform.position,.32f,IsOwner) && selected==0 && (i<2 || Magazines[selected]==0)){var clip=Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/weapons/iskra/"+clips[i]);if(clip)sound.PlayOneShot(clip,0.6f);}}
            }
        }
        void Update()
        {
            if(!IsSpawned || !CrestSession.Instance || !CrestSession.Instance.Ready){if(IsOwner){CancelLocalSecondary();TalentCancelThrowableInput();}if(IsServer)CancelServerSecondary();return;}
            if(IsServer)
            {
                // Defensive cleanup for an owner disconnect/despawn during a capture.
                if(IsHookCaptured && !CrestEnemy.All.Exists(e=>e && e.Alive && e.NetworkObjectId==HookCaptor.Value &&
                    e.HookPhase.Value==CrestEnemy.HookLatched && e.HookVictimId.Value==NetworkObjectId))
                    HookCaptor.Value=ulong.MaxValue;
                if(!Survival && !Alive && Time.time>=respawnAt){HookCaptor.Value=ulong.MaxValue;HP.Value=MaxHP;Armor.Value=0;RespawnProtectedUntil.Value=Unity.Netcode.NetworkManager.Singleton.ServerTime.Time+2.5;Magazines[Selected.Value]=Capacity(Selected.Value);Reserves[Selected.Value]=Mathf.Max(Reserves[Selected.Value],Gun["reserve"].I()/2);TeleportRpc(CrestMap.Start+Vector3.right*(OwnerClientId%4)*1.2f);}
                TickFlashlight();TickSecondary();TalentTick();TalentCombatTick();TalentThrowableTick();
                // Also handles selecting an empty weapon and picking up reserve ammo.
                int slot=Selected.Value;
                if(Alive && !Reloading.Value && Time.time>=autoAt && slot>=0 &&
                    slot<Magazines.Count && slot<Reserves.Count && Magazines[slot]==0 && Reserves[slot]>0)
                    BeginReload();
                if(Alive && (!Survival||TalentCombatPhase) && !TalentReplacesLegacyDrone && Level(4)>0 && Time.time>=droneAt)
                {
                    droneAt=Time.time+Mathf.Max(0.25f,1.3f-Level(4)*0.09f);var target=CrestEnemy.Nearest(transform.position,12+Level(4)*2);
                    if(target && CrestCombat.Visible(transform.position+Vector3.up,target.transform.position,this.transform)){CrestTalentCombat.Device(()=>target.Hurt(20*(1+Level(4)*0.25f),target.transform.position-transform.position,false,false,source:this));CrestSession.Instance.Effect(CrestDeviceArt.DroneCue,transform.position+Vector3.up,target.transform.position,unchecked((int)NetworkObjectId),.065f,.03f);}
                }
            }
            SyncReloadAudio();
            FieldTick();
            TickDronePresentation();
            if(!IsOwner)return;
            // Continue the pull even if a lab panel or cursor unlock pauses input.
            if(Alive && IsHookCaptured)ApplyHookPull();
            if(CrestAILab.Current && CrestAILab.Current.Inspecting){CancelLocalSecondary();TalentCancelThrowableInput();return;}
            Presentation();if(flash)flash.enabled=false;var k=Keyboard.current;var m=Mouse.current;if(k==null || m==null){CancelLocalSecondary();TalentCancelThrowableInput();return;}
            if(ShopInput(k)){CancelLocalSecondary();TalentCancelThrowableInput();return;}
            if(k.escapeKey.wasPressedThisFrame){CancelLocalSecondary();TalentCancelThrowableInput();bool locked=Cursor.lockState==CursorLockMode.Locked;Cursor.lockState=locked?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=locked;return;}
            if(Cursor.lockState!=CursorLockMode.Locked){CancelLocalSecondary();TalentCancelThrowableInput();if(CrestAILab.Current && m.leftButton.wasPressedThisFrame && m.position.ReadValue().y<Screen.height-140){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}return;}
            if(!Alive || Defeated){CancelLocalSecondary();TalentCancelThrowableInput();return;}
            UpdateCrouchMotion(k);
            if(Survival && k.vKey.wasPressedThisFrame && (Role.Value==4||!IsHookCaptured))SkillRpc(transform.forward);
            if(Survival){TalentAuxInput(k);TalentUltInput(k);}
            if(Survival && Time.time<dashEnd){
                CancelLocalSecondary();TalentCancelThrowableInput();
                cc.Move(dashVector*Mathf.Min(Time.deltaTime,Mathf.Max(0,dashRemaining)));
                dashRemaining-=Time.deltaTime;return;
            }
            var look=m.delta.ReadValue()*0.10f*(IsAiming?.72f:1f);transform.Rotate(0,look.x,0);pitch=Mathf.Clamp(pitch-look.y,-85,85);view.transform.localRotation=Quaternion.Euler(pitch,0,0);FlashlightInput(k);bool throwing=TalentThrowableInput(k,m);
            Vector2 move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));move=Vector2.ClampMagnitude(move,1);
            bool ladder=!IsHookCaptured && OnLadder(move,k.spaceKey.wasPressedThisFrame,k.eKey.wasPressedThisFrame);
            if(!ladder && !IsHookCaptured)
            {
                if(cc.isGrounded && vertical<0)vertical=-2;
                if(!motionCrouching && cc.isGrounded && Time.time>=retryAt && k.spaceKey.wasPressedThisFrame)vertical=Mathf.Sqrt(2*(CrestData.Player["gravity"].F(11.5f)*1.78f)*CrestData.Player["jumpHeight"].F(1.89f)*(Survival&&Role.Value==4?1.2f:1));
                TalentTryJump(k);
                vertical-=(CrestData.Player["gravity"].F(11.5f)*1.78f)*Time.deltaTime;
                float speed=CrestData.Player[motionSprint?"runSpeed":"walkSpeed"].F(5.2f)*TalentSpeedFactor(motionSprint);if(Time.time<stumbleUntil)speed*=0.35f;if(motionCrouching)speed*=.40f;
                cc.Move((transform.right*move.x*speed+transform.forward*move.y*speed+Vector3.up*vertical+externalVelocity)*Time.deltaTime);
            }
            externalVelocity=Vector3.MoveTowards(externalVelocity,Vector3.zero,20*Time.deltaTime);
            if(transform.position.y<-12 && Time.time>=fallAt){fallAt=Time.time+0.5f;FallRpc();}
            bool reloadInput=k.rKey.wasPressedThisFrame;
            if(reloadInput){CancelLocalSecondary();ReloadRpc();}if(k.qKey.wasPressedThisFrame)AmmoModeRpc();
            float wheel=m.scroll.ReadValue().y;bool switching=Mathf.Abs(wheel)>.01f;if(switching){CancelLocalSecondary();CycleRpc(wheel>0?1:-1);}
            for(int i=0;i<numberKeys.Length;i++)if((k[numberKeys[i]].wasPressedThisFrame||k[numpadKeys[i]].wasPressedThisFrame)&&WeaponAtSlot(i)>=0){switching=true;CancelLocalSecondary();SelectRpc(i);break;}
            if(!ladder && !IsHookCaptured && k.eKey.wasPressedThisFrame)InteractRpc();
            UpdateLocalSecondary(m,throwing||reloadInput || switching || Survival&&!TalentCombatPhase);
            string secondaryId=WeaponId(Selected.Value);bool modeActive=(HoldSecondary(secondaryId) || TapSecondary(secondaryId)) && m.rightButton.isPressed;
            if((!Survival||TalentCombatPhase) && !throwing && !reloadInput && !switching && !modeActive && m.leftButton.isPressed && Time.time>=fireAt && !Reloading.Value && Magazines.Count>Selected.Value && Magazines[Selected.Value]>0){fireAt=Time.time+(Gun["shotInterval"].F(0.2f)/TalentShotRate);FireRpc(view.transform.forward,IsAiming);}
        }
        void Presentation()
        {
            var appearance=GetComponent<CrestWeaponAppearance>();bool restored=appearance && appearance.Ready;
            if(!restored && (!weapon || !iskraClips))return;
            int selected=Selected.Value;bool iskra=selected==0;
            // Keep the old 0.3 view only until the explicit visual-library setup has completed.
            if(!restored && visualWeapon!=selected){visualWeapon=selected;iskraClips.Sample("Idle",0);}
            if(Reloading.Value && !previousReload){reloadVisualAt=Time.time;emptyReload=Magazines[selected]==0;if(!restored)iskraClips.Play(Magazines[selected]==0?"ReloadEmpty":"Reload",false,ReloadSeconds,true);}
            if(!restored && previousReload && !Reloading.Value)iskraClips.Sample("Idle",0);
            previousReload=Reloading.Value;
            if(!restored && !Reloading.Value && Time.time>shotUntil){if(Magazines.Count>selected && Magazines[selected]==0)iskraClips.Sample("FireEmpty",1);else iskraClips.Sample("Idle",0);}
        }
        public void Hurt(float damage,bool enemyDamage=true,CrestEnemy attacker=null)
        {
            if(!IsServer || !Alive || !float.IsFinite(damage) || damage<=0)return;
            if(enemyDamage && transform.position.y>=-10 && RespawnProtectionSeconds>0)return;
            if(CrestAILab.Current && CrestAILab.Current.God && transform.position.y>=-10)return;
            if(Survival&&!TalentCombatPhase&&transform.position.y>=-10)return;
            if(enemyDamage && CrestSession.Instance)damage*=CrestSession.Instance.Difficulty["damage"].F(1);
            float mult=(Survival && Role.Value==1?.85f:1)*(1-Level(7)*CrestData.Upgrade(7)["perLevel"].F());damage*=TalentReduction(mult,enemyDamage,attacker,damage);TalentDamage(damage,enemyDamage,attacker);
            if(HP.Value<=0){RespawnProtectedUntil.Value=0;if(Survival){CancelTalentRevive();Down();}FlashlightOn.Value=false;CancelServerSecondary();HookCaptor.Value=ulong.MaxValue;Deaths.Value++;StopAllCoroutines();Reloading.Value=false;respawnAt=Time.time+CrestData.Load("config/network.json")["respawnSeconds"].F(4);}
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void FallRpc(){if(transform.position.y<-10)Hurt(99999);}
        static readonly Key[] numberKeys={Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6,Key.Digit7,Key.Digit8,Key.Digit9,Key.Digit0};
        static readonly Key[] numpadKeys={Key.Numpad1,Key.Numpad2,Key.Numpad3,Key.Numpad4,Key.Numpad5,Key.Numpad6,Key.Numpad7,Key.Numpad8,Key.Numpad9,Key.Numpad0};
        public int WeaponAtSlot(int ordinal)
        {
            if(ordinal<0)return -1;
            for(int i=0;i<CrestData.WeaponIds.Length;i++)if((Owned.Value&(1<<i))!=0){if(ordinal--==0)return i;}
            return -1;
        }
        public int WeaponSlotNumber(int index){int n=0;for(int i=0;i<CrestData.WeaponIds.Length;i++)if((Owned.Value&(1<<i))!=0){n++;if(i==index)return n;}return 0;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void SelectRpc(int ordinal){Select(WeaponAtSlot(ordinal));}
        void Select(int index)
        {if(!Alive || index<0 || index>=CrestData.WeaponIds.Length || (Owned.Value&(1<<index))==0 || index==Selected.Value)return;CancelServerSecondary();StopAllCoroutines();Reloading.Value=false;TalentResetAttackSequence();Selected.Value=index;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void CycleRpc(int step)
        {step=step>0?1:step<0?-1:0;if(step==0)return;for(int i=1;i<CrestData.WeaponIds.Length;i++){int index=(Selected.Value+step*i+CrestData.WeaponIds.Length)%CrestData.WeaponIds.Length;if((Owned.Value&(1<<index))!=0){Select(index);return;}}}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void AmmoModeRpc(){AmmoMode.Value=(AmmoMode.Value+1)%3;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void InteractRpc(){if(Alive && !IsHookCaptured && CrestSession.Instance)CrestSession.Instance.Interact(this);}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void ReloadRpc(){BeginReload();}
        float autoAt;
        void BeginReload(){if(IsServer && Alive && !Reloading.Value && Magazines[Selected.Value]<Capacity(Selected.Value) && Reserves[Selected.Value]>0){CancelServerSecondary();StartCoroutine(Reload());}}
        IEnumerator Reload(){Reloading.Value=true;int index=Selected.Value;yield return new WaitForSeconds(ReloadSeconds);if(!Alive)yield break;int add=Mathf.Min(Capacity(index)-Magazines[index],Reserves[index]);Magazines[index]+=add;Reserves[index]-=add;Reloading.Value=false;}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]void FireRpc(Vector3 direction,bool ads)
        {
            if(Defeated || !Alive || Survival&&!TalentCombatPhase || Reloading.Value || serverSecondarySlot>=0 || Magazines[Selected.Value]<=0 || Time.time<serverFireAt || !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.z) || direction.sqrMagnitude<0.5f)return;
            direction.Normalize();Bloom(ads);serverFireAt=Time.time+(Gun["shotInterval"].F(0.2f)/TalentShotRate);if(!TalentPreserveRound())Magazines[Selected.Value]--;autoAt=Time.time+.16f;int charge=0;
            if(AmmoMode.Value==1 && PushCharges.Value>0){PushCharges.Value--;charge=1;}if(AmmoMode.Value==2 && BlastCharges.Value>0){BlastCharges.Value--;charge=2;}
            Vector3[] endpoints;byte surface;Vector3 contact;TalentBeginAttack();
            try{endpoints=CrestCombat.Fire(this,transform.position+Vector3.up*0.65f,direction,charge,out surface,out contact);}finally{TalentEndAttack();}
            ShotRpc(Selected.Value,Magazines[Selected.Value]==0,direction,endpoints,surface,contact,0);
        }
        float serverFireAt;
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]void ShotRpc(int index,bool lastRound,Vector3 direction,Vector3[] endpoints,byte surface,Vector3 contact,int mode)
        {
            MotionShot(index);
            var appearance=GetComponent<CrestWeaponAppearance>();
            Transform output=ShotMuzzle(index,appearance);
            if(output)
            {
                CrestShotFx.Burst(index,output,direction,transform);
                if(mode==1 && appearance && appearance.TryOtherShotMuzzle(index,out var otherMuzzle) && otherMuzzle)
                {
                    CrestShotFx.Burst(index,otherMuzzle,direction,transform);
                    if(endpoints!=null){int half=endpoints.Length/2;for(int i=0;i<endpoints.Length;i++)CrestShotFx.Trace(index,i<half?output:otherMuzzle,endpoints[i]);}
                }
                else if(mode!=2 && mode!=6 && endpoints!=null)foreach(var endpoint in endpoints)CrestShotFx.Trace(index,output,endpoint);
            }
            if(appearance && appearance.Ready && Selected.Value==index)appearance.Fire(lastRound);
            if(IsOwner && index==0 && (!appearance || !appearance.Ready) && iskraClips){iskraClips.Play(lastRound?"FireEmpty":"Fire",false,0.14f,true);shotUntil=Time.time+0.14f;}
            string id=CrestData.WeaponIds[index];
            if(surface!=0){
                string impact=id=="kriostaz"?"kriostaz_impact":id=="plazmator"?"plazmator_impact":
                    surface==4?"shield-heavy/ability_head_block":surface==5?"biohead/ability_wing_hit":surface==1?"impact_soft":surface==2?"impact_metal":"impact_concrete";
                CrestSoundBank.Play(impact,contact,.21f,false,3);
            }
            if(id=="peklo"){
                if(CrestSoundBank.Play("peklo_loop",transform.position,.29f,IsOwner,4,
                    Mathf.Max(.17f,CrestData.Weapon(index)["shotInterval"].F(.085f)*1.8f),transform))return;
            }else if(CrestSoundBank.Play(id+"_shot",transform.position,IsOwner?.46f:.29f,IsOwner,8)){
                CrestSoundBank.Play(id+"_action",transform.position,.14f,IsOwner);
                return;
            }
            var clip=CrestAudio.Shot(index);
            if(clip)sound.PlayOneShot(clip,0.6f);
        }
        Transform ShotMuzzle(int index,CrestWeaponAppearance appearance)
        {
            if(appearance && appearance.TryShotMuzzle(index,out var point) && point)return point;
            return index==0 && IsOwner && muzzle && muzzle.gameObject.activeInHierarchy ? muzzle : null;
        }
        // Only the visual is offset. CrestProjectile still starts and collides at the original server pose.
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        public void LaunchShotVisualRpc(int index,Vector3 origin,Vector3 velocity,int color,float life,bool gravity,int streamId)
        {
            Transform point=ShotMuzzle(index,GetComponent<CrestWeaponAppearance>());
            Vector3 offset=point?point.position-origin:Vector3.zero;
            if(index>=0 && index<CrestData.WeaponIds.Length && CrestData.WeaponIds[index]=="granit")CrestGranitVisual.Show(origin,velocity,color,life,gravity,offset,streamId);
            else CrestEffects.Projectile(origin,velocity,color,life,gravity,offset,transform);
        }
        [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]public void ImpulseRpc(Vector3 impulse,float slow=0){externalVelocity+=impulse*(Survival&&Role.Value==1?.3f:1);stumbleUntil=Mathf.Max(stumbleUntil,Time.time+slow);}
        [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]public void TeleportRpc(Vector3 position){SetPosition(position);pitch=0;vertical=0;}
        public string LadderHint {get;private set;}
        int rung=-1;
        float holdTime;
        float retryAt;
        // +1 stepping onto the deck, -1 backing out over its edge, 0 climbing.
        int transfer;
        bool OnLadder(Vector2 move,bool jump,bool interact)
        {
            LadderHint=null;
            if(rung>=CrestMap.Ladders.Count){rung=-1;transfer=0;}
            if(Time.time<retryAt)return false;
            float half=cc.height*.5f-cc.center.y;
            Vector3 feet=transform.position-Vector3.up*half;
            Vector3 wish=transform.forward*move.y+transform.right*move.x;
            if(rung<0)
            {
                for(int i=0;i<CrestMap.Ladders.Count;i++)
                {
                    var l=CrestMap.Ladders[i];Vector3 inward=(l.exit-l.top).normalized;
                    Vector3 delta=feet-l.bottom;
                    float gap=Vector3.Dot(delta,inward);
                    if(Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,inward)))>.68f)continue;
                    bool above=feet.y>=l.top.y-.12f && feet.y<=l.top.y+.32f;
                    if(above)
                    {
                        if(gap<-.25f || gap>2.65f)continue;
                        LadderHint="E  ·  Спуститься по лестнице";
                        if(!interact && !(pitch>32 && Vector3.Dot(wish,inward)<-.45f))continue;
                        transfer=-1;
                    }
                    else
                    {
                        if(feet.y<-.3f || feet.y>=l.top.y || gap<-.8f || gap>.86f)continue;
                        LadderHint="W / E  ·  Взяться за лестницу";
                        if(!interact && (Vector3.Dot(wish,inward)<.35f || Vector3.Dot(transform.forward,inward)<.4f))continue;
                        transfer=0;
                    }
                    rung=i;holdTime=0;vertical=0;externalVelocity=Vector3.zero;jump=false;break;
                }
            }
            if(rung<0)return false;
            var rail=CrestMap.Ladders[rung];Vector3 into=(rail.exit-rail.top).normalized;
            LadderHint="W / S  ·  Подъём и спуск       Space  ·  Оттолкнуться";
            if(jump || (interact && holdTime>.2f))
            {
                rung=-1;transfer=0;retryAt=Time.time+.38f;
                externalVelocity=-into*CrestData.Player["ladderPushSpeed"].F(4.65f)+transform.right*move.x*1.6f;
                vertical=jump?3.6f:0;return false;
            }
            holdTime+=Time.deltaTime;
            float step=CrestData.Player["ladderSpeed"].F(5.2f)*Time.deltaTime;
            vertical=0;externalVelocity=Vector3.zero;
            if(transfer!=0)
            {
                Vector3 goal=transfer>0?rail.exit:rail.top;
                if(transfer<0 && Vector3.ProjectOnPlane(rail.top-feet,Vector3.up).sqrMagnitude<.025f)
                    goal.y-=.64f;
                goal.y+=.08f;
                cc.Move(Vector3.ClampMagnitude(goal-feet,step));
                if((transfer>0 || goal.y<rail.top.y) && Vector3.Distance(transform.position-Vector3.up*half,goal)<.14f)
                {
                    if(transfer>0){rung=-1;retryAt=Time.time+.3f;}
                    transfer=0;
                }
                return true;
            }
            float axis=pitch>32 && move.y>0?-move.y:move.y;
            var align=Vector3.ProjectOnPlane(rail.bottom-feet,Vector3.up);
            var shift=Vector3.ClampMagnitude(align,step*1.35f);
            if(align.magnitude<.24f)shift.y=Mathf.Clamp(axis*step,-feet.y,rail.top.y+.08f-feet.y);
            cc.Move(shift);
            float level=transform.position.y-half;
            if(axis>0 && level>=rail.top.y+.024f)transfer=1;
            if(axis<0 && level<.14f){rung=-1;retryAt=Time.time+.32f;}
            return true;
        }
        void SetPosition(Vector3 position){ResetCrouchMotion();rung=-1;transfer=0;retryAt=0;cc.enabled=false;transform.position=position;lastMotionPosition=position;measuredVelocity=Vector3.zero;cc.enabled=true;GetComponent<SectorCrest.OwnerNetworkTransform>().Teleport(position,transform.rotation,transform.localScale);}
        public bool Collect(int kind,int index)
        {
            if(!IsServer || !Alive)return false;
            switch(kind)
            {
                case 1:if(HP.Value>=MaxHP&&!(Survival&&Role.Value==2&&Talent(2,3)>0&&TalentTempHP.Value<10*Talent(2,3)))return false;TalentHeal(35,true);return true;
                case 2:if(Armor.Value>=MaxArmor)return false;Armor.Value=Mathf.Min(MaxArmor,Armor.Value+40);return true;
                case 3:Reserves[Selected.Value]=Mathf.Min(Gun["reserve"].I()*2,Reserves[Selected.Value]+Capacity(Selected.Value)*3);return true;
                case 4:index=Mathf.Clamp(index,0,CrestData.WeaponIds.Length-1);Owned.Value|=1<<index;Magazines[index]=Capacity(index);Reserves[index]=Mathf.Min(CrestData.Weapon(index)["reserve"].I()*2,Reserves[index]+CrestData.Weapon(index)["reserve"].I());return true;
                case 5:if(index<0 || index>=8 || Level(index)>=CrestData.Upgrade(index)["max"].I())return false;Levels[index]++;if(index==0)HP.Value=Mathf.Min(MaxHP,HP.Value+CrestData.Upgrade(index)["perLevel"].F());if(index==1)Armor.Value=Mathf.Min(MaxArmor,Armor.Value+CrestData.Upgrade(index)["perLevel"].F());if(index==2){int add=Mathf.Min(Capacity(Selected.Value)-Magazines[Selected.Value],Reserves[Selected.Value]);Magazines[Selected.Value]+=add;Reserves[Selected.Value]-=add;}return true;
                case 6:PushCharges.Value=Mathf.Min(CrestData.Load("config/ammo/push.json")["maxCharges"].I(36),PushCharges.Value+CrestData.Load("config/ammo/push.json")["count"].I(18));return true;
                case 7:BlastCharges.Value=Mathf.Min(CrestData.Load("config/ammo/blast.json")["maxCharges"].I(24),BlastCharges.Value+CrestData.Load("config/ammo/blast.json")["count"].I(12));return true;
            }return false;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemy:NetworkBehaviour
    {
        public static readonly List<CrestEnemy> All=new List<CrestEnemy>();
        public NetworkVariable<int> Kind=new NetworkVariable<int>(0),Action=new NetworkVariable<int>(0),Sequence=new NetworkVariable<int>(0),Phase=new NetworkVariable<int>(1),LootSlot=new NetworkVariable<int>(-1);
        public NetworkVariable<float> HP=new NetworkVariable<float>(70),MaxHP=new NetworkVariable<float>(70),Shield=new NetworkVariable<float>(0);
        public NetworkVariable<float> MotionDuration=new NetworkVariable<float>(0);
        public NetworkVariable<double> MotionStarted=new NetworkVariable<double>(0);
        public NetworkVariable<bool> MainBoss=new NetworkVariable<bool>(false),Revealed=new NetworkVariable<bool>(true);
        public Transform detailed,fallbackBody;public SectorCrest.ClipPlayer clips;
        NavMeshAgent agent;CapsuleCollider hitbox;CrestPlayer target;
        AudioSource audioSource;float ambientAt,hasteUntil;
        float guardUntil;
        public NetworkVariable<bool> Guarding=new NetworkVariable<bool>(false);
        // Presentation only; burn damage, timing and source remain the original server fields.
        public NetworkVariable<bool> Burning=new NetworkVariable<bool>(false);
        bool CanStavenGuard => (LostParts.Value&48)==0 &&
            (Id=="shield-heavy" || (Id=="shield" && Shield.Value>0 && (LostParts.Value&(1<<3))==0));
        void Guard()
        {
            if(Id!="shield-heavy" && Id!="shield")return;
            guardUntil=Time.time+Ability["guardDuration"].F(2.2f);
            Guarding.Value=CanStavenGuard;
        }
        float falling;float pathAt,attackAt,abilityAt,pauseUntil,freezeUntil,buffUntil,buffMultiplier=1,deadUntil,burnUntil,burnAt,burnDamage,burnInterval;
        Vector3 previewPush;Vector3 push;bool busy,dying,flight,initialized,phaseChanging,hasAuthoredMotion;
        int lastAction=-1,lastSeq=-1;Vector3 previousPosition;
        // Fissure launch is server-owned. No extra network fields: the existing NetworkTransform
        // synchronizes the moving root, and Action/Sequence/Duration/Started synchronize the pose.
        const float FissureLaunchDuration=.92f,FissureRiseEnd=.32f,FissureThrowEnd=.80f;
        bool fissureLaunching,fissureLandPose,fissureChips;
        float fissureElapsed;
        Vector3 fissureFrom,fissureTo;

        internal bool PrepareFissureLaunch(Vector3 startFeet,Vector3 landingRoot)
        {
            // Called by the host after Configure, before NetworkObject.Spawn. Disguises retain
            // PlaceMimic and flying/boss enemies retain their normal insertion paths.
            if(Boss||Id=="biohead"||!Revealed.Value||CrestPhysicsLab.Current)return false;
            if(!float.IsFinite(startFeet.x)||!float.IsFinite(startFeet.y)||!float.IsFinite(startFeet.z)||
               !float.IsFinite(landingRoot.x)||!float.IsFinite(landingRoot.y)||!float.IsFinite(landingRoot.z))return false;
            fissureFrom=startFeet+Vector3.up*(Height*.5f+.05f);
            fissureTo=landingRoot;
            if(fissureTo.y-fissureFrom.y<1f)return false;
            fissureElapsed=0;fissureLaunching=true;fissureLandPose=false;fissureChips=false;busy=true;
            var navigation=GetComponent<NavMeshAgent>();
            if(navigation)navigation.enabled=false;
            transform.position=fissureFrom;
            Vector3 face=Vector3.ProjectOnPlane(fissureTo-fissureFrom,Vector3.up);
            if(face.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(face);
            int action=CrestAuthoredMotion.Has(this,"SC_JumpAir")?CrestAuthoredMotion.JumpAir:6;
            SetAction(action,FissureLaunchDuration*FissureThrowEnd);
            return true;
        }

        // Reserve the landing while the enemy is still in the hole, so fast waves cannot
        // select the same arrival point simply because its root is currently elsewhere.
        internal bool ReservesFissureLanding(Vector3 point,float radius)
        {
            if(!Alive||!fissureLaunching)return false;
            Vector3 feet=fissureTo-Vector3.up*(Height*.5f+.05f);
            Vector3 ground=point-Vector3.up;
            return Mathf.Abs(feet.y-ground.y)<.8f &&
                new Vector2(feet.x-ground.x,feet.z-ground.z).sqrMagnitude<radius*radius;
        }

        // First rise vertically until feet are clear of the rim, then travel laterally
        // above the slab and settle at the already sampled walkable landing. No physics
        // impulse/rigidbody or NavMeshAgent is required while traversing the void.
        static Vector3 FissurePosition(Vector3 start,Vector3 end,float t)
        {
            t=Mathf.Clamp01(t);
            const float top=1.12f,landingClearance=.72f;
            if(t<=FissureRiseEnd)
            {
                float q=Mathf.SmoothStep(0f,1f,t/FissureRiseEnd);
                var pos=start;pos.y=Mathf.Lerp(start.y,end.y+top,q);return pos;
            }
            if(t<FissureThrowEnd)
            {
                float q=Mathf.Clamp01((t-FissureRiseEnd)/(FissureThrowEnd-FissureRiseEnd));
                var pos=Vector3.Lerp(start,end,Mathf.SmoothStep(0f,1f,q));
                pos.y=end.y+Mathf.Lerp(top,landingClearance,Mathf.SmoothStep(0f,1f,q))+.29f*Mathf.Sin(Mathf.PI*q);
                return pos;
            }
            float settle=Mathf.SmoothStep(0f,1f,(t-FissureThrowEnd)/(1f-FissureThrowEnd));
            return end+Vector3.up*Mathf.Lerp(landingClearance,0f,settle);
        }

        void AdvanceFissureLaunch()
        {
            // Time.deltaTime respects the host's game pause; a dead actor never follows
            // the remaining curve or re-enables its agent.
            if(!Alive){fissureLaunching=false;return;}
            if(Time.deltaTime<=0f)return;
            fissureElapsed+=Time.deltaTime;
            float t=Mathf.Clamp01(fissureElapsed/FissureLaunchDuration);
            if(!fissureChips&&t>=FissureRiseEnd)
            {
                fissureChips=true;
                // Existing client-side projectile visual is a tiny capsule without a
                // physical collider or damage. Three muted chips, no new RNG/gameplay.
                var session=CrestSession.Instance;
                if(session&&session.IsSpawned)
                {
                    Vector3 direction=Vector3.ProjectOnPlane(fissureTo-fissureFrom,Vector3.up).normalized;
                    if(direction.sqrMagnitude<.001f)direction=Vector3.forward;
                    Vector3 side=Vector3.Cross(Vector3.up,direction);
                    var rim=new Vector3(fissureFrom.x,fissureTo.y-Height*.5f+.09f,fissureFrom.z)+direction*.88f;
                    session.Projectile(rim+side*.78f,direction*1.25f+side*1.1f+Vector3.up*2.7f,0x55514b,.38f,true);
                    session.Projectile(rim-side*.69f,direction*1.8f-side*.82f+Vector3.up*2.15f,0x777168,.32f,true);
                    session.Projectile(rim+direction*.24f,direction*2.1f+Vector3.up*1.65f,0x625e56,.27f,true);
                }
            }
            if(!fissureLandPose&&t>=FissureThrowEnd&&t<1f)
            {
                fissureLandPose=true;
                if(CrestAuthoredMotion.Has(this,"SC_JumpLand"))
                    SetAction(CrestAuthoredMotion.JumpLand,Mathf.Max(.06f,FissureLaunchDuration-fissureElapsed));
            }
            transform.position=FissurePosition(fissureFrom,fissureTo,t);
            if(t<1f)return;
            fissureLaunching=false;busy=false;
            // Revalidate the floor: never bind to a different storey or to a vanished
            // NavMesh. The normal recovery path can retry from the landing if necessary.
            Vector3 expectedFeet=fissureTo-Vector3.up*(Height*.5f+.05f);
            transform.position=fissureTo;
            if(agent&&NavMesh.SamplePosition(expectedFeet,out var landing,.65f,NavMesh.AllAreas)&&
                Mathf.Abs(landing.position.y-expectedFeet.y)<.4f)
            {
                transform.position=landing.position+Vector3.up*(Height*.5f);
                agent.enabled=true;
                if(agent.isOnNavMesh){agent.isStopped=false;agent.ResetPath();}
                else agent.enabled=false;
            }
            pathAt=0;stalled=0;checkpoint=transform.position;
            SetAction(1);
        }

        public J Data=>CrestData.Enemy(Kind.Value);public J Ability=>Data["ability"];public string Id=>CrestData.MobIds[Kind.Value];public bool Boss=>Kind.Value>=CrestData.MobCount;public bool Alive=>IsSpawned && HP.Value>0 && !dying;public float Height=>Variant.Value==9?.72f:Data["height"].F(1.9f);
        public void Configure(int kind,float multiplier,bool mainBoss,bool campaign,bool brood=false)
        {
            Kind.Value=kind;Variant.Value=brood?9:CrestReinforcements.Pick(CrestData.MobIds[kind]);MainBoss.Value=mainBoss;var data=CrestData.Enemy(kind);
            float hp=kind>=CrestData.MobCount && !campaign?data["survival"]["hp"].F(data["hp"].F()):data["hp"].F()+(kind>=CrestData.MobCount?CrestSession.Instance.Mission.Value*35:0);MaxHP.Value=HP.Value=CrestPace.Health(this,Variant.Value==9?NormalHealth:hp)*multiplier;
            Shield.Value=data["ability"]["shieldHp"].F();Revealed.Value=!data["equipmentRole"].S().StartsWith("mimic");
        }
        public override void OnNetworkSpawn()
        {
            heardDeath=false;heardHP=-1;nextAlert=nextPain=0;
            All.Add(this);CrestCorpsePhysics.IgnoreNewActor(gameObject);audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=1;audioSource.minDistance=2;audioSource.maxDistance=30;ambientAt=Time.time+Random.Range(4,10);agent=GetComponent<NavMeshAgent>();hitbox=GetComponent<CapsuleCollider>();flight=Id=="biohead";hasAuthoredMotion=CrestAuthoredMotion.Enabled(this);
            agent.enabled=false;hitbox.center=Vector3.zero;hitbox.direction=1;hitbox.height=Mathf.Max(0.7f,Height);hitbox.radius=Mathf.Clamp(Height*0.2f,0.28f,0.7f);
            if(detailed)detailed.gameObject.SetActive(false);
            if(fallbackBody)fallbackBody.gameObject.SetActive(false);
            if(IsServer && !flight && !CrestPhysicsLab.Current){agent.height=Height;agent.radius=hitbox.radius;agent.baseOffset=Height*0.5f;agent.autoTraverseOffMeshLink=false;agent.autoRepath=true;agent.obstacleAvoidanceType=ObstacleAvoidanceType.MedQualityObstacleAvoidance;
                agent.angularSpeed=420;agent.avoidancePriority=Boss?12:Id=="brute"?23:35+(int)(NetworkObjectId%42);
                agent.stoppingDistance=.32f;agent.enabled=!fissureLaunching;}
            if(!Revealed.Value && IsServer && !CrestPhysicsLab.Current)PlaceMimic();previousPosition=transform.position;initialized=true;
            // Prepare the same surfaces on host and clients before the first shot.
            if(!CrestPhysicsLab.Current)
            {
                var presentation=GetComponent<CrestEnemyAppearance>();
                if(!presentation)presentation=gameObject.AddComponent<CrestEnemyAppearance>();
                presentation.enabled=true;
                presentation.PrepareArenaSpawn();
            }
        }
        public override void OnNetworkDespawn(){fissureLaunching=false;ReleaseHookOnDespawn();ClearEncounter();All.Remove(this);}
        public static CrestEnemy Nearest(Vector3 at,float radius)
        {CrestEnemy best=null;float d=radius*radius;foreach(var e in All)if(e && e.Alive && (e.transform.position-at).sqrMagnitude<d){best=e;d=(e.transform.position-at).sqrMagnitude;}return best;}
        CrestPlayer FindTarget()
        {CrestPlayer best=null;float d=float.MaxValue;foreach(var p in CrestPlayer.All)if(p.Alive){float v=(p.transform.position-transform.position).sqrMagnitude;if(v<d){d=v;best=p;}}return best;}
        void Update()
        {
            if(!IsSpawned || !initialized)return;Visual();
            if(Burning.Value && Alive)CrestBurnVisual.Ensure();
            if(Encounter){
                if(Alive)EncounterView();
                else if(markers[0] || markers[1] || markers[2] || markers[3])ClearEncounter();
            }
            if(!IsServer)return;
            if(Burning.Value && (!Alive || Time.time>=burnUntil))Burning.Value=false;
            if(Guarding.Value && (dying || Time.time>=guardUntil || !CanStavenGuard))Guarding.Value=false;
            // Do not turn the plate away from the shooter while following a curved NavMesh path.
            if((Id=="shield" || Id=="shield-heavy") && agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink && agent.updatePosition)agent.updateRotation=!Guarding.Value;
            if(CrestPhysicsLab.Current && !dying){
                CrestPhysicsLab.Current.Drive(this);
                previewPush+=push*Time.deltaTime;
                previewPush=Vector3.ClampMagnitude(previewPush,5);
                transform.position+=previewPush;
                push=Vector3.MoveTowards(push,Vector3.zero,32*Time.deltaTime);
                return;
            }
            if(dying)
            {
                fissureLaunching=false;
                if(push.sqrMagnitude>0.01f){var step=push*Time.deltaTime;if(!Physics.Raycast(transform.position,step.normalized,step.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))transform.position+=step;push=Vector3.MoveTowards(push,Vector3.zero,8*Time.deltaTime);}
                if(flight){falling+=19.5f*Time.deltaTime;float drop=falling*Time.deltaTime;if(Physics.Raycast(transform.position,Vector3.down,out var ground,drop+Height/2,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){transform.position=ground.point+Vector3.up*Height/2;falling=0;}else transform.position+=Vector3.down*drop;}
                if(Time.time>deadUntil)NetworkObject.Despawn(true);return;
            }
            if(CrestSession.Instance&&!CrestSession.Instance.Campaign&&!CrestAILab.Current&&!CrestPhysicsLab.Current&&!CrestEnemyHazard.Active){
                if(Burning.Value)Burning.Value=false;burnUntil=0;
                if(busy){StopAllCoroutines();busy=false;}
                if(agent.enabled&&agent.isOnNavMesh&&!agent.isOnOffMeshLink)agent.isStopped=true;return;
            }
            TalentStatusTick();if(!Alive)return;
            if(Time.time<burnUntil && Time.time>=burnAt){burnAt=Time.time+burnInterval;CrestTalentCombat.Proc(()=>Hurt(burnDamage,Vector3.zero,false,false,source:burnSource));if(!Alive)return;}
            if(fissureLaunching){AdvanceFissureLaunch();return;}
            if(CrestSession.Instance && CrestSession.Instance.Phase.Value==9)return;
            if(TumbleTick())return;
            if(Encounter)EncounterTick();
            if(!busy || !target || !target.Alive)Sense();
            var taunt=!Boss?CrestPlayer.TalentTauntTarget(transform.position):null;
            if(!busy && taunt){if(target!=taunt){slot=-1;pathAt=0;}target=taunt;sees=true;Goal=taunt.transform.position;Tactic="Крепость";}
            if(!target){if(agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink)agent.isStopped=true;return;}
            if(Boss && Phase.Value==1 && HP.Value<=MaxHP.Value*Data["phase2HpFraction"].F(0.5f) && !phaseChanging)
            {
                if((Id=="armor" || Id=="venom") && CrestAuthoredMotion.Has(this,"SC_PhaseTransition"))
                {
                    if(!busy && (!agent.enabled || !agent.isOnNavMesh || !agent.isOnOffMeshLink))
                    {StartCoroutine(PhaseShift());return;}
                }
                else{
                    phaseChanging=true;ApplyPhaseTwo();
                    if(Encounter && Id!="crusher"){SetAction(CrestAuthoredMotion.PhaseIn,1);pauseUntil=Time.time+1;nextCast=Mathf.Max(Time.time+1,nextCast);}
                }
            }
            if(flight && push.sqrMagnitude>.01f)
            {
                Vector3 pushed=transform.position+push*Time.deltaTime;
                if(ClearAir(transform.position,pushed))transform.position=pushed;
                push=Vector3.MoveTowards(push,Vector3.zero,20*Time.deltaTime);airAt=0;
            }
            if(!flight && agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink && push.sqrMagnitude>0.01f)
            {Vector3 step=push*Time.deltaTime;if(!Physics.CapsuleCast(transform.position+Vector3.up*Height*0.2f,transform.position-Vector3.up*Height*0.2f,hitbox.radius*0.8f,step.normalized,step.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){agent.Move(step);}push=Vector3.MoveTowards(push,Vector3.zero,20*Time.deltaTime);}
            if(busy || Time.time<pauseUntil){if(agent.enabled && agent.isOnNavMesh)agent.isStopped=true;return;}
            Vector3 offset=target.transform.position-transform.position;float distance=offset.magnitude;Vector3 decoy=Vector3.zero;CrestPlayer deviceOwner=null;int deviceSlot=0;double deviceToken=0;bool decoyActive=!Boss&&!taunt&&CrestPlayer.TryTalentDecoy(transform.position,out decoy,out deviceOwner,out deviceSlot,out deviceToken);bool siren=CrestSession.Instance.SirenActive && !MainBoss.Value && !taunt;bool distracted=siren||decoyActive;
            Vector3 distractAt=siren?CrestSession.Siren:decoy;
            if(!Revealed.Value)
            {if(distance<Ability["ambushRange"].F(5) || (Id.StartsWith("mimic",System.StringComparison.Ordinal) && CrestSession.Instance.LastMimicsOnly())){Revealed.Value=true;LootSlot.Value=-1;pathAt=0;pauseUntil=Time.time+Ability["revealTime"].F(0.65f);SetAction(9,Ability["revealTime"].F(.65f));}else if(distance>Ability["relocateDistance"].F(17) && Time.time>abilityAt){PlaceMimic();abilityAt=Time.time+5;}return;}
            if(!flight && (!agent.enabled || !agent.isOnNavMesh))
            {
                if(NavMesh.SamplePosition(transform.position-Vector3.up*Height*.5f,out var floorHit,2.2f,NavMesh.AllAreas))
                {
                    agent.enabled=false;transform.position=floorHit.position+Vector3.up*Height*.5f;
                    agent.enabled=true;pathAt=0;
                }
                else return;
            }
            Vector3 upgradeGoal=Vector3.zero,upgradeCenter=Vector3.zero;
            bool upgradeHold=!distracted && CrestSession.Instance.TryUpgradeGuard(this,out upgradeGoal,out upgradeCenter)
                && Vector3.Distance(target.transform.position,upgradeCenter)>7f && (distance>3f || !sees);
            if(agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped=false;float speed=(GaitSpeed+Mathf.Min(0.45f,(CrestSession.Instance.Campaign?CrestSession.Instance.Mission.Value:CrestSession.Instance.Wave.Value)*0.07f))*CrestSession.Instance.Difficulty["speed"].F(1);
                if(MainBoss.Value && !CrestSession.Instance.Campaign)speed*=Data["survival"]["speed"].F(1);if(Phase.Value==2)speed*=Data[CrestSession.Instance.Campaign?"campaignPhase2SpeedMultiplier":"phase2SpeedMultiplier"].F(1.15f);
                if(Id=="shield" && Shield.Value<=0)speed=CrestPace.Factor(this)*Ability["brokenSpeed"].F(3.3f)*CrestSession.Instance.Difficulty["speed"].F(1);
                else if(Guarding.Value)speed*=Ability["guardSpeedMultiplier"].F(.65f);
                agent.speed=speed*(Time.time<tripUntil?.36f:1)*((LostParts.Value&48)!=0?.44f:(LostParts.Value&CrestAnatomy.MultiLegMask)!=0?.72f:1)*(Time.time<buffUntil?buffMultiplier:1)*(Time.time<freezeUntil?(Boss?0.7f:0.36f):1)*(Time.time<hasteUntil?1.42f:1);
                
                if(agent.isOnOffMeshLink){StartCoroutine(Traverse());return;}
                if((upgradeHold?Vector3.Distance(transform.position-Vector3.up*Height*.5f,upgradeGoal)>1.35f:distance>2 && !(holdingRange && Mathf.Abs(distance-6.2f)<.65f)) && (checkpoint-transform.position).sqrMagnitude<.09f)stalled+=Time.deltaTime;
                else {checkpoint=transform.position;stalled=0;}
                if(stalled>1.3f && !agent.pathPending)
                {
                    agent.ResetPath();RecoverRoute();
                    stalled=0;pathAt=0;
                }
                if(Time.time>=pathAt){pathAt=Time.time+.22f+.012f*(NetworkObjectId%9);Vector3 destination=Approach(distance);if(Variant.Value==9 || Variant.Value==6 || Variant.Value==7)destination=target.transform.position-Vector3.up;var ally=Variant.Value!=9 && Id.StartsWith("healer")?FindWounded():null;if(Id.StartsWith("healer") && ally){destination=ally.transform.position+(transform.position-ally.transform.position).normalized*Ability["followGap"].F(2.8f);if(sees && distance<Ability["retreatRange"].F(7))destination=transform.position-offset.normalized*4;}
                    if(distracted)destination=distractAt-Vector3.up;
                    if(distracted){slot=-1;Tactic=decoyActive&&!siren?"Ложная цель":"Сирена";}
                    else if(ally)Tactic="Поддержка";
                    if(upgradeHold){slot=-1;holdingRange=false;agent.stoppingDistance=.6f;agent.SetDestination(upgradeGoal);Tactic="\u041e\u0445\u0440\u0430\u043d\u0430 \u0431\u043e\u043d\u0443\u0441\u0430";}
                    else Route(destination,distracted || ally!=null);}
            }
            if(!distracted && Variant.Value==7 && !Crawling && agent.enabled && agent.isOnNavMesh && (agent.velocity.sqrMagnitude>.04f || distance<1.85f) && Time.time>=pistonAt){
                pistonAt=Time.time+(RunningGait?.60f:.72f);
                CrestCombat.Wave(transform.position-Vector3.up*Height*.5f,1.8f,7,5,attacker:this);
            }
            if(flight)Fly(distracted?distractAt+Vector3.forward*1.35f:Goal);
            if(!siren && deviceOwner && Time.time>=attackAt && Vector3.Distance(transform.position,decoy)<Ability["meleeRange"].F(1.65f)+.25f && CrestCombat.Visible(transform.position,decoy,transform)){
                Face(decoy-transform.position);attackAt=Time.time+Ability["biteCooldown"].F(1.25f);StartCoroutine(MeleeDevice(deviceOwner,deviceSlot,deviceToken));return;
            }
            if(Guarding.Value && !distracted)
            {
                var threat=aggressor && aggressor.Alive && Time.time<revengeUntil?aggressor:target;
                if(threat && threat.Alive)Face(threat.transform.position-transform.position);
            }
            else if(sees && !distracted && distance<2.5f)Face(offset);
            if(!Crawling && !distracted && (sees || Id.StartsWith("healer") || Id=="drummer") && Time.time>=abilityAt && TryAbility(distance))return;
            float melee=Ability["meleeRange"].F(flight?1.8f:1.65f);
            if((Variant.Value!=7 || Crawling) && sees && !distracted && distance<melee && Time.time>=attackAt && CrestCombat.Visible(transform.position,target.transform.position,transform)){attackAt=Time.time+Ability["biteCooldown"].F(Id=="healer-bug"?1.15f:1.25f);StartCoroutine(Melee());return;}
            if(Action.Value!=1 && Action.Value!=0)SetAction(1);else Action.Value=flight?(distance>melee?1:0):(agent.enabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude>(Action.Value==1?.025f:.09f)?1:0);
        }
        void SetAction(int action,float duration=0)
        {
            MotionDuration.Value=Mathf.Max(0,duration);
            MotionStarted.Value=Unity.Netcode.NetworkManager.Singleton?Unity.Netcode.NetworkManager.Singleton.ServerTime.Time:0;
            Action.Value=action;Sequence.Value++;
        }
        void ApplyPhaseTwo()
        {
            Phase.Value=2;
            if(Id=="venom"){
                CrestCombat.Explosion(transform.position,Ability["transition"]["radius"].F(9),Ability["transition"]["blastDamage"].F(25),true,transform,0x9cff22);
                CrestCombat.Cloud(transform.position-Vector3.up*Height/2,Ability["transition"]["radius"].F(9),Ability["transition"]["duration"].F(10),Ability["transition"]["tickDamage"].F(7),attacker:this);
            }
        }
        IEnumerator PhaseShift()
        {
            phaseChanging=true;busy=true;SetAction(CrestAuthoredMotion.PhaseOut,.85f);
            yield return new WaitForSeconds(.85f);
            if(!Alive)yield break;
            ApplyPhaseTwo();SetAction(CrestAuthoredMotion.PhaseIn,.7f);
            yield return new WaitForSeconds(.7f);
            if(Alive){busy=false;SetAction(0);}
        }
        bool TryAbility(float d)
        {
            if(Encounter)return false;
            if(Variant.Value==9){
                if(d>1.3f && d<4 && sees){abilityAt=Time.time+3;StartCoroutine(BroodJump());return true;}
                return false;
            }
            
            if(Variant.Value==7)return false;
            if(Variant.Value==6){
                if(d<2.85f && sees){abilityAt=Time.time+3.4f;Face(target.transform.position-transform.position);StartCoroutine(Slam(.81f,1,3.1f,14,9));return true;}
                return false;
            }
            switch(Id)
            {
                case "bomber":if(d<Ability["fuseRange"].F(2.2f)){StartCoroutine(Fuse());return true;}break;
                case "spitter":case "oracle":case "venom":
                    var phase=Id=="venom"?Ability[Phase.Value==2?"phase2":"phase1"]:Ability;
                    if(d<(Id=="spitter"?8.5f:Id=="venom"?(Phase.Value==2?20:10):Mathf.Min(16,phase["range"].F(Ability["spitRange"].F(15)))) && d>2 && CrestCombat.Visible(transform.position,target.transform.position,transform))
                    {abilityAt=Time.time+phase["interval"].F(Ability["spitCooldown"].F(2));StartCoroutine(Spit(phase));return true;}break;
                case "drummer":if(d<Ability["attackRange"].F(9.5f)){abilityAt=Time.time+Ability["attackCooldown"].F(9.5f);StartCoroutine(Slam(Ability["windup"].F(0.81f),1,Ability["waveRadius"].F(10.9f),Ability["waveDamage"].F(13),Ability["waveSpeed"].F(8.6f)));return true;}break;
                case "armor":if(Phase.Value==2 && d>3 && d<Ability["dashRange"].F(15)){abilityAt=Time.time+Ability["dashSlamCooldown"].F(5.8f);StartCoroutine(Dash(true));return true;}
                    if(d>2.2f && d<Ability["waveRange"].F(24)/2){abilityAt=Time.time+Ability["slamCooldown"].F(7.3f);StartCoroutine(Slam(0.8f,Ability["waveCount"].I(3),Ability["waveRange"].F(24),Ability[Phase.Value==2?"phase2WaveDamage":"waveDamage"].F(15),Ability["waveSpeed"].F(13.8f)));return true;}break;
                case "crusher":case "titan":if(d<Ability["slamRange"].F(5)){abilityAt=Time.time+Ability["slamCooldown"].F(7);StartCoroutine(TargetSlam());return true;}break;
                case "phantom":if(d>Ability["dashMinRange"].F(3) && d<Ability["dashRange"].F(11)){abilityAt=Time.time+Ability["dashCooldown"].F(3.5f);hasteUntil=Time.time+Ability["dashDuration"].F(1.5f);CrestSession.Instance.Effect(2,transform.position,Vector3.zero,0x88ccff,0.3f,0.8f);}break;
                case "stalker":if(d>Ability["jumpMinRange"].F(Ability["dashMinRange"].F(3)) && d<Ability["jumpRange"].F(Ability["dashRange"].F(11))){abilityAt=Time.time+Ability["cooldown"].F(Ability["dashCooldown"].F(4.2f));StartCoroutine(Dash(false));return true;}break;
                case "screecher":if(d>=Ability["triggerMinRange"].F(3) && d<=Ability["triggerMaxRange"].F(4)){abilityAt=Time.time+Ability["cooldown"].F(7);StartCoroutine(Scream());return true;}break;
                case "screecher-support":int count=0;foreach(var e in All)if(e!=this && e.Alive && Vector3.Distance(e.transform.position,transform.position)<Ability["radius"].F(5))count++;
                    if(count>=Ability["minAllies"].I(2)){abilityAt=Time.time+Ability["cooldown"].F(9);StartCoroutine(Rally());return true;}break;
                case "hook":if(CanHookPlayer(target)){abilityAt=Time.time+Ability["attackCooldown"].F(8.5f);StartCoroutine(Hook());return true;}break;
                case "healer":case "healer-beam":var patient=FindWounded();if(patient && d>Ability["meleeRange"].F(1.6f) && Vector3.Distance(transform.position,patient.transform.position)<=Ability["healRange"].F(4.5f) && CrestCombat.Visible(transform.position,patient.transform.position,transform)){abilityAt=Time.time+Ability["healCooldown"].F(2.8f)+Ability["castDuration"].F(2.4f);StartCoroutine(HealCast(patient));return true;}break;
            }return false;
        }
        IEnumerator MeleeDevice(CrestPlayer owner,int deviceSlot,double deviceToken)
        {
            busy=true;float duration=Ability["meleeDuration"].F(Id=="healer-bug"?.85f:.75f);
            float contact=Ability["meleeContact"].F(Ability["biteWindup"].F(Id=="healer-bug"?.38f:.35f));
            SetAction(2,duration);yield return new WaitForSeconds(contact);
            if(owner && Alive)owner.TalentHitTurret(deviceSlot,deviceToken,this,Ability["meleeRange"].F(1.8f)+.3f,Data["meleeDamage"].F(7));
            yield return new WaitForSeconds(Mathf.Max(.01f,duration-contact));busy=false;
        }
        IEnumerator Melee()
        {
            busy=true;SetAction(2,Ability["meleeDuration"].F(Id=="healer-bug"?.85f:.75f));var victim=target;
            float contact=Ability["meleeContact"].F(Ability["biteWindup"].F(Id=="healer-bug"?.38f:.35f));
            yield return new WaitForSeconds(contact);
            if(Alive && victim && victim.Alive && Vector3.Distance(transform.position,victim.transform.position)<Ability["meleeRange"].F(1.8f)+0.3f && CrestCombat.Visible(transform.position,victim.transform.position,transform))victim.Hurt(Phase.Value==2 && Boss?(Id=="venom"?Ability["phase2"]["meleeDamage"].F(29):Ability["phase2MeleeDamage"].F(Data["meleeDamage"].F(25)*1.2f)):Data["meleeDamage"].F(7),attacker:this);
            yield return new WaitForSeconds(Mathf.Max(.01f,Ability["meleeDuration"].F(Id=="healer-bug"?.85f:.75f)-contact));busy=false;
        }
        bool detonated;
        internal void LabDetonate()
        {
            // Only the local physics stand can explicitly trigger a real detonation.
            if(!CrestPhysicsLab.Current || !IsServer || !Alive || Id!="bomber")return;
            detonated=true;Hurt(HP.Value+1,Vector3.zero,true,false);
        }
        public bool InjuredGait=>hasAuthoredMotion && !Boss && Id!="bomber" && Id!="biohead" && !Id.StartsWith("mimic") && HP.Value<=MaxHP.Value*.45f;
        bool HookRunning=>!InjuredGait && !Crawling &&
            ((CrestPhysicsLab.Current && Action.Value==21) || (LookTarget && (LookTarget.transform.position-transform.position).sqrMagnitude>64));
        public bool RunningGait=>Id=="bomber" || (Id=="hook"?HookRunning:Id=="grunt"?HP.Value>MaxHP.Value*.45f:Data["speed"].F()>3 && !InjuredGait);
        public float GaitSpeed=>OriginalGait*CrestPace.Factor(this);
        public float BaseMetres=>Variant.Value==9?4.7f:Id=="biohead"?Data["speed"].F(3)*Ability["flightSpeedMultiplier"].F(1.32f):
            Id=="grunt"?Data["runSpeed"].F(3.65f):Id=="bomber"?Data["runSpeed"].F(4.15f):Data["speed"].F(2);
        public float OriginalGait=>Variant.Value==9?4.7f:Id=="grunt"?(RunningGait?Data["runSpeed"].F(3.65f):Data["woundedSpeed"].F(1.75f)):Id=="bomber"?Data["runSpeed"].F(4.15f):Id=="hook" && RunningGait?Data["runSpeed"].F(2.7f):Data["speed"].F(2)*(InjuredGait?.74f:1f);
        IEnumerator Fuse(){busy=true;SetAction(20,Ability["fuseSeconds"].F(0.85f));yield return new WaitForSeconds(Ability["fuseSeconds"].F(0.85f));if(Alive){detonated=true;Hurt(HP.Value+1,Vector3.zero,true,false);}}
        IEnumerator Spit(J phase)
        {
            busy=true;SetAction(20,1f);Vector3 goal=target.transform.position;yield return new WaitForSeconds(0.65f);if(!Alive)yield break;
            int count=phase["projectiles"].I(Id=="oracle"?3:1);float damage=phase["spitDamage"].F(Ability["spitDamage"].F(13));Vector3 start=transform.position+Vector3.up*Height*0.35f;Vector3 direction=(goal-start).normalized;
            if(Id=="venom")
            {
                bool second=Phase.Value==2;
                var visual=GetComponent<CrestEnemyAppearance>();
                for(int i=0;i<count;i++)
                {
                    Vector3 origin=visual?visual.AcidOrigin(i,start):start;
                    Vector3 delta=goal-origin;
                    delta=Vector3.ClampMagnitude(delta,second?20:10);
                    float travel=Mathf.Clamp(delta.magnitude/(second?16:12),.24f,second?1.35f:.95f);
                    float yaw=(i-(count-1)*.5f)*(second?.055f:.115f)*Mathf.Rad2Deg;
                    Vector3 velocity=Quaternion.Euler(0,yaw,0)*delta/travel+Vector3.up*(4.905f*travel);
                    CrestProjectile.Spawn(origin,velocity,damage,1.3f,travel+.08f,true,transform,true);
                }
            }
            else for(int i=0;i<count;i++)
            {
                float angle=count==1?0:Mathf.Lerp(-15,15,i/(float)(count-1));
                float limit=Id=="spitter"?8.5f:Mathf.Min(16,phase["range"].F(12));
                var arc=Vector3.ClampMagnitude(goal-start,limit);
                float duration=Mathf.Clamp(arc.magnitude/11.5f,.28f,1.4f);
                var stream=Quaternion.Euler(0,angle,0)*arc/duration+Vector3.up*(4.905f*duration);
                CrestProjectile.Spawn(start,stream,damage,1.3f,duration+.08f,true,transform,true);
            }
            yield return new WaitForSeconds(0.35f);busy=false;
        }
        IEnumerator Slam(float delay,int count,float range,float damage,float speed)
        {
            busy=true;SetAction(Id=="armor" && count>1 && CrestAuthoredMotion.Has(this,"SC_SlamTriple")?CrestAuthoredMotion.SlamTriple:22,delay+count*Ability["waveInterval"].F(.25f));CrestSession.Instance.Effect(6,transform.position-Vector3.up*Height/2,Vector3.zero,0xff8844,delay,range);yield return new WaitForSeconds(delay);
            if(Alive && count>0)CrestSession.Instance.Effect(182,transform.position,Vector3.zero,Boss?1:0,0,0);
            for(int i=0;i<count && Alive;i++){CrestCombat.Wave(transform.position-Vector3.up*Height/2,range,speed,damage,attacker:this);yield return new WaitForSeconds(Ability["waveInterval"].F(0.25f));}busy=false;
        }
        IEnumerator Dash(bool armor)
        {
            busy=true;Vector3 heading=target.transform.position-transform.position;heading.y=0;heading.Normalize();if(heading.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(heading);
            float windup=armor?Ability["dashWindup"].F(0.56f):Ability["windup"].F(0.34f);
            bool authored=CrestAuthoredMotion.Enabled(this);
            SetAction(authored?CrestAuthoredMotion.ChargeStart:20,windup);yield return new WaitForSeconds(windup);
            if(!Alive)yield break;if(agent.enabled)agent.enabled=false;Vector3 start=transform.position;float time=0,duration=armor?1.1f:Ability["jumpDuration"].F(0.76f),distance=armor?Mathf.Min(Ability["dashRange"].F(15),Vector3.Distance(start,target.transform.position)):Ability["jumpTravel"].F(5.5f);if(armor)duration=distance/Ability["dashSpeed"].F(11.9f);duration=Mathf.Max(.08f,duration);SetAction(21,armor?0:duration);bool hitPlayer=false;
            while(time<duration && Alive)
            {
                time+=Time.deltaTime;float p=Mathf.Clamp01(time/duration);Vector3 next=start+heading*distance*p+Vector3.up*(armor?0:Mathf.Sin(p*Mathf.PI)*Ability["jumpHeight"].F(0.8f));Vector3 move=next-transform.position;
                if(Physics.CapsuleCast(transform.position+Vector3.up*Height*0.15f,transform.position-Vector3.up*Height*0.15f,hitbox.radius*0.8f,move.normalized,out var wall,move.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && !wall.collider.GetComponentInParent<CrestPlayer>() && wall.collider!=hitbox)break;
                transform.position=next;
                foreach(var player in CrestPlayer.All)if(!hitPlayer && player.Alive && Vector3.Distance(player.transform.position,transform.position)<1.5f){hitPlayer=true;player.Hurt(armor?Ability["dashDamage"].F(17):Ability["jumpDamage"].F(18),attacker:this);}
                yield return null;
            }
            if(!flight && NavMesh.SamplePosition(transform.position,out var end,3,NavMesh.AllAreas)){agent.enabled=true;agent.Warp(end.position+Vector3.up*Height/2);}
            if(!Alive)yield break;
            if(authored){
                float recovery=armor?.22f:Ability["recovery"].F(.38f);
                SetAction(CrestAuthoredMotion.ChargeBrake,recovery);yield return new WaitForSeconds(recovery);
            }
            if(!Alive)yield break;
            busy=false;if(armor)StartCoroutine(Slam(0.65f,Ability["waveCount"].I(3),Ability["waveRange"].F(24),Ability["phase2WaveDamage"].F(17),Ability["waveSpeed"].F(13.8f)));else if(!authored)pauseUntil=Time.time+Ability["recovery"].F(0.38f);
        }
        IEnumerator TargetSlam()
        {
            busy=true;SetAction(22);Vector3 point=target.transform.position-Vector3.up;float radius=Ability["slamRadius"].F(3);
            CrestSession.Instance.Effect(6,point,Vector3.zero,0x69caff,0.75f,radius);yield return new WaitForSeconds(0.75f);
            foreach(var p in CrestPlayer.All)if(p.Alive && Mathf.Abs((p.transform.position.y-1)-point.y)<1.2f && Vector2.Distance(new Vector2(p.transform.position.x,p.transform.position.z),new Vector2(point.x,point.z))<radius)p.Hurt(Ability["slamDamage"].F(22)*(Phase.Value==2?1.2f:1),attacker:this);
            CrestSession.Instance.Effect(3,point,Vector3.zero,0x69caff,0.3f,radius);busy=false;
        }
        IEnumerator Scream()
        {
            busy=true;SetAction(20,Ability["contact"].F(1)+1);Vector3 forward=(target.transform.position-transform.position).normalized;yield return new WaitForSeconds(Ability["contact"].F(1));
            foreach(var p in CrestPlayer.All)if(p.Alive){Vector3 delta=p.transform.position-transform.position;if(delta.magnitude<Ability["range"].F(5) && Mathf.Abs(delta.y)<Ability["verticalRange"].F(2) && Vector3.Angle(forward,delta)<Ability["halfAngle"].F(30) && CrestCombat.Visible(transform.position,p.transform.position,transform)){p.Hurt(Ability["damage"].F(16),attacker:this);p.ImpulseRpc(delta.normalized*2,0.6f);}}
            CrestSession.Instance.Effect(172,transform.position,forward,Mathf.RoundToInt(Ability["halfAngle"].F(30)*10f),0.6f,Ability["range"].F(5));yield return new WaitForSeconds(1);busy=false;
        }
        IEnumerator Rally()
        {
            busy=true;SetAction(20,Ability["contact"].F(0.68f)+.30f);yield return new WaitForSeconds(Ability["contact"].F(0.68f));foreach(var e in All)if(e!=this && e.Alive && Vector3.Distance(e.transform.position,transform.position)<Ability["radius"].F(5)){e.buffUntil=Time.time+Ability["buffDuration"].F(6);e.buffMultiplier=1+Ability["speedBonus"].F(0.35f);}CrestSession.Instance.Effect(171,transform.position-Vector3.up*Height*.5f,Vector3.zero,0xff4477,0.7f,Ability["radius"].F(5));busy=false;
        }
        CrestEnemy FindWounded()
        {if(Id!="healer" && Id!="healer-beam")return null;CrestEnemy best=null;float missing=0;foreach(var e in All)if(e!=this && e.Alive && e.MaxHP.Value-e.HP.Value>missing && Vector3.Distance(e.transform.position,transform.position)<Ability["searchRange"].F(20)){best=e;missing=e.MaxHP.Value-e.HP.Value;}return best;}
        IEnumerator HealCast(CrestEnemy ally)
        {
            busy=true;SetAction(20,Ability["windup"].F(0.45f)+Ability["castDuration"].F(2.4f));yield return new WaitForSeconds(Ability["windup"].F(0.45f));float end=Time.time+Ability["castDuration"].F(2.4f),range=Ability["healRange"].F(4.5f);
            while(Alive && Time.time<end)
            {
                if(!ally || !ally.Alive || ally.HP.Value>=ally.MaxHP.Value || Time.time<freezeUntil ||
                    (target && Vector3.Distance(target.transform.position,transform.position)<Ability["meleeRange"].F(1.6f)) ||
                    Vector3.Distance(ally.transform.position,transform.position)>range || !CrestCombat.Visible(transform.position,ally.transform.position,transform))break;
                {Vector3 facing=(ally.transform.position-transform.position).normalized;foreach(var e in All)if(e!=this && e.Alive && (Id!="healer-beam" || e==ally)){Vector3 delta=e.transform.position-transform.position;if(delta.magnitude<range && Vector3.Dot(delta.normalized,facing)>0.6f && CrestCombat.Visible(transform.position,e.transform.position,transform)){e.Heal(Ability["healPerSecond"].F(50)*0.25f);CrestSession.Instance.Line(transform.position,e.transform.position,0x44eec4);}}
                    if(Id=="healer")foreach(var p in CrestPlayer.All)if(p.Alive){var d=p.transform.position-transform.position;if(d.magnitude<range && Vector3.Dot(d.normalized,facing)>0.6f && CrestCombat.Visible(transform.position,p.transform.position,transform))p.Hurt(Ability["cloudDamage"].F(9)*0.5f,attacker:this);}}
                yield return new WaitForSeconds(0.25f);
            }busy=false;
        }
        void PlaceMimic()
        {
            int chosen=-1;float best=float.MaxValue;Vector3 point=target?target.transform.position:CrestMap.Start;
            for(int i=0;i<CrestMap.Loot.Count;i++){if(i>=CrestSession.Instance.Pickups.Count || CrestSession.Instance.Pickups[i]/100!=(Id=="mimic"?1:2))continue;bool occupied=false;foreach(var e in All)if(e!=this && e.Alive && !e.Revealed.Value && e.LootSlot.Value==i){occupied=true;break;}if(occupied || !CrestSession.Instance.HiddenLoot(CrestMap.Loot[i]))continue;float d=Vector3.Distance(point,CrestMap.Loot[i]);if(d<Ability["seekMinDistance"].F(7) || d>Ability["seekMaxDistance"].F(30))continue;if(d<best){best=d;chosen=i;}}
            if(chosen>=0){LootSlot.Value=chosen;Vector3 at=CrestMap.Loot[chosen]+Vector3.up*(Height*.5f-.6f);if(agent.enabled && agent.isOnNavMesh)agent.Warp(at);else transform.position=at;}else if(LootSlot.Value<0)Revealed.Value=true;
        }
        static readonly RaycastHit[] airHits=new RaycastHit[96];
        static readonly List<Vector3> sky=new List<Vector3>();
        static readonly List<int[]> routes=new List<int[]>();
        static GameObject airMap;
        const float Clearance=.61f;
        Vector3 airGoal;
        float airAt,stalled;
        Vector3 checkpoint;
        static bool ClearAir(Vector3 a,Vector3 b)
        {
            Vector3 delta=b-a;
            if(delta.sqrMagnitude<.000001f)return true;
            int n=Physics.SphereCastNonAlloc(a,Clearance,delta.normalized,airHits,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==airHits.Length)return false;
            for(int i=0;i<n;i++)
            {
                var t=airHits[i].collider.transform;
                if(t && t.IsChildOf(CrestMap.Root.transform) && !airHits[i].rigidbody)return false;
            }
            return true;
        }
        internal static void BuildAir()
        {
            airMap=CrestMap.Root;sky.Clear();routes.Clear();
            if(CrestSession.Instance.Campaign)return;
            sky.AddRange(CrestMap.AirNodes);
            costs=new float[sky.Count];closed=new bool[sky.Count];
            for(int i=0;i<sky.Count;i++)
            {
                var edges=new List<int>();
                for(int j=0;j<sky.Count;j++)if(i!=j && (sky[i]-sky[j]).sqrMagnitude<1050 && ClearAir(sky[i],sky[j]))edges.Add(j);
                routes.Add(edges.ToArray());
            }
        }
        static float[] costs;
        static bool[] closed;
        static Vector3 AirWaypoint(Vector3 from,Vector3 goal)
        {
            if(airMap!=CrestMap.Root)BuildAir();
            if(ClearAir(from,goal))return goal;
            if(sky.Count==0)return from+Vector3.up;
            for(int i=0;i<sky.Count;i++)
            {
                closed[i]=false;costs[i]=ClearAir(goal,sky[i])?Vector3.Distance(goal,sky[i]):float.PositiveInfinity;
            }
            for(int pass=0;pass<sky.Count;pass++)
            {
                int best=-1;float min=float.PositiveInfinity;
                for(int i=0;i<sky.Count;i++)if(!closed[i] && costs[i]<min){min=costs[i];best=i;}
                if(best<0)break;
                closed[best]=true;
                foreach(int j in routes[best])costs[j]=Mathf.Min(costs[j],min+Vector3.Distance(sky[j],sky[best]));
            }
            float score=float.PositiveInfinity;Vector3 via=from;
            for(int i=0;i<sky.Count;i++)
            {
                float d=Vector3.Distance(from,sky[i]);
                if(d>.32f && costs[i]+d<score && ClearAir(from,sky[i])){score=costs[i]+d;via=sky[i];}
            }
            return via;
        }
        void Fly(Vector3 aim)
        {
            Vector3 here=transform.position;
            if(Time.time>=airAt || (here-airGoal).sqrMagnitude<.05f)
            {
                airAt=Time.time+.22f;
                Vector3 goal=aim+Vector3.up*.12f;
                float distance=Vector3.Distance(here,goal);
                float rise=Mathf.Clamp((distance-2)*.55f,0,2.1f);
                Vector3 high=goal+Vector3.up*(rise*(1+.09f*Mathf.Sin(Time.time*2)));
                if(ClearAir(goal,high) && ClearAir(here,high))airGoal=high;
                else airGoal=AirWaypoint(here,goal);
            }
            float velocity=CrestPace.Factor(this)*Data["speed"].F(3)*Ability["flightSpeedMultiplier"].F(1.32f)*((LostParts.Value&192)!=0?Ability["damagedWingSpeedMultiplier"].F(.84f):1);
            Vector3 next=Vector3.MoveTowards(here,airGoal,velocity*Time.deltaTime);
            if(ClearAir(here,next))transform.position=next;else airAt=0;
            Vector3 flat=Vector3.ProjectOnPlane(aim-here,Vector3.up);
            if(flat.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),360*Time.deltaTime);
        }
        IEnumerator Traverse()
        {
            busy=true;
            var link=agent.currentOffMeshLinkData;
            Vector3 from=transform.position;
            Vector3 to=link.endPos+Vector3.up*Height*.5f;
            bool up=to.y>from.y;
            bool ladder=false;LadderInfo rail=default;
            foreach(var l in CrestMap.Ladders)
            {
                if(Vector3.Distance(up?link.startPos:link.endPos,l.bottom)<1.6f &&
                   Vector3.Distance(up?link.endPos:link.startPos,l.exit)<1.6f)
                {rail=l;ladder=true;break;}
            }
            agent.updatePosition=false;agent.updateRotation=false;
            if(CrestAuthoredMotion.Enabled(this) && !Crawling)
            {
                yield return StartCoroutine(TraverseAuthored(from,to,up,ladder,rail));
                if(Alive && agent.enabled)
                {
                    if(agent.isOnNavMesh && agent.isOnOffMeshLink)agent.CompleteOffMeshLink();
                    agent.updatePosition=true;agent.updateRotation=true;
                    if(agent.isOnNavMesh)transform.position=agent.nextPosition;
                    pathAt=0;SetAction(1);
                }
                busy=false;yield break;
            }
            SetAction(Crawling?1:ladder?7:6);
            Vector3 axis=ladder?rail.exit-rail.top:Vector3.ProjectOnPlane(to-from,Vector3.up);
            if(axis.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(axis);
            Vector3 bottom=rail.bottom+Vector3.up*(Height*.5f+.06f);
            Vector3 top=rail.top+Vector3.up*(Height*.5f+.13f);
            float duration=(ladder?2.22f:.68f)*(Crawling?1.55f:1);
            float elapsed=0;
            while(Alive && elapsed<duration)
            {
                elapsed+=Time.deltaTime;float t=Mathf.Clamp01(elapsed/duration);
                if(ladder)
                {
                    float q=up?t:1-t;
                    transform.position=q<.12f?Vector3.Lerp(up?from:to,bottom,q/.12f):
                        q<.76f?Vector3.Lerp(bottom,top,(q-.12f)/.64f):
                        Vector3.Lerp(top,up?to:from,Mathf.SmoothStep(0,1,(q-.76f)/.24f));
                }
                else
                {
                    // Clear the near lip before travelling over a crate. Reverse for descent.
                    float q=up?t:1-t;Vector3 low=up?from:to,high=up?to:from;
                    Vector3 pos=Vector3.Lerp(low,high,Mathf.SmoothStep(0,1,(q-.32f)/.68f));
                    pos.y=Mathf.Lerp(low.y,high.y,Mathf.SmoothStep(0,1,q/.42f))+.27f*Mathf.Sin(q*Mathf.PI);
                    transform.position=pos;
                }
                yield return null;
            }
            if(Alive && agent.enabled)
            {
                if(agent.isOnNavMesh && agent.isOnOffMeshLink)agent.CompleteOffMeshLink();
                agent.updatePosition=true;agent.updateRotation=true;
                if(agent.isOnNavMesh)transform.position=agent.nextPosition;
                pathAt=0;SetAction(1);
            }
            busy=false;
        }
        IEnumerator TravelStage(int stage,Vector3 start,Vector3 end,float seconds,bool curve=false,bool arc=false)
        {
            if(!Alive)yield break;
            SetAction(stage,seconds);float elapsed=0;
            while(Alive && elapsed<seconds)
            {
                elapsed+=Time.deltaTime;float t=Mathf.Clamp01(elapsed/Mathf.Max(.02f,seconds));float q=curve?Mathf.SmoothStep(0,1,t):t;
                Vector3 p=Vector3.Lerp(start,end,q);if(arc)p.y+=Mathf.Sin(t*Mathf.PI)*.21f;
                transform.position=p;yield return null;
            }
            if(Alive)transform.position=end;
        }
        IEnumerator TraverseAuthored(Vector3 from,Vector3 to,bool up,bool ladder,LadderInfo rail)
        {
            bool human=CrestAuthoredMotion.Humanoid(this) && !CrestAuthoredMotion.Heavy(this);
            Vector3 axis=ladder?rail.exit-rail.top:Vector3.ProjectOnPlane(to-from,Vector3.up);
            if(axis.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(axis);
            if(ladder)
            {
                Vector3 bottom=rail.bottom+Vector3.up*(Height*.5f+.06f),top=rail.top+Vector3.up*(Height*.5f+.13f);
                // Multi-legged and bulky characters use a body pull-up rather than human hand-over-hand.
                // Keep existing route reachable; map-specific ladder exclusions require an alternate NavMesh route.
                if(human && CrestAuthoredMotion.Has(this,"SC_LadderLoop"))
                {
                    int loop=up?CrestAuthoredMotion.LadderLoop:CrestAuthoredMotion.LadderDown;
                    yield return TravelStage(CrestAuthoredMotion.LadderEnter,from,up?bottom:top,.32f,true);
                    yield return TravelStage(loop,up?bottom:top,up?top:bottom,Mathf.Max(.8f,Vector3.Distance(top,bottom)/1.8f));
                    yield return TravelStage(CrestAuthoredMotion.LadderExit,up?top:bottom,to,.48f,true);
                }
                else
                {
                    int stage=up?CrestAuthoredMotion.ClimbUp:CrestAuthoredMotion.ClimbDown;
                    yield return TravelStage(stage,from,up?bottom:top,.32f,true);
                    yield return TravelStage(stage,up?bottom:top,up?top:bottom,Mathf.Max(1f,Vector3.Distance(top,bottom)/1.5f));
                    yield return TravelStage(stage,up?top:bottom,to,.50f,true);
                }
            }
            else
            {
                float dy=Mathf.Abs(to.y-from.y);bool low=dy<.55f && human && CrestAuthoredMotion.Has(this,"SC_JumpAir");
                if(low)
                {
                    Vector3 middle=Vector3.Lerp(from,to,.8f);
                    yield return TravelStage(CrestAuthoredMotion.JumpStart,from,from,.20f);
                    yield return TravelStage(CrestAuthoredMotion.JumpAir,from,middle,.40f,false,true);
                    yield return TravelStage(CrestAuthoredMotion.JumpLand,middle,to,.24f,true);
                }
                else
                {
                    int stage=up?(dy<.65f && human?CrestAuthoredMotion.VaultLow:CrestAuthoredMotion.ClimbUp):CrestAuthoredMotion.ClimbDown;
                    float sec=Mathf.Clamp(.65f+dy*.39f+Vector3.Distance(from,to)*.08f,.75f,1.8f);
                    // Clear the near lip first, then carry center over it (reverse order descending).
                    SetAction(stage,sec);float elapsed=0;
                    while(Alive && elapsed<sec)
                    {
                        elapsed+=Time.deltaTime;float t=Mathf.Clamp01(elapsed/sec),q=up?t:1-t;
                        Vector3 lowPos=up?from:to,highPos=up?to:from;
                        Vector3 pos=Vector3.Lerp(lowPos,highPos,Mathf.SmoothStep(0,1,(q-.28f)/.72f));
                        pos.y=Mathf.Lerp(lowPos.y,highPos.y,Mathf.SmoothStep(0,1,q/.48f))+.14f*Mathf.Sin(q*Mathf.PI);
                        transform.position=pos;yield return null;
                    }
                    if(Alive)transform.position=to;
                }
            }
        }
        public void Heal(float amount){if(IsServer && Alive)HP.Value=Mathf.Min(MaxHP.Value,HP.Value+amount);}
        public void Push(Vector3 impulse){if(IsServer && !Boss)push=Vector3.ClampMagnitude(push+impulse*CrestPace.Live(Profile)*(Id=="runner"?1.45f:1),Id=="runner"?10:7.6f);}
        public void Freeze(float seconds){if(IsServer)freezeUntil=Mathf.Max(freezeUntil,Time.time+seconds);}
        CrestPlayer burnSource;
        public void Burn(float seconds,float damage,float interval,CrestPlayer owner=null,int generation=0){if(IsServer && Alive){
            // Burn damage is per tick: scale rate and duration, never multiply an existing burn twice.
            if(generation==0&&CrestTalentCombat.Role(owner,5)){seconds+=.5f*owner.Talent(1,1);damage*=1+.10f*owner.Talent(1,0);}
            if(Time.time<burnUntil && damage/Mathf.Max(.01f,interval)<burnDamage/Mathf.Max(.01f,burnInterval))return;
            if(Time.time>=burnUntil)burnAt=Time.time+interval;
            burnSource=owner;burnUntil=Time.time+seconds;burnDamage=damage;burnInterval=interval;talentBurnGeneration=generation;
            bool visible=Alive && Time.time<burnUntil;if(Burning.Value!=visible)Burning.Value=visible;}}
        public bool Crawling=>(LostParts.Value&48)!=0;
        public CrestAnatomy Anatomy;
        public NetworkVariable<int> LostParts=new NetworkVariable<int>(0);
        readonly float[] injuries=new float[CrestAnatomy.Names.Length];
        public void Strike(int zone,float damage,Vector3 direction,Vector3 point,CrestPlayer shooter=null,int pellets=1,float range=90,bool boosted=false,bool reservoir=false)
        {
            if(Id=="crusher" && Modules.Value!=0)return;
            if(!IsServer || !Alive || zone<0 || zone>=injuries.Length)return;
            // Mimics always have a single body damage zone, even for stale/legacy callers.
            if(Id.StartsWith("mimic",System.StringComparison.Ordinal))zone=0;
            if(shooter){aggressor=shooter;revengeUntil=Time.time+3;nextSense=0;}
            if(zone==8 && Id=="shield" && Shield.Value>0 && (LostParts.Value&(1<<3))==0)
            {
                Shield.Value=Mathf.Max(0,Shield.Value-damage);
                Guard();
                CrestSession.Instance.Effect(5,point,direction,0xffdd88,.18f,.18f);
                return;
            }
            if(zone==8 || (LostParts.Value&(1<<zone))!=0)return;
            bool head=zone==1,armoredHead=head && Id=="shield-heavy";var cfg=CrestData.Load("config/impact.json");
            injuries[zone]+=damage*(armoredHead?.10f:1f);
            bool leg=CrestAnatomy.IsLegZone(zone);
            float limit=cfg[head?"head":leg?"leg":zone==6 || zone==7?"wing":"arm"].F(55);
            // A fixed instant-death threshold defeats growing survival HP. Keep fragile enemies fragile,
            // but scale the head-break threshold with actual maximum health of stronger late-wave enemies.
            if(head && !Boss && !armoredHead && !CrestPhysicsLab.Current && CrestSession.Instance && !CrestSession.Instance.Campaign)
                limit*=Mathf.Max(1f,MaxHP.Value/70f);
            bool cut=zone>0 && !armoredHead && !(head && Id=="biohead") && !Boss && Id!="bomber" && !Id.StartsWith("mimic") && injuries[zone]>=limit*(Id=="brute"?1.8f:1);
            if(cut)
            {
                LostParts.Value|=1<<zone;
                if(Id=="shield" && zone==3){Shield.Value=0;Guarding.Value=false;}
                if((zone==4 || zone==5) && agent.enabled && agent.isOnNavMesh)
                {
                    if(!agent.isOnOffMeshLink)agent.ResetPath();
                    agent.stoppingDistance=.85f;
                }
            }
            float amount=damage*(head?(armoredHead?1f:1.8f):((zone==4 || zone==5) && !Boss && Id!="bomber")?.48f:1f);
            if(cut && (head || (LostParts.Value&192)==192))amount=Mathf.Max(amount,HP.Value*15+10);
            var presentation=GetComponent<CrestEnemyAppearance>();
            int region=presentation?presentation.Region(zone,point):head?1:0;
            float close=pellets>1?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.5f,7,range)):0;
            float energy=Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0,damage*(armoredHead?.10f:1f))/39f),.15f,1.9f)
                *(pellets>1?.62f+.8f*close:1)*(boosted?1.32f:1);
            ReportImpact(zone,direction,point,damage*(armoredHead?.10f:1f),cut,region,energy);
            if(Id=="bomber" && reservoir && zone==0){
                detonated=true;amount=Mathf.Max(amount,HP.Value+1);
            }
            Hurt(amount,direction,false,head,true,point,shooter,talentBaseDamage:damage);
            if(Alive && !Boss && Id!="brute"){
                Displace(direction,energy*(1.55f+close*1.6f)*(shooter?shooter.TalentPushFactor:1));
                if(!busy && !Crawling && (region==6 || region==8)){
                    tripUntil=Time.time+(region==8?.34f:.26f);
                }
            }
        }
        float tripUntil;
        void Displace(Vector3 dir,float speed)
        {
            if(!CrestPhysicsLab.Current && ((agent.enabled && agent.isOnNavMesh && agent.isOnOffMeshLink) || (!flight && !agent.enabled)))return;
            Push(Vector3.ProjectOnPlane(dir,Vector3.up).normalized*speed);
        }
        void ReportImpact(int zone,Vector3 dir,Vector3 point,float damage,bool cut,int region,float energy)
        {
            ImpactRpc(zone,dir,point-transform.position,damage,cut,region,energy);
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void ImpactRpc(int zone,Vector3 direction,Vector3 offset,float damage,bool cut,int region,float energy)
        {
            var view=GetComponent<CrestEnemyAppearance>();
            if(view)view.Impact(zone,direction,transform.position+offset,damage,cut,region,energy);
        }
        public void Hurt(float damage,Vector3 direction,bool explosive,bool head,bool precise=false,Vector3 point=default,CrestPlayer source=null,bool talentDirect=false,float talentBaseDamage=0)
        {
            if(!IsServer || !Alive || !float.IsFinite(damage) || damage<=0)return;
            if(CrestSession.Instance&&!CrestSession.Instance.Campaign&&!CrestAILab.Current&&!CrestPhysicsLab.Current&&!CrestEnemyHazard.Active)return;
            if(Id=="crusher" && Modules.Value!=0)return;
            if(!Revealed.Value){Revealed.Value=true;pauseUntil=Time.time+Ability["revealTime"].F(0.65f);SetAction(9,Ability["revealTime"].F(.65f));}
            // Shield HP is consumed only by an exact hit on the separate visible zone 8.
            // Area damage and exposed limbs must not be intercepted by an imaginary frontal cone.
            if(explosive && damage>0){
                float energy=Mathf.Clamp(Mathf.Sqrt(damage/42f)*1.6f,.2f,2.4f);
                ReportImpact(0,direction,transform.position-Vector3.up*(Height*.14f),damage,false,10,energy);
                if(push.sqrMagnitude<.01f)Displace(direction,energy*4.4f);
            }
            if(damage>0)Guard();
            // The armored head takes exactly 10% of incoming damage; Strike did not apply
            // the usual neck/head multiplier, and its armor cannot trigger instant decapitation.
            if(head && Id=="shield-heavy")damage*=.10f;
            if(MainBoss.Value && !CrestSession.Instance.Campaign){
                float armor=Data["survival"]["armor"].F();
                if((precise||talentDirect)&&CrestTalentCombat.Role(source,0)&&!CrestTalentCombat.ProcActive)armor*=1-.06f*source.Talent(0,2);
                damage*=1-Mathf.Clamp01(armor);
            }
            if(Encounter)damage=EncounterDamage(damage,precise,point);
            bool direct=(precise||talentDirect)&&source&&source.IsSpawned&&!CrestTalentCombat.ProcActive;
            bool weak=precise&&TalentWeak(head,point);
            if(direct){damage*=TalentVulnerability();damage=source.TalentDirectModifier(this,damage,weak,Vector3.Distance(source.transform.position,precise?point:transform.position));}
            float beforeHit=HP.Value;
            HP.Value=Mathf.Max(0,HP.Value-damage);
            CrestTalentEventLedger.Record(source&&source.IsSpawned?source.NetworkObjectId:ulong.MaxValue,NetworkObjectId,"enemy_hp",Mathf.Max(0,beforeHit-HP.Value));
            if(Id=="hook" && HP.Value<beforeHit)BreakHookAt(HookPoint.Value);
            if(source && source.IsSpawned){
                source.Dealt.Value+=Mathf.Max(0,beforeHit-HP.Value);TalentTrackAssist(source,Mathf.Max(0,beforeHit-HP.Value));
                if(HP.Value<=0)source.Frags.Value++;
            }
            CrestSession.Instance.Effect(5,precise?point:transform.position,direction,0xc41523,0.4f,0.65f);
            if(HP.Value<=0)
            {
                if(Id=="bomber")explosive=detonated||ruptured;
                dying=true;TalentDeath(source,head,direct,talentBaseDamage>0?talentBaseDamage:damage);fissureLaunching=false;if(Burning.Value)Burning.Value=false;Modules.Value=0;Exposed.Value=false;ClearEncounter();busy=false;StopAllCoroutines();if(agent.enabled)agent.enabled=false;hitbox.enabled=false;SetAction(head || explosive?5:4);push=CrestData.Load("config/physics.json")["enabled"].B(true)?Vector3.zero:direction.normalized*(Id=="brute" || Boss?0:Id=="runner"?5:2);deadUntil=Time.time+(detonated?.42f:8);CrestSession.Instance.Kills.Value++;CrestSession.Instance.OnEnemyKilled();CrestPlayer.KillPay(this);
                if(detonated && !CrestData.Load("config/physics.json")["enabled"].B(true))CrestSession.Instance.Effect(7,transform.position,Vector3.zero,0xb71424,1,Height);
                if(detonated)CrestCombat.Explosion(transform.position,Ability["blastRadius"].F(3.85f)*1.3f,Ability["blastDamage"].F(43)*1.23f,true,transform,credit:source,bomberFx:true);
                if(Id=="healer-bug" && Variant.Value!=9)CrestCombat.Cloud(transform.position-Vector3.up*Height/2,Ability["cloudRadius"].F(3),Ability["cloudDuration"].F(7),Ability["cloudDamage"].F(9),Ability["healPerSecond"].F(50),attacker:this);
                if(Id=="venom")StartCoroutine(VenomDeath());
                DeathRpc(direction,explosive,head,ruptured);
            }
            else if(!precise && !explosive && !busy && Time.time>pauseUntil){SetAction(3,.22f);pauseUntil=Time.time+0.22f;}
            if(direct)source.TalentDirectApplied(this,Mathf.Max(0,beforeHit-HP.Value),weak);
        }
        IEnumerator VenomDeath()
        {
            yield return new WaitForSeconds(1.2f);
            if(!IsSpawned || !IsServer)yield break;
            {var d=Ability["death"];CrestCombat.Explosion(transform.position,d["radius"].F(7),d["blastDamage"].F(29),true,transform,0x9cff22);CrestCombat.Cloud(transform.position-Vector3.up*Height/2,d["radius"].F(7),d["duration"].F(7),d["tickDamage"].F(9),attacker:this);}
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]void DeathRpc(Vector3 direction,bool explosive,bool head,bool shred){DeathSound(shred);ruptured=shred;if(hitbox)hitbox.enabled=false;var appearance=GetComponent<CrestEnemyAppearance>();if(appearance)appearance.ReceiveDeath(direction,explosive,head);}
        float heardHP=-1,heardShield,nextPain,nextAlert;
        int heardPhase,heardModules;
        bool heardGuard,heardCore,heardDeath;
        string SoundId=>Variant.Value==6?"drummer":Variant.Value==8?"crusher":Profile;
        bool Voice(string cue,float gain=.29f){
            return CrestSoundBank.Play(SoundId+"/"+cue,transform.position,gain,false,Boss?3:2,0,cue=="dead"?null:transform);
        }
        void DeathSound(bool shred){
            if(heardDeath)return;
            heardDeath=true;
            if(!Voice("dead",.37f)){
                var old=CrestAudio.Enemy(Id,"dead");if(old && audioSource)audioSource.PlayOneShot(old,.6f);
            }
            if(SoundId=="healer-bug")Voice("ability_cloud");
            if(Id=="venom")Voice("ability_vapor_death");
            if(Id=="bomber" && shred)Voice("ability_rupture");
        }
        string CastVoice(int a){
            if(a==HookReleaseAction)return "cast";
            if(a==HookPullAction)return "pull";
            if(a==9)return "reveal";
            if(a==CrestAuthoredMotion.ChargeStart)return "charge";
            if(a==CrestAuthoredMotion.SlamTriple)return "slam";
            if(a==22)return Id=="oracle"?"push":"slam";
            if(a!=20)return null;
            switch(SoundId){
                case "bomber":return "fuse";
                case "spitter":return "spit";
                case "stalker":return "leap";
                case "screecher":return "cone";
                case "screecher-support":return "buff";
                case "healer":return "spray";
                case "healer-bug":return "heal";
                case "healer-beam":return "beam";
                case "brood":return "jump";
                case "armor":return "charge";
                case "venom":return Phase.Value==2?"volley":"spray";
                case "crusher":return "deploy";
                case "phantom":return "lay";
                case "oracle":return Phase.Value==2?"dual_field":"pull";
                case "titan":return Phase.Value==2?"multi_cast":"cast";
                default:return null;
            }
        }
        void SoundState(bool changed){
            if(!Alive || heardDeath)return;
            if(heardHP>=0){
                if(HP.Value<heardHP && Time.time>=nextPain){
                    nextPain=Time.time+.34f;
                    if(!Voice("hit",.21f)){
                        var old=CrestAudio.Enemy(Id,"hit");if(old)audioSource.PlayOneShot(old,.4f);
                    }
                }
                if(Phase.Value==2 && heardPhase!=2)Voice("ability_phase2",.48f);
                if(Guarding.Value && !heardGuard)Voice(Id=="shield"?"ability_guard":"ability_brace");
                if(heardShield>0 && Shield.Value<=0 && Id=="shield")Voice("ability_shield_break");
                if(heardModules!=0 && Modules.Value==0 && Id=="crusher")Voice("ability_shield_down");
                if(!heardCore && Exposed.Value && Id=="titan")Voice("ability_core_open");
            }else if(SoundId=="brood")Voice("ability_hatch");
            heardHP=HP.Value;heardShield=Shield.Value;heardGuard=Guarding.Value;
            heardModules=Modules.Value;heardCore=Exposed.Value;heardPhase=Phase.Value;
            if(!changed)return;
            int a=Action.Value;
            if(a==1 && Time.time>=nextAlert && (Id=="grunt" || Id=="runner")){
                nextAlert=Time.time+13;
                Voice(Id=="grunt"?"ability_alert":"ability_sprint",.14f);
            }
            string cue=CastVoice(a);
            if(a==2 && Sequence.Value%2==0){
                if(Id=="brute")cue="heavy_swing";
                if(Id=="biohead")cue="dive";
                if(Id.StartsWith("mimic"))cue="snap";
            }
            if(cue!=null && Voice("ability_"+cue,(Id=="bomber" || Id=="spitter" || Id=="stalker" || Id=="screecher" || Id=="hook" || Id=="drummer" || Boss)?.50f:.38f))return;
            if((a==2 || a==20 || a==22) && !Voice("attack")){
                var old=Id=="grunt"?CrestRoster.Attack:CrestAudio.Enemy(Id,"attack");
                if(old)audioSource.PlayOneShot(old,.6f);
            }
        }
        void Visual()
        {
            if(!Alive && hitbox)hitbox.enabled=false;
            bool changed=lastAction!=Action.Value || lastSeq!=Sequence.Value;
            if(audioSource)SoundState(changed);
            if(Alive && Revealed.Value && audioSource && Time.time>=ambientAt){
                ambientAt=Time.time+Random.Range(5f,11f);
                if(!Voice("ambient",.125f)){
                    if(Id=="grunt")CrestRoster.Growl(audioSource);
                    else {var clip=CrestAudio.Enemy(Id,"ambient");if(clip)audioSource.PlayOneShot(clip,.25f);}
                }
            }
            lastAction=Action.Value;lastSeq=Sequence.Value;
        }
    }
}

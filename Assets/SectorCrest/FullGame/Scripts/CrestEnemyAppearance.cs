using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemyAppearance : MonoBehaviour
    {
        static readonly Dictionary<int,Bounds> referenceBounds=new Dictionary<int,Bounds>();
        CrestCorpsePhysics corpse;bool physicsStarted,deathPending,deathExplosive,deathHead;Vector3 deathDirection;
        CapsuleCollider rootCollider;
        CrestEnemy actor;Transform motion,model,shield;GameObject disguise;CrestModelAnimation animationPlayer;
        int kind=-1,phase=-1,variant=-1,sequence=-1,action=-1;float actionAt;bool procedural,hidden,deathAnimation;
        readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
        readonly List<Transform[]> legs=new List<Transform[]>();readonly List<Transform> jaws=new List<Transform>();
        readonly Dictionary<Transform,Quaternion> rest=new Dictionary<Transform,Quaternion>();
        readonly List<Material> ghostMaterials=new List<Material>();readonly List<Renderer> ghostRenderers=new List<Renderer>();readonly List<Material[]> originalMaterials=new List<Material[]>();
        readonly Dictionary<Transform,Vector3> lastBones=new Dictionary<Transform,Vector3>();
        readonly Dictionary<Transform,Vector3> jointMotion=new Dictionary<Transform,Vector3>();
        void RecordBones()
        {
            if(Time.deltaTime<.0001f)return;
            foreach(var pair in bones)
            {
                var joint=pair.Value;if(!joint)continue;
                if(lastBones.TryGetValue(joint,out var previous))
                    jointMotion[joint]=Vector3.ClampMagnitude((joint.position-previous)/Time.deltaTime-carry,4);
                lastBones[joint]=joint.position;
            }
        }
        Vector3 lastLocation,carry,impactPoint;float impactTime=-20,impactDamage;int lastMask;
        void Awake(){actor=GetComponent<CrestEnemy>();rootCollider=GetComponent<CapsuleCollider>();}
        Vector3 FeetAnchor=>rootCollider?rootCollider.center-Vector3.up*rootCollider.height*.5f:Vector3.down*actor.Height*.5f;
        float fatalAt=-1;
        Vector3 incoming;
        readonly List<(Transform bone,Vector3 position,Quaternion rotation)> entryPose=new List<(Transform,Vector3,Quaternion)>();
        public string DeathStatus => corpse ? corpse.Report() : physicsStarted ? "Завершено" :
            fatalAt<0 ? "Анимация" : $"Потеря равновесия • {Time.time-fatalAt:F2} с";
        public bool Ready=>model || physicsStarted;
        internal void PrepareArenaSpawn()
        {
            if(!actor)Awake();
            if(!CrestVisualLibrary.Current)
            {
                if(!warnedMissingLibrary)
                    Debug.LogWarning("Sector Crest: VisualLibrary отсутствует. Спавн отключён. Проверь импорт моделей.",this);
                warnedMissingLibrary=true;
                return;
            }
            if(!model || kind!=actor.Kind.Value || phase!=actor.Phase.Value || variant!=actor.Variant.Value)Build();
            if(!model || !enabled)return;
            model.parent.gameObject.SetActive(actor.Revealed.Value);
            if(disguise)
            {
                disguise.SetActive(!actor.Revealed.Value);
                disguise.transform.localPosition=Vector3.up*.35f;
            }
            if(shield)shield.gameObject.SetActive(StavenShieldVisible);
        }
        static bool warnedMissingLibrary;
#if UNITY_EDITOR
        static bool showArenaZones;
        static int checkedFrame=-1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOverlay(){showArenaZones=false;checkedFrame=-1;warnedMissingLibrary=false;}
        void InspectArena()
        {
            if(CrestPhysicsLab.Current || !actor.Alive || !actor.Anatomy)return;
            if(checkedFrame!=Time.frameCount)
            {
                checkedFrame=Time.frameCount;
                var keys=UnityEngine.InputSystem.Keyboard.current;
                if(keys!=null && keys.f8Key.wasPressedThisFrame)showArenaZones=!showArenaZones;
            }
            if(!showArenaZones || !CrestPlayer.Local)return;
            Camera cam=CrestPlayer.Local.view;
            if(!cam || !cam.isActiveAndEnabled)return;
            Vector3 offset=transform.position-cam.transform.position;
            if(offset.sqrMagnitude<=144f && Vector3.Dot(cam.transform.forward,offset)>0)
                actor.Anatomy.DrawZones(cam);
        }
#endif
        void Build()
        {
            springs.Clear();UndoStavenPose();UndoTraversalContact();
            if(motion)Destroy(motion.gameObject);foreach(var material in ghostMaterials)Destroy(material);ghostMaterials.Clear();ghostRenderers.Clear();originalMaterials.Clear();rest.Clear();bones.Clear();legs.Clear();jaws.Clear();
            kind=actor.Kind.Value;phase=actor.Phase.Value;variant=actor.Variant.Value;fallUntil=-1;authoredFall=false;lastMask=actor.LostParts.Value;deathAnimation=false;hidden=false;sequence=-1;action=-1;shield=null;disguise=null;
            motion=CrestVisualFactory.Group(transform,"Appearance",FeetAnchor);
            string key="enemy/"+(actor.Id=="venom" && phase==2?"venom-phase-2":actor.Id);
            var entry=actor.Extra;
            var go=entry!=null?CrestVisualLibrary.Create(entry,motion,key):CrestVisualLibrary.Spawn(key,motion,out entry);procedural=!go;
            if(!go){Debug.LogError("[SC] Missing GLB "+key,this);enabled=false;return;}
            model=go.transform;
            animationPlayer=go.AddComponent<CrestModelAnimation>();animationPlayer.Bind(entry==null?null:entry.clips);animationPlayer.EnableNaturalTransitions();procedural=procedural || !animationPlayer.Available;

            Bounds pose;
            int templateId=entry!=null && entry.prefab?entry.prefab.GetInstanceID():0;
            if(templateId==0 || !referenceBounds.TryGetValue(templateId,out pose))
            {
                var neutral=animationPlayer.Match("SC_Idle","Sector_Idle","Idle","Walking","Running");
                if(neutral!=null){animationPlayer.Play(neutral,true);animationPlayer.Hold();animationPlayer.SampleNow();}
                pose=CrestVisualLibrary.BoundsOf(go);if(templateId!=0)referenceBounds[templateId]=pose;}
            CrestVisualLibrary.Fit(go,motion,actor.Height,true,true,pose);
            foreach(var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)){skin.updateWhenOffscreen=true;skin.quality=SkinQuality.Bone4;}
            foreach(var bone in model.GetComponentsInChildren<Transform>(true)){rest[bone]=bone.localRotation;bones[bone.name]=bone;}
            foreach(var chain in actor.Data["skeleton"]["legs"].Items){var list=new List<Transform>();foreach(var name in chain.Items)list.Add(Node(name.S()));legs.Add(list.ToArray());}
            foreach(var name in actor.Data["skeleton"]["jaws"].Items)jaws.Add(Node(name.S()));
            if(actor.detailed)actor.detailed.gameObject.SetActive(false);if(actor.fallbackBody)actor.fallbackBody.gameObject.SetActive(false);if(actor.clips)actor.clips.enabled=false;
            ResetStavenPose();
            if(actor.Id=="shield")BuildStavenShield();
            ApplyStavenPose();
            if(actor.Id.StartsWith("mimic"))disguise=CrestVisualFactory.Pickup(actor.Id=="mimic"?1:2,0,motion);
            if(actor.Id=="stalker")foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
            {ghostRenderers.Add(renderer);originalMaterials.Add(renderer.sharedMaterials);foreach(var material in renderer.sharedMaterials){var ghost=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));ghost.color=new Color(.025f,.035f,.055f,.20f);if(ghost.HasProperty("_BaseColor"))ghost.SetColor("_BaseColor",ghost.color);ghost.SetFloat("_Surface",1);ghost.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);ghost.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);ghost.SetInt("_ZWrite",0);ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");ghost.renderQueue=3000;ghostMaterials.Add(ghost);}}
            lastLocation=transform.position;carry=Vector3.zero;lastBones.Clear();jointMotion.Clear();
            actor.Anatomy=motion.gameObject.AddComponent<CrestAnatomy>();actor.Anatomy.Setup(actor,model,shield,disguise);
            // Accessories are presentation, not enemy damage surfaces.
            actor.BindKit(go);
            for(int bit=1;bit<CrestAnatomy.Names.Length;bit++)if((actor.LostParts.Value&(1<<bit))!=0)actor.Anatomy.Sever(bit,Vector3.zero,false);
        }
        string FromConfig(string key)
        {
            J value=actor.Data["animations"][key];var candidates=new List<string>();foreach(var item in value.Items){string name=item["name"].S(item.S());if(name!="")candidates.Add(name);}
            if(candidates.Count>0)return candidates[Mathf.Abs(actor.Sequence.Value)%candidates.Count];return value.S();
        }
        bool previousRun,previousHurt,previousGuard;
        float fallUntil=-1,evalCheck;
        bool authoredFall;
        string Auth(params string[] names)
        {
            foreach(var n in names){var hit=animationPlayer.Exact(n);if(hit!=null)return hit;}
            return null;
        }
        bool AuthPlaying=>animationPlayer && !string.IsNullOrEmpty(animationPlayer.Playing) && animationPlayer.Playing.StartsWith("SC_",System.StringComparison.Ordinal);
        bool IsAuthoredCrawl=>AuthPlaying && (animationPlayer.Playing.StartsWith("SC_Crawl",System.StringComparison.Ordinal) || animationPlayer.Playing=="SC_FallToCrawl");
        bool HurtGait => actor.HP.Value<=actor.MaxHP.Value*.45f || (CrestAuthoredMotion.MultiLeg(actor) && (actor.LostParts.Value&CrestAnatomy.MultiLegMask)!=0);
        string CrawlClip()
        {
            int mask=actor.LostParts.Value&48;
            return Auth(mask==48?"SC_CrawlBoth":mask==16?"SC_CrawlLeft":"SC_CrawlRight","SC_Crawl");
        }
        string DamagedCreatureClip(int mask)
        {
            if(actor.Id=="biohead" && (mask&192)!=0)
                return Auth((mask&64)!=0?"SC_DamagedFlightLeft":"SC_DamagedFlightRight","SC_DamagedFlight");
            if(actor.Variant.Value==7 || actor.Variant.Value==9)
            {
                bool l=(mask&((1<<9)|(1<<11)|(1<<13)|(1<<15)))!=0;
                bool r=(mask&((1<<10)|(1<<12)|(1<<14)|(1<<16)))!=0;
                if(l || r)
                    return actor.Variant.Value==9?Auth(l?"SC_Brood_DamagedLeft":"SC_Brood_DamagedRight","SC_Brood_Run"):
                        Auth(l && r?"SC_CrawlBoth":l?"SC_CrawlLeft":"SC_CrawlRight","SC_PistonMove");
                return null;
            }
            if(actor.Id=="healer-bug" || actor.Id=="screecher-support")
            {
                // Source GLB leg-chain side by bone-index mapping, not by humanoid labels.
                int left=actor.Id=="healer-bug"?(1<<9)|(1<<11):(1<<10)|(1<<11)|(1<<13);
                int right=actor.Id=="healer-bug"?(1<<10)|(1<<12):(1<<9)|(1<<12)|(1<<14);
                bool l=(mask&left)!=0,r=(mask&right)!=0;
                if(l || r)return Auth(l && r?"SC_CrawlBoth":l?"SC_CrawlLeft":"SC_CrawlRight","SC_HurtWalk");
            }
            return null;
        }
        void EvaluateDistance()
        {
            if(Time.time<evalCheck || !animationPlayer)return;evalCheck=Time.time+.31f+(actor.NetworkObjectId%7)*.018f;
            float closest=float.MaxValue;
            foreach(var p in CrestPlayer.All)if(p && p.Alive)closest=Mathf.Min(closest,(p.transform.position-transform.position).sqrMagnitude);
            // Keep close/attacking/ragdoll-entry bones exact; only reduce idle/run evaluation far from every player.
            animationPlayer.SetEvaluationInterval(CrestPhysicsLab.Current || (action!=0 && action!=1)?0:closest>6400?.05f:closest>2025?1f/30f:0);
        }
        float AuthoredSeconds(bool loop)
        {
            if(loop)return 0;
            // Lab changes the old actions directly, so use normal preview lengths there.
            if(!CrestPhysicsLab.Current && actor.MotionDuration.Value>.015f)return actor.MotionDuration.Value;
            if(action==2)return actor.Ability["meleeDuration"].F(actor.Id=="healer-bug"?.85f:.75f);
            if(action==22)return .8f;
            if(action==4 || action==5)return actor.Id=="venom"?1.2f:0;
            return 0;
        }
        void SeekNetwork(bool loop,float seconds)
        {
            if(loop || seconds<=0 || CrestPhysicsLab.Current || !NetworkManager.Singleton)return;
            float age=(float)(NetworkManager.Singleton.ServerTime.Time-actor.MotionStarted.Value);
            // Bound catch-up to the action duration. A stale snapshot cannot seek into a different clip.
            if(age>0 && age<seconds+.25f)animationPlayer.SeekRealTime(age);
        }
        void Update()
        {
            if(physicsStarted || !actor || !actor.IsSpawned || !CrestVisualLibrary.Current)return;
            UndoStavenPose();UndoHit();UndoTraversalContact();UndoPose();
            if(kind!=actor.Kind.Value || phase!=actor.Phase.Value || variant!=actor.Variant.Value)Build();
            if(!model || !enabled)return;
            if(Time.deltaTime>.0001f)carry=Vector3.Lerp(carry,Vector3.ClampMagnitude((transform.position-lastLocation)/Time.deltaTime,9),1-Mathf.Exp(-16*Time.deltaTime));
            lastLocation=transform.position;
            if(actor.LostParts.Value!=0)for(int bit=1;bit<CrestAnatomy.Names.Length;bit++)if((actor.LostParts.Value&(1<<bit))!=0)actor.Anatomy.Sever(bit,Vector3.zero,false);
            if((deathPending || actor.HP.Value<=0) && (!actor.Boss || (actor.Id!="armor" && actor.Id!="venom")) && CrestData.Load("config/physics.json")["enabled"].B(true))
            {
                if(fatalAt<0)
                {
                    fatalAt=Time.time;incoming=carry;actionAt=fatalAt;action=deathHead?5:4;
                    if(!actor.ruptured && actor.Id!="biohead" && (actor.Id!="bomber" || !deathExplosive) && !procedural)
                    {
                        foreach(var bone in rest.Keys)if(bone)entryPose.Add((bone,bone.localPosition,bone.localRotation));
                        string fall=Auth("SC_Death")??animationPlayer.Match(actor.Id=="brute"?"Shot_and_Slow_Fall_Backward":"",
                            deathHead?"Shot_and_Blown_Back":"Knock_Down_1",FromConfig("death"),"Dying","Death");
                        deathAnimation=animationPlayer.Play(fall,false,0,true);
                    }
                }
                float lead=actor.ruptured || actor.Crawling || (actor.Id=="bomber" && deathExplosive) || actor.Id=="biohead"?0f:
                    actor.Id=="brute"?.46f:deathExplosive?.055f:momentumBank.magnitude*BankDecay>1.55f?.06f:actor.Id=="runner"?.08f:.115f;
                if(Time.time-fatalAt<lead)return;
                for(int rendererIndex=0;rendererIndex<ghostRenderers.Count;rendererIndex++)if(ghostRenderers[rendererIndex])ghostRenderers[rendererIndex].sharedMaterials=originalMaterials[rendererIndex];
                if(animationPlayer)animationPlayer.ReleaseToPhysics();ApplyHit(false);if(disguise)disguise.SetActive(false);model.parent.gameObject.SetActive(true);if(shield)shield.gameObject.SetActive(false);
                motion.SetParent(CrestMap.Root?CrestMap.Root.transform:null,true);
                physicsStarted=true;corpse=motion.gameObject.AddComponent<CrestCorpsePhysics>();
                corpse.profile=actor.Profile;corpse.shredded=actor.ruptured;
                corpse.Begin(model,actor.Id=="bomber" && !deathExplosive?"grunt":actor.Id,actor.Height,deathDirection,deathExplosive,deathHead,incoming,fatalAt-impactTime<.3f?impactPoint:transform.position,fatalAt-impactTime<.3f?impactDamage:40,actor.LostParts.Value,jointMotion,fatalAt-impactTime<.32f?momentumBank*Mathf.Exp(-Mathf.Max(0,fatalAt-impactTime)*4.2f):Vector3.zero);return;
            }
            model.parent.gameObject.SetActive(actor.Revealed.Value);if(disguise){disguise.SetActive(!actor.Revealed.Value);disguise.transform.localPosition=Vector3.up*.35f;}
            EvaluateDistance();
            // The authored FallToCrawl plays once on a newly lost leg, then enters the correct asymmetric cycle.
            // Legacy procedural Crawl must not tilt a pose that is already authored near the floor.
            int mask=actor.LostParts.Value;
            bool newCrawl=(lastMask&48)==0 && (mask&48)!=0 && CrestAuthoredMotion.Humanoid(actor);
            if(authoredFall && actor.Action.Value!=0 && actor.Action.Value!=1){authoredFall=false;fallUntil=-1;}
            if(authoredFall && Time.time<fallUntil && actor.Alive){lastMask=mask;return;}
            if(authoredFall){authoredFall=false;action=-1;}
            if(newCrawl && actor.Alive && (actor.Action.Value==0 || actor.Action.Value==1))
            {
                string fall=Auth("SC_FallToCrawl");
                if(fall!=null){
                    authoredFall=true;fallUntil=Time.time+animationPlayer.ClipLength(fall,.68f);lastMask=mask;
                    action=actor.Action.Value;sequence=actor.Sequence.Value;actionAt=Time.time;
                    animationPlayer.SetEvaluationInterval(0);animationPlayer.Play(fall,false,0,true);return;
                }
            }
            if((action==1 || (action==21 && CrestPhysicsLab.Current)) && !procedural)
            {
                float reference=actor.Crawling?actor.GaitSpeed*.44f:actor.GaitSpeed;
                float ratio=CrestPhysicsLab.Current?1:carry.magnitude/Mathf.Max(.20f,reference);
                animationPlayer.SetStride(Mathf.Clamp(GaitRate()*ratio*CrestPace.Tempo(actor),.25f,2.4f));
            }
            bool hurt=HurtGait;
            if(action==actor.Action.Value && sequence==actor.Sequence.Value && lastMask==mask &&
                (action!=1 || (previousRun==actor.RunningGait && previousHurt==hurt && previousGuard==actor.Guarding.Value)))return;
            previousRun=actor.RunningGait;previousHurt=hurt;previousGuard=actor.Guarding.Value;lastMask=mask;
            action=actor.Action.Value;sequence=actor.Sequence.Value;actionAt=Time.time;string clip=null;
            bool loop=action==0 || action==1 || action==7 || CrestAuthoredMotion.IsLoop(action);
            string crawl=CrestAuthoredMotion.Humanoid(actor) && actor.Crawling?CrawlClip():null;
            string damagedCreature=DamagedCreatureClip(mask);
            switch(action)
            {
                case 0:
                    clip=crawl??(actor.Id=="biohead"?damagedCreature:null)??Auth("SC_Idle")??animationPlayer.Match(FromConfig("idle"),"Sector_Idle","Idle","Breathing");
                    if(clip==null){clip=animationPlayer.Match("Walking","Walk");animationPlayer.Play(clip,true);animationPlayer.Hold();return;}break;
                case 1:
                    clip=crawl??damagedCreature??Auth(hurt?"SC_HurtWalk":actor.RunningGait?"SC_Run":"SC_Walk",
                        actor.RunningGait?"SC_Run":"SC_Walk");
                    if(clip==null)clip=animationPlayer.Match(actor.Crawling?"Sector_Crawl":"",FromConfig(actor.RunningGait?"run":"walk"),actor.RunningGait?"Running":"Walking","Running","Walking","Walk","Run");
                    break;
                case 2:
                    clip=Auth(crawl!=null || (damagedCreature!=null && actor.Id!="biohead")?"SC_CrawlAttack":"",actor.Id=="shield" && actor.Shield.Value<=0?"SC_UnshieldedMelee":"",
                        actor.Id=="grunt" && (++strikeIndex+Seed)%2==1?"SC_MeleeB":"","SC_Melee");
                    if(clip==null)clip=animationPlayer.Match(FromConfig(actor.Id=="shield" && actor.Shield.Value<=0?"unshieldedMelee":"melee"),actor.Boss?"Sector_RightPunch":"Sector_Swipe","Attack","Left_Hook","Punch","Bite","Slash","Kick","Shield_Push_Left");break;
                case 3:if(crawl!=null){clip=Auth("SC_CrawlHit");if(clip==null){clip=crawl;loop=true;}}else clip=Auth("SC_Hit")??animationPlayer.Match(FromConfig("hit"),"Hit_Reaction","HitReaction","Taking_Punch","React","Hurt");break;
                case 4:case 5:clip=Auth("SC_Death")??animationPlayer.Match(FromConfig("death"),actor.Boss?"Sector_ForwardFall":"",action==5?"Shot_and_Blown_Back":"Knock_Down_1","Dying","Dead","Death","Shot_and_Slow_Fall_Backward");break;
                case 6:clip=Auth(actor.Variant.Value==5?"SC_JumpAir":"",actor.Boss?"SC_ClimbUp":"SC_Jump","SC_VaultLow","SC_JumpAir","SC_ClimbUp")??animationPlayer.Match(FromConfig("jump"),"Regular_Jump","Jumping_Down","Jump");break;
                case 7:clip=Auth("SC_LadderLoop","SC_ClimbUp")??animationPlayer.Match(FromConfig("ladder"),"Slow_Ladder_Climb","Fast_Ladder_Climb","Ladder");break;
                case 20:clip=Auth(actor.Id=="bomber"?"SC_Fuse":"",actor.Id=="healer-beam" && (sequence&1)!=0?"SC_CastAlt":"","SC_Cast","SC_Melee")??animationPlayer.Match(FromConfig("cast"),FromConfig("heal"),FromConfig("scream"),"Scream","Roar","Skill_01","Crouch_Walk_Left_with_Torch_inplace","Crouch","Attack");break;
                case 21:
                    clip=Auth(CrestPhysicsLab.Current?"SC_Run":"",actor.Id=="stalker"?"SC_Lunge":"",actor.Id=="stalker"?"SC_JumpAir":"","SC_Charge","SC_Run","SC_Walk")??animationPlayer.Match("Sector_Charge","Run_02","Running","Run");
                    loop=CrestPhysicsLab.Current || actor.Id!="stalker";break;
                case 22:clip=Auth("SC_Slam","SC_Melee")??animationPlayer.Match("Sector_RightSlam","Smash","Slam","Charged_Upward_Slash","Attack");break;
                case 9:clip=Auth("SC_Reveal","SC_Melee")??animationPlayer.Match(FromConfig("reveal"),"Reveal","Attack");break;
                case CrestAuthoredMotion.JumpStart:clip=Auth("SC_JumpStart","SC_ClimbUp","SC_VaultLow")??animationPlayer.Match("Regular_Jump","Jump");break;
                case CrestAuthoredMotion.JumpAir:clip=Auth("SC_JumpAir","SC_VaultLow","SC_ClimbUp")??animationPlayer.Match("Regular_Jump","Jump");break;
                case CrestAuthoredMotion.JumpLand:clip=Auth("SC_JumpLand","SC_ClimbDown","SC_Idle")??animationPlayer.Match("Jumping_Down","Idle");break;
                case CrestAuthoredMotion.VaultLow:clip=Auth("SC_VaultLow","SC_ClimbUp","SC_JumpAir")??animationPlayer.Match("Regular_Jump","Jump");break;
                case CrestAuthoredMotion.ClimbUp:clip=Auth("SC_ClimbUp","SC_VaultLow","SC_Walk")??animationPlayer.Match("Regular_Jump","Walking");break;
                case CrestAuthoredMotion.ClimbDown:clip=Auth("SC_ClimbDown","SC_JumpLand","SC_Walk")??animationPlayer.Match("Jumping_Down","Walking");break;
                case CrestAuthoredMotion.LadderEnter:clip=Auth("SC_LadderEnter","SC_LadderLoop","SC_ClimbUp")??animationPlayer.Match("Slow_Ladder_Climb","Sector_Ladder");break;
                case CrestAuthoredMotion.LadderLoop:clip=Auth("SC_LadderLoop","SC_ClimbUp")??animationPlayer.Match("Slow_Ladder_Climb","Sector_Ladder");break;
                case CrestAuthoredMotion.LadderExit:clip=Auth("SC_LadderExit","SC_ClimbUp","SC_Idle")??animationPlayer.Match("Ladder_Climb_Finish","Sector_Ladder");break;
                case CrestAuthoredMotion.LadderDown:clip=Auth("SC_LadderDown","SC_LadderLoop","SC_ClimbDown")??animationPlayer.Match("Slow_Ladder_Climb","Sector_Ladder");break;
                case CrestAuthoredMotion.PhaseOut:clip=Auth("SC_PhaseTransition","SC_Idle");break;
                case CrestAuthoredMotion.PhaseIn:clip=actor.Id=="venom"?Auth("SC_PhaseTransition","SC_Idle"):Auth("SC_Idle");break;
                case CrestAuthoredMotion.ChargeStart:clip=Auth("SC_ChargeStart","SC_JumpStart","SC_Idle");break;
                case CrestAuthoredMotion.ChargeBrake:clip=Auth("SC_ChargeBrake","SC_JumpLand","SC_Idle");break;
                case CrestAuthoredMotion.SlamTriple:clip=Auth("SC_SlamTriple","SC_Slam");break;
                case CrestEnemy.HookWindupAction:clip=Auth("SC_HookWindup","SC_Cast");break;
                case CrestEnemy.HookReleaseAction:clip=Auth("SC_HookRelease","SC_Cast");break;
                case CrestEnemy.HookPullAction:clip=Auth("SC_HookPull","SC_Idle");loop=true;break;
                case CrestEnemy.HookRecoverAction:clip=Auth("SC_HookRecover","SC_Idle");break;
            }
            int skin=actor.Variant.Value;
            if(skin==5 && action==20)clip=Auth("SC_HookSequence")??clip;
            if(skin==6 && (action==22||action==20))clip=Auth("SC_DrumSlam")??clip;
            if(skin==7 && action==1)clip=damagedCreature??Auth("SC_PistonMove")??clip;
            if(skin==7 && action==20)clip=Auth("SC_Pulse")??clip;
            bool traversal=CrestAuthoredMotion.IsTraversal(action)||action==6||action==7;
            bool descending=action==CrestAuthoredMotion.ClimbDown||action==CrestAuthoredMotion.LadderDown;
            if(skin==7 && traversal)
                clip=Auth(descending?"SC_ClimbDown":"SC_ClimbUp")??clip;
            if(skin==8)
            {
                // A previously unconditional Idle fallback erased the selected climb/phase/slam clip.
                // Keep the existing action protocol; select the appropriate visual action only.
                if(traversal)clip=Auth(descending?"SC_ClimbDown":"SC_ClimbUp")??clip??Auth("SC_RelayMove");
                else
                {
                    bool two=actor.Phase.Value==2;
                    string state=action==1?(two?"MovePhase2":"Move"):action==2?"Melee":action==3?"Hit":
                        action==20?(two?"DualPulse":"Pulse"):action==21?"Run":action==22?"Cast":
                        action==CrestAuthoredMotion.PhaseIn||action==CrestAuthoredMotion.PhaseOut?"Transition":
                        action==4||action==5?"Death":two?"IdlePhase2":"Idle";
                    clip=Auth("SC_Relay"+state)??clip;
                }
            }
            if(skin==9)
            {
                if(traversal)clip=Auth(descending?"SC_ClimbDown":"SC_ClimbUp")??clip??Auth("SC_Brood_Run");
                else clip=(action==1?damagedCreature:null)??Auth("SC_Brood_"+(action==1?"Run":action==2?"Bite":action==3?"Hit":action==20?"Lunge":action==21?"Run":action==4||action==5?"Death":action==9?"Hatch":"Idle"))??clip;
            }
            if(actor.Boss && CrestRoster.Slot(actor.Id)>=10)
            {
                bool two=actor.Phase.Value==2;
                if(traversal)
                {
                    // New bosses already have climbing/clearance poses in their own GLBs.
                    // Do not select Idle while the server is moving the actor through a traversal.
                    clip=Auth(actor.Id=="oracle"?(descending?"SC_ClearanceDown":"SC_ClearanceUp"):
                        (descending?"SC_ClimbDown":"SC_ClimbUp"))??clip??animationPlayer.Match("Move");
                }
                else
                {
                    string ability=actor.Id=="phantom"?(two?"MultiSpawn":"LayCocoon"):actor.Id=="oracle"?(two?"DualField":"Pull"):(two?"MultiCast":"Cast");
                    string state=action==CrestAuthoredMotion.PhaseIn||action==CrestAuthoredMotion.PhaseOut?"PhaseTransition":
                        action==4||action==5?"Death":action==3?"Hit":action==1?(two?"MovePhase2":"Move"):
                        action==20?ability:action==22?"Push":action==2?"Melee":two?"IdlePhase2":"Idle";
                    // These bosses previously reused their spell/deploy animation as ordinary melee.
                    clip=animationPlayer.Exact(state)??(action==2?animationPlayer.Exact(ability):null)??animationPlayer.Match(state)??clip??animationPlayer.Match("Idle");
                }
            }
            bool restart=!loop;
            float seconds=AuthoredSeconds(loop);
            // A looping gait retains its current phase until its actual clip changes.
            string previous=animationPlayer.Playing;
            bool played=animationPlayer.Play(clip,loop,seconds,restart);
            if(played && action==1 && previous!=clip && crawl==null && !authoredFall && !animationPlayer.KeptCycleOnPlay)
                animationPlayer.SetCycle(Seed*.618034f);
            if(played)SeekNetwork(loop,seconds);
            if(played && action==0 && crawl!=null)animationPlayer.Hold();
            if(action!=0 && action!=1)animationPlayer.SetEvaluationInterval(0);
            if(action==4 || action==5)deathAnimation=played;
        }
        void LateUpdate()
        {
            if(physicsStarted || !model || !actor || !actor.IsSpawned){if(actor && actor.IsSpawned)actor.KitFrame();return;}
            UndoStavenPose();float age=Time.time-actionAt,walk=action==1 || action==21 || action==7 || CrestAuthoredMotion.IsTraversal(action)?1:0;float t=Time.time*(action==21?13:actor.GaitSpeed*3.2f);
            motion.localRotation=Quaternion.identity;motion.localPosition=FeetAnchor;
            if(procedural)
            {
                foreach(var pair in rest)if(pair.Key)pair.Key.localRotation=pair.Value;
                foreach(var pair in rest)
                {
                    string name=pair.Key.name;
                    if(name.StartsWith("sk-part-leg"))Rotate(pair.Key,new Vector3(Mathf.Sin(t+(name.EndsWith("Left")?0:Mathf.PI))*30*walk,0,0));
                    if(name.StartsWith("sk-part-arm"))Rotate(pair.Key,new Vector3(Mathf.Sin(t+(name.EndsWith("Left")?Mathf.PI:0))*22*walk-(action==2 || action==22?Mathf.Sin(Mathf.Clamp01(age/.75f)*Mathf.PI)*65:0),0,0));
                }
                int i=0;foreach(var chain in legs)
                {float stride=Mathf.Sin(t+(i%2)*Mathf.PI);int joint=0;foreach(var bone in chain){Rotate(bone,new Vector3(action==7?-45:stride*walk*(joint==0?18:12),0,stride*walk*(i%2==0?12:-12)));joint++;}i++;}
                foreach(var jaw in jaws)Rotate(jaw,new Vector3((action==2 || action==9?45:12)*Mathf.Sin(Mathf.Min(1,age)*Mathf.PI),0,0));
                if(actor.Id=="biohead")
                {Rotate(Node("Bone_004"),new Vector3(8,Mathf.Sin(t*2)*16,Mathf.Sin(t*2)*35));Rotate(Node("Bone_002"),new Vector3(8,-Mathf.Sin(t*2)*16,-Mathf.Sin(t*2)*35));}
                if(actor.Id=="venom" && phase==2)
                {
                    foreach(string code in new[]{"007","011","045","049"})Rotate(Node("Bone_"+code),new Vector3(Mathf.Sin(t+(code=="007" || code=="049"?0:Mathf.PI))*28*walk,0,0));
                    foreach(string code in new[]{"050","078","086","085"})Rotate(Node("Bone_"+code),new Vector3(action==20?-24:Mathf.Sin(Time.time*1.6f)*3,0,0));
                }
                if(!actor.Alive){motion.localRotation=Quaternion.Euler(Mathf.SmoothStep(0,85,age/(actor.Id=="venom"?1.2f:actor.Boss?2.2f:1.0f)),0,0);motion.localPosition-=Vector3.up*Mathf.SmoothStep(0,actor.Height*.20f,age/1.5f);}
                else if(actor.Id!="biohead")motion.localPosition+=Vector3.up*Mathf.Abs(Mathf.Sin(t))*.025f*walk;
            }
            if(!procedural && !actor.Alive && !deathAnimation){motion.localRotation=Quaternion.Euler(Mathf.SmoothStep(0,85,age/(actor.Id=="venom"?1.2f:1.5f)),0,0);}
            if(action==3 && actor.Alive && !AuthPlaying)motion.localRotation*=Quaternion.Euler(-Mathf.Sin(Mathf.Clamp01(age/.32f)*Mathf.PI)*9,0,0);
            if(action==20 && actor.Id=="venom" && phase==1 && !AuthPlaying)motion.localScale=Vector3.Lerp(Vector3.one,new Vector3(1,.87f,1),Mathf.Sin(Mathf.Clamp01(age)*Mathf.PI));else motion.localScale=Vector3.one;
            if(!actor.Alive && actor.Id=="venom" && (action==4 || action==5) && age>=1.2f)
                motion.gameObject.SetActive(false);
            if(fatalAt>=0 && deathAnimation && entryPose.Count>0)
            {
                float mix=Mathf.SmoothStep(0,1,(Time.time-fatalAt)/.12f);
                foreach(var pose in entryPose)if(pose.bone)
                {
                    pose.bone.localPosition=Vector3.Lerp(pose.position,pose.bone.localPosition,mix);
                    pose.bone.localRotation=Quaternion.Slerp(pose.rotation,pose.bone.localRotation,mix);
                }
                if(mix>=1)entryPose.Clear();
            }
            if(fatalAt>=0 && !deathAnimation)
            {
                float lean=Mathf.SmoothStep(0,14,(Time.time-fatalAt)/.32f);
                Vector3 axis=Vector3.Cross(Vector3.up,deathDirection);
                motion.rotation=Quaternion.AngleAxis(lean,axis.sqrMagnitude>.001f?axis.normalized:transform.right)*transform.rotation;
            }
            if(actor.Crawling && actor.Alive && CrestAuthoredMotion.Humanoid(actor) && !IsAuthoredCrawl && !AuthPlaying)Crawl(age);
            LivingPose();ApplyTraversalContact();ApplyHit();
            ApplyStavenPose();TumblePose();RecordBones();
            // Hook chain uses the completed animated/IK pose, not last frame's hand socket.
            if(actor && actor.IsSpawned)actor.KitFrame();
            if(ghostRenderers.Count>0)
            {
                bool conceal=actor.Alive && CrestPlayer.Local && Vector3.Distance(CrestPlayer.Local.transform.position,transform.position)>actor.Ability["revealDistance"].F(10);
                if(conceal!=hidden){hidden=conceal;int offset=0;for(int r=0;r<ghostRenderers.Count;r++){var materials=new Material[originalMaterials[r].Length];for(int m=0;m<materials.Length;m++)materials[m]=conceal?ghostMaterials[offset++]:originalMaterials[r][m];ghostRenderers[r].sharedMaterials=materials;}}
            }
            if(actor.Anatomy)actor.Anatomy.PoseChanged();
#if UNITY_EDITOR
            InspectArena();
#endif
        }
        float crawlMix,cycle;
        Transform Joint(string key)
        {
            // SmartRig Hooker names are numeric, unlike the usual Mixamo rigs.
            if(actor && actor.Variant.Value==5)
            {
                string number=key switch{
                    "Hips"=>"000","Spine"=>"002","Spine1"=>"001","Spine2"=>"009","Neck"=>"016","Head"=>"015",
                    "LeftArm"=>"020","LeftForeArm"=>"019","LeftHand"=>"026",
                    "RightArm"=>"024","RightForeArm"=>"023","RightHand"=>"028",
                    "LeftUpLeg"=>"008","LeftLeg"=>"007","LeftFoot"=>"006",
                    "RightUpLeg"=>"005","RightLeg"=>"004","RightFoot"=>"003",_=>null};
                if(number!=null){var b=Node("Bone_"+number);if(b)return b;}
            }
            return Node("mixamorig"+key)??Node(key);
        }
        // Cosmetic fire anchors are sampled after the final animation/IK pose.
        internal bool BurnAnchors(out Vector3 middle,out Vector3 left,out Vector3 right)
        {
            middle=left=right=transform.position;
            if(!actor || !actor.Alive || !model || !motion || !motion.gameObject.activeInHierarchy || physicsStarted)return false;
            float h=Mathf.Max(.35f,actor.Height);
            Vector3 center=actor.Crawling?motion.position+Vector3.up*h*.20f:motion.position+motion.up*h*.56f;
            var spine=Joint("Spine2")??Joint("Spine1")??Joint("Spine");
            // Some creatures have no humanoid naming. The fitted visual holder is still posed.
            if(spine && spine.gameObject.activeInHierarchy)center=spine.position;
            Vector3 side=motion.right*h*.15f;
            middle=center;left=center-side;right=center+side;
            if((actor.LostParts.Value&(1<<2))==0){var shoulder=Joint("LeftArm");if(shoulder && shoulder.gameObject.activeInHierarchy)left=Vector3.Lerp(center,shoulder.position,.82f);}
            if((actor.LostParts.Value&(1<<3))==0){var shoulder=Joint("RightArm");if(shoulder && shoulder.gameObject.activeInHierarchy)right=Vector3.Lerp(center,shoulder.position,.82f);}
            return true;
        }
        void AimJoint(Transform joint,Transform end,Vector3 desired,float mix)
        {
            if(!joint || !end)return;
            var delta=Quaternion.FromToRotation(end.position-joint.position,transform.TransformDirection(desired));
            joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,mix)*joint.rotation;
        }
        void Crawl(float age)
        {
            crawlMix=Mathf.MoveTowards(crawlMix,1,Time.deltaTime*3.4f);
            float blend=Mathf.SmoothStep(0,1,crawlMix);
            float speed=Mathf.Clamp01(carry.magnitude);
            cycle+=Time.deltaTime*(2+speed*5);
            float wave=Mathf.Sin(cycle)*speed;
            var hips=Joint("Hips");
            float h=actor.Height;
            Vector3 anchor=hips?hips.position:motion.position+transform.up*h*.5f;
            Vector3 pivot=Vector3.Lerp(anchor,motion.position+Vector3.up*h*.115f-transform.forward*h*.13f,blend);
            var tilt=Quaternion.AngleAxis(79*blend,transform.right);
            motion.rotation=tilt*motion.rotation;
            motion.position=pivot+tilt*(motion.position-anchor);
            AimJoint(Joint("Neck"),Joint("Head"),new Vector3(0,.82f,.55f),blend);
            var head=Joint("Head");
            if(head && rest.TryGetValue(head,out var neutral))
                head.localRotation=Quaternion.Slerp(head.localRotation,neutral*Quaternion.Euler(-28,0,0),blend);
            float swipe=action==2?Mathf.Sin(Mathf.Clamp01(age/.75f)*Mathf.PI):0;
            for(int i=0;i<2;i++)
            {
                string side=i==0?"Left":"Right";float sign=i==0?-1:1;
                float reach=wave*sign;
                AimJoint(Joint(side+"Arm"),Joint(side+"ForeArm"),new Vector3(sign*.42f,-.66f+.18f*reach,.45f+.55f*reach+swipe),blend);
                AimJoint(Joint(side+"ForeArm"),Joint(side+"Hand"),new Vector3(-sign*.32f,-.22f+.4f*swipe,1),blend);
                AimJoint(Joint(side+"UpLeg"),Joint(side+"Leg"),new Vector3(sign*.18f,-.14f,-1),blend);
                AimJoint(Joint(side+"Leg"),Joint(side+"Foot"),new Vector3(sign*.08f,.1f+.12f*reach,-1),blend);
            }
        }
        public void ReceiveDeath(Vector3 direction,bool explosive,bool head)
        {deathDirection=direction;deathExplosive=explosive;deathHead=head;deathPending=true;if(physicsStarted && corpse)corpse.ApplyImpulse(direction,explosive,head);}
        // Original GLB points mirrored along X for the imported glTF coordinate system.
        static readonly Vector3[] dorsal={
            new Vector3(.80f,2.10f,-.58f),new Vector3(-.72f,2.12f,-.62f),
            new Vector3(.42f,2.38f,-.72f),new Vector3(-.34f,2.42f,-.75f)};
        public Vector3 AcidOrigin(int index,Vector3 fallback)
        {
            if(!model || phase!=actor.Phase.Value || variant!=actor.Variant.Value)return fallback;
            if(phase==2)
            {
                if(index>=2 && index<6)return model.TransformPoint(dorsal[index-2]);
                var gland=Node(index==0?"Bone_080":"Bone_083");
                return gland?gland.position:fallback;
            }
            var head=Node("Head")??Node("mixamorigHead");
            return head?head.position+(transform.forward+Vector3.up)*actor.Height*.13f:fallback;
        }
        Transform Node(string name){if(bones.TryGetValue(name,out var bone))return bone;foreach(var pair in bones)if(pair.Key.EndsWith(":"+name))return pair.Value;return null;}
        void Rotate(Transform bone,Vector3 degrees){if(bone && rest.TryGetValue(bone,out var q))bone.localRotation=q*Quaternion.Euler(degrees);}
        void OnDestroy(){foreach(var material in ghostMaterials)if(material)Destroy(material);}
    }
}

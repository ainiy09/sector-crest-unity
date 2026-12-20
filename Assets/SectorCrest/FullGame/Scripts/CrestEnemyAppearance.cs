using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemyAppearance : MonoBehaviour
    {
        static readonly Dictionary<int,Bounds> referenceBounds=new Dictionary<int,Bounds>();
        CrestCorpsePhysics corpse;bool physicsStarted,deathPending,deathExplosive,deathHead;Vector3 deathDirection;
        CapsuleCollider rootCollider;
        CrestEnemy actor;Transform motion,model,shield;GameObject disguise;CrestModelAnimation animationPlayer;
        int kind=-1,phase=-1,sequence=-1,action=-1;float actionAt;bool procedural,hidden,deathAnimation;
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
        Vector3 lastLocation,carry,impactPoint,impactVector;float impactTime=-20,impactDamage;int impactZone,lastMask;
        Transform recoilBone;Quaternion beforeRecoil,afterRecoil;bool applied;
        public void Impact(int zone,Vector3 direction,Vector3 point,float damage,bool cut)
        {
            impactPoint=point;impactVector=direction;impactDamage=damage;impactZone=zone;impactTime=Time.time;
            if(cut && actor.Anatomy)actor.Anatomy.Sever(zone,direction,true);
        }
        void RestoreRecoil()
        {
            if(applied && recoilBone && Quaternion.Angle(recoilBone.localRotation,afterRecoil)<.001f)recoilBone.localRotation=beforeRecoil;
            applied=false;
        }
        void Recoil()
        {
            float t=(Time.time-impactTime)/.34f;if(t>=1 || !actor.Alive)return;
            string part=impactZone==1?"Head":impactZone==2?"LeftArm":impactZone==3?"RightArm":impactZone==4?"LeftUpLeg":impactZone==5?"RightUpLeg":"Spine2";
            recoilBone=Node("mixamorig:"+part)??Node("mixamorig"+part)??Node(part)??Node("sk-part-head")??Node("Bone_000");
            if(!recoilBone)return;
            float weight=Mathf.Sin(Mathf.PI*Mathf.Sqrt(t))*(1-t)*Mathf.Clamp(impactDamage*.55f,5,26)*(actor.Boss || actor.Id=="brute"?.32f:1);
            var axis=Vector3.Cross(Vector3.up,impactVector).normalized;
            beforeRecoil=recoilBone.localRotation;recoilBone.rotation=Quaternion.AngleAxis(weight,axis)*recoilBone.rotation;afterRecoil=recoilBone.localRotation;applied=true;
        }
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
                    Debug.LogWarning("Sector Crest: VisualLibrary отсутствует. Активны резервные капсулы. Проверь импорт моделей.",this);
                warnedMissingLibrary=true;
                return;
            }
            if(!model || kind!=actor.Kind.Value || phase!=actor.Phase.Value)Build();
            model.parent.gameObject.SetActive(actor.Revealed.Value);
            if(disguise)
            {
                disguise.SetActive(!actor.Revealed.Value);
                disguise.transform.localPosition=Vector3.up*.35f;
            }
            if(shield)shield.gameObject.SetActive(actor.Shield.Value>0 && actor.Alive);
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
            if(motion)Destroy(motion.gameObject);foreach(var material in ghostMaterials)Destroy(material);ghostMaterials.Clear();ghostRenderers.Clear();originalMaterials.Clear();rest.Clear();bones.Clear();legs.Clear();jaws.Clear();
            kind=actor.Kind.Value;phase=actor.Phase.Value;deathAnimation=false;hidden=false;sequence=-1;action=-1;shield=null;disguise=null;
            motion=CrestVisualFactory.Group(transform,"Appearance",FeetAnchor);
            string key="enemy/"+(actor.Id=="venom" && phase==2?"venom-phase-2":actor.Id);
            var go=CrestVisualLibrary.Spawn(key,motion,out var entry);procedural=!go;
            if(!go)go=CrestVisualFactory.Enemy(actor.Id,actor.Data,motion);
            model=go.transform;
            animationPlayer=go.AddComponent<CrestModelAnimation>();animationPlayer.Bind(entry==null?null:entry.clips);procedural=procedural || !animationPlayer.Available;
            string neutral=animationPlayer.Match("Sector_Idle","Idle","Walking","Running");
            if(neutral!=null){animationPlayer.Play(neutral,true);animationPlayer.Hold();animationPlayer.SampleNow();}
            Bounds pose;
            int templateId=entry!=null && entry.prefab?entry.prefab.GetInstanceID():0;
            if(templateId==0 || !referenceBounds.TryGetValue(templateId,out pose))
            {pose=CrestVisualLibrary.BoundsOf(go);if(templateId!=0)referenceBounds[templateId]=pose;}
            CrestVisualLibrary.Fit(go,motion,actor.Height,true,true,pose);
            foreach(var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
            foreach(var bone in model.GetComponentsInChildren<Transform>(true)){rest[bone]=bone.localRotation;bones[bone.name]=bone;}
            foreach(var chain in actor.Data["skeleton"]["legs"].Items){var list=new List<Transform>();foreach(var name in chain.Items)list.Add(Node(name.S()));legs.Add(list.ToArray());}
            foreach(var name in actor.Data["skeleton"]["jaws"].Items)jaws.Add(Node(name.S()));
            if(actor.detailed)actor.detailed.gameObject.SetActive(false);if(actor.fallbackBody)actor.fallbackBody.gameObject.SetActive(false);if(actor.clips)actor.clips.enabled=false;
            if(actor.Id=="shield")
            {
                var anchor=Node("mixamorigLeftHand")??Node("LeftHand");
                // Follow the hand position in LateUpdate; keep shield facing the enemy's forward axis.
                var s=CrestVisualLibrary.Spawn("equipment/staven-shield",motion,out var unused);
                if(s){shield=CrestVisualFactory.Group(motion,"ShieldMount",Vector3.zero);CrestVisualLibrary.Fit(s,shield,actor.Ability["shieldHeight"].F(1.48f),true,false);}
            }
            if(actor.Id.StartsWith("mimic"))disguise=CrestVisualFactory.Pickup(actor.Id=="mimic"?1:2,0,motion);
            if(actor.Id=="stalker" || actor.Id=="phantom")foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
            {ghostRenderers.Add(renderer);originalMaterials.Add(renderer.sharedMaterials);foreach(var material in renderer.sharedMaterials){var ghost=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));ghost.color=new Color(.025f,.035f,.055f,.20f);if(ghost.HasProperty("_BaseColor"))ghost.SetColor("_BaseColor",ghost.color);ghost.SetFloat("_Surface",1);ghost.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);ghost.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);ghost.SetInt("_ZWrite",0);ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");ghost.renderQueue=3000;ghostMaterials.Add(ghost);}}
            lastLocation=transform.position;carry=Vector3.zero;lastBones.Clear();jointMotion.Clear();
            actor.Anatomy=motion.gameObject.AddComponent<CrestAnatomy>();actor.Anatomy.Setup(actor,model,shield,disguise);
            for(int bit=1;bit<15;bit++)if((actor.LostParts.Value&(1<<bit))!=0)actor.Anatomy.Sever(bit,Vector3.zero,false);
        }
        string FromConfig(string key)
        {
            J value=actor.Data["animations"][key];var candidates=new List<string>();foreach(var item in value.Items){string name=item["name"].S(item.S());if(name!="")candidates.Add(name);}
            if(candidates.Count>0)return candidates[Mathf.Abs(actor.Sequence.Value)%candidates.Count];return value.S();
        }
        void Update()
        {
            if(physicsStarted || !actor || !actor.IsSpawned || !CrestVisualLibrary.Current)return;
            RestoreRecoil();UndoPose();
            if(kind!=actor.Kind.Value || phase!=actor.Phase.Value)Build();
            if(Time.deltaTime>.0001f)carry=Vector3.Lerp(carry,Vector3.ClampMagnitude((transform.position-lastLocation)/Time.deltaTime,9),1-Mathf.Exp(-16*Time.deltaTime));
            lastLocation=transform.position;
            if(actor.LostParts.Value!=0)for(int bit=1;bit<15;bit++)if((actor.LostParts.Value&(1<<bit))!=0)actor.Anatomy.Sever(bit,Vector3.zero,false);
            if((deathPending || actor.HP.Value<=0) && (!actor.Boss || (actor.Id!="armor" && actor.Id!="venom")) && CrestData.Load("config/physics.json")["enabled"].B(true))
            {
                if(fatalAt<0)
                {
                    fatalAt=Time.time;incoming=carry;actionAt=fatalAt;action=deathHead?5:4;
                    if(actor.Id!="biohead" && actor.Id!="bomber" && !procedural)
                    {
                        foreach(var bone in rest.Keys)if(bone)entryPose.Add((bone,bone.localPosition,bone.localRotation));
                        string fall=animationPlayer.Match(actor.Id=="brute"?"Shot_and_Slow_Fall_Backward":"",
                            deathHead?"Shot_and_Blown_Back":"Knock_Down_1",FromConfig("death"),"Dying","Death");
                        deathAnimation=animationPlayer.Play(fall,false,0,true);
                    }
                }
                float lead=actor.Crawling || actor.Id=="bomber" || actor.Id=="biohead"?0f:
                    actor.Id=="brute"?.46f:deathExplosive?.08f:actor.Id=="runner"?.08f:.13f;
                if(Time.time-fatalAt<lead)return;
                for(int rendererIndex=0;rendererIndex<ghostRenderers.Count;rendererIndex++)if(ghostRenderers[rendererIndex])ghostRenderers[rendererIndex].sharedMaterials=originalMaterials[rendererIndex];
                if(animationPlayer)animationPlayer.ReleaseToPhysics();if(disguise)disguise.SetActive(false);model.parent.gameObject.SetActive(true);if(shield)shield.gameObject.SetActive(false);
                motion.SetParent(CrestMap.Root?CrestMap.Root.transform:null,true);
                physicsStarted=true;corpse=motion.gameObject.AddComponent<CrestCorpsePhysics>();
                corpse.Begin(model,actor.Id,actor.Height,deathDirection,deathExplosive,deathHead,incoming,fatalAt-impactTime<.3f?impactPoint:transform.position,fatalAt-impactTime<.3f?impactDamage:40,actor.LostParts.Value,jointMotion);return;
            }
            model.parent.gameObject.SetActive(actor.Revealed.Value);if(disguise){disguise.SetActive(!actor.Revealed.Value);disguise.transform.localPosition=Vector3.up*.35f;}
            if(action==1 && !procedural)animationPlayer.SetStride(Mathf.Clamp(GaitRate()*carry.magnitude/Mathf.Max(.5f,actor.Data["speed"].F(2)),.58f,1.45f));
            if(action==actor.Action.Value && sequence==actor.Sequence.Value && lastMask==actor.LostParts.Value)return;lastMask=actor.LostParts.Value;
            action=actor.Action.Value;sequence=actor.Sequence.Value;actionAt=Time.time;string clip=null;bool loop=action==0 || action==1 || action==7;
            switch(action)
            {
                case 0:clip=animationPlayer.Match(FromConfig("idle"),"Sector_Idle","Idle","Breathing");if(clip==null){clip=animationPlayer.Match("Walking","Walk");animationPlayer.Play(clip,true);animationPlayer.Hold();return;}break;
                case 1:clip=animationPlayer.Match((actor.LostParts.Value&48)!=0?"Sector_Crawl":"",FromConfig(actor.Data["speed"].F()>3?"run":"walk"),actor.Data["speed"].F()>3?"Running":"Walking","Running","Walking","Walk","Run");break;
                case 2:clip=animationPlayer.Match(FromConfig(actor.Id=="shield" && actor.Shield.Value<=0?"unshieldedMelee":"melee"),actor.Boss?"Sector_RightPunch":"Sector_Swipe","Attack","Left_Hook","Punch","Bite","Slash","Kick","Shield_Push_Left");break;
                case 3:clip=animationPlayer.Match(FromConfig("hit"),"Hit_Reaction","HitReaction","Taking_Punch","React","Hurt");break;
                case 4:case 5:clip=animationPlayer.Match(FromConfig("death"),actor.Boss?"Sector_ForwardFall":"",action==5?"Shot_and_Blown_Back":"Knock_Down_1","Dying","Dead","Death","Shot_and_Slow_Fall_Backward");break;
                case 6:clip=animationPlayer.Match(FromConfig("jump"),"Regular_Jump","Jumping_Down","Jump");break;
                case 7:clip=animationPlayer.Match(FromConfig("ladder"),"Slow_Ladder_Climb","Fast_Ladder_Climb","Ladder");break;
                case 20:clip=animationPlayer.Match(FromConfig("cast"),FromConfig("heal"),FromConfig("scream"),"Scream","Roar","Skill_01","Crouch_Walk_Left_with_Torch_inplace","Crouch","Attack");break;
                case 21:clip=animationPlayer.Match("Sector_Charge","Run_02","Running","Run");loop=true;break;
                case 22:clip=animationPlayer.Match("Sector_RightSlam","Smash","Slam","Charged_Upward_Slash","Attack");break;
                case 9:clip=animationPlayer.Match(FromConfig("reveal"),"Reveal","Attack");break;
            }
            if(action==2 && actor.Id=="grunt" && (++strikeIndex+Seed)%2==1){
                var alternative=animationPlayer.Match("Left_Hook","Punch","Slash","Attack_02");
                if(!string.IsNullOrEmpty(alternative))clip=alternative;
            }
            bool played=animationPlayer.Play(clip,loop,action==2?actor.Ability["meleeDuration"].F(actor.Id=="healer-bug"?.85f:.75f):action==22?.8f:(action==4 || action==5) && actor.Id=="venom"?1.2f:0,!loop);if(played && action==1)animationPlayer.SetCycle(Seed*.618034f);if(action==4 || action==5)deathAnimation=played;
        }
        void LateUpdate()
        {
            if(physicsStarted || !model || !actor.IsSpawned)return;float age=Time.time-actionAt,walk=action==1 || action==21 || action==7?1:0;float t=Time.time*(action==21?13:actor.Data["speed"].F(2)*3.2f);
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
            if(action==3 && actor.Alive)motion.localRotation*=Quaternion.Euler(-Mathf.Sin(Mathf.Clamp01(age/.32f)*Mathf.PI)*9,0,0);
            if(action==20 && actor.Id=="venom" && phase==1)motion.localScale=Vector3.Lerp(Vector3.one,new Vector3(1,.87f,1),Mathf.Sin(Mathf.Clamp01(age)*Mathf.PI));else motion.localScale=Vector3.one;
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
            if(actor.Guarding.Value && actor.Id=="shield-heavy" && actor.Alive)
            {
                var skull=Node("mixamorig:Head")??Node("mixamorigHead")??Node("Head");
                if(skull && rest.TryGetValue(skull,out var neutralHead))skull.localRotation=neutralHead*Quaternion.Euler(30,0,0);
            }
            if(actor.Crawling && actor.Alive)Crawl(age);
            LivingPose();Recoil();RecordBones();
            if(shield)
            {shield.gameObject.SetActive(actor.Shield.Value>0 && actor.Alive);var hand=Node("mixamorigLeftHand")??Node("LeftHand");shield.position=hand?hand.position+transform.forward*.18f:transform.position+transform.forward*.50f;shield.rotation=transform.rotation;
                if(actor.Guarding.Value)shield.position=transform.position+transform.forward*.5f+Vector3.up*(actor.Height*.07f);}
            if(ghostRenderers.Count>0)
            {
                bool conceal=actor.Alive && CrestPlayer.Local && Vector3.Distance(CrestPlayer.Local.transform.position,transform.position)>actor.Ability["revealDistance"].F(10);
                if(conceal!=hidden){hidden=conceal;int offset=0;for(int r=0;r<ghostRenderers.Count;r++){var materials=new Material[originalMaterials[r].Length];for(int m=0;m<materials.Length;m++)materials[m]=conceal?ghostMaterials[offset++]:originalMaterials[r][m];ghostRenderers[r].sharedMaterials=materials;}}
            }
#if UNITY_EDITOR
            InspectArena();
#endif
        }
        float crawlMix,cycle;
        Transform Joint(string key)=>Node("mixamorig"+key)??Node(key);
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
            if(!model || phase!=actor.Phase.Value)return fallback;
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

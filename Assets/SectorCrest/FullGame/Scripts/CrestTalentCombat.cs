using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // All talent damage decisions run only on the host. A proc cannot start another proc.
    internal static class CrestTalentCombat
    {
        static int depth,fieldDepth,deviceDepth;
        static CrestSession budgetSession;
        static readonly Queue<float> budgetTeam=new Queue<float>();
        static readonly Dictionary<ulong,Queue<float>> budgetPlayer=new Dictionary<ulong,Queue<float>>();
        static void Expire(Queue<float> queue,float now){while(queue.Count>0&&now-queue.Peek()>=1)queue.Dequeue();}
        internal static bool DeviceActive=>deviceDepth>0;
        internal static void Device(Action action){using(var scope=CrestTalentEventLedger.Child(CrestTalentEventLedger.Kind.Device)){deviceDepth++;try{action();}finally{deviceDepth--;}}}
        internal static bool TrySecondaryDetonation(CrestPlayer source){
            if(!Playing||!source||!source.IsSpawned||!source.Alive)return false;
            if(budgetSession!=CrestSession.Instance){budgetSession=CrestSession.Instance;budgetTeam.Clear();budgetPlayer.Clear();}
            float now=Time.time;Expire(budgetTeam,now);if(!budgetPlayer.TryGetValue(source.NetworkObjectId,out Queue<float> events)){events=new Queue<float>();budgetPlayer[source.NetworkObjectId]=events;}Expire(events,now);
            if(events.Count>=24||budgetTeam.Count>=64)return false;events.Enqueue(now);budgetTeam.Enqueue(now);return true;
        }
        internal static bool ProcActive=>depth>0;
        internal static bool FieldActive=>fieldDepth>0;
        internal static bool Playing=>CrestSession.Instance && CrestSession.Instance.IsServer &&
            !CrestSession.Instance.Campaign && !CrestAILab.Current && !CrestPhysicsLab.Current && (CrestSession.Instance.Phase.Value==1 || CrestSession.Instance.Phase.Value==2);
        internal static bool Role(CrestPlayer p,int role)=>p && p.IsSpawned && p.Survival && p.Role.Value==role;
        internal static void Proc(Action action,bool field=false){using(var scope=CrestTalentEventLedger.Child(field?CrestTalentEventLedger.Kind.Field:CrestTalentEventLedger.Kind.Secondary)){depth++;if(field)fieldDepth++;try{action();}finally{depth--;if(field)fieldDepth--;}}}
        internal static bool Reach(Vector3 a,Vector3 b,float radius,Transform ignore=null)=>
            (a-b).sqrMagnitude<=radius*radius && Mathf.Abs(a.y-b.y)<2.5f && CrestCombat.Visible(a,b,ignore);
        internal static List<CrestEnemy> Near(Vector3 at,float radius,Transform ignore=null)
        {
            var list=new List<CrestEnemy>();foreach(var e in CrestEnemy.All)if(e && e.Alive && Reach(at,e.transform.position,radius,ignore))list.Add(e);
            list.Sort((a,b)=>(a.transform.position-at).sqrMagnitude.CompareTo((b.transform.position-at).sqrMagnitude));return list;
        }
        internal static void Splash(CrestPlayer source,Vector3 at,float radius,float damage,int color,int cap=24)
        {
            if(!TrySecondaryDetonation(source))return;
            if(Role(source,5))CrestSession.Instance.Effect(CrestClassVfx.StrikeImpact,CrestSecondaryZone.GroundPoint(at),Vector3.zero,0,1.2f,radius);else CrestSession.Instance.Effect(1,at,Vector3.zero,color,.35f,radius);
            var targets=Near(at,radius,source.transform);Proc(()=>{
                for(int i=0;i<Mathf.Min(cap,targets.Count);i++)if(targets[i] && targets[i].Alive)
                {var e=targets[i];e.Hurt(damage,(e.transform.position-at).normalized,false,false,source:source);}
            });
        }
    }
    public partial class CrestPlayer
    {
        float talentPreviousAttack=-10,talentContinuousStart=-10,talentLastWeak=-10,talentMedicBuffUntil,talentStaticAt;
        int talentAttackGun=-1,talentWeakCount,talentSuppressCount,talentExplosionCount;
        CrestEnemy talentWeakTarget,talentShotWeakTarget,talentAimTarget;
        float talentAimAt,talentAimTick,talentAimMarkedAt;
        bool talentShotCrit,talentShotWeak,talentShotDifferent,talentProcUsed,talentSuppressionUsed,talentPrimaryExplosionUsed,talentBloodFountainUsed,talentVerdictUsed;
        float talentGhostBoost=1;CrestTalentEventLedger.Scope talentAttackScope;
        float talentHealSecondStart;float talentHealSecond;
        public float TalentMedicDamageFactor=>CrestTalentCombat.Role(this,2)&&Time.time<talentMedicBuffUntil?1+.04f*Talent(2,2):1;
        
        public void TalentBeginAttack(bool primary=true)
        {
            talentAttackScope=CrestTalentEventLedger.Root(primary?CrestTalentEventLedger.Kind.Primary:CrestTalentEventLedger.Kind.Alternate,NetworkObjectId);
            TalentMainAttack=primary;talentShotWeak=false;talentShotDifferent=false;talentShotWeakTarget=null;talentProcUsed=false;talentSuppressionUsed=false;talentPrimaryExplosionUsed=false;talentBloodFountainUsed=false;talentVerdictUsed=false;
            talentShotCrit=false;talentGhostBoost=1;if(!primary)return;
            if(talentAttackGun!=Selected.Value || Time.time-talentPreviousAttack>.45f){talentContinuousStart=Time.time;}
            talentAttackGun=Selected.Value;talentPreviousAttack=Time.time;
            if(Time.time-talentLastWeak>3){talentWeakCount=0;talentWeakTarget=null;}
            float crit=0;if(CrestTalentCombat.Role(this,0)&&Talent(0,1)>0)crit=.02f*Talent(0,1);else if(CrestTalentCombat.Role(this,4)&&Talent(0,2)>0)crit=.05f;
            talentShotCrit=UnityEngine.Random.value<crit;
            talentGhostBoost=CrestTalentCombat.Role(this,4)?TalentConsumeGhostShift():1; // consumes the next primary attack, even if it misses
        }
        public void TalentResetAttackSequence(){talentAttackGun=-1;talentWeakCount=0;talentWeakTarget=null;talentPreviousAttack=-10;talentContinuousStart=-10;}
        public void TalentEndAttack()
        {
            if(TalentMainAttack&&CrestTalentCombat.Role(this,4)&&Talent(0,4)>0)
            {
                if(!talentShotWeak || talentShotDifferent){talentWeakCount=0;talentWeakTarget=null;}
                else
                {
                    if(talentWeakTarget!=talentShotWeakTarget)talentWeakCount=0;
                    talentWeakTarget=talentShotWeakTarget;talentLastWeak=Time.time;
                    talentWeakCount=talentWeakCount>=5?0:talentWeakCount+1;
                }
            }
            TalentMainAttack=false;talentShotCrit=false;talentGhostBoost=1;talentAttackScope.Dispose();
        }
        public float TalentContinuousFactor()=>CrestTalentCombat.Role(this,0)&&TalentMainAttack&&Time.time-talentContinuousStart>=2?1+.05f*Talent(1,3):1;
        internal float TalentDirectModifier(CrestEnemy enemy,float damage,bool weak,float range)
        {
            if(!Survival||!IsServer||CrestTalentCombat.ProcActive||damage<=0)return damage;
            int role=Role.Value;
            if(role==0){
                if(weak)damage*=1+.06f*Talent(0,0);
                if(TalentMainAttack&&talentShotCrit)damage*=1.5f;
                if(Talent(0,4)>0 && weak){float fraction=enemy.HP.Value/Mathf.Max(1,enemy.MaxHP.Value);
                    if(enemy.Boss){if(fraction<=.25f)damage*=1.15f;}
                    else if(fraction<=(enemy.Data["special"].B()?.12f:.25f))damage=Mathf.Max(damage,enemy.HP.Value+1);
                }
                if(TalentMainAttack && Talent(1,4)>0 && !talentSuppressionUsed){talentSuppressionUsed=true;talentSuppressCount++;if(talentSuppressCount>=5){talentSuppressCount=0;damage*=1.7f;CrestSession.Instance.Effect(CrestClassVfx.Suppression,transform.position+Vector3.up*.5f,enemy.transform.position,0,.18f,.035f);}}
            }else if(role==4){
                float permanent=weak?1.30f+.05f*Talent(0,0):1;
                Vector3 toSource=transform.position-enemy.transform.position;if(Vector3.Dot(enemy.transform.forward,toSource.normalized)<=-.5f)permanent*=1.25f+.08f*Talent(0,1);
                int longRange=Talent(2,0);if(longRange>0){if(range>15)permanent*=1+.05f*longRange;else if(range>=8)permanent*=1.05f;}
                if(enemy.Data["special"].B()&&!enemy.Boss)permanent*=1+.05f*Talent(2,2);
                if(enemy.Boss&&Talent(2,4)>0)permanent*=1.2f;
                damage*=Mathf.Min(2,permanent);
                if(TalentMainAttack)damage*=talentGhostBoost;
                bool verdict=false;
                if(TalentMainAttack&&Talent(0,4)>0&&weak){
                    if(!talentShotWeak){talentShotWeak=true;talentShotWeakTarget=enemy;}else if(talentShotWeakTarget!=enemy)talentShotDifferent=true;
                    verdict=!talentVerdictUsed&&talentWeakCount>=5&&talentWeakTarget==enemy&&!talentShotDifferent;if(verdict)talentVerdictUsed=true;
                }
                if(verdict)damage*=enemy.Boss?2:3;
                else if((TalentMainAttack&&talentShotCrit)||(TalentUltActive&&weak))damage*=Mathf.Min(2.5f,1.5f+.10f*Talent(0,2));

            }
            return damage;
        }
        internal void TalentDirectApplied(CrestEnemy enemy,float actual,bool weak)
        {
            if(!IsServer||!Survival||CrestTalentCombat.ProcActive||actual<=0)return;
            if(enemy.Boss&&weak&&enemy.TalentRewardEligible)TalentChargeWeakBossBonus(actual);
            int role=Role.Value;
            if(role==2){
                TalentReceiveVampirism(actual*.006f*Talent(2,0),12);
                if(TalentMainAttack&&!talentProcUsed&&enemy.Alive&&Talent(1,1)>0){talentProcUsed=true;if(UnityEngine.Random.value<.04f*Talent(1,1))enemy.TalentPoison(this,0);}
            }
            // Exactly one strongest symbiosis aura; no overlap stacking and no cooldown spending on zero HP.
            CrestPlayer medic=null;foreach(var p in All)if(p&&p.Alive&&CrestTalentCombat.Role(p,2)&&p.Talent(2,4)>0&&
                CrestTalentCombat.Reach(transform.position,p.transform.position,10)){
                if(p==this && All.Exists(q=>q&&q!=this&&q.IsSpawned))continue;medic=p;break;
            }
            if(medic)TalentReceiveVampirism(actual*.02f,medic==this?12:6);
            if(role==3&&TalentMainAttack&&!talentProcUsed&&Talent(2,1)>0&&Time.time>=talentStaticAt){
                talentProcUsed=true;
                if(UnityEngine.Random.value<.03f*Talent(2,1)){talentStaticAt=Time.time+.5f;TalentElectricPulse(enemy.transform.position,2+Talent(2,2),4,20);}
            }
        }
        void TalentReceiveVampirism(float amount,float cap)
        {
            if(amount<=0||!Alive)return;if(Time.time-talentHealSecondStart>=1){talentHealSecondStart=Time.time;talentHealSecond=0;}
            amount=Mathf.Min(amount,Mathf.Min(cap-talentHealSecond,MaxHP-HP.Value));if(amount<=0)return;
            float before=HP.Value;TalentHeal(amount,false);talentHealSecond+=Mathf.Max(0,HP.Value-before);
        }
        public void TalentCombatTick()
        {
            if(!IsServer||!Alive||!CrestTalentCombat.Playing||!CrestTalentCombat.Role(this,4)||Talent(2,3)<=0||(MotionFlags.Value&MotionAim)==0){talentAimTarget=null;return;}
            if(Time.time<talentAimTick)return;talentAimTick=Time.time+.12f;
            if(!float.IsFinite(MotionPitch.Value)){talentAimTarget=null;return;}
            Vector3 at=transform.position+Vector3.up*.65f;
            Vector3 direction=transform.rotation*Quaternion.Euler(Mathf.Clamp(MotionPitch.Value,-85,85),0,0)*Vector3.forward;
            var hits=CrestAnatomy.Cast(at,direction,Mathf.Min(95,Gun["range"].F(90)),transform);
            CrestEnemy enemy=hits.Count>0&&hits[0].zone!=8?hits[0].enemy:null;
            if(!enemy||!enemy.Alive){talentAimTarget=null;return;}
            if(enemy!=talentAimTarget){talentAimTarget=enemy;talentAimAt=Time.time;talentAimMarkedAt=0;return;}
            if(Time.time-talentAimAt>=.7f&&Time.time>=talentAimMarkedAt){talentAimMarkedAt=Time.time+4.8f;TalentMarkEnemy(enemy,Talent(2,3),5);CrestSession.Instance.Effect(CrestClassVfx.Suppression,at,hits[0].point,0,.15f,.015f);}
        }
        // Existing encounter markers still show exposed cores. This local reticle confirms a real weak point through the posed geometry query, never through a wall.
        public void TalentDrawWeakpoint(float scale,float screenHeight)
        {
            if(!IsOwner||!Alive||!Survival||Role.Value!=4||!view||Event.current.type!=EventType.Repaint)return;
            var contacts=CrestAnatomy.Cast(view.transform.position,view.transform.forward,90,transform);
            if(contacts.Count==0)return;var h=contacts[0];if(!h.enemy||!h.enemy.Alive||!h.enemy.TalentIsWeakZone(h.zone,h.point))return;
            var p=view.WorldToScreenPoint(h.point);if(p.z<=0)return;GUI.Box(new Rect(p.x/scale-68,screenHeight-p.y/scale+32,136,24),"◆ Слабая точка");
        }
        internal void TalentCombatKill(CrestEnemy enemy,bool head,bool direct,float baseDamage)
        {
            if(!Survival||!IsServer||!Alive||CrestTalentCombat.ProcActive||!enemy.TalentRewardEligible)return;
            if(Role.Value==0){
                TalentReceiveVampirism(Talent(2,2),10);
                if(head&&direct&&TalentMainAttack&&Talent(0,3)>0&&!talentBloodFountainUsed){talentBloodFountainUsed=true;if(UnityEngine.Random.value<.10f*Talent(0,3))
                    CrestTalentCombat.Splash(this,enemy.transform.position,2.5f,Gun["damage"].F(baseDamage)*.6f,0xb71424);}
            }
            if(Role.Value==2&&(enemy.Boss||enemy.Data["special"].B())&&Talent(2,2)>0)talentMedicBuffUntil=Time.time+8;
        }
        internal void TalentMedicAssist(CrestEnemy enemy){if(CrestTalentCombat.Role(this,2)&&(enemy.Boss||enemy.Data["special"].B())&&Talent(2,2)>0)talentMedicBuffUntil=Time.time+8;}
        public void TalentMarkEnemy(CrestEnemy enemy,int tierRank,float seconds){if(IsServer&&enemy&&tierRank>0)enemy.TalentMark(.03f*tierRank,seconds);}
        public float TalentElectricalFactor()=>CrestTalentCombat.Role(this,3)?1+.08f*Talent(2,0):1;
        public int TalentElectricalJumps()=>CrestTalentCombat.Role(this,3)?Talent(2,2):0;
        public void TalentElectricStun(CrestEnemy enemy){if(IsServer&&enemy&&!enemy.Boss&&CrestTalentCombat.Role(this,3)&&Talent(2,3)>0)enemy.TalentStun(.25f*Talent(2,3));}
        public void TalentElectricPulse(Vector3 at,int count,float radius,float baseDamage)
        {
            if(!CrestTalentCombat.Playing||!IsServer||!CrestTalentCombat.Role(this,3))return;
            var targets=CrestTalentCombat.Near(at,radius,transform);CrestTalentCombat.Proc(()=>{
                for(int i=0;i<Mathf.Min(Mathf.Clamp(count,0,12),targets.Count);i++){
                    var e=targets[i];if(!e||!e.Alive)continue;var pos=e.transform.position;
                    CrestSession.Instance.Effect(CrestClassVfx.Electric,at,pos,0,.24f,.025f);e.Hurt(baseDamage*TalentElectricalFactor(),(pos-at).normalized,false,false,source:this);TalentElectricStun(e);
                }
            });
        }
        public void TalentExplosionTriggered(Vector3 at,float radius,float damage,int color)
        {
            if(!CrestTalentCombat.Playing||!CrestTalentCombat.Role(this,5)||CrestTalentCombat.ProcActive)return;
            if(TalentMainAttack){if(talentPrimaryExplosionUsed)return;talentPrimaryExplosionUsed=true;}
            // Supplemental detonations are terminal, bounded by the three-generation cap and LOS.
            if(Talent(0,2)>0){
                // The draft copied Bastion's ram wording. Artillerist instead gets an outward blast pulse once per primary explosion.
                float waveRadius=radius+2+.75f*Talent(0,2);CrestSession.Instance.Effect(CrestClassVfx.Ram,at,Vector3.zero,0,.5f,waveRadius);
                var targets=CrestTalentCombat.Near(at,waveRadius,transform);CrestTalentCombat.Proc(()=>{foreach(var e in targets)if(e&&e.Alive&&!e.Boss)e.Push((e.transform.position-at).normalized*(2+.75f*Talent(0,2)));});
            }
            if(UnityEngine.Random.value<.15f+.04f*Talent(0,3)){
                Vector3 center=at;var seen=new HashSet<CrestEnemy>();
                for(int i=0;i<3;i++){CrestEnemy next=null;foreach(var e in CrestTalentCombat.Near(center,radius*1.35f,transform))if(!seen.Contains(e)){next=e;break;}
                    if(!next)break;seen.Add(next);center=next.transform.position;CrestTalentCombat.Splash(this,center,radius*.7f,damage*.4f,color);
                }
            }
            if(Talent(0,4)>0&&++talentExplosionCount>=5){talentExplosionCount=0;CrestTalentDelayed.Spawn(this,at,radius*Mathf.Min(1.30f,1.75f/(1.15f*(1+.04f*Talent(0,1)))),damage*.8f,color);}
            if(Talent(1,4)>0)CrestTalentField.Spawn(this,at,3,5,18,true,8);
        }
    }
    public partial class CrestEnemy
    {
        public bool TalentRewardSuppressed {get;set;}
        public bool TalentRewardEligible=>!TalentRewardSuppressed&&Variant.Value!=9;
        CrestPlayer talentPoisoner;float talentPoisonEnd,talentPoisonAt;
        readonly float[] talentMarkExpiry=new float[6];
        float talentStunReady;
        public void TalentStun(float seconds){if(!IsServer||!Alive||Boss||fissureLaunching||phaseChanging||seconds<=0||Time.time<talentStunReady)return;talentStunReady=Time.time+seconds+3;pauseUntil=Mathf.Max(pauseUntil,Time.time+seconds);if(busy){StopAllCoroutines();busy=false;}SetAction(3,seconds);if(agent.enabled&&agent.isOnNavMesh)agent.isStopped=true;}
        int talentPoisonGeneration,talentBurnGeneration;
        readonly Dictionary<CrestPlayer,float> talentAssist=new Dictionary<CrestPlayer,float>();
        public bool TalentIsWeakZone(int zone,Vector3 point)=>zone>=0&&zone<CrestAnatomy.Names.Length&&zone!=8&&(LostParts.Value&(1<<zone))==0&&TalentWeak(zone==1,point);
        public bool TalentWeak(bool head,Vector3 point)
        {
            if(head&&Id!="shield-heavy"&&!Id.StartsWith("mimic",StringComparison.Ordinal))return true;
            if(!Encounter)return false;
            return Exposed.Value&&(point-WeakPoint).sqrMagnitude<.55f || Id=="phantom"&&LateStage&&point.y<transform.position.y&&point.y>transform.position.y-Height*.35f;
        }
        public void TalentMark(float fraction,float seconds)
        {
            if(!IsServer||!Alive||fraction<=0||seconds<=0)return;int rank=Mathf.Clamp(Mathf.RoundToInt(fraction/.03f),1,5);talentMarkExpiry[rank]=Mathf.Max(talentMarkExpiry[rank],Time.time+seconds);CrestSession.Instance.Effect(CrestClassVfx.Mark,transform.position,Vector3.zero,unchecked((int)NetworkObjectId),seconds,.4f);
        }
        public void TalentPoison(CrestPlayer owner,int generation)
        {
            if(!IsServer||!Alive||!CrestTalentCombat.Role(owner,2))return;
            bool starting=Time.time>=talentPoisonEnd;
            if(starting||!talentPoisoner||!talentPoisoner.IsSpawned||owner.Talent(1,2)>=talentPoisoner.Talent(1,2)){talentPoisoner=owner;talentPoisonGeneration=generation;}
            talentPoisonEnd=Time.time+4;if(starting)talentPoisonAt=Time.time+.5f;
            CrestSession.Instance.Effect(CrestClassVfx.Poison,transform.position,Vector3.up,unchecked((int)NetworkObjectId),4,.45f);
        }
        internal float TalentVulnerability()
        {
            float poison=Time.time<talentPoisonEnd&&talentPoisoner&&talentPoisoner.IsSpawned?.04f*talentPoisoner.Talent(1,2)*(Boss?.5f:1):0;
            float marked=0;for(int i=5;i>0;i--)if(Time.time<talentMarkExpiry[i]){marked=.03f*i*(Boss?.5f:1);break;}return Mathf.Min(Boss?1.125f:1.25f,(1+poison)*(1+marked));
        }
        internal void TalentStatusTick()
        {
            if(!CrestTalentCombat.Playing||!Alive||Time.time>=talentPoisonEnd||Time.time<talentPoisonAt)return;
            talentPoisonAt=Time.time+.5f;CrestTalentCombat.Proc(()=>Hurt(6,Vector3.zero,false,false,source:talentPoisoner));
        }
        internal void TalentTrackAssist(CrestPlayer p,float amount)
        {
            if(!p||!p.IsSpawned||!p.Survival||!TalentRewardEligible||amount<=0)return;
            talentAssist.TryGetValue(p,out float prior);talentAssist[p]=prior+amount;
            if(Boss)p.TalentChargeFromDirect(amount,false);
        }
        internal void TalentDeath(CrestPlayer source,bool head,bool direct,float baseDamage)
        {
            if(!CrestTalentCombat.Playing){talentAssist.Clear();return;}
            if(TalentRewardEligible){
            var rewarded=new List<CrestPlayer>();
            if(source&&source.IsSpawned&&source.Survival){source.TalentAwardKillXp(this);rewarded.Add(source);}
            foreach(var pair in talentAssist)if(pair.Key&&pair.Key.IsSpawned&&pair.Key.Survival&&pair.Value>=Mathf.Min(30,MaxHP.Value*.20f)){
                if(pair.Key!=source){pair.Key.TalentAwardAssistXp(this);rewarded.Add(pair.Key);}pair.Key.TalentMedicAssist(this);
            }
            // Fixed total kill charge, split across meaningful participants. Any device finishing hit uses 0.35%.
            float stake=CrestTalentCombat.DeviceActive?.35f:Boss?15:Data["special"].B()?2:.5f;
            foreach(var player in rewarded)player.TalentAwardKillCharge(stake/Mathf.Max(1,rewarded.Count));
            }
            if(source&&source.IsSpawned)source.TalentCombatKill(this,head,direct,baseDamage);
            talentAssist.Clear();
            // Status deaths can transfer one existing status; field ticks cannot seed further clouds.
            if(CrestTalentCombat.FieldActive)return;
            if(talentPoisoner&&talentPoisoner.IsSpawned&&Time.time<talentPoisonEnd){
                var p=talentPoisoner;if(talentPoisonGeneration==0&&p.Talent(1,3)>0&&UnityEngine.Random.value<.2f*p.Talent(1,3)){
                    foreach(var e in CrestTalentCombat.Near(transform.position,4,p.transform))if(Time.time>=e.talentPoisonEnd){e.TalentPoison(p,1);break;}
                }
                if(p.Talent(1,4)>0)CrestTalentField.Spawn(p,transform.position,3,4,12,false,6);
            }
            if(burnSource&&burnSource.IsSpawned&&CrestTalentCombat.Role(burnSource,5)&&Time.time<burnUntil&&talentBurnGeneration==0&&burnSource.Talent(1,3)>0&&UnityEngine.Random.value<.2f*burnSource.Talent(1,3)){
                foreach(var e in CrestTalentCombat.Near(transform.position,4,burnSource.transform))if(Time.time>=e.burnUntil){e.Burn(Mathf.Max(.5f,burnUntil-Time.time),burnDamage,burnInterval,burnSource,1);break;}
            }
        }
    }
}

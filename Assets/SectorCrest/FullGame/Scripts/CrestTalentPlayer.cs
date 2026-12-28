using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;
namespace SectorCrest.FullGame
{
    // Host-owned match snapshot. Six long-term profiles live locally; ranks cannot be edited mid-match.
    public partial class CrestPlayer
    {
        public NetworkVariable<ulong> TalentBuild=new NetworkVariable<ulong>(0);
        public NetworkVariable<int> TalentLevel=new NetworkVariable<int>(1);
        public NetworkVariable<int> TalentMatchXP=new NetworkVariable<int>(0);
        public NetworkVariable<float> TalentEnergy=new NetworkVariable<float>(0);
        public NetworkVariable<float> TalentTempHP=new NetworkVariable<float>(0);
        public NetworkVariable<float> TalentShield=new NetworkVariable<float>(0);
        public NetworkVariable<double> TalentShieldUntil=new NetworkVariable<double>(0);
        public NetworkVariable<double> TalentStimUntil=new NetworkVariable<double>(0);
        public NetworkVariable<float> TalentStimulus=new NetworkVariable<float>(0);
        public NetworkVariable<double> TalentReviveUntil=new NetworkVariable<double>(0);
        public bool TalentMainAttack {get;set;}
        public int Talent(int branch,int tier)
        {
            if(!Survival||branch<0||branch>2||tier<0||tier>4)return 0;
            return (int)((TalentBuild.Value>>((branch*5+tier)*3))&7UL);
        }
        void TalentValidate()
        {
            if(!IsServer)return;
            TalentLevel.Value=Mathf.Clamp(TalentLevel.Value,1,30);
            if(!CrestTalentProfile.Valid(Role.Value,TalentLevel.Value,TalentBuild.Value))TalentBuild.Value=0;
        }
        float talentEnemyHpDebt;
        float talentLastDamage=-100,talentNextRepair,talentUndyingReady,talentImmuneUntil,talentDomeReady,talentTempUntil;
        CrestPlayer talentPatient;Vector3 talentReviveOrigin;
        float classFxNextDomeImpact;
        public float TalentEnergyCapacity=>100+20*Talent(2,1);
        public float TalentPushFactor=>Survival&&Role.Value==1?1+.15f*Talent(1,0):Survival&&Role.Value==0&&TalentUltActive?2:1;
        public float TalentStimulusFactor=>Survival&&IsSpawned&&TalentStimUntil.Value>Now?1+Mathf.Clamp(TalentStimulus.Value,0,.16f):1;
        public float TalentMovement(bool sprint)
        {
            float value=TalentStimulusFactor*(1+.01f*Momentum);
            if(Survival&&Role.Value==4)value*=(1+.03f*Talent(1,0))*(TalentUltActive?1.30f:1);
            if(Survival&&Role.Value==1&&sprint)value*=1+.04f*Talent(1,1);
            return value;
        }
        public float TalentFireFactor=>TalentStimulusFactor*(Survival&&Role.Value==0?(1+.03f*Talent(1,1))*(1+.02f*Momentum):1);
        public float TalentShotRate=>Mathf.Min(1.75f,(Boosted?1.30f:1)*TalentFireFactor);
        public float TalentSpeedFactor(bool sprint){float upgrade=1+Level(6)*CrestData.Upgrade(6)["perLevel"].F();return Survival?Mathf.Min(1.75f,upgrade*pace[Role.Value]*(Boosted?1.15f:1)*TalentMovement(sprint)):upgrade;}
        public float TalentRecoilFactor=>Survival&&Role.Value==4?Mathf.Max(.60f,1-.08f*Talent(2,1)):1;
        public float TalentBoostDamage()
        {
            if(!Survival)return 1;
            float boost=1;
            if(Role.Value==0){if(HP.Value<MaxHP*.5f)boost+=.04f*Talent(2,1);if(TalentUltActive)boost+=.25f;}
            if(Role.Value==1&&Talent(2,0)>0&&TalentEnergy.Value>=TalentEnergyCapacity-.01f)boost+=.05f*Talent(2,3);
            if(Role.Value==2)boost*=TalentMedicDamageFactor;
            return boost;
        }
        public void TalentAwardKillXp(CrestEnemy enemy)
        {
            if(!IsServer||!TalentCombatPhase||!enemy||!enemy.TalentRewardEligible)return;
            int xp=enemy.Boss?100:enemy.Data["special"].B()?12:5;
            TalentGrantXp(xp);TalentUltOnKill(enemy);
        }
        void TalentGrantXp(int amount)
        {
            if(!IsServer||!Survival||Defeated||amount<=0)return;
            TalentMatchXP.Value=Mathf.Min(1000000,TalentMatchXP.Value+amount);
            EarnRpc(amount,Mathf.Clamp(Role.Value,0,5));
        }
        public void TalentHeal(float amount,bool direct=false)=>TalentReceiveHeal(amount,this,direct);
        public void TalentReceiveHeal(float amount,CrestPlayer source,bool direct,bool fixedAmount=false)
        {
            if(!IsServer||!Alive||!float.IsFinite(amount)||amount<=0)return;
            // No altered healing in campaign/labs. Source is the medic, not the recipient's class.
            bool medic=Survival&&source&&source.IsSpawned&&source.Role.Value==2;
            if(medic&&direct&&!fixedAmount)amount*=1.30f+.06f*source.Talent(0,0);
            float actual=Mathf.Min(amount,Mathf.Max(0,MaxHP-HP.Value));HP.Value+=actual;
            CrestTalentEventLedger.Record(source&&source.IsSpawned?source.NetworkObjectId:ulong.MaxValue,NetworkObjectId,"restore_hp",actual);
            float restoredEnemyHp=Mathf.Min(talentEnemyHpDebt,actual);talentEnemyHpDebt-=restoredEnemyHp;
            if(medic&&source!=this&&actual>0){source.TalentCharge(actual*.06f);source.TalentSupportXp(actual);}
            if(medic&&source==this&&CrestPlayer.All.FindAll(p=>p&&p.IsSpawned&&p.Survival).Count==1)TalentCharge(restoredEnemyHp*.02f);
            if(medic&&direct)
            {
                int stim=source.Talent(0,3);
                if(stim>0&&actual>0&&source!=this)
                {
                    float val=.04f*stim;
                    if(TalentStimUntil.Value<=Now||val>=TalentStimulus.Value){TalentStimulus.Value=val;TalentStimUntil.Value=Now+5;}
                }
                int temp=source.Talent(2,3);float excess=amount-actual;
                if(temp>0&&excess>0&&!fixedAmount){TalentTempHP.Value=Mathf.Min(Mathf.Max(TalentTempHP.Value,10*temp),TalentTempHP.Value+excess);talentTempUntil=Time.time+8;}
            }
            // Donation is a single direct recipient, no recursive healing or multiplication.
            if(medic&&source==this&&actual>0&&Talent(2,1)>0)
            {
                CrestPlayer best=null;float dist=64;
                foreach(var p in All)if(p&&p!=this&&p.Alive&&p.HP.Value<p.MaxHP&&Mathf.Abs(p.transform.position.y-transform.position.y)<1.5f&&CrestCombat.Visible(transform.position,p.transform.position,transform))
                {float d=(p.transform.position-transform.position).sqrMagnitude;if(d<dist){dist=d;best=p;}}
                if(best){best.TalentReceiveHeal(actual*.10f*Talent(2,1),this,false,true);CrestSession.Instance.Effect(CrestClassVfx.Donation,transform.position,best.transform.position,0,.45f,.2f);}
            }
        }
        bool TalentNearby(CrestPlayer p,float radius)=>p&&p.Alive&&Mathf.Abs(p.transform.position.y-transform.position.y)<1.6f&&(p.transform.position-transform.position).sqrMagnitude<=radius*radius&&CrestCombat.Visible(transform.position,p.transform.position,transform);
        float TalentAuraReduction()
        {
            if(!Survival)return 0;float best=0;
            foreach(var p in All)if(p!=this&&p&&p.Role.Value==1&&p.Talent(0,3)>0&&TalentNearby(p,6))best=Mathf.Max(best,.03f*p.Talent(0,3));
            return best;
        }
        float TalentConsumeDome(float damage,bool enemyDamage,CrestEnemy attacker)
        {
            if(!Survival)return damage;CrestPlayer best=null;
            foreach(var p in All)if(p&&p.TalentShield.Value>0&&p.TalentShieldUntil.Value>Now&&(p==this||TalentNearby(p,6))&&(!best||p.TalentShield.Value>best.TalentShield.Value))best=p;
            if(!best)return damage;float taken=Mathf.Min(best.TalentShield.Value,damage);best.TalentShield.Value-=taken;if(taken>0&&Time.time>=best.classFxNextDomeImpact){best.classFxNextDomeImpact=Time.time+.12f;Vector3 d=attacker?attacker.transform.position-best.transform.position:best.transform.forward;CrestSession.Instance.Effect(CrestClassVfx.DomeImpact,best.transform.position-Vector3.up*.99f,d,unchecked((int)best.NetworkObjectId),.48f,6);}if(enemyDamage&&attacker&&attacker.TalentRewardEligible&&best.Role.Value==1&&(best!=this||All.FindAll(p=>p&&p.IsSpawned&&p.Survival).Count==1)){best.TalentCharge(taken*.02f);best.TalentSupportXp(taken);}return damage-taken;
        }
        bool TalentFall=>transform.position.y<-10;
        // Calculated after normal difficulty, armor, and per-match upgrades. No reflection of friendly/self/fall damage.
        void TalentDamage(float damage,bool enemyDamage,CrestEnemy attacker)
        {
            bool active=Survival&&!TalentFall;
            if(active&&Time.time<talentImmuneUntil)return;
            float beforeHp=HP.Value,beforeArmor=Armor.Value;
            if(active){talentLastDamage=Time.time;damage=TalentConsumeDome(damage,enemyDamage,attacker);}
            float armorAbsorb=Mathf.Min(Armor.Value,damage*CrestData.Player["armorAbsorbFraction"].F(.65f));Armor.Value-=armorAbsorb;
            float hpDamage=Mathf.Max(0,damage-armorAbsorb);
            if(active&&TalentTempHP.Value>0){float absorbed=Mathf.Min(TalentTempHP.Value,hpDamage);TalentTempHP.Value-=absorbed;hpDamage-=absorbed;}
            HP.Value=Mathf.Max(0,HP.Value-hpDamage);
            CrestTalentEventLedger.Record(attacker&&attacker.IsSpawned?attacker.NetworkObjectId:ulong.MaxValue,NetworkObjectId,"player_hp_armor",Mathf.Max(0,beforeHp-HP.Value)+Mathf.Max(0,beforeArmor-Armor.Value));
            if(!active)return;
            if(enemyDamage&&attacker&&attacker.TalentRewardEligible)talentEnemyHpDebt=Mathf.Min(MaxHP,talentEnemyHpDebt+Mathf.Max(0,beforeHp-HP.Value));
            if(Role.Value==0&&Talent(2,4)>0&&HP.Value<=0&&Time.time>=talentUndyingReady)
            {HP.Value=1;talentImmuneUntil=Time.time+3;talentUndyingReady=Time.time+150;CrestSession.Instance.Effect(CrestClassVfx.Undying,transform.position,Vector3.zero,0,3,2);}
            if(Role.Value==1)
            {
                float loss=Mathf.Max(0,beforeHp-HP.Value)+Mathf.Max(0,beforeArmor-Armor.Value);
                
                if(enemyDamage&&attacker&&Talent(2,0)>0)TalentEnergy.Value=Mathf.Min(TalentEnergyCapacity,TalentEnergy.Value+loss*.04f*Talent(2,0));
                if(enemyDamage&&attacker&&attacker.Alive&&Talent(2,2)>0&&loss>0)
                    CrestTalentCombat.Proc(()=>attacker.Hurt(loss*.08f*Talent(2,2),attacker.transform.position-transform.position,false,false,source:this));
                if(Talent(0,4)>0&&beforeArmor>0&&Armor.Value<=0&&HP.Value>0&&Time.time>=talentDomeReady)
                {TalentShield.Value=350;TalentShieldUntil.Value=Now+6;talentDomeReady=Time.time+90;}
            }
        }
        float TalentReduction(float existing,bool enemyDamage,CrestEnemy attacker=null,float damage=0)
        {
            if(!Survival||TalentFall)return existing;
            float multiplier=existing;
            if(Role.Value==0){if(HP.Value<MaxHP*.35f)multiplier*=1-.05f*Talent(2,3);if(TalentUltActive)multiplier*=.75f;}
            float preTeam=Mathf.Max(.20f,multiplier);float fortress=TalentFortressReduction();multiplier*=fortress;
            float aura=enemyDamage?TalentAuraReduction():0;multiplier*=1-aura;
            float result=Mathf.Max(.20f,multiplier);
            if(enemyDamage&&attacker&&attacker.TalentRewardEligible&&TalentCombatPhase&&Time.time>=talentImmuneUntil){
                bool solo=All.FindAll(p=>p&&p.IsSpawned&&p.Survival).Count==1;
                CrestPlayer credit=null;if(solo&&Role.Value==1)credit=this;
                else foreach(var p in All)if(p&&p!=this&&p.Role.Value==1&&TalentNearby(p,6)&&(p.TalentUltActive||p.Talent(0,3)>0)&&(!credit||(p.TalentUltActive&&!credit.TalentUltActive)||p.TalentUltActive==credit.TalentUltActive&&p.Talent(0,3)>credit.Talent(0,3)))credit=p;
                if(credit){float baseline=solo?Mathf.Max(.20f,existing/.85f):preTeam;float blocked=Mathf.Max(0,Mathf.Min(damage*baseline,HP.Value+Armor.Value+TalentTempHP.Value)-Mathf.Min(damage*result,HP.Value+Armor.Value+TalentTempHP.Value));credit.TalentCharge(blocked*.02f);credit.TalentSupportXp(blocked);if(blocked>0&&credit.TalentUltActive&&credit.Role.Value==1&&Time.time>=credit.classFxNextDomeImpact){credit.classFxNextDomeImpact=Time.time+.12f;CrestSession.Instance.Effect(CrestClassVfx.DomeImpact,credit.transform.position-Vector3.up*.99f,attacker.transform.position-credit.transform.position,unchecked((int)credit.NetworkObjectId),.48f,6);}}
            }return result;
        }
        void TalentTick()
        {
            if(!IsServer||!Survival)return;
            TalentUltTick();
            if(TalentShield.Value>0&&TalentShieldUntil.Value<=Now)TalentShield.Value=0;
            if(TalentTempHP.Value>0&&Time.time>=talentTempUntil)TalentTempHP.Value=0;
            if(TalentStimUntil.Value<=Now&&TalentStimulus.Value>0)TalentStimulus.Value=0;
            if(Alive&&!Defeated&&CrestSession.Instance.Phase.Value!=4&&Role.Value==1&&Talent(0,2)>0&&Time.time>=talentNextRepair&&Time.time>=talentLastDamage+6)
            {talentNextRepair=Time.time+1;float cap=MaxArmor*.5f;if(Armor.Value<cap)Armor.Value=Mathf.Min(cap,Armor.Value+Talent(0,2));}
            if(TalentReviveUntil.Value>0)
            {
                if(!Alive||Defeated||CrestSession.Instance.Phase.Value==4||IsHookCaptured||Kits.Value<=0||!talentPatient||!talentPatient.IsSpawned||talentPatient.Alive||(transform.position-talentReviveOrigin).sqrMagnitude>.16f||Vector3.Distance(transform.position,talentPatient.FallenAt.Value+Vector3.up*.36f)>2.65f||!CrestCombat.Visible(transform.position,talentPatient.FallenAt.Value+Vector3.up*.36f,transform))CancelTalentRevive();
                else if(Now>=TalentReviveUntil.Value){var patient=talentPatient;CancelTalentRevive();Kits.Value--;patient.Stand(false);Credits.Value+=75;TalentGrantXp(25);TalentCharge(10);PickupSoundRpc(1);CrestSession.Instance.Effect(CrestClassVfx.Revive,patient.FallenAt.Value,Vector3.zero,0,1.1f,2);}
            }
        }
        bool BeginTalentRevive(CrestPlayer patient)
        {
            if(TalentReviveUntil.Value>0)return true;
            if(!patient||!IsServer||Kits.Value<=0)return false;
            talentPatient=patient;talentReviveOrigin=transform.position;float factor=Role.Value==2?1+.1f*Talent(0,1):1;
            TalentReviveUntil.Value=Now+2/factor;CrestSession.Instance.Effect(CrestClassVfx.ReviveStart,patient.FallenAt.Value,Vector3.zero,0,.65f,1.2f);return true;
        }
        void CancelTalentRevive(){talentPatient=null;TalentReviveUntil.Value=0;}
        bool TalentPreserveRound()=>Survival&&Role.Value==0&&(TalentUltActive||(Gun["type"].S()!="grenade"&&Talent(1,2)>0&&Random.value<.04f*Talent(1,2)));
    }
}

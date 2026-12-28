using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
namespace SectorCrest.FullGame
{
    public partial class CrestPlayer
    {
        public NetworkVariable<float> TalentUltCharge=new NetworkVariable<float>();
        public NetworkVariable<double> TalentUltEnd=new NetworkVariable<double>();
        public NetworkVariable<double> TalentUltReadyAt=new NetworkVariable<double>();
        public NetworkVariable<int> TalentScrap=new NetworkVariable<int>();
        public NetworkVariable<int> TalentMomentum=new NetworkVariable<int>();
        public NetworkVariable<double> TalentMomentumUntil=new NetworkVariable<double>();
        public bool TalentUltActive=>IsSpawned&&Survival&&Alive&&TalentUltEnd.Value>Now;
        public bool TalentPendingUltRevive=>talentUltAutoAt>0;
        float talentUltLimit,talentUltAutoAt,talentUltSoloReady,talentRainNext,talentNanoregenAt,talentSupportRemainder;
        int talentRainLeft,talentSupportWave=-1,talentSupportPaid,talentWaveRewarded=-1;
        Vector3 talentRainCenter;bool talentDoubleJump;
        public bool TalentCombatPhase=>Survival&&CrestSession.Instance.Ready&&(CrestSession.Instance.Phase.Value==1||CrestSession.Instance.Phase.Value==2);
        int Momentum=>Survival&&Role.Value==0&&IsSpawned&&TalentMomentumUntil.Value>Now?Mathf.Clamp(TalentMomentum.Value,0,10):0;
        public void TalentChargeFromDirect(float actual,bool weakBoss)
        {
            if(!float.IsFinite(actual)||actual<=0)return;
            float amount=actual*.002f;
            if(Role.Value==4&&weakBoss&&Talent(2,4)>0)amount*=1.3f;
            TalentCharge(amount);
        }
        internal void TalentChargeWeakBossBonus(float actual){if(Role.Value==4&&Talent(2,4)>0&&actual>0)TalentCharge(actual*.0006f);}
        void TalentCharge(float value,bool completedWave=false)
        {
            if(!IsServer||(!Alive&&!completedWave)||Defeated||(!TalentCombatPhase&&!completedWave)||TalentLevel.Value<8||TalentUltActive||!float.IsFinite(value)||value<=0)return;
            TalentUltCharge.Value=Mathf.Min(100,TalentUltCharge.Value+value);
        }
        void TalentSupportXp(float contribution)
        {
            if(!IsServer||!Alive||!TalentCombatPhase||!float.IsFinite(contribution)||contribution<=0)return;
            int wave=CrestSession.Instance.Wave.Value;
            if(talentSupportWave!=wave){talentSupportWave=wave;talentSupportPaid=0;talentSupportRemainder=0;}
            if(talentSupportPaid>=50)return;talentSupportRemainder+=contribution;
            int reward=Mathf.Min(50-talentSupportPaid,Mathf.FloorToInt(talentSupportRemainder/20));
            if(reward>0){talentSupportRemainder-=reward*20;talentSupportPaid+=reward;TalentGrantXp(reward);}
        }
        public void TalentAwardAssistXp(CrestEnemy enemy)
        {
            if(!IsServer||!TalentCombatPhase||!enemy||!enemy.TalentRewardEligible)return;
            TalentGrantXp(enemy.Boss?20:3);
            if(Role.Value==3)TalentScrap.Value=Mathf.Min(100,TalentScrap.Value+(enemy.Boss?15:enemy.Data["special"].B()?5:2));
            if(Role.Value==0)TalentMomentumStack();
        }
        internal void TalentAwardKillCharge(float share){TalentCharge(share);}
        internal void TalentWaveCharge(int wave){if(wave<=talentWaveRewarded)return;talentWaveRewarded=wave;TalentCharge(5,true);}
        void TalentMomentumStack()
        {
            if(Role.Value!=0||!TalentCombatPhase)return;
            TalentMomentum.Value=Mathf.Min(10,Momentum+1);TalentMomentumUntil.Value=Now+5;
        }
        public void TalentResetUltimateForLab()
        {
            if(!CrestClassLab.Active||!IsServer)return;
            TalentUltEnd.Value=0;TalentUltReadyAt.Value=0;TalentUltCharge.Value=100;talentRainLeft=0;talentUltAutoAt=0;
        }
        void TalentUltInput(Keyboard k){if(k.xKey.wasPressedThisFrame&&TalentLevel.Value>=8)TalentUltRpc();}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        void TalentUltRpc()
        {
            if(!IsServer||!Alive||!TalentCombatPhase||IsHookCaptured||TalentLevel.Value<8||TalentUltCharge.Value<99.99f||TalentUltActive||Now<TalentUltReadyAt.Value)return;
            using var ledger=CrestTalentEventLedger.Root(CrestTalentEventLedger.Kind.Ability,NetworkObjectId);
            Vector3 center=transform.position;int role=Role.Value;
            if(role==5){Vector3 at=transform.position+transform.forward*6;while((at-transform.position).sqrMagnitude>.25f&&!CrestCombat.Visible(transform.position,at,transform))at=Vector3.MoveTowards(at,transform.position,.5f);center=CrestSecondaryZone.GroundPoint(at);if(center==at||Mathf.Abs(center.y-transform.position.y)>1.65f)return;}
            TalentUltCharge.Value=0;TalentUltReadyAt.Value=Now+60;
            switch(role)
            {
                case 0:TalentUltEnd.Value=Now+12;CrestSession.Instance.Effect(CrestClassVfx.Undying,transform.position,Vector3.zero,0,1.4f,3);break;
                case 1:TalentUltEnd.Value=Now+12;break;
                case 2:
                    TalentUltEnd.Value=Now+3;
                    foreach(var p in new System.Collections.Generic.List<CrestPlayer>(All))if(p&&p.IsSpawned&&p.Survival)
                    {
                        Vector3 target=p.Alive?p.transform.position:p.FallenAt.Value+Vector3.up*.6f;
                        if((target-transform.position).sqrMagnitude>625||Mathf.Abs(target.y-transform.position.y)>2||!CrestCombat.Visible(transform.position,target,transform))continue;
                        if(!p.Alive){p.Stand(false);if(p.Alive&&p!=this)TalentGrantXp(25);}else p.TalentReceiveHeal(p.MaxHP*.70f,this,true,true);
                        p.talentImmuneUntil=Mathf.Max(p.talentImmuneUntil,Time.time+3);
                        CrestSession.Instance.Effect(CrestClassVfx.Revive,target-Vector3.up*.6f,Vector3.zero,0,1.4f,2);
                    }
                    break;
                case 3:TalentUltEnd.Value=Now+20+2*Talent(1,1);TalentStartSwarm();break;
                case 4:TalentUltEnd.Value=Now+10;talentUltLimit=(float)Now+15;CrestSession.Instance.Effect(CrestClassVfx.GhostShiftEnd,transform.position,Vector3.zero,0,1.3f,.6f);break;
                case 5:TalentUltEnd.Value=Now+6.5;talentRainCenter=center;talentRainLeft=12;talentRainNext=Time.time+.5f;CrestSession.Instance.Effect(CrestClassVfx.StrikeWarning,center,Vector3.zero,unchecked((int)NetworkObjectId),6.5f,1+4*Mathf.Sqrt(11.5f/12)+3.8f*1.15f*(1+.04f*Talent(0,1))*1.33f);break;
            }
        }
        bool TalentTryArmUltSolo()
        {
            if(!IsServer||!TalentCombatPhase||Role.Value!=2||TalentLevel.Value<8||TalentUltCharge.Value<99.99f||Time.time<talentUltSoloReady||Now<TalentUltReadyAt.Value||Now<talentReviveReady||transform.position.y<-8)return false;
            int n=0;foreach(var p in All)if(p&&p.IsSpawned&&p.Survival)n++;if(n!=1)return false;
            TalentUltCharge.Value=0;TalentUltReadyAt.Value=Now+60;talentUltSoloReady=Time.time+150;talentReviveReady=Now+150;talentUltAutoAt=Time.time+3;CrestSession.Instance.Effect(CrestClassVfx.ReviveStart,FallenAt.Value,Vector3.zero,0,3,2);return true;
        }
        void TalentUltTick()
        {
            if(!IsServer||!Survival)return;
            if(talentUltAutoAt>0&&!TalentCombatPhase)talentUltAutoAt=0;
            if(talentUltAutoAt>0&&Time.time>=talentUltAutoAt){talentUltAutoAt=0;if(!Alive&&!Defeated){Stand(false);talentImmuneUntil=Time.time+3;}}
            if(Defeated||CrestSession.Instance.Phase.Value==4||!Alive){TalentUltEnd.Value=0;talentRainLeft=0;return;}
            if(Role.Value==0&&TalentMomentumUntil.Value<=Now&&TalentMomentum.Value>0)TalentMomentum.Value=0;
            if(Role.Value==2&&Time.time>=talentNanoregenAt&&Time.time>=talentLastDamage+5&&HP.Value<MaxHP*.7f){talentNanoregenAt=Time.time+1;TalentHeal(Mathf.Min(3,MaxHP*.7f-HP.Value),false);}
            if(!TalentCombatPhase){TalentUltEnd.Value=0;talentRainLeft=0;return;}
            if(Role.Value==5&&talentRainLeft>0&&Time.time>=talentRainNext)
            {
                talentRainNext+=.5f;int i=12-talentRainLeft--;float angle=i*137.5f;float rad=1+4*Mathf.Sqrt((i+.5f)/12);
                Vector3 point=talentRainCenter+Quaternion.Euler(0,angle,0)*Vector3.forward*rad+Vector3.up*.6f;
                Vector3 floor=CrestSecondaryZone.GroundPoint(point);
                if(CrestTalentCombat.TrySecondaryDetonation(this)&&floor!=point&&Mathf.Abs(floor.y-talentRainCenter.y)<1.5f&&CrestCombat.Visible(talentRainCenter+Vector3.up*.3f,floor+Vector3.up*.2f,transform))
                {CrestCombat.Explosion(floor+Vector3.up*.3f,3.8f,90,false,transform,talentSecondary:true,classFx:CrestClassVfx.StrikeImpact);CrestTalentField.Spawn(this,floor,3,3,12,true,8);}
            }
        }
        void TalentUltOnKill(CrestEnemy enemy)
        {
            if(Role.Value==0)TalentMomentumStack();
            if(Role.Value==3)TalentScrap.Value=Mathf.Min(100,TalentScrap.Value+(enemy.Boss?15:enemy.Data["special"].B()?5:2));
            if(Role.Value==4&&TalentUltActive)TalentUltEnd.Value=System.Math.Min(talentUltLimit,TalentUltEnd.Value+.5);
        }
        float TalentFortressReduction()
        {
            if(!Survival)return 1;if(Role.Value==1&&TalentUltActive)return .30f;
            foreach(var p in All)if(p&&p!=this&&p.Role.Value==1&&p.TalentUltActive&&TalentNearby(p,6))return .65f;
            return 1;
        }
        bool TalentTryJump(Keyboard k)
        {
            if(cc.isGrounded){talentDoubleJump=false;return false;}
            if(!Survival||Role.Value!=4||talentDoubleJump||motionCrouching||!k.spaceKey.wasPressedThisFrame||IsHookCaptured)return false;
            talentDoubleJump=true;vertical=Mathf.Sqrt(2*CrestData.Player["gravity"].F(11.5f)*1.78f*CrestData.Player["jumpHeight"].F(1.89f)*1.2f);return true;
        }
    }
}

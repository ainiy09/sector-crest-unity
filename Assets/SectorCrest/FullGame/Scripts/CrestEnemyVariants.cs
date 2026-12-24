using System.Collections;
using UnityEngine;
using Unity.Netcode;
using SectorCrest.HookerKit;

namespace SectorCrest.FullGame {
    public partial class CrestEnemy {
        public NetworkVariable<int> Variant=new NetworkVariable<int>(0);
        public string Profile=>Variant.Value==7?"drummer-piston":Variant.Value==8?"relay":Variant.Value==9?"brood":Id;
        public float NormalHealth=>Variant.Value==9?24:Boss?Data["survival"]["hp"].F(Data["hp"].F(100)):Data["hp"].F(100);
        public CrestVisualLibrary.Entry Extra=>Variant.Value>0 && CrestReinforcements.Bank?CrestReinforcements.Bank.entries[Variant.Value-1]:null;
        internal bool ruptured;
        float pistonAt,linkAt;
        int linked;
        HookerVisual chain;
        float castAt=-100;
        int previewSequence=-1;
        public void BindKit(GameObject go){
            if(Variant.Value!=5 || !CrestReinforcements.Bank)return;
            chain=go.AddComponent<HookerVisual>();
            chain.exactHookPrefab=CrestReinforcements.Bank.hook;
            if(!chain.Initialize(go))chain=null;
        }
        internal void KitFrame(){
            if(!chain)return;
            if(!Alive){if(castAt> -90)chain.ResetVisual();castAt=-100;return;}
            if(CrestPhysicsLab.Current && Action.Value==20 && previewSequence!=Sequence.Value){
                previewSequence=Sequence.Value;
                castAt=Time.time;chain.BeginVisual(transform.position+transform.forward*5);
            }
            if(castAt< -90)return;
            float age=Time.time-castAt;
            if(age>1.54f){chain.ResetVisual();castAt=-100;}
            else chain.SetElapsed(age);
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void HookStartRpc(Vector3 aim){
            if(chain){castAt=Time.time;chain.BeginVisual(aim);}
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void HookContactRpc(ulong id,Vector3 aim){
            if(!chain)return;
            Transform victim=null;
            foreach(var p in CrestPlayer.All)if(p && p.IsSpawned && p.NetworkObjectId==id){victim=p.transform;break;}
            chain.Resolve(victim!=null,victim,victim?victim.position:aim);
        }
        void UpdateLinks(){
            linkAt=Time.time+.5f;linked=0;
            foreach(var ally in All){
                if(!ally||ally==this||ally.Boss||!ally.Alive||!ally.Revealed.Value)continue;
                if((transform.position-ally.transform.position).sqrMagnitude>100 ||
                    !CrestCombat.Visible(transform.position,ally.transform.position,transform))continue;
                CrestSession.Instance.Line(transform.position,ally.transform.position,0x55ccff);
                if(++linked>=(Phase.Value==2?3:2))break;
            }
        }
        IEnumerator RelayPulse(){
            busy=true;SetAction(20,1.8f);
            Vector3 floor=transform.position-Vector3.up*Height*.5f;
            CrestSession.Instance.Effect(6,floor,Vector3.zero,0x64ceff,.85f,7);
            yield return new WaitForSeconds(.85f);
            for(int i=0;i<(Phase.Value==2?2:1)&&Alive;i++){
                CrestCombat.Wave(floor,7,9,13);yield return new WaitForSeconds(.44f);
            }
            busy=false;
        }
        IEnumerator BroodJump(){
            busy=true;var victim=target;
            Vector3 d=Vector3.ProjectOnPlane(victim.transform.position-transform.position,Vector3.up).normalized;
            Face(d);SetAction(20,.8f);
            yield return new WaitForSeconds(.24f);
            float left=2.1f;
            while(left>0 && Alive && agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink){
                if(!victim || !victim.Alive || (victim.transform.position-transform.position).sqrMagnitude<1.6f)break;
                float step=Mathf.Min(left,Time.deltaTime*8);
                if(agent.Raycast(transform.position-Vector3.up*Height*.5f+d*(step+.15f),out var wall))break;
                agent.Move(d*step);left-=step;yield return null;
            }
            if(Alive && victim && victim.Alive && (victim.transform.position-transform.position).sqrMagnitude<2.8f &&
                CrestCombat.Visible(transform.position,victim.transform.position,transform))victim.Hurt(8);
            attackAt=Time.time+.8f;yield return new WaitForSeconds(.24f);busy=false;
        }
        public void BlastPush(Vector3 away,float falloff,bool core){
            if(!IsServer||!Alive||Boss)return;
            ruptured=core && Id!="brute";
            if(ruptured)return;
            float mass=Mathf.Clamp(55f/CrestPace.Weight(Profile),.18f,2);
            var d=Vector3.ProjectOnPlane(away,Vector3.up);
            if(d.sqrMagnitude<.001f)d=-transform.forward;
            push=Vector3.ClampMagnitude(push+d.normalized*(6+17*falloff)*mass*CrestPace.Live(Profile),24);
        }
    }
}

using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

namespace SectorCrest.FullGame {
public partial class CrestPlayer {
    float dashEnd,dashRemaining,ramUntil,nextDevice;
    Vector3 dashVector,ramFrom,ramDir,ramStart;
    readonly HashSet<ulong> touched=new HashSet<ulong>();
    Transform remains,gadget;
    bool downView,fieldInitialized;
    [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
    void SkillRpc(Vector3 forward){
        if(!TalentBattle || !Alive || Trading || (IsHookCaptured && Role.Value!=4) || !ValidAim(forward))return;
        TalentRefreshCharges();if(TalentSkillCharges.Value<=0)return;
        using var ledger=CrestTalentEventLedger.Root(CrestTalentEventLedger.Kind.Ability,NetworkObjectId);
        Vector3 dir=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        if(dir.sqrMagnitude<.9f)return;
        int role=Role.Value;
        Vector3 at=transform.position;
        if(role==0)BoostUntil.Value=Now+7;
        if(role==1 || role==4){
            // Charge and shift stay within the playable arena and stop at solid obstacles.
            if(role==1 && ramUntil>Time.time)return;
            float len=role==1?9:8+.8f*Talent(1,1);
            foreach(var h in Physics.CapsuleCastAll(at-Vector3.up*.48f,at+Vector3.up*.48f,.36f,dir,len,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                if(h.collider.GetComponentInParent<CrestPlayer>() || h.collider.GetComponentInParent<CrestEnemy>())continue;
                len=Mathf.Min(len,Mathf.Max(0,h.distance-.12f));
            }
            // Search backward for a stable landing on the same elevation. Do not shift into a void.
            if(role==4){while(len>=.2f){var p=at+dir*len;var ground=CrestSecondaryZone.GroundPoint(p);if(ground!=p && Mathf.Abs((ground.y+.99f)-at.y)<=1.4f)break;len-=.4f;}}
            if(len<.2f)return;
            if(role==1){
                touched.Clear();ramFrom=ramStart=at;ramDir=dir;ramUntil=Time.time+.68f;talentRamReduction=0;
                TalentReactorSpend(at);
                CrestSession.Instance.Effect(CrestClassVfx.Ram,at-Vector3.up*.99f,dir,0,.5f,1.6f);
            }else {
                if(IsHookCaptured){foreach(var hook in new List<CrestEnemy>(CrestEnemy.All))if(hook && hook.NetworkObjectId==HookCaptor.Value && hook.IsHookActive){hook.BreakHookAt(hook.HookPoint.Value);break;}HookCaptor.Value=ulong.MaxValue;}
                TalentSpawnDecoy(at);
                CrestSession.Instance.Effect(CrestClassVfx.Teleport,at,Vector3.zero,0,.75f,.6f);
            }
            TalentSpendCharge();
            if(role==1)RamSweep(at);
            DashFieldRpc(dir*len,role==1?.38f:.12f);return;
        }
        if(role>=2 && role!=4){
            float range=role==3?1.6f:role==2?4:9;
            while(range>.1f && !CrestCombat.Visible(at,at+dir*range,transform))range-=.4f;
            Vector3 floor=CrestSecondaryZone.GroundPoint(at+dir*range);
            if(floor==at+dir*range || Mathf.Abs(floor.y+1-at.y)>1.65f || !CrestCombat.Visible(at,floor+Vector3.up*.12f,transform))return;
            if(role==5){
                CrestSession.Instance.Effect(CrestItemArt.GroundCue,floor,Vector3.zero,CrestItemArt.Cassette,.24f,0);
                CrestCombat.Explosion(floor+Vector3.up*.3f,3,95,false,transform,talentPrimary:true,classFx:CrestClassVfx.StrikeImpact);
                int count=6+Talent(2,1);float damage=36f*6/count;
                for(int i=0;i<count;i++){
                    var sub=floor+Vector3.up*.35f+Quaternion.Euler(0,i*360f/count,0)*dir*2.6f;
                    if(CrestCombat.Visible(floor+Vector3.up*.35f,sub,transform)&&CrestTalentCombat.TrySecondaryDetonation(this))CrestCombat.Explosion(sub,1.9f,damage,false,transform,talentSecondary:true,classFx:CrestClassVfx.StrikeImpact);
                }
            }else if(role==3){
                // A third activation must not silently overwrite an occupied charge emplacement.
                if(Talent(0,4)>0 && DeviceEnd.Value>Now && TalentSecondEnd.Value>Now)return;
                if(Talent(0,4)==0 && DeviceEnd.Value>Now)return;
                foreach(var collider in Physics.OverlapBox(floor+Vector3.up*.6f,new Vector3(.38f,.55f,.38f),Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    if(!collider.GetComponentInParent<CrestPlayer>() && !collider.GetComponentInParent<CrestEnemy>())return;
                }
                foreach(var engineer in All)if(engineer && engineer.Role.Value==3){
                    if(engineer.DeviceEnd.Value>Now && (engineer.Device.Value-floor).sqrMagnitude<1.44f)return;
                    if(engineer.TalentSecondEnd.Value>Now && (engineer.TalentSecondDevice.Value-floor).sqrMagnitude<1.44f)return;
                }
                TalentPlaceTurret(floor);
            }else{
                Device.Value=floor;DeviceEnd.Value=Now+6+.8f*Talent(0,2);nextDevice=0;talentFieldPatient=null;talentFieldEntered=0;
                CrestSession.Instance.Effect(CrestClassVfx.Heal,floor,Vector3.zero,0,.8f,.65f);
            }
        }
        TalentSpendCharge();
    }
    [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]
    void DashFieldRpc(Vector3 distance,float duration){
        dashEnd=Time.time+duration;dashRemaining=duration;dashVector=distance/duration;
    }
    void RamSweep(Vector3 to){
        Vector3 path=to-ramFrom;
        if((to-ramStart).sqrMagnitude>110){TalentRamFinish();return;}
        foreach(var e in new List<CrestEnemy>(CrestEnemy.All)){
            if(!e || !e.Alive || touched.Contains(e.NetworkObjectId))continue;
            Vector3 v=e.transform.position-ramFrom;
            Vector3 near=ramFrom+path*Mathf.Clamp01(Vector3.Dot(path,v)/Mathf.Max(.001f,path.sqrMagnitude));
            var delta=e.transform.position-near;
            if(Vector3.Dot(e.transform.position-ramStart,ramDir)<-.25f || delta.sqrMagnitude>2.65f ||
               !CrestCombat.Visible(near,e.transform.position,transform))continue;
            touched.Add(e.NetworkObjectId);
            bool knocked=e.RamHit(this,ramDir);if(knocked)TalentRamCredit(e);
        }
        ramFrom=to;
    }
    void DeviceTick(){
        if(!TalentBattle || Role.Value!=2 || Time.time<nextDevice)return;
        nextDevice=Time.time+.5f;
        var at=Device.Value+Vector3.up*.8f;
        foreach(var p in All)if(p && p.Alive && TalentWithin(at,p.transform.position,5) && CrestCombat.Visible(at,p.transform.position,transform))
            p.TalentReceiveHeal(5,this,true);
        foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.Alive && e.Revealed.Value && TalentWithin(at,e.transform.position,5) && CrestCombat.Visible(at,e.transform.position,transform))
            e.Hurt(7.5f*(1+.2f*Talent(1,0)),(e.transform.position-at).normalized,false,false,source:this);
        TalentFieldRevive(at);
    }
    Transform Part(Transform parent,Vector3 pos,Vector3 size,PrimitiveType type=PrimitiveType.Cube){
        var go=GameObject.CreatePrimitive(type);go.layer=2;
        var col=go.GetComponent<Collider>();col.enabled=false;Destroy(col);
        var t=go.transform;t.SetParent(parent,false);t.localPosition=pos;t.localScale=size;
        if(body)go.GetComponent<Renderer>().sharedMaterial=body.sharedMaterial;
        return t;
    }
    Transform Remains(){
        var root=new GameObject("Downed operative").transform;root.SetParent(transform,false);
        Part(root,new Vector3(0,.18f,.13f),new Vector3(.49f,.31f,.71f));
        Part(root,new Vector3(0,.18f,.67f),Vector3.one*.32f,PrimitiveType.Sphere);
        for(int i=-1;i<=1;i+=2){
            Part(root,new Vector3(.15f*i,.12f,-.64f),new Vector3(.19f,.22f,.86f));
            Part(root,new Vector3(.39f*i,.1f,.12f),new Vector3(.14f,.18f,.7f)).localRotation=Quaternion.Euler(0,-i*20,0);
        }
        return root;
    }
    void FieldTick(){
        if(!Survival)return;
        if(IsServer && !fieldInitialized){InitRole(Mathf.Clamp(Role.Value,0,5));fieldInitialized=true;}
        TalentAbilityTick();
        TalentDeviceVisualTick();
        CrestClassVfx.SyncPlayer(this);
        if(downView != (!Alive)){
            downView=!Alive;
            if(body){
                body.enabled=Alive && !IsOwner;
                var col=body.GetComponent<Collider>();if(col && col!=cc)col.enabled=Alive && !IsOwner;
            }
            if(IsOwner){ResetCrouchMotion();cc.enabled=Alive;vertical=0;externalVelocity=Vector3.zero;dashEnd=0;}
            if(!Alive && !remains)remains=Remains();
            if(remains)remains.gameObject.SetActive(!Alive && !MotionHasAvatar);
        }
        if(!Alive && remains){remains.position=FallenAt.Value;remains.gameObject.SetActive(!MotionHasAvatar);}
        if(IsServer && Alive && !Defeated && Time.time<ramUntil)RamSweep(transform.position);
        bool active=Alive && !Defeated && DeviceEnd.Value>Now;
        if(active){
            if(!gadget){
                gadget=new GameObject("Field device").transform;gadget.SetParent(transform,false);
                if(Role.Value==3){
                    if(!MakeTurretPresentation(gadget)){
                        Part(gadget,new Vector3(0,.22f,0),new Vector3(.4f,.44f,.4f));
                        Part(gadget,new Vector3(0,.57f,.14f),new Vector3(.25f,.25f,.68f));
                    }
                }else if(!CrestItemArt.Attach(CrestItemArt.Biocapsule,gadget)){
                    Part(gadget,new Vector3(0,.22f,0),new Vector3(.4f,.44f,.4f));
                    Part(gadget,new Vector3(0,.48f,0),new Vector3(.8f,.1f,.2f));
                    Part(gadget,new Vector3(0,.48f,0),new Vector3(.2f,.1f,.8f));
                }
            }
            gadget.SetPositionAndRotation(Device.Value,Quaternion.identity);
            if(IsServer && Role.Value==2)DeviceTick();
        }
        if(gadget)gadget.gameObject.SetActive(active);
    }
}
}

using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using System.Collections.Generic;

namespace SectorCrest.FullGame {
public partial class CrestPlayer {
    // Ability state is controlled by the server, rendered from replicated values on every peer.
    public NetworkVariable<int> TalentSkillCharges=new NetworkVariable<int>();
    public NetworkVariable<float> TalentDeviceHP=new NetworkVariable<float>();
    public NetworkVariable<float> TalentSecondHP=new NetworkVariable<float>();
    public NetworkVariable<Vector3> TalentSecondDevice=new NetworkVariable<Vector3>();
    public NetworkVariable<double> TalentSecondEnd=new NetworkVariable<double>();
    public NetworkVariable<double> TalentDroneEnd=new NetworkVariable<double>();
    public NetworkVariable<float> TalentDroneHP=new NetworkVariable<float>();
    public NetworkVariable<Vector3> TalentDronePosition=new NetworkVariable<Vector3>();
    public NetworkVariable<Vector3> TalentSwarm0=new NetworkVariable<Vector3>(),TalentSwarm1=new NetworkVariable<Vector3>(),TalentSwarm2=new NetworkVariable<Vector3>(),TalentSwarm3=new NetworkVariable<Vector3>();
    public NetworkVariable<int> TalentSwarmMask=new NetworkVariable<int>();
    readonly Collider[] talentDeviceHitboxes=new Collider[3];
    readonly CrestEnemy[] swarmDiveTarget=new CrestEnemy[4];
    readonly Vector3[] swarmDivePoint=new Vector3[4];
    double swarmDiveAt;float droneMotionAt,swarmMotionAt;

    public NetworkVariable<double> TalentSwarmEnd=new NetworkVariable<double>();
    public NetworkVariable<Vector3> TalentDecoy=new NetworkVariable<Vector3>();
    public NetworkVariable<float> TalentDecoyYaw=new NetworkVariable<float>();
    public NetworkVariable<double> TalentDecoyEnd=new NetworkVariable<double>();
    public NetworkVariable<int> TalentMines=new NetworkVariable<int>();
    readonly List<TalentMine> activeTalentMines=new List<TalentMine>();
    sealed class TalentMine { public Vector3 At;public double Armed; }
    bool talentChargesInit,talentSoloUsed;
    double talentChargeAt,talentAutoReviveAt,talentReviveReady,talentFieldEntered,talentGhostAttackUntil;
    CrestPlayer talentFieldPatient;
    double talentDroneReady,talentDroneFire,talentDroneDamageAt,talentMineNext,talentMineVisualAt,talentSwarmFire,talentRepairEnd;
    double talentRepairToken;float talentMineCombatTime;int talentRepairSlot;Vector3 talentRepairPosition;
    float talentDeviceDamageAt,talentSecondDamageAt,talentDeviceHitAt,talentSecondHitAt,talentSecondFire,talentTurretPulse,talentSecondPulse,talentRamReduction;
    Transform secondGadget,decoyArt;
    CrestDeviceArt secondTurretArt;
    static Material talentGhostMaterial;
    readonly Transform[] talentSwarmAnchors=new Transform[4];
    readonly CrestDeviceArt[] talentSwarmArt=new CrestDeviceArt[4];
    public bool TalentPendingSoloRevive=>talentAutoReviveAt>0;
    public bool TalentReplacesLegacyDrone=>Survival && Role.Value==3 && Talent(1,0)>0;
    public bool TalentDroneActive=>Alive && TalentDroneEnd.Value>Now && TalentDroneHP.Value>0;
    public int SkillMaxCharges=>Role.Value==4?2+(Talent(1,4)>0?1:0):Role.Value==1 && Talent(1,4)>0?2:Role.Value==3 && Talent(0,4)>0?2:1;
    float TalentSkillCooldown=>Mathf.Max(cool[Mathf.Clamp(Role.Value,0,5)]*.4f,cool[Mathf.Clamp(Role.Value,0,5)]-(Role.Value==4?.8f*Talent(1,2):Role.Value==5?2*Talent(2,2):0));
    bool TalentBattle=>IsSpawned && Survival && CrestSession.Instance && CrestSession.Instance.Ready && (CrestSession.Instance.Phase.Value==1 || CrestSession.Instance.Phase.Value==2);
    float TurretMaxHP=>250*(1+.1f*Talent(0,0));
    float DroneMaxHP=>75;
    public int TalentMinePrice=>Mathf.Max(100,Mathf.RoundToInt(200*(1-.05f*Talent(2,0))));
    public bool TalentCanBuyMine=>Survival && Alive && Trading && Role.Value==5 && Talent(2,0)>0 && TalentMines.Value<3 && Credits.Value>=TalentMinePrice;
    public bool TalentBuyMine(){if(!IsServer || !TalentCanBuyMine)return false;Credits.Value-=TalentMinePrice;TalentMines.Value++;return true;}
    public void TalentAuxInput(Keyboard keyboard){if(!Survival || !Alive || !TalentBattle || IsHookCaptured)return;
        if(keyboard.tKey.wasPressedThisFrame && Role.Value==3 && Talent(1,0)>0 && Talent(1,4)==0)TalentDroneRpc();
        if(keyboard.yKey.wasPressedThisFrame && Role.Value==3)TalentRepairRpc();
        if(keyboard.mKey.wasPressedThisFrame && Role.Value==5 && Talent(2,0)>0)TalentMineRpc();
    }
    [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
    void TalentDroneRpc(){if(!TalentBattle || !Alive || IsHookCaptured || Role.Value!=3 || Talent(1,0)<=0 || Talent(1,4)>0 || TalentDroneEnd.Value>Now || Now<talentDroneReady || TalentScrap.Value<25)return;
        TalentScrap.Value-=25;TalentStartDrone(false);
    }
    void TalentStartDrone(bool permanent){TalentDroneEnd.Value=permanent?double.MaxValue:Now+20+2*Talent(1,1);TalentDroneHP.Value=DroneMaxHP;talentDroneFire=0;talentDroneDamageAt=0;TalentDronePosition.Value=transform.position+Vector3.up*.95f;droneMotionAt=Time.time;if(!permanent)talentDroneReady=Now+30;}
    [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
    void TalentMineRpc(){if(!TalentBattle || !Alive || IsHookCaptured || Role.Value!=5 || Talent(2,0)<=0 || TalentMines.Value<=0 || activeTalentMines.Count>=6 || Now<talentMineNext)return;
        Vector3 at=transform.position+transform.forward*.8f;Vector3 floor=CrestSecondaryZone.GroundPoint(at);
        if(floor==at || Mathf.Abs(floor.y-transform.position.y)>1.65f || !CrestCombat.Visible(transform.position,floor+Vector3.up*.12f,transform))return;
        foreach(var mine in activeTalentMines)if((mine.At-floor).sqrMagnitude<.64f)return;
        TalentMines.Value--;talentMineNext=Now+.5;activeTalentMines.Add(new TalentMine{At=floor,Armed=Now+.55});
        CrestSession.Instance.Effect(CrestClassVfx.MineMarker,floor,Vector3.zero,0,1.2f,.45f);
        CrestSession.Instance.Effect(CrestItemArt.GroundCue,floor,Vector3.zero,CrestItemArt.FieldNode,1.2f,0);
    }
    void TalentMineTick(){
        if(!TalentBattle)return;
        if(Talent(2,4)>0){talentMineCombatTime+=Time.deltaTime;if(talentMineCombatTime>=15){talentMineCombatTime-=15;TalentMines.Value=Mathf.Min(3,TalentMines.Value+1);}}
        float radius=1.6f+.5f*Talent(2,3);
        bool mark=Now>=talentMineVisualAt;if(mark)talentMineVisualAt=Now+.75;
        for(int i=activeTalentMines.Count-1;i>=0;i--){var mine=activeTalentMines[i];if(mark){CrestSession.Instance.Effect(CrestClassVfx.MineMarker,mine.At,Vector3.zero,0,.85f,.40f);CrestSession.Instance.Effect(CrestItemArt.GroundCue,mine.At,Vector3.zero,CrestItemArt.FieldNode,.85f,0);}
            if(Now<mine.Armed)continue;
            var target=TalentNearestEnemy(mine.At+Vector3.up*.25f,radius,true);if(!target)continue;
            activeTalentMines.RemoveAt(i);CrestSession.Instance.Effect(CrestItemArt.RemoveCue,mine.At,Vector3.zero,CrestItemArt.FieldNode,0,0);CrestCombat.Explosion(mine.At+Vector3.up*.25f,2.4f,75*(1+.20f*Talent(2,3)),false,transform,talentPrimary:true,classFx:CrestClassVfx.StrikeImpact);
        }
    }
    void TalentRefreshCharges(){if(!IsServer)return;
        int cap=SkillMaxCharges;
        if(!talentChargesInit){talentChargesInit=true;TalentSkillCharges.Value=cap;talentChargeAt=0;SkillReady.Value=0;return;}
        if(TalentSkillCharges.Value<cap && talentChargeAt<=0)talentChargeAt=Now+TalentSkillCooldown;
        while(TalentSkillCharges.Value<cap && Now>=talentChargeAt){TalentSkillCharges.Value++;talentChargeAt+=TalentSkillCooldown;}
        if(TalentSkillCharges.Value>=cap){TalentSkillCharges.Value=cap;talentChargeAt=0;}
        SkillReady.Value=TalentSkillCharges.Value>0?0:talentChargeAt;
    }
    void TalentSpendCharge(){if(TalentSkillCharges.Value>=SkillMaxCharges || talentChargeAt<=0)talentChargeAt=Now+TalentSkillCooldown;
        TalentSkillCharges.Value=Mathf.Max(0,TalentSkillCharges.Value-1);SkillReady.Value=TalentSkillCharges.Value>0?0:talentChargeAt;
    }
    void TalentRamCredit(CrestEnemy enemy){if(!enemy || enemy.Boss || Talent(1,4)<=0 || talentChargeAt<=0)return;
        float reduction=Mathf.Min(.5f,6-talentRamReduction);if(reduction<=0)return;talentRamReduction+=reduction;talentChargeAt=System.Math.Max(Now,talentChargeAt-reduction);
    }
    void TalentRamFinish(){if(ramUntil<=0)return;ramUntil=0;
        if(Talent(1,3)<=0 || !Alive || !TalentBattle)return;
        float radius=2+.75f*Talent(1,3);var center=transform.position-Vector3.up*.75f;
        CrestSession.Instance.Effect(CrestClassVfx.Ram,center,Vector3.zero,0,.6f,radius);
        foreach(var enemy in new List<CrestEnemy>(CrestEnemy.All)){if(!enemy || !enemy.Alive || enemy.Boss || touched.Contains(enemy.NetworkObjectId) || !TalentWithin(center,enemy.transform.position,radius) || !CrestCombat.Visible(transform.position,enemy.transform.position,transform))continue;
            touched.Add(enemy.NetworkObjectId);enemy.Hurt(40,(enemy.transform.position-center).normalized,false,false,source:this);
        }
    }
    void TalentReactorSpend(Vector3 at){float max=100+20*Talent(2,1);if(TalentEnergy.Value+0.001f<max)return;
        TalentEnergy.Value=0;if(Talent(2,4)<=0)return;
        CrestSession.Instance.Effect(CrestClassVfx.Reactor,at-Vector3.up*.75f,Vector3.zero,0,.65f,8);
        foreach(var enemy in new List<CrestEnemy>(CrestEnemy.All)){if(!enemy || !enemy.Alive || !TalentWithin(at,enemy.transform.position,8) || !CrestCombat.Visible(at,enemy.transform.position,transform))continue;
           float dist=Vector3.Distance(at,enemy.transform.position);enemy.Hurt(600*Mathf.Clamp01(1-.8f*dist/8),(enemy.transform.position-at).normalized,false,false,source:this);
        }
    }
    // Consume on a primary attack only. Secondary or delayed status events do not consume it.
    public float TalentConsumeGhostShift(){if(!IsServer || Role.Value!=4 || Now>talentGhostAttackUntil || talentGhostAttackUntil<=0)return 1;
        talentGhostAttackUntil=0;return 1+.25f*Talent(0,3);
    }
    void TalentSpawnDecoy(Vector3 at){TalentExpireDecoy(true);TalentDecoy.Value=at;TalentDecoyYaw.Value=transform.eulerAngles.y;TalentDecoyEnd.Value=Now+2+Talent(1,3);talentGhostAttackUntil=Now+3;}
    void TalentExpireDecoy(bool replaced){if(TalentDecoyEnd.Value<=0)return;var at=TalentDecoy.Value;TalentDecoyEnd.Value=0;
        if(Talent(1,4)>0 && TalentBattle && Alive){CrestSession.Instance.Effect(CrestClassVfx.DecoyBreak,at,Vector3.zero,0,.65f,4);foreach(var enemy in new List<CrestEnemy>(CrestEnemy.All))if(enemy && enemy.Alive && TalentWithin(at,enemy.transform.position,4) && CrestCombat.Visible(at,enemy.transform.position,transform))enemy.Hurt(150,(enemy.transform.position-at).normalized,false,false,source:this);}
    }
    internal static bool TalentWithin(Vector3 a,Vector3 b,float radius){return Mathf.Abs(a.y-b.y)<2 && (a-b).sqrMagnitude<=radius*radius;}
    CrestEnemy TalentNearestEnemy(Vector3 at,float radius,bool sameFloor){CrestEnemy best=null;float d=radius*radius;foreach(var e in CrestEnemy.All){if(!e || !e.Alive || !e.Revealed.Value)continue;var pos=sameFloor?e.transform.position-Vector3.up*(e.Height*.5f-.8f):e.transform.position;var delta=pos-at;float sq=delta.sqrMagnitude;if(sq>=d || (sameFloor && Mathf.Abs(delta.y)>2) || !CrestCombat.Visible(at,e.transform.position,transform))continue;d=sq;best=e;}return best;}
    // Server AI may choose visible decoys and turret emplacements rather than chase actual players.
    // Server-only logical device target. Identity includes the emplacement's expiration token;
    // a strike started against an old emplacement cannot damage its replacement.
    internal static bool TryTalentDecoy(Vector3 from,out Vector3 decoy,out CrestPlayer owner,out int slot,out double token){
        decoy=Vector3.zero;owner=null;slot=0;token=0;float best=144;bool found=false;
        foreach(var p in All){if(!p || !p.IsSpawned || !p.Alive || !p.TalentBattle)continue;
            if(p.Role.Value==4 && p.TalentDecoyEnd.Value>p.Now){Vector3 at=p.TalentDecoy.Value;float sq=(from-at).sqrMagnitude;if(sq<best && TalentWithin(from,at,12) && CrestCombat.Visible(from,at)){decoy=at;best=sq;found=true;owner=null;slot=0;token=0;}}
            if(p.Role.Value!=3)continue;
            for(int i=1;i<=3;i++){if(!p.TalentTurretTarget(i,out var at,out var expiration))continue;
                float sq=(from-at).sqrMagnitude;if(sq>=best || !TalentWithin(from,at,7) || !CrestCombat.Visible(from,at))continue;
                decoy=at;best=sq;found=true;owner=p;slot=i;token=expiration;
            }
        }if(TryThrowableDecoy(from,out var lure)&&(from-lure).sqrMagnitude<best){decoy=lure;found=true;owner=null;slot=0;token=0;}return found;
    }
    internal bool TalentTurretTarget(int slot,out Vector3 at,out double token){
        at=Vector3.zero;token=0;if(!IsServer || !Alive || !TalentBattle || Role.Value!=3 || slot<1 || slot>3)return false;
        if(slot==3){token=TalentDroneEnd.Value;at=TalentDronePosition.Value;return token>Now && TalentDroneHP.Value>0 && Mathf.Abs(at.y-transform.position.y)<3;}
        token=slot==1?DeviceEnd.Value:TalentSecondEnd.Value;
        if(token<=Now || (slot==1?TalentDeviceHP.Value:TalentSecondHP.Value)<=0)return false;
        at=(slot==1?Device.Value:TalentSecondDevice.Value)+Vector3.up*.8f;return true;
    }
    Collider TalentDeviceHitbox(int slot,Vector3 at){
        var box=talentDeviceHitboxes[slot-1];
        if(!box){var go=new GameObject("Server device melee hitbox "+slot);go.layer=2;go.transform.SetParent(transform,false);
            if(slot==3){var sphere=go.AddComponent<SphereCollider>();sphere.radius=.36f;box=sphere;}
            else{var cube=go.AddComponent<BoxCollider>();cube.size=new Vector3(.8f,.95f,.8f);cube.center=Vector3.down*.075f;box=cube;}
            box.isTrigger=true;talentDeviceHitboxes[slot-1]=box;
        }
        box.transform.SetPositionAndRotation(at,Quaternion.identity);box.enabled=true;return box;
    }
    void TalentSyncDeviceHitboxes(){
        for(int i=1;i<=3;i++){
            if(TalentTurretTarget(i,out var at,out _))TalentDeviceHitbox(i,at);
            else if(talentDeviceHitboxes[i-1])talentDeviceHitboxes[i-1].enabled=false;
        }
    }
    internal bool TalentHitTurret(int slot,double token,CrestEnemy enemy,float range,float damage){
        if(!enemy || !enemy.Alive || enemy.Boss || !TalentTurretTarget(slot,out var at,out var current) || token!=current)return false;
        // Conservative query-only emplacement box: it never blocks NavMesh, player rays or other devices.
        var hitbox=TalentDeviceHitbox(slot,at);
        var closest=hitbox.ClosestPoint(enemy.transform.position);
        if(!TalentWithin(enemy.transform.position,closest,range) || !CrestCombat.Visible(enemy.transform.position,at,enemy.transform))return false;
        if(slot==3){TalentDroneHP.Value=Mathf.Max(0,TalentDroneHP.Value-Mathf.Max(0,damage));if(TalentDroneHP.Value<=0)hitbox.enabled=false;return true;}
        var hp=slot==1?TalentDeviceHP:TalentSecondHP;var end=slot==1?DeviceEnd:TalentSecondEnd;
        hp.Value=Mathf.Max(0,hp.Value-Mathf.Max(0,damage));
        if(slot==1)talentDeviceHitAt=Time.time;else talentSecondHitAt=Time.time;
        if(hp.Value<=0){end.Value=0;CrestSession.Instance.Effect(CrestClassVfx.DeviceBreak,at,Vector3.zero,0,1.2f,1);hitbox.enabled=false;}
        return true;
    }
    internal static CrestPlayer TalentTauntTarget(Vector3 from){
        CrestPlayer best=null;float d=36;
        foreach(var p in All){if(!p || !p.IsServer || !p.Alive || !p.TalentBattle || p.Role.Value!=1 || !p.TalentUltActive)continue;
            float sq=(p.transform.position-from).sqrMagnitude;
            if(sq>=d || !TalentWithin(from,p.transform.position,6) || !CrestCombat.Visible(from,p.transform.position))continue;
            d=sq;best=p;
        }return best;
    }
    internal static bool TalentNeutralizesAcid(Vector3 point){
        foreach(var p in All){if(!p || !p.IsServer || !p.Alive || !p.TalentBattle || p.Role.Value!=2 || p.DeviceEnd.Value<=p.Now)continue;
            var center=p.Device.Value+Vector3.up*.8f;
            if(TalentWithin(center,point,5) && CrestCombat.Visible(center,point,p.transform))return true;
        }return false;
    }
    public bool TalentTryArmSoloRevive(){if(!IsServer || Role.Value!=2 || Talent(0,4)==0 || talentSoloUsed || !TalentBattle || transform.position.y<-8 || Now<talentReviveReady || Time.time<talentUltSoloReady)return false;
        int n=0;foreach(var p in All)if(p && p.IsSpawned && p.Survival)n++;if(n!=1)return false;
        talentSoloUsed=true;talentReviveReady=Now+150;talentUltSoloReady=Time.time+150;talentAutoReviveAt=Now+3;CrestSession.Instance.Effect(CrestClassVfx.ReviveStart,FallenAt.Value,Vector3.zero,0,3,2);return true;
    }
    void TalentFieldRevive(Vector3 at){if(Talent(0,4)<=0 || Now<talentReviveReady)return;
        CrestPlayer best=null;float nearest=25;foreach(var p in All)if(p && p!=this && p.IsSpawned && !p.Alive && p.Survival){var goal=p.FallenAt.Value+Vector3.up*.6f;float d=(goal-at).sqrMagnitude;if(d<nearest && TalentWithin(goal,at,5) && CrestCombat.Visible(at,goal,transform)){nearest=d;best=p;}}
        if(!best){talentFieldPatient=null;talentFieldEntered=0;return;}
        if(best!=talentFieldPatient){talentFieldPatient=best;talentFieldEntered=Now;return;}
        if(Now-talentFieldEntered>=3){best.Stand(false);if(best.Alive){TalentGrantXp(25);TalentCharge(10);}talentFieldPatient=null;talentFieldEntered=0;talentReviveReady=Now+90;CrestSession.Instance.Effect(CrestClassVfx.Revive,best.transform.position-Vector3.up*.75f,Vector3.zero,0,1.2f,2.4f);}
    }
    void TalentPlaceTurret(Vector3 floor){
        bool second=Talent(0,4)>0 && DeviceEnd.Value>Now && TalentDeviceHP.Value>0;
        if(second){TalentSecondDevice.Value=floor;TalentSecondEnd.Value=Now+Mathf.Min(50,35+3*Talent(0,2));TalentSecondHP.Value=TurretMaxHP;talentSecondFire=talentSecondDamageAt=talentSecondPulse=0;talentSecondHitAt=Time.time;}
        else{Device.Value=floor;DeviceEnd.Value=Now+Mathf.Min(50,35+3*Talent(0,2));TalentDeviceHP.Value=TurretMaxHP;nextDevice=talentDeviceDamageAt=talentTurretPulse=0;talentDeviceHitAt=Time.time;}
    }
    void TalentTurretTick(Vector3 ground,NetworkVariable<double> end,NetworkVariable<float> hp,ref float fireAt,ref float damageAt,ref float hitAt,ref float pulseAt){
        if(end.Value<=Now || hp.Value<=0){if(end.Value>0){end.Value=0;hp.Value=0;}return;}
        if(!TalentBattle)return;Vector3 at=ground+Vector3.up*.8f;
        // Auto-repair runs only after a genuine enemy strike has stopped for three seconds.
        if(Time.time>=damageAt){damageAt=Time.time+1;
            if(Talent(0,3)>0 && Time.time-hitAt>=3 && hp.Value<TurretMaxHP){hp.Value=Mathf.Min(TurretMaxHP,hp.Value+TurretMaxHP*.01f*Talent(0,3));CrestSession.Instance.Effect(CrestClassVfx.Repair,at,at,0,.5f,.5f);}
        }
        if(Time.time>=fireAt){fireAt=Time.time+.22f/(1+.05f*Talent(0,1));var target=TalentNearestEnemy(at,22,true);if(target){CrestSession.Instance.Effect(CrestDeviceArt.TurretCue,at,target.transform.position,unchecked((int)NetworkObjectId),.065f,.03f);CrestTalentCombat.Device(()=>target.Hurt(18,(target.transform.position-at).normalized,false,false,source:this));}}
        if(Talent(2,0)>0 && Time.time>=pulseAt){pulseAt=Time.time+4;CrestTalentCombat.Device(()=>TalentElectricPulse(at,Talent(2,4)>0?8:2+Talent(2,2),Talent(2,4)>0?6:4,20));}
    }
    void TalentDroneTick(){
        if(!TalentReplacesLegacyDrone)return;
        if(!TalentBattle){if(TalentDroneEnd.Value>0 && Now>=TalentDroneEnd.Value){TalentDroneEnd.Value=0;TalentDroneHP.Value=0;}return;}
        bool permanent=Talent(1,4)>0; if(permanent && TalentDroneEnd.Value<=0 && Now>=talentDroneReady)TalentStartDrone(true);
        if(TalentDroneEnd.Value<=0)return;
        Vector3 at=TalentDronePosition.Value;
        if(Time.time>=droneMotionAt){droneMotionAt=Time.time+.10f;var near=TalentNearestEnemy(at,12,true);Vector3 desired=DroneAnchor(0);
            if(near){Vector3 delta=Vector3.ProjectOnPlane(near.transform.position-transform.position,Vector3.up);if(delta.sqrMagnitude>.001f)desired=transform.position+Vector3.ClampMagnitude(delta,5)+Vector3.up*1.25f;}
            TalentDronePosition.Value=at=DeviceFly(at,desired,.65f);
        }
        if(Now>=TalentDroneEnd.Value || TalentDroneHP.Value<=0){TalentDroneEnd.Value=0;TalentDroneHP.Value=0;if(permanent)talentDroneReady=Now+45;
            {float damage=45*(1+.25f*Talent(1,3));CrestTalentCombat.Device(()=>CrestCombat.Explosion(at,2.3f,damage,false,transform,talentSecondary:true,classFx:CrestClassVfx.DeviceBreak));}return;}
        if(TalentDroneHP.Value<=0)return;
        if(Now<talentDroneFire)return;talentDroneFire=Now+.85;var target=TalentNearestEnemy(at,16,true);if(!target)return;
        CrestSession.Instance.Effect(CrestDeviceArt.DroneCue,at,target.transform.position,unchecked((int)NetworkObjectId),.065f,.03f);
        CrestTalentCombat.Device(()=>target.Hurt(20*(1+.08f*Talent(1,0)),(target.transform.position-at).normalized,false,false,source:this));
        if(target.Alive && Talent(1,2)>0)TalentMarkEnemy(target,Talent(1,2),3);
    }
    Vector3 DroneAnchor(int i){return transform.position+Quaternion.Euler(0,90*i+Time.time*38,0)*transform.forward*2+Vector3.up*1.1f;}
    // Physical movement is resolved on the server. Queries ignore actors but not walls, ceilings or floors.
    Vector3 DeviceFly(Vector3 at,Vector3 desired,float step){
        var to=Vector3.MoveTowards(at,desired,step);
        if((to-at).sqrMagnitude<.000001f)return at;
        foreach(var hit in Physics.SphereCastAll(at,.19f,(to-at).normalized,Vector3.Distance(at,to),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
            if(hit.collider.GetComponentInParent<CrestPlayer>() || hit.collider.GetComponentInParent<CrestEnemy>())continue;
            return at;
        }
        return to;
    }
    NetworkVariable<Vector3> SwarmPositionVar(int i)=>i==0?TalentSwarm0:i==1?TalentSwarm1:i==2?TalentSwarm2:TalentSwarm3;
    Vector3 TalentSwarmPosition(int i)=>SwarmPositionVar(i).Value;
    public void TalentStartSwarm(){if(!IsServer || !Alive || !TalentBattle || Role.Value!=3 || TalentSwarmEnd.Value>Now)return;
        TalentSwarmEnd.Value=Now+20+2*Talent(1,1);talentSwarmFire=0;swarmDiveAt=0;swarmMotionAt=Time.time;TalentSwarmMask.Value=15;
        for(int i=0;i<4;i++){SwarmPositionVar(i).Value=transform.position+Vector3.up*.8f;swarmDiveTarget[i]=null;}
    }
    void TalentSwarmTick(){if(TalentSwarmEnd.Value<=0)return;
        if(!TalentBattle){TalentSwarmEnd.Value=0;TalentSwarmMask.Value=0;swarmDiveAt=0;return;}
        if(Now>=TalentSwarmEnd.Value && swarmDiveAt<=0){
            // Distinct dive destinations where possible; impact occurs only once after actual travel.
            swarmDiveAt=Now+1.6;TalentSwarmEnd.Value=swarmDiveAt+.2;
            var used=new HashSet<CrestEnemy>();
            for(int i=0;i<4;i++){var at=TalentSwarmPosition(i);CrestEnemy best=null;float dist=144;
                foreach(var e in CrestEnemy.All){if(!e || !e.Alive || !e.Revealed.Value || used.Contains(e) || !TalentWithin(at,e.transform.position,12) || !CrestCombat.Visible(at,e.transform.position,transform))continue;
                    float sq=(at-e.transform.position).sqrMagnitude;if(sq<dist){dist=sq;best=e;}}
                if(!best)best=TalentNearestEnemy(at,12,true);if(best)used.Add(best);
                swarmDiveTarget[i]=best;swarmDivePoint[i]=best?best.transform.position:at;
            }
        }
        if(Time.time>=swarmMotionAt){swarmMotionAt=Time.time+.10f;
            for(int i=0;i<4;i++){if((TalentSwarmMask.Value&(1<<i))==0)continue;var at=TalentSwarmPosition(i);
                if(swarmDiveAt>0){
                    var target=swarmDiveTarget[i];var point=target && target.Alive && TalentWithin(at,target.transform.position,12) ? target.transform.position:swarmDivePoint[i];
                    var next=DeviceFly(at,point,1.5f);SwarmPositionVar(i).Value=next;
                    if(Vector3.Distance(next,point)<.72f && CrestCombat.Visible(next,point,transform)){
                        TalentSwarmMask.Value&=~(1<<i);CrestTalentCombat.Device(()=>CrestCombat.Explosion(next,2.1f,45*(1+.25f*Talent(1,3)),false,transform,talentSecondary:true,classFx:CrestClassVfx.DeviceBreak));
                    }else if(Now>=swarmDiveAt)TalentSwarmMask.Value&=~(1<<i);
                }else{var target=TalentNearestEnemy(at,12,true);Vector3 desired=DroneAnchor(i);
                    if(target){var delta=Vector3.ProjectOnPlane(target.transform.position-transform.position,Vector3.up);if(delta.sqrMagnitude>.001f)desired=transform.position+Vector3.ClampMagnitude(delta,5)+Quaternion.Euler(0,90*i,0)*Vector3.forward*1.3f+Vector3.up*1.2f;}
                    SwarmPositionVar(i).Value=DeviceFly(at,desired,.8f);
                }
            }
        }
        if(swarmDiveAt>0){if(TalentSwarmMask.Value==0 || Now>=swarmDiveAt+.15){TalentSwarmMask.Value=0;TalentSwarmEnd.Value=0;swarmDiveAt=0;}return;}
        if(Now<talentSwarmFire)return;talentSwarmFire=Now+1;
        for(int i=0;i<4;i++){var at=TalentSwarmPosition(i);var target=TalentNearestEnemy(at,16,true);if(!target)continue;
            CrestSession.Instance.Effect(CrestDeviceArt.DroneCue,at,target.transform.position,unchecked((int)NetworkObjectId),.065f,.03f);
            CrestTalentCombat.Device(()=>target.Hurt(20*(1+.08f*Talent(1,0)),(target.transform.position-at).normalized,false,false,source:this));
            if(target.Alive && Talent(1,2)>0)TalentMarkEnemy(target,Talent(1,2),3);
        }
    }
    [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
    void TalentRepairRpc(){if(!TalentBattle || !Alive || IsHookCaptured || Role.Value!=3 || TalentScrap.Value<5 || talentRepairEnd>0)return;
        int slot=0;float best=9;var at=transform.position;
        if(DeviceEnd.Value>Now && TalentDeviceHP.Value>0 && TalentDeviceHP.Value<TurretMaxHP && TalentWithin(at,Device.Value+Vector3.up*.8f,3) && CrestCombat.Visible(at,Device.Value+Vector3.up*.8f,transform)){slot=1;best=(at-Device.Value-Vector3.up*.8f).sqrMagnitude;}
        if(TalentSecondEnd.Value>Now && TalentSecondHP.Value>0 && TalentSecondHP.Value<TurretMaxHP && TalentWithin(at,TalentSecondDevice.Value+Vector3.up*.8f,3) && (at-TalentSecondDevice.Value-Vector3.up*.8f).sqrMagnitude<best && CrestCombat.Visible(at,TalentSecondDevice.Value+Vector3.up*.8f,transform))slot=2;
        if(slot==0)return;talentRepairSlot=slot;talentRepairPosition=slot==1?Device.Value:TalentSecondDevice.Value;talentRepairToken=slot==1?DeviceEnd.Value:TalentSecondEnd.Value;talentRepairEnd=Now+1;
    }
    void TalentRepairTick(){if(talentRepairEnd<=0)return;var at=talentRepairSlot==1?Device.Value:TalentSecondDevice.Value;var hp=talentRepairSlot==1?TalentDeviceHP:TalentSecondHP;var end=talentRepairSlot==1?DeviceEnd:TalentSecondEnd;
        if(!TalentBattle || end.Value!=talentRepairToken || end.Value<=Now || hp.Value<=0 || (at-talentRepairPosition).sqrMagnitude>.01f || !TalentWithin(transform.position,at+Vector3.up*.8f,3) || !CrestCombat.Visible(transform.position,at+Vector3.up*.8f,transform)){talentRepairEnd=0;return;}
        if(Now<talentRepairEnd)return;talentRepairEnd=0;if(TalentScrap.Value<5 || hp.Value>=TurretMaxHP)return;TalentScrap.Value-=5;hp.Value=Mathf.Min(TurretMaxHP,hp.Value+25);CrestSession.Instance.Effect(CrestClassVfx.Repair,transform.position+Vector3.up*.15f,at+Vector3.up*.65f,0,.65f,1);
    }
    void TalentAbilityTick(){if(!IsServer || !Survival)return;
        TalentSyncDeviceHitboxes();
        TalentRefreshCharges();
        if(talentAutoReviveAt>0&&!TalentBattle)talentAutoReviveAt=0;
        if(talentAutoReviveAt>0 && Now>=talentAutoReviveAt){talentAutoReviveAt=0;if(!Alive && !Defeated)Stand(false);}
        if(Defeated || CrestSession.Instance.Phase.Value==4){activeTalentMines.Clear();TalentMines.Value=0;TalentDecoyEnd.Value=0;TalentDroneEnd.Value=0;TalentSwarmEnd.Value=0;TalentSecondEnd.Value=0;DeviceEnd.Value=0;talentRepairEnd=0;return;}
        if(!Alive){ramUntil=0;TalentDecoyEnd.Value=0;if(Role.Value==3 && Talent(1,4)>0 && TalentDroneEnd.Value>0)talentDroneReady=System.Math.Max(talentDroneReady,Now+45);TalentDroneEnd.Value=0;TalentDroneHP.Value=0;TalentSwarmEnd.Value=0;TalentSecondEnd.Value=0;DeviceEnd.Value=0;talentRepairEnd=0;return;}
        if(!TalentBattle){
            activeTalentMines.Clear();TalentDecoyEnd.Value=0;TalentDroneEnd.Value=0;TalentDroneHP.Value=0;
            TalentSwarmEnd.Value=0;TalentSwarmMask.Value=0;swarmDiveAt=0;
            TalentSecondEnd.Value=0;TalentSecondHP.Value=0;DeviceEnd.Value=0;TalentDeviceHP.Value=0;talentRepairEnd=0;talentFieldPatient=null;talentFieldEntered=0;ramUntil=0;return;
        }
        if(Role.Value==1 && ramUntil>0 && Time.time>=ramUntil)TalentRamFinish();
        if(Role.Value==4 && TalentDecoyEnd.Value>0 && Now>=TalentDecoyEnd.Value)TalentExpireDecoy(false);
        if(Role.Value==3){TalentTurretTick(Device.Value,DeviceEnd,TalentDeviceHP,ref nextDevice,ref talentDeviceDamageAt,ref talentDeviceHitAt,ref talentTurretPulse);TalentTurretTick(TalentSecondDevice.Value,TalentSecondEnd,TalentSecondHP,ref talentSecondFire,ref talentSecondDamageAt,ref talentSecondHitAt,ref talentSecondPulse);TalentDroneTick();TalentSwarmTick();TalentRepairTick();}
        if(Role.Value==5)TalentMineTick();
    }
    void TalentDeviceVisualTick(){if(!IsClient)return;
        bool second=Alive && Role.Value==3 && TalentSecondEnd.Value>Now && TalentSecondHP.Value>0;
        if(second && !secondGadget){secondGadget=new GameObject("Field device 2").transform;secondGadget.SetParent(transform,false);secondTurretArt=CrestDeviceArt.CreateTurret(secondGadget);if(!secondTurretArt){Part(secondGadget,new Vector3(0,.22f,0),new Vector3(.4f,.44f,.4f));Part(secondGadget,new Vector3(0,.57f,.14f),new Vector3(.25f,.25f,.68f));}}
        if(secondGadget){secondGadget.gameObject.SetActive(second);if(second)secondGadget.SetPositionAndRotation(TalentSecondDevice.Value,Quaternion.identity);}
        bool ghost=Alive && Role.Value==4 && TalentDecoyEnd.Value>Now;
        if(ghost && !decoyArt){decoyArt=MakeTalentDecoy();}
        if(decoyArt){decoyArt.gameObject.SetActive(ghost);if(ghost)decoyArt.SetPositionAndRotation(TalentDecoy.Value-Vector3.up*.99f,Quaternion.Euler(0,TalentDecoyYaw.Value,0));}
        bool swarm=Alive && Role.Value==3 && TalentSwarmEnd.Value>Now;
        for(int i=0;i<4;i++){if(swarm && !talentSwarmAnchors[i]){var anchor=new GameObject("Swarm drone anchor "+i).transform;anchor.SetParent(transform,false);talentSwarmAnchors[i]=anchor;talentSwarmArt[i]=CrestDeviceArt.CreateDrone(anchor);if(!talentSwarmArt[i])Part(anchor,Vector3.zero,Vector3.one*.35f,PrimitiveType.Sphere);}
            if(talentSwarmAnchors[i]){var anchor=talentSwarmAnchors[i];anchor.gameObject.SetActive(swarm);if(swarm){anchor.SetPositionAndRotation(TalentSwarmPosition(i),transform.rotation);if(talentSwarmArt[i])talentSwarmArt[i].SetAuthoritativePosition(TalentSwarmPosition(i));}anchor.gameObject.SetActive(swarm && (TalentSwarmMask.Value&(1<<i))!=0);}
        }
    }
    static Material TalentGhostMaterial(){
        var atmospheric=CrestClassVfx.HologramMaterial();if(atmospheric)return atmospheric;
        if(talentGhostMaterial)return talentGhostMaterial;
        var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)shader=Shader.Find("Sprites/Default");
        if(!shader)return CrestMap.Material(0x788eff);
        var mat=new Material(shader){name="Ghost hologram shared material"};Color color=new Color(.32f,.58f,1,.48f);
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
        if(mat.HasProperty("_Surface"))mat.SetFloat("_Surface",1);if(mat.HasProperty("_SrcBlend"))mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);if(mat.HasProperty("_DstBlend"))mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);if(mat.HasProperty("_ZWrite"))mat.SetFloat("_ZWrite",0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;talentGhostMaterial=mat;return mat;
    }
    Transform MakeTalentDecoy(){var root=new GameObject("Ghost hologram").transform;root.SetParent(transform,false);root.gameObject.layer=2;
        var assets=SectorCrest.PlayerKit.PlayerMotionAssets.Load();if(assets && assets.model){var m=Instantiate(assets.model,root,false);m.name="Hologram avatar";m.transform.localPosition=Vector3.zero;
            foreach(var t in m.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;foreach(var c in m.GetComponentsInChildren<Collider>(true)){c.enabled=false;Destroy(c);}foreach(var rb in m.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.detectCollisions=false;Destroy(rb);}
            foreach(var a in m.GetComponentsInChildren<Animator>(true))a.enabled=false;foreach(var a in m.GetComponentsInChildren<Animation>(true))a.enabled=false;
            var clip=assets.Find("Idle");var sample=string.IsNullOrEmpty(assets.animationRootPath)?m.transform:m.transform.Find(assets.animationRootPath);if(clip && sample)clip.SampleAnimation(sample.gameObject,0);
            var mat=TalentGhostMaterial();foreach(var rr in m.GetComponentsInChildren<Renderer>(true)){var mats=rr.sharedMaterials;for(int i=0;i<mats.Length;i++)mats[i]=mat;rr.sharedMaterials=mats;rr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;rr.receiveShadows=false;}
        }else{Part(root,new Vector3(0,.95f,0),new Vector3(.48f,1.8f,.48f),PrimitiveType.Capsule);}
        return root;
    }
}
}

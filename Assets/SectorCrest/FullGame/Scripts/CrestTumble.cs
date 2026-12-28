using Unity.Netcode;
using UnityEngine;
namespace SectorCrest.FullGame {
public partial class CrestEnemy {
    public NetworkVariable<double> FallStamp=new NetworkVariable<double>(-100);
    public NetworkVariable<Vector3> FallVector=new NetworkVariable<Vector3>();
    public float FallSeconds=>Boss?.78f:Id=="brute"?2.45f:Id=="runner"?1.38f:flight?1.32f:1.88f;
    public float FallProgress=>(float)(NetworkManager.ServerTime.Time-FallStamp.Value)/FallSeconds;
    public bool RamHit(CrestPlayer source,Vector3 dir){
        if(!IsServer || !Alive || FallProgress<1)return false;
        if(Id=="shield")Shield.Value=0;
        Guarding.Value=false;
        if(Id=="hook")BreakHookAt(transform.position);
        // Decide whether the pawn can tumble BEFORE applying damage. Bosses only stagger via their own pose rule.
        bool possible=!fissureLaunching && !phaseChanging && (flight || (agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink && agent.updatePosition));
        float scale=source && source.Role.Value==1?1+.2f*source.Talent(1,2):1;
        Hurt(120*scale,dir,false,false,source:source);
        if(!Alive || !possible)return false;
        if(!Boss){
            StopAllCoroutines();busy=false;
            Revealed.Value=true;SetAction(0);
            Push(dir*7*(source?source.TalentPushFactor:1));
        }
        FallVector.Value=dir;
        FallStamp.Value=NetworkManager.ServerTime.Time;
        return !Boss;
    }
    bool TumbleTick(){
        if(Boss || FallProgress>=1)return false;
        if(!flight && agent.enabled && agent.isOnNavMesh){
            agent.isStopped=true;agent.Move(push*Time.deltaTime);
        }else if(flight){
            var dest=transform.position+push*Time.deltaTime;
            if(ClearAir(transform.position,dest))transform.position=dest;
        }
        push=Vector3.MoveTowards(push,Vector3.zero,22*Time.deltaTime);
        return true;
    }
}
public partial class CrestEnemyAppearance {
    void TumblePose(){
        if(!actor.Alive)return;
        float t=actor.FallProgress;
        if(t<0 || t>=1)return;
        float fall=Mathf.SmoothStep(0,1,t/.26f);
        float stand=Mathf.SmoothStep(0,1,(t-.49f)/.51f);
        float down=fall*(1-stand);
        float brace=Mathf.Sin(stand*Mathf.PI);
        float impact=Mathf.Sin(Mathf.Clamp01((t-.26f)/.14f)*Mathf.PI);
        var dir=actor.FallVector.Value;
        var axis=Vector3.Cross(Vector3.up,dir).normalized;
        if(axis.sqrMagnitude<.1f)return;
        if(actor.Boss || actor.Crawling || actor.Id=="biohead"){
            motion.rotation=Quaternion.AngleAxis((actor.Boss?14:actor.Crawling?10:65)*down,axis)*motion.rotation;
            if(actor.Id=="biohead")motion.position+=Vector3.down*(actor.Height*.25f*down);
            return;
        }
        float h=actor.Height;
        var pivot=motion.position+Vector3.up*(h*.47f);
        float pitch=down*87-6*impact-12*brace;
        var rot=Quaternion.AngleAxis(pitch,axis);
        motion.position=pivot+rot*(motion.position-pivot)+Vector3.up*h*(-.335f*down+.032f*impact-.06f*brace);
        motion.rotation=rot*motion.rotation;
        if(!CrestAuthoredMotion.Humanoid(actor))return;
        float sign=Vector3.Dot(dir,transform.forward)>0?1:-1;
        BendForFall("Spine",sign*(9*down-32*brace));
        BendForFall("Head",-sign*15*down);
        BendForFall("LeftUpLeg",-28*brace);BendForFall("RightUpLeg",-49*brace);
        BendForFall("LeftLeg",34*brace);BendForFall("RightLeg",63*brace);
        BendForFall("LeftArm",-40*brace);BendForFall("RightArm",-54*brace);
    }
    void BendForFall(string key,float angle){
        if(edits>=changed.Length || Mathf.Abs(angle)<.01f)return;
        var bone=Joint(key);if(bone)PoseRotation(bone,Quaternion.AngleAxis(angle,transform.right)*bone.rotation);
    }
}
}

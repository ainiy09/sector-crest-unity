using UnityEngine;
using UnityEngine.AI;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemy
    {
        public const float Sight=29;
        bool holdingRange;
        public string Tactic {get;private set;}="Поиск";
        public Vector3 Goal {get;private set;}
        public bool Contact=>sees;
        public int Recoveries {get;private set;}
        public CrestPlayer Focus=>target;
        Unity.Netcode.NetworkVariable<ulong> gaze=new Unity.Netcode.NetworkVariable<ulong>(ulong.MaxValue);
        public CrestPlayer LookTarget {
            get {
                if(gaze.Value!=ulong.MaxValue)
                    foreach(var player in CrestPlayer.All)
                        if(player && player.Alive && player.OwnerClientId==gaze.Value)return player;
                return null;
            }
        }
        CrestPlayer aggressor;
        bool sees;
        float nextSense,revengeUntil,rememberUntil,heardUntil,scanAt,lastSeenAt,detourUntil;
        Vector3 heard,lastSeen,lead,search;
        int slot=-1;

        public static void Noise(Vector3 point,float radius)
        {
            foreach(var e in All)
            {
                if(!e || !e.IsServer || !e.Alive || (e.transform.position-point).sqrMagnitude>radius*radius)continue;
                e.heard=point;
                e.heardUntil=Time.time+2.6f;
            }
        }
        static readonly RaycastHit[] visionHits=new RaycastHit[24];
        bool CanSee(Vector3 point)
        {
            Vector3 delta=point-transform.position;
            int n=Physics.RaycastNonAlloc(transform.position,delta.normalized,visionHits,delta.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==visionHits.Length)return CrestCombat.Visible(transform.position,point,transform);
            for(int i=0;i<n;i++){
                var t=visionHits[i].transform;
                if(t.IsChildOf(transform) || t.GetComponentInParent<CrestEnemy>() || t.GetComponentInParent<CrestPlayer>())continue;
                return false;
            }
            return true;
        }
        void Sense()
        {
            float now=Time.time;
            if(now<nextSense && target && target.Alive)return;
            nextSense=now+.14f+.013f*(NetworkObjectId%7);
            float best=float.MaxValue;
            CrestPlayer pick=null;
            foreach(var p in CrestPlayer.All)
            {
                if(!p || !p.Alive)continue;
                var delta=p.transform.position-transform.position;
                float d=delta.magnitude;
                bool threat=p==aggressor && now<revengeUntil;
                if(d>Sight && !threat)continue;
                if(d>6 && !threat && !(sees && p==target) && Vector3.Dot(transform.forward,delta)<-.32f*d && now>heardUntil)continue;
                float score=d*(p==target?.79f:1)*(threat?.45f:1);
                if(score>=best || !CanSee(p.transform.position))continue;
                pick=p;best=score;
            }
            if(Guarding.Value && aggressor && aggressor.Alive && now<revengeUntil &&
               CanSee(aggressor.transform.position))pick=aggressor;
            var old=target;
            target=pick?pick:(target && target.Alive?target:FindTarget());
            gaze.Value=pick?pick.OwnerClientId:ulong.MaxValue;
            if(!target){Tactic="Нет цели";sees=false;slot=-1;return;}
            if(target!=old){slot=-1;rememberUntil=0;scanAt=0;pathAt=0;}
            if(pick)
            {
                var point=pick.transform.position;
                lead=sees && old==pick?Vector3.ClampMagnitude((point-lastSeen)/Mathf.Max(.08f,now-lastSeenAt),7):Vector3.zero;
                lead.y=0;lastSeenAt=now;lastSeen=Goal=point;rememberUntil=now+3.4f;
                if(flight)Tactic="Полёт";
            }
            else
            {
                slot=-1;
                if(now<heardUntil && now>lastSeenAt+.35f){Goal=heard;Tactic="Звук";}
                else if(now<rememberUntil && (transform.position-lastSeen).sqrMagnitude>1){Goal=lastSeen;Tactic="След";}
                else
                {
                    // Coarse arena sector, refreshed slowly so the last wave cannot idle forever.
                    if(sees || now>=scanAt || (transform.position-search).sqrMagnitude<2)
                    {
                        search=target.transform.position;
                        search.x=Mathf.Round(search.x/4)*4;search.z=Mathf.Round(search.z/4)*4;
                        scanAt=now+2.3f;
                        if((transform.position-search).sqrMagnitude<2)search=target.transform.position;
                    }
                    Goal=search;Tactic="Поиск";
                    var turn=Goal-transform.position;turn.y=0;
                    if(turn.sqrMagnitude>1 && turn.sqrMagnitude<42)transform.rotation=Quaternion.LookRotation(turn);
                }
            }
            if(sees!=(pick!=null))pathAt=0;
            sees=pick!=null;
        }
        void Face(Vector3 v)
        {
            v.y=0;
            if(v.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(v),Time.deltaTime*420);
        }
        void RecoverRoute()
        {
            Recoveries++;slot=-1;detourUntil=Time.time+1.1f;scanAt=0;
            agent.avoidancePriority=Random.Range(20,65);
        }
        static Vector3 Radial(int index)=>Quaternion.Euler(0,index*45,0)*Vector3.forward;
        void Claim(Vector3 away)
        {
            int occupied=0;
            foreach(var e in All)
                if(e && e!=this && e.Alive && e.target==target && e.slot>=0)occupied|=1<<e.slot;
            float best=-2;slot=-1;
            for(int i=0;i<8;i++){
                if((occupied&(1<<i))!=0)continue;
                float score=Vector3.Dot(away,Radial(i));
                if(score>best){best=score;slot=i;}
            }
        }
        Vector3 Approach(float distance)
        {
            holdingRange=false;
            Vector3 floor=Goal-Vector3.up*.92f;
            agent.stoppingDistance=.29f;
            if(distance>5 || !sees)slot=-1;
            Vector3 away=transform.position-Goal;away.y=0;away.Normalize();
            if(Time.time<detourUntil){
                Tactic="Обход";
                return transform.position-Vector3.up*Height*.5f+Vector3.Cross(away,Vector3.up)*(Recoveries%2==0?2:-2)-away;
            }
            if(!sees)return floor;
            if(Guarding.Value && (Id=="shield" || Id=="shield-heavy"))
            {
                slot=-1;Tactic="Защита • вперёд";
                // Keep advancing head-on rather than choosing an exposed flanking slot.
                return floor+away*Mathf.Clamp(Ability["meleeRange"].F(1.65f)-.6f,.48f,1.14f);
            }
            if(Id=="spitter" && distance>3 && distance<10 && Mathf.Abs(Goal.y-transform.position.y)<1.5f){
                holdingRange=true;Tactic="Дистанция";slot=-1;return floor+away*6.2f;
            }
            if(distance>5 || Boss || Id.StartsWith("healer")){
                slot=-1;Tactic="Погоня";
                if(Id=="runner" || Id=="stalker"){Tactic="Перехват";return floor+lead*.36f;}
                if(!Boss && NetworkObjectId%3==0 && distance>6 && distance<13){
                    Tactic="Фланг";return floor+Vector3.Cross(away,Vector3.up)*(NetworkObjectId%2==0?2.4f:-2.4f);
                }
                return floor;
            }
            if(slot<0)Claim(away);
            Tactic=slot<0?"Второй ряд":"Охват "+(slot+1);
            if(slot<0)return floor+away*1.72f;
            var dir=Radial(slot);
            if(away.sqrMagnitude>.01f && Vector3.Dot(dir,away)<.15f && distance>1.6f)
                return floor+Quaternion.RotateTowards(Quaternion.LookRotation(away),Quaternion.LookRotation(dir),65)*Vector3.forward*1.85f;
            return floor+dir*Mathf.Clamp(Ability["meleeRange"].F(1.65f)-.6f,.48f,1.14f);
        }
        void Route(Vector3 wanted,bool overrideGoal)
        {
            var fallback=Goal-Vector3.up*.92f;
            if(!NavMesh.SamplePosition(wanted,out var hit,1.4f,NavMesh.AllAreas) ||
                (!overrideGoal && sees && slot>=0 && NavMesh.Raycast(fallback,hit.position,out _,NavMesh.AllAreas)))
            {
                slot=-1;
                if(!NavMesh.SamplePosition(fallback,out hit,2,NavMesh.AllAreas)){
                    if(!target || !NavMesh.SamplePosition(target.transform.position-Vector3.up,out hit,2,NavMesh.AllAreas))return;
                }
            }
            agent.SetDestination(hit.position);
        }
    }
}

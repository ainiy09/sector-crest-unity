using System.Collections;
using UnityEngine;
using Unity.Netcode;

namespace SectorCrest.FullGame
{
    // Server owns acquisition, projectile contact, chain damage and release.
    // The existing owner-authoritative player controller only applies the server's pull.
    public partial class CrestEnemy
    {
        public const int HookWindupAction=45, HookReleaseAction=46, HookPullAction=47, HookRecoverAction=48;
        public const int HookIdle=0, HookWindup=1, HookFlight=2, HookLatched=3, HookLost=4;
        public NetworkVariable<int> HookPhase=new NetworkVariable<int>(HookIdle);
        public NetworkVariable<Vector3> HookPoint=new NetworkVariable<Vector3>(Vector3.zero);
        public NetworkVariable<ulong> HookVictimId=new NetworkVariable<ulong>(ulong.MaxValue);
        CrestPlayer hookVictim;
        public NetworkVariable<float> HookAttachHeight=new NetworkVariable<float>(.12f);
        public NetworkVariable<Vector3> HookLaunchOrigin=new NetworkVariable<Vector3>(Vector3.zero);
        public NetworkVariable<Vector3> HookLaunchDirection=new NetworkVariable<Vector3>(Vector3.forward);
        public NetworkVariable<double> HookLaunchTime=new NetworkVariable<double>(0);
        public bool IsHookActive=>HookPhase.Value==HookFlight || HookPhase.Value==HookLatched;
        public float HookRange=>Ability["attackRange"].F(25);
        float HookSpeed=>Mathf.Max(1,Ability["projectileSpeed"].F(42));
        Vector3 HookSocketPosition=>chain && chain.socket?chain.socket.position:
            transform.position+transform.forward*.48f+Vector3.up*Height*.15f;

        public bool CanHookPlayer(CrestPlayer victim)
        {
            if(!victim || !victim.Alive || victim.IsHookCaptured || Crawling || !Alive)return false;
            float d=Vector3.Distance(transform.position,victim.transform.position);
            return d>3 && d<=HookRange && CrestCombat.Visible(HookSocketPosition,victim.transform.position,transform);
        }
        IEnumerator Hook()
        {
            if(!CanHookPlayer(target))yield break;
            busy=true;
            var intended=target;
            HookPhase.Value=HookWindup;
            float windup=Mathf.Max(.08f,Ability["attackWindup"].F(.48f));
            SetAction(HookWindupAction,windup);
            float releaseAt=Time.time+windup;
            while(Alive && HookPhase.Value==HookWindup && intended && intended.Alive && Time.time<releaseAt)
            {
                Face(intended.transform.position-transform.position);
                yield return null;
            }
            if(Alive && HookPhase.Value==HookWindup && CanHookPlayer(intended))
            {
                Vector3 start=HookSocketPosition;
                Vector3 aim=intended.transform.position+Vector3.up*.12f;
                Vector3 direction=(aim-start).normalized;
                if(direction.sqrMagnitude>.01f)
                {
                    HookPoint.Value=start;
                    HookLaunchOrigin.Value=start;
                    HookLaunchDirection.Value=direction;
                    HookLaunchTime.Value=Unity.Netcode.NetworkManager.Singleton?Unity.Netcode.NetworkManager.Singleton.ServerTime.Time:0;
                    HookPhase.Value=HookFlight;
                    SetAction(HookReleaseAction,Mathf.Max(.08f,Vector3.Distance(start,aim)/HookSpeed));
                    float left=HookRange;
                    while(Alive && !Crawling && HookPhase.Value==HookFlight && left>.001f)
                    {
                        // Swept volume uses the current server pose of every player; a dodge
                        // after the launch can miss, and a wall wins if it is nearer.
                        float step=Mathf.Min(left,HookSpeed*Time.deltaTime);
                        if(step<=0){yield return null;continue;}
                        Vector3 from=HookPoint.Value;
                        float wall=HookSolidDistance(from,direction,step,.11f);
                        CrestPlayer caught=null;float nearest=wall;
                        foreach(var p in CrestPlayer.All)
                        {
                            if(!p || !p.Alive)continue;
                            p.HookCapsule(out var a,out var b,out var radius);
                            if(RayCapsule(from,direction,a,b,radius+.11f,step,out float contact) && contact<nearest)
                            {caught=p;nearest=contact;}
                        }
                        if(caught)
                        {
                            HookPoint.Value=from+direction*nearest;
                            if(caught.IsHookCaptured || !caught.TryHookCapture(this,Ability["pullSpeed"].F(6.65f),
                                Ability["pullStopDistance"].F(1.55f)))
                            {BreakHookAt(HookPoint.Value);break;}
                            hookVictim=caught;
                            HookVictimId.Value=caught.NetworkObjectId;
                            HookAttachHeight.Value=Mathf.Clamp(HookPoint.Value.y-caught.transform.position.y,-.35f,.48f);
                            HookPoint.Value=HookLatchPoint(caught);
                            HookPhase.Value=HookLatched;
                            SetAction(HookPullAction);
                            caught.Hurt(Ability["hookDamage"].F(5));
                            break;
                        }
                        if(wall<step+.0001f)
                        {HookPoint.Value=from+direction*wall;BreakHookAt(HookPoint.Value);break;}
                        HookPoint.Value=from+direction*step;
                        left-=step;
                        yield return null;
                    }
                    // No artificial hold timer: movement remains locked after the player reaches
                    // the Hooker, until the chain/Hooker is hit or a safety condition releases it.
                    while(Alive && !Crawling && HookPhase.Value==HookLatched && hookVictim &&
                        hookVictim.Alive && hookVictim.HookCapturerId==NetworkObjectId)
                    {
                        var victim=hookVictim;
                        Face(victim.transform.position-transform.position);
                        HookPoint.Value=HookLatchPoint(victim);
                        Vector3 delta=HookPoint.Value-HookSocketPosition;
                        if(delta.magnitude>HookRange+1.25f || !CrestCombat.Visible(HookSocketPosition,HookPoint.Value,transform) ||
                            (Vector3.ProjectOnPlane(victim.transform.position-transform.position,Vector3.up).magnitude<2 &&
                             Mathf.Abs(victim.transform.position.y-transform.position.y)>1.65f))break;
                        victim.RefreshHookAnchor(this);
                        yield return null;
                    }
                }
            }
            if(IsServer && IsSpawned)BreakHookAt(HookPoint.Value);
            if(!Alive)yield break;
            float recover=Mathf.Max(.1f,Ability["hookRecovery"].F(.32f));
            SetAction(HookRecoverAction,recover);
            yield return new WaitForSeconds(recover);
            if(Alive){busy=false;SetAction(0);}
        }
        Vector3 HookVisualPoint()
        {
            if(IsServer)return HookPoint.Value;
            if(HookPhase.Value==HookFlight && Unity.Netcode.NetworkManager.Singleton)
            {
                float age=(float)(Unity.Netcode.NetworkManager.Singleton.ServerTime.Time-HookLaunchTime.Value);
                var dir=HookLaunchDirection.Value;
                float confirmed=Mathf.Max(0,Vector3.Dot(HookPoint.Value-HookLaunchOrigin.Value,dir));
                float travelled=Mathf.Clamp(age*HookSpeed,confirmed,Mathf.Min(HookRange,confirmed+HookSpeed*.05f));
                return HookLaunchOrigin.Value+dir*travelled;
            }
            if(HookPhase.Value==HookLatched)
                foreach(var p in CrestPlayer.All)if(p && p.Alive && p.NetworkObjectId==HookVictimId.Value)return HookLatchPoint(p);
            return HookPoint.Value;
        }
        Vector3 HookLatchPoint(CrestPlayer p)
        {
            // The ring sits on the captor-facing side of the player's capsule; looking
            // around cannot rotate the latch into the muzzle or make the pull spin.
            p.HookCapsule(out _,out _,out float radius);
            Vector3 at=p.transform.position+Vector3.up*HookAttachHeight.Value;
            Vector3 toward=HookSocketPosition-at;
            return at+(toward.sqrMagnitude>.00001f?toward.normalized*radius*.82f:Vector3.zero);
        }

        // Release is idempotent and can run synchronously in Hurt before StopAllCoroutines.
        public void BreakHookAt(Vector3 cut)
        {
            if(!IsServer || !IsSpawned)return;
            int state=HookPhase.Value;
            if(state==HookIdle || state==HookLost)return;
            Vector3 socket=HookSocketPosition, end=HookPoint.Value;
            var victim=hookVictim;
            hookVictim=null;
            if(victim)victim.ReleaseHook(this);
            HookVictimId.Value=ulong.MaxValue;
            HookPhase.Value=(state==HookWindup?HookIdle:HookLost);
            abilityAt=Mathf.Max(abilityAt,Time.time+Ability["attackCooldown"].F(8.5f));
            if(state==HookFlight || state==HookLatched)HookDropRpc(socket,end,cut);
        }
        internal void ReleaseHookOnDespawn()
        {
            if(!IsServer)return;
            var victim=hookVictim;
            hookVictim=null;
            if(victim)victim.ReleaseHook(this);
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void HookDropRpc(Vector3 start,Vector3 end,Vector3 cut)
        {
            CrestSoundBank.Play("hook/ability_chain_break",end);
            if(chain)chain.DropWorld(start,end,cut);
        }
        static float HookSolidDistance(Vector3 from,Vector3 dir,float max,float radius)
        {
            // Infinity means no obstruction, not a hit coincident with the sweep end.
            float best=float.PositiveInfinity;
            foreach(var c in Physics.OverlapSphere(from,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(c && !c.GetComponentInParent<CrestPlayer>() && !c.GetComponentInParent<CrestEnemy>() &&
                    !c.GetComponentInParent<CrestCorpsePhysics>())return 0;
            foreach(var h in Physics.SphereCastAll(from,radius,dir,max,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(!h.collider || h.collider.GetComponentInParent<CrestPlayer>() ||
                    h.collider.GetComponentInParent<CrestEnemy>() ||
                    h.collider.GetComponentInParent<CrestCorpsePhysics>())continue;
                best=Mathf.Min(best,h.distance);
            }
            return best;
        }

        // Non-mutating nearest chain query. Callers arbitrate with the actual anatomical
        // and world ray hits BEFORE releasing, so walls/nearer enemies retain precedence.
        public static bool TraceHookChain(Vector3 origin,Vector3 direction,float maxDistance,
            out CrestEnemy owner,out float distance,out Vector3 point)
        {
            owner=null;distance=maxDistance;point=default;
            if(maxDistance<=0 || direction.sqrMagnitude<.000001f)return false;
            direction.Normalize();
            foreach(var e in All)
            {
                if(!e || !e.IsServer || !e.Alive || !e.IsHookActive)continue;
                Vector3 a=e.HookSocketPosition,b=e.HookPoint.Value;
                if((b-a).sqrMagnitude<.045f)continue;
                float r=Mathf.Clamp(e.Ability["chainHitRadius"].F(.085f),.03f,.14f);
                if(RayCapsule(origin,direction,a,b,r,distance,out var d) && d<distance)
                {owner=e;distance=d;point=origin+direction*d;}
            }
            return owner!=null;
        }
        // Exact intersection of a finite ray with a swept sphere/capsule. Direction unit length.
        // Handles parallel axis, origin within volume, and both endpoint spheres.
        public static bool RayCapsule(Vector3 origin,Vector3 dir,Vector3 a,Vector3 b,float radius,float max,out float distance)
        {
            Vector3 axis=b-a,oa=origin-a;
            double aa=Dot64(axis,axis),rr=(double)radius*radius;
            float t=aa>1e-10?Mathf.Clamp01((float)(Dot64(oa,axis)/aa)):0;
            if(Dot64(origin-(a+axis*t),origin-(a+axis*t))<=rr){distance=0;return true;}
            double result=double.PositiveInfinity;
            if(aa>1e-8)
            {
                double ad=Dot64(axis,dir),ao=Dot64(axis,oa),ro=Dot64(dir,oa);
                double qa=aa-ad*ad,qb=aa*ro-ao*ad,qc=aa*Dot64(oa,oa)-ao*ao-rr*aa;
                double h=qb*qb-qa*qc,eps=1e-12*System.Math.Max(1,System.Math.Abs(qb*qb)+System.Math.Abs(qa*qc));
                if(qa>1e-8 && h>=-eps)
                {
                    double d=(-qb-System.Math.Sqrt(System.Math.Max(0,h)))/qa,y=ao+d*ad;
                    if(d>=0 && y>=0 && y<=aa)result=d;
                }
            }
            result=System.Math.Min(result,RaySphere(origin,dir,a,rr));
            result=System.Math.Min(result,RaySphere(origin,dir,b,rr));
            distance=(float)result;
            return result<=max;
        }
        // Double intermediates avoid catastrophic cancellation at 25m / 8.5cm chain.
        static double Dot64(Vector3 a,Vector3 b)=>(double)a.x*b.x+(double)a.y*b.y+(double)a.z*b.z;
        static double RaySphere(Vector3 origin,Vector3 dir,Vector3 center,double rr)
        {
            Vector3 oc=origin-center;
            double b=Dot64(oc,dir),c=Dot64(oc,oc)-rr,h=b*b-c;
            if(c<=0)return 0;
            if(h<0)return double.PositiveInfinity;
            double d=-b-System.Math.Sqrt(h);
            return d>=0?d:double.PositiveInfinity;
        }
    }
}

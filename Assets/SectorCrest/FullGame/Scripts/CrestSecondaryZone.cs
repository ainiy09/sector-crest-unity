using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Server-only gameplay field, no collider and no local VFX state. Rendering is via the ordinary session RPC.
    public sealed class CrestSecondaryZone : MonoBehaviour
    {
        static readonly List<CrestSecondaryZone> active=new List<CrestSecondaryZone>();
        readonly HashSet<CrestEnemy> affected=new HashSet<CrestEnemy>();
        CrestPlayer credit;
        Vector3 center;
        bool frost;
        float radius,end,next,tick,damage,slow,bossSlow;
        public static Vector3 GroundPoint(Vector3 at)
        {
            var surfaces=Physics.RaycastAll(at+Vector3.up*.35f,Vector3.down,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            System.Array.Sort(surfaces,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var h in surfaces)if(!h.collider.GetComponentInParent<CrestPlayer>() && !h.collider.GetComponentInParent<CrestEnemy>() && h.normal.y>.35f)
                return h.point+Vector3.up*.03f;
            return at;
        }
        public static void Spawn(CrestPlayer owner,Vector3 at,bool cold,J cfg,float damage)
        {
            var session=CrestSession.Instance;if(!session || !session.IsServer || !session.IsSpawned)return;
            active.RemoveAll(x=>!x);
            // With four players and the separate cooldowns, normal play stays well under this cap.
            if(active.Count>=16)return;
            var go=new GameObject(cold?"Server frost field":"Server Granit field");go.transform.SetParent(CrestMap.Root?CrestMap.Root.transform:session.transform);go.transform.position=at;
            var zone=go.AddComponent<CrestSecondaryZone>();zone.center=at;zone.credit=owner;zone.frost=cold;
            zone.radius=Mathf.Clamp(cfg["radius"].F(cold?4.2f:3.2f),.5f,12);
            float lifetime=Mathf.Clamp(cfg["duration"].F(3),.25f,8);
            zone.end=Time.time+lifetime;zone.tick=cold?.20f:Mathf.Clamp(cfg["tickSeconds"].F(.5f),.25f,2);
            zone.next=Time.time;zone.damage=Mathf.Max(0,damage);
            zone.slow=Mathf.Clamp(cfg["slowSeconds"].F(1.6f),.05f,4);zone.bossSlow=Mathf.Clamp(cfg["bossSlowSeconds"].F(.55f),.05f,1);
            active.Add(zone);
            session.Effect(cold?192:195,at,Vector3.zero,cold?0x5be4ff:0xff7152,lifetime,zone.radius);
        }
        bool InZone(CrestEnemy enemy)
        {
            Vector3 feet=enemy.transform.position-Vector3.up*enemy.Height*.5f;
            Vector3 delta=feet-center;
            if(Mathf.Abs(delta.y)>2 || Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude>radius*radius)return false;
            return CrestCombat.Visible(center+Vector3.up*.3f,enemy.transform.position,credit?credit.transform:null);
        }
        void Update()
        {
            if(!CrestSession.Instance || !CrestSession.Instance.IsServer || !CrestSession.Instance.Ready || Time.time>=end){Destroy(gameObject);return;}
            if(Time.time<next)return;next=Time.time+tick;
            foreach(var enemy in new List<CrestEnemy>(CrestEnemy.All))
            {
                if(!enemy || !enemy.Alive || !InZone(enemy))continue;
                if(frost)
                {
                    // Each enemy receives at most one slow application per field. Bosses only briefly slowed.
                    if(affected.Add(enemy))enemy.Freeze(enemy.Boss?bossSlow:slow);
                }
                else
                {
                    Vector3 direction=enemy.transform.position-center;
                    enemy.Hurt(damage,direction.normalized,false,false,source:credit);
                }
            }
        }
        void OnDestroy(){active.Remove(this);}
    }
}

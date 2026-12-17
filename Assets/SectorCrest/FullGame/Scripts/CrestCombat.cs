using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public static class CrestCombat
    {
        public static bool Visible(Vector3 from,Vector3 to,Transform ignore=null)
        {
            Vector3 delta=to-from;var hits=Physics.RaycastAll(from,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore);
            foreach(var h in hits)
            {
                if(ignore && h.transform.IsChildOf(ignore))continue;
                if(h.collider.GetComponentInParent<CrestEnemy>() || h.collider.GetComponentInParent<CrestPlayer>())continue;
                return false;
            }return true;
        }
        public static void Fire(CrestPlayer p,Vector3 from,Vector3 direction,int charges)
        {
            var gun=p.Gun;float damage=gun["damage"].F()*(1+p.Level(5)*CrestData.Upgrade(5)["perLevel"].F());if(charges==2)damage+=CrestData.Load("config/ammo/blast.json")["extraDamage"].F(22);string type=gun["type"].S();int color=gun["color"].I(0xffcc66);
            if(type=="grenade")
            {
                CrestProjectile.Spawn(from,direction*gun["projectileSpeed"].F(23)+Vector3.up*gun["projectileLift"].F(2.1f),damage,gun["blastRadius"].F(3.65f),gun["projectileLifetime"].F(2.1f),false,p.transform,true,color);return;
            }
            if(type=="flame")
            {
                foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.Alive)
                {
                    var delta=e.transform.position-from;float dist=delta.magnitude;
                    if(dist<gun["range"].F(7.6f) && Vector3.Dot(delta.normalized,direction)>gun["coneDot"].F(0.93f) && Visible(from,e.transform.position,p.transform))
                    {e.Hurt(damage,direction,false,false);if(charges==1)e.Push(direction*8);if(charges==2)Explosion(e.transform.position,2.4f,48,false,p.transform);e.Burn(gun["burnDuration"].F(2.1f),gun["burnDamage"].F(12),gun["burnInterval"].F(0.42f));}
                }
                if(CrestData.Load("config/network.json")["friendlyFire"].B())foreach(var other in CrestPlayer.All)if(other!=p && other.Alive){var delta=other.transform.position-from;if(delta.magnitude<gun["range"].F(7.6f) && Vector3.Dot(delta.normalized,direction)>gun["coneDot"].F(0.93f) && Visible(from,other.transform.position,p.transform))other.Hurt(damage,false);}
                CrestSession.Instance.Effect(2,from+direction*2,direction,color,0.12f,1.3f);return;
            }
            int pellets=gun["pellets"].I(1);float scatter=gun["scatter"].F();bool blastDone=false;
            for(int i=0;i<pellets;i++)
            {
                Vector2 spread=Random.insideUnitCircle*scatter;var axis=Quaternion.LookRotation(direction);Vector3 ray=(direction+axis*new Vector3(spread.x,spread.y,0)).normalized;
                float range=gun["range"].F(90);var hits=Physics.RaycastAll(from,ray,range,~0,QueryTriggerInteraction.Ignore);System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));Vector3 end=from+ray*range;
                var hitEnemies=new HashSet<CrestEnemy>();int penetration=gun["penetration"].I(1);
                foreach(var hit in hits)
                {
                    if(hit.transform.IsChildOf(p.transform))continue;
                    end=hit.point;var enemy=hit.collider.GetComponentInParent<CrestEnemy>();
                    if(enemy && enemy.Alive)
                    {
                        if(!hitEnemies.Add(enemy))continue;
                        bool head=hit.point.y>enemy.transform.position.y+enemy.Height*0.25f;
                        enemy.Hurt(damage*(head?1.8f:1),ray,false,head);
                        if(charges==1)enemy.Push(ray*6*CrestData.Load("config/ammo/push.json")["force"].F(1.34f));
                        string effect=gun["effect"].S();
                        if(effect=="ice")enemy.Freeze(enemy.Boss?gun["bossFreezeDuration"].F(1.45f):gun["freezeDuration"].F(3.25f));
                        if(effect=="plasma")Explosion(hit.point,gun["splashRadius"].F(2.8f),gun["splashDamage"].F(43),false,p.transform,color);
                        if(effect=="chain")Chain(enemy,gun["chainJumps"].I(2),gun["chainRange"].F(5.5f),gun["chainDamage"].F(38),gun["chainDamageDrop"].F(10));
                        if(charges==2 && !blastDone){blastDone=true;Explosion(hit.point,2.4f,48,false,p.transform,0xff7844);}
                        if(--penetration<=0)break;
                    }
                    else {var other=hit.collider.GetComponentInParent<CrestPlayer>();if(other && other!=p && CrestData.Load("config/network.json")["friendlyFire"].B())other.Hurt(damage,false);break;}
                }
                CrestSession.Instance.Line(from,end,color);
            }
        }
        static void Chain(CrestEnemy first,int jumps,float range,float damage,float drop)
        {
            var seen=new HashSet<CrestEnemy>{first};Vector3 last=first.transform.position;
            for(int i=0;i<jumps;i++)
            {
                CrestEnemy target=null;float best=range*range;
                foreach(var e in CrestEnemy.All)if(e && e.Alive && !seen.Contains(e) && (e.transform.position-last).sqrMagnitude<best && Visible(last,e.transform.position)){target=e;best=(e.transform.position-last).sqrMagnitude;}
                if(!target)break;seen.Add(target);CrestSession.Instance.Line(last,target.transform.position,0x66ccff);target.Hurt(Mathf.Max(1,damage-i*drop),target.transform.position-last,false,false);last=target.transform.position;
            }
        }
        public static void Explosion(Vector3 at,float radius,float damage,bool hurtPlayers,Transform ignore=null,int color=0xff7944)
        {
            foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.Alive && e.transform!=ignore)
            {float dist=Vector3.Distance(at,e.transform.position);if(dist<radius && Visible(at+Vector3.up*0.15f,e.transform.position))e.Hurt(damage*(1-dist/radius*0.7f),(e.transform.position-at).normalized,true,false);}
            if(hurtPlayers)foreach(var p in CrestPlayer.All)if(p.Alive)
            {float dist=Vector3.Distance(at,p.transform.position);if(dist<radius && Visible(at+Vector3.up*0.15f,p.transform.position))p.Hurt(damage*(1-dist/radius*0.65f),!ignore || ignore.GetComponent<CrestEnemy>());}
            CrestSession.Instance.Effect(1,at,Vector3.zero,color,0.45f,radius);
        }
        public static void Wave(Vector3 at,float radius,float speed,float damage)
        {var o=new GameObject("Server seismic wave");o.transform.SetParent(CrestSession.Instance.transform);var w=o.AddComponent<CrestWave>();w.at=at;w.range=radius;w.speed=speed;w.damage=damage;CrestSession.Instance.Effect(3,at,Vector3.zero,0xffa65e,radius/speed,radius);}
        public static void Cloud(Vector3 at,float radius,float seconds,float damage,float heal=0)
        {var go=new GameObject("Server acid cloud");go.transform.SetParent(CrestSession.Instance.transform);var cloud=go.AddComponent<CrestCloud>();cloud.at=at;cloud.radius=radius;cloud.end=Time.time+seconds;cloud.damage=damage;cloud.heal=heal;CrestSession.Instance.Effect(4,at,Vector3.zero,heal>0?0x42c7b8:0x9dff21,seconds,radius);}
    }
    
    
    
}

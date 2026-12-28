using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public static class CrestCombat
    {
        public static bool Visible(Vector3 from,Vector3 to,Transform ignore=null)
        {
            Vector3 delta=to-from;var hits=Physics.RaycastAll(from,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            foreach(var h in hits)
            {
                if(ignore && h.transform.IsChildOf(ignore))continue;
                if(h.collider.GetComponentInParent<CrestEnemy>() || h.collider.GetComponentInParent<CrestPlayer>())continue;
                return false;
            }return true;
        }
        public static Vector3[] Fire(CrestPlayer p,Vector3 from,Vector3 direction,int charges)=>Fire(p,from,direction,charges,out _,out _);
        public static Vector3[] Fire(CrestPlayer p,Vector3 from,Vector3 direction,int charges,out byte surface,out Vector3 contact,float damageScale=1,bool granitZone=false)
        {
            surface=0;contact=from;
            CrestEnemy.Noise(from-Vector3.up*.65f,20);
            var gun=p.Gun;float damage=gun["damage"].F()*(1+p.Level(5)*CrestData.Upgrade(5)["perLevel"].F())*damageScale*p.TalentBoostDamage()*p.TalentContinuousFactor();if(charges==2)damage+=CrestData.Load("config/ammo/blast.json")["extraDamage"].F(22);string type=gun["type"].S();int color=gun["color"].I(0xffcc66);if(gun["effect"].S()=="chain")damage*=p.TalentElectricalFactor();
            if(type=="grenade")
            {
                CrestProjectile.Spawn(from,direction*gun["projectileSpeed"].F(23)+Vector3.up*gun["projectileLift"].F(2.1f),damage,gun["blastRadius"].F(3.65f),gun["projectileLifetime"].F(2.1f),false,p.transform,true,color,p,p.Selected.Value,granitZone);return System.Array.Empty<Vector3>();
            }
            if(type=="flame")
            {
                foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.Alive)
                {
                    if(e.Modules.Value!=0)e.BurnModules(from,direction,gun["range"].F(7.6f),p.FlameCone(gun["coneDot"].F(.93f)),damage);
                    var delta=e.transform.position-from;float dist=delta.magnitude;
                    if(dist<gun["range"].F(7.6f) && Vector3.Dot(delta.normalized,direction)>p.FlameCone(gun["coneDot"].F(0.93f)) && Visible(from,e.transform.position,p.transform))
                    {e.Hurt(damage,direction,false,false,source:p,talentDirect:true,talentBaseDamage:gun["damage"].F());if(charges==1)e.Push(direction*8*p.TalentPushFactor);if(charges==2)Explosion(e.transform.position,2.4f,48,false,p.transform,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);e.Burn(gun["burnDuration"].F(2.1f),gun["burnDamage"].F(12),gun["burnInterval"].F(0.42f),p);}
                }
                if(CrestData.Load("config/network.json")["friendlyFire"].B())foreach(var other in CrestPlayer.All)if(other!=p && other.Alive){var delta=other.transform.position-from;if(delta.magnitude<gun["range"].F(7.6f) && Vector3.Dot(delta.normalized,direction)>p.FlameCone(gun["coneDot"].F(0.93f)) && Visible(from,other.transform.position,p.transform))other.Hurt(damage,false);}
                return System.Array.Empty<Vector3>();
            }
            int pellets=gun["pellets"].I(1);float scatter=gun["scatter"].F()*p.SpreadFactor;bool blastDone=false;var endpoints=new Vector3[pellets];
            for(int i=0;i<pellets;i++)
            {
                Vector2 spread=Random.insideUnitCircle*scatter;var axis=Quaternion.LookRotation(direction);Vector3 ray=(direction+axis*new Vector3(spread.x,spread.y,0)).normalized;
                float range=gun["range"].F(90);var hits=CrestAnatomy.Cast(from,ray,range,p.transform);Vector3 end=from+ray*range;
                bool chainHit=CrestEnemy.TraceHookChain(from,ray,range,out var hooker,out var chainDistance,out var chainPoint);
                float firstHit=hits.Count>0?hits[0].distance:range;
                if(CrestEnemy.ShootModule(from,ray,chainHit?Mathf.Min(firstHit,chainDistance):firstHit,damage,out var part)){
                    endpoints[i]=part;if(surface==0){surface=2;contact=part;}
                    if(charges==2 && !blastDone){blastDone=true;Explosion(part,2.4f,48,false,p.transform,0xff7844,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);}
                    continue;
                }
                var hitEnemies=new HashSet<CrestEnemy>();int penetration=gun["penetration"].I(1);bool stopped=false;
                foreach(var hit in hits)
                {
                    
                    // A chain is just another physical obstruction: a nearer wall, body
                    // or shield receives the shot first. Piercing shots can reach it later.
                    if(chainHit && hooker && hooker.IsHookActive && chainDistance<hit.distance)
                    {
                        end=chainPoint;if(surface==0){surface=2;contact=end;}hooker.BreakHookAt(end);stopped=true;
                        if(charges==2 && !blastDone){blastDone=true;Explosion(end,2.4f,48,false,p.transform,0xff7844,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);}
                        break;
                    }
                    end=hit.point;var enemy=hit.enemy;
                    if(enemy && enemy.Alive)
                    {
                        if(!hitEnemies.Add(enemy))continue;
                        
                        if(surface!=1){surface=(byte)(hit.zone==8?2:enemy.Id=="shield-heavy" && hit.zone==1?4:enemy.Id=="biohead" && (hit.zone==6 || hit.zone==7)?5:1);contact=hit.point;}
                        enemy.Strike(hit.zone,damage,ray,hit.point,p,pellets,Vector3.Distance(from,hit.point),charges==1,hit.reservoir);
                        if(hit.zone==8)
                        {
                            // A solid shield consumes the pellet (even on the hit that breaks it).
                            // Explicit explosive payloads detonate on the plate, not on the body.
                            if(gun["effect"].S()=="plasma")Explosion(hit.point,gun["splashRadius"].F(2.8f),gun["splashDamage"].F(43),false,p.transform,color,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);
                            if(charges==2 && !blastDone){blastDone=true;Explosion(hit.point,2.4f,48,false,p.transform,0xff7844,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);}
                            stopped=true;break;
                        }
                        if(charges==1)enemy.Push(ray*6*CrestData.Load("config/ammo/push.json")["force"].F(1.34f)*p.TalentPushFactor);
                        string effect=gun["effect"].S();
                        if(effect=="ice")enemy.Freeze(enemy.Boss?gun["bossFreezeDuration"].F(1.45f):gun["freezeDuration"].F(3.25f));
                        if(effect=="plasma")Explosion(hit.point,gun["splashRadius"].F(2.8f),gun["splashDamage"].F(43),false,p.transform,color,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);
                        if(effect=="chain"){p.TalentElectricStun(enemy);Chain(p,enemy,gun["chainJumps"].I(2),gun["chainRange"].F(5.5f),gun["chainDamage"].F(38),gun["chainDamageDrop"].F(10));}
                        if(charges==2 && !blastDone){blastDone=true;Explosion(hit.point,2.4f,48,false,p.transform,0xff7844,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);}
                        if(--penetration<=0){stopped=true;break;}
                    }
                    else {if(surface==0){surface=3;contact=hit.point;}var other=hit.other?hit.other.GetComponentInParent<CrestPlayer>():null;if(other && other!=p && CrestData.Load("config/network.json")["friendlyFire"].B())other.Hurt(damage,false);stopped=true;break;}
                }
                if(!stopped && chainHit && hooker && hooker.IsHookActive)
                {
                    end=chainPoint;if(surface==0){surface=2;contact=end;}hooker.BreakHookAt(end);
                    if(charges==2 && !blastDone){blastDone=true;Explosion(end,2.4f,48,false,p.transform,0xff7844,talentPrimary:p.TalentMainAttack,talentSecondary:!p.TalentMainAttack);}
                }
                endpoints[i]=end;
            }
            return endpoints;
        }
        // A held game ray uses the same server pose and first obstruction as ordinary fire;
        // never applies the primary plasma explosion or stacks splash damage each tick.
        public static Vector3 SecondaryBeam(CrestPlayer p,Vector3 from,Vector3 ray,J cfg,out byte surface,out Vector3 contact)
        {
            surface=0;contact=from;var gun=p.Gun;
            float range=Mathf.Clamp(gun["range"].F(94)*cfg["rangeScale"].F(.62f),2,gun["range"].F(94));
            float damage=gun["damage"].F()*(1+p.Level(5)*CrestData.Upgrade(5)["perLevel"].F())*cfg["damageScale"].F(.47f)*p.TalentBoostDamage();
            CrestEnemy.Noise(from-Vector3.up*.65f,20);
            var hits=CrestAnatomy.Cast(from,ray,range,p.transform);float first=hits.Count>0?hits[0].distance:range;
            bool chainHit=CrestEnemy.TraceHookChain(from,ray,range,out var hooker,out var chainDistance,out var chainPoint);
            if(CrestEnemy.ShootModule(from,ray,chainHit?Mathf.Min(first,chainDistance):first,damage,out var part))
            {surface=2;contact=part;return part;}
            if(chainHit && chainDistance<first && hooker && hooker.IsHookActive)
            {hooker.BreakHookAt(chainPoint);surface=2;contact=chainPoint;return chainPoint;}
            if(hits.Count==0)return from+ray*range;
            var hit=hits[0];contact=hit.point;var enemy=hit.enemy;
            if(enemy && enemy.Alive)
            {
                surface=(byte)(hit.zone==8?2:enemy.Id=="shield-heavy" && hit.zone==1?4:enemy.Id=="biohead" && (hit.zone==6 || hit.zone==7)?5:1);
                enemy.Strike(hit.zone,damage,ray,hit.point,p,1,hit.distance,false,hit.reservoir);
            }
            else {surface=3;var other=hit.other?hit.other.GetComponentInParent<CrestPlayer>():null;if(other && other!=p && CrestData.Load("config/network.json")["friendlyFire"].B())other.Hurt(damage,false);}
            return hit.point;
        }
        public static void SecondaryStorm(CrestPlayer p,Vector3 from,J cfg)
        {
            float radius=Mathf.Clamp(cfg["radius"].F(5.2f),1,12);int cap=Mathf.Clamp(cfg["maxTargets"].I(5),1,12);
            float damage=p.Gun["damage"].F()*(1+p.Level(5)*CrestData.Upgrade(5)["perLevel"].F())*cfg["damageScale"].F(.85f)*p.TalentBoostDamage()*p.TalentElectricalFactor();cap=Mathf.Clamp(cap+p.TalentElectricalJumps(),1,12);
            var candidates=new List<CrestEnemy>();
            foreach(var e in CrestEnemy.All)if(e && e.Alive && (e.transform.position-from).sqrMagnitude<radius*radius && Visible(from,e.transform.position,p.transform))candidates.Add(e);
            candidates.Sort((a,b)=>(a.transform.position-from).sqrMagnitude.CompareTo((b.transform.position-from).sqrMagnitude));
            CrestEnemy.Noise(from-Vector3.up*.65f,20);
            for(int i=0;i<Mathf.Min(cap,candidates.Count);i++)
            {
                var e=candidates[i];if(!e || !e.Alive)continue;Vector3 at=e.transform.position;
                // The radial ability is an area effect, not a fictional front-facing shot or extra pellet.
                CrestSession.Instance.Effect(193,from,at,0x7cffac,.24f,.025f);
                CrestTalentCombat.Proc(()=>e.Hurt(damage,(at-from).normalized,false,false,source:p));p.TalentElectricStun(e);if(e && e.Alive)e.Push((at-from).normalized*cfg["push"].F(3.2f)*p.TalentPushFactor);
            }
        }
        static void Chain(CrestPlayer shooter,CrestEnemy first,int jumps,float range,float damage,float drop)
        {
            var seen=new HashSet<CrestEnemy>{first};Vector3 last=first.transform.position;
            for(int i=0;i<Mathf.Clamp(jumps+shooter.TalentElectricalJumps(),1,12);i++)
            {
                CrestEnemy target=null;float best=range*range;
                foreach(var e in CrestEnemy.All)if(e && e.Alive && !seen.Contains(e) && (e.transform.position-last).sqrMagnitude<best && Visible(last,e.transform.position)){target=e;best=(e.transform.position-last).sqrMagnitude;}
                if(!target)break;seen.Add(target);CrestSession.Instance.Effect(193,last,target.transform.position,0x7cffac,.18f,.025f);CrestTalentCombat.Proc(()=>target.Hurt(Mathf.Max(1,damage-i*drop)*shooter.TalentElectricalFactor(),target.transform.position-last,false,false,source:shooter));shooter.TalentElectricStun(target);last=target.transform.position;
            }
        }
        public static void Explosion(Vector3 at,float radius,float damage,bool hurtPlayers,Transform ignore=null,int color=0xff7944,CrestPlayer credit=null,bool bomberFx=false,bool grenadeSound=false,bool talentPrimary=false,bool talentSecondary=false,int classFx=0)
        {
            if(!credit && ignore)credit=ignore.GetComponentInParent<CrestPlayer>();
            CrestEnemy.Noise(at,30);
            bool acid=color==0x9cff22;
            bool talented=!acid&&(talentPrimary||talentSecondary)&&CrestTalentCombat.Role(credit,5)&&!CrestTalentCombat.ProcActive;
            if(talented){damage*=1.20f*(1+.06f*credit.Talent(0,0));radius*=1.15f*(1+.04f*credit.Talent(0,1));}
            float playerRange=radius;
            if(!acid)radius*=1.33f;
            foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.Alive && e.transform!=ignore){
                if(!acid && e.Modules.Value!=0)e.SplashModules(at,radius,damage);
                Vector3 v=e.transform.position-at;
                float dist=v.magnitude;
                if(dist>=radius || !Visible(at+Vector3.up*.09f,e.transform.position,ignore))continue;
                float force=1-dist/radius;
                if(!acid)e.BlastPush(v,force*(credit?credit.TalentPushFactor:1),dist<=Mathf.Min(2.15f,radius*.37f));
                float amount=e.ruptured?e.HP.Value+1:damage*(.3f+.7f*force);
                if(talentPrimary&&!CrestTalentCombat.ProcActive)e.Hurt(amount,v.normalized,true,false,source:credit);
                else CrestTalentCombat.Proc(()=>e.Hurt(amount,v.normalized,true,false,source:credit));
                if(talented&&talentPrimary&&e.Alive&&credit.Talent(1,2)>0&&Random.value<.15f*credit.Talent(1,2))e.Burn(4,6,.5f,credit);
                
            }
            if(hurtPlayers)foreach(var p in CrestPlayer.All)if(p.Alive)
            {float dist=Vector3.Distance(at,p.transform.position);if(dist<playerRange && Visible(at+Vector3.up*0.15f,p.transform.position))p.Hurt(damage*(1-dist/playerRange*0.65f)*(p.Survival&&p.Role.Value==2&&acid?.60f:p.Survival&&p.Role.Value==5&&!acid&&ignore&&ignore.GetComponent<CrestEnemy>()?.35f:1),!ignore || ignore.GetComponent<CrestEnemy>(),ignore?ignore.GetComponent<CrestEnemy>():null);}
            // Dedicated bomber presentation uses the existing player hazard radius; all damage and impulse above remain unchanged.
            if(bomberFx)CrestSession.Instance.Effect(174,at,Vector3.zero,color,0.45f,playerRange);
            else if(classFx!=0)CrestSession.Instance.Effect(classFx,classFx==CrestClassVfx.DeviceBreak?at:CrestSecondaryZone.GroundPoint(at),Vector3.zero,color,1.2f,radius);
            else CrestSession.Instance.Effect(grenadeSound?181:1,at,Vector3.zero,color,0.45f,radius);
            if(talented&&talentPrimary)credit.TalentExplosionTriggered(at,radius,damage,color);
        }
        public static void Wave(Vector3 at,float radius,float speed,float damage,CrestEnemy attacker=null)
        {var o=new GameObject("Server seismic wave");o.transform.SetParent(CrestSession.Instance.transform);var w=o.AddComponent<CrestWave>();w.at=at;w.range=radius;w.speed=speed;w.damage=damage;w.attacker=attacker;CrestSession.Instance.Effect(170,at,Vector3.zero,0xffa65e,radius/speed,radius);}
        public static void Cloud(Vector3 at,float radius,float seconds,float damage,float heal=0,CrestEnemy attacker=null)
        {var go=new GameObject("Server acid cloud");go.transform.SetParent(CrestSession.Instance.transform);var cloud=go.AddComponent<CrestCloud>();cloud.at=at;cloud.radius=radius;cloud.end=Time.time+seconds;cloud.damage=damage;cloud.heal=heal;cloud.attacker=attacker;CrestSession.Instance.Effect(4,at,Vector3.zero,heal>0?0x42c7b8:0x9dff21,seconds,radius);}
    }
    
    
    
}

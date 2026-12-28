using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
public class CrestProjectile:MonoBehaviour
    {
        static int serial;int streamId;Vector3 velocity;float damage,radius,end;bool acid,gravity,granitZone,tracked,talentPrimary;Transform owner;CrestPlayer credit;CrestTalentEventLedger.Token eventToken;
        public static void Spawn(Vector3 from,Vector3 velocity,float damage,float radius,float lifetime,bool acid,Transform owner,bool gravity=false,int color=0x9eff23,CrestPlayer shooter=null,int weaponIndex=-1,bool granitZone=false)
        {
            var go=new GameObject("Server projectile");go.transform.SetParent(CrestSession.Instance.transform);go.transform.position=from;var p=go.AddComponent<CrestProjectile>();p.velocity=velocity;p.damage=damage;p.radius=radius;p.end=Time.time+lifetime;p.acid=acid;p.owner=owner;p.gravity=gravity;p.granitZone=granitZone;p.credit=shooter;p.talentPrimary=shooter&&shooter.TalentMainAttack;p.eventToken=CrestTalentEventLedger.Capture(CrestTalentEventLedger.Kind.Projectile,shooter&&shooter.IsSpawned?shooter.NetworkObjectId:ulong.MaxValue);p.streamId=++serial;p.tracked=!acid && shooter;
            if(acid){
                CrestSession.Instance.Effect(65,from,velocity,p.streamId,lifetime,radius);
            }else if(shooter)shooter.LaunchShotVisualRpc(weaponIndex,from,velocity,color,lifetime,gravity,p.streamId);
            else CrestSession.Instance.Projectile(from,velocity,color,lifetime,gravity);
        }
        void Update()
        {
            if(!CrestEnemyHazard.Active){Destroy(gameObject);return;}
            Vector3 step=velocity*Time.deltaTime;if(gravity){var dv=Vector3.down*9.81f*Time.deltaTime;step+=dv*(.5f*Time.deltaTime);velocity+=dv;}
            if(!acid && step.sqrMagnitude>0){
                var contacts=CrestAnatomy.Cast(transform.position,step.normalized,step.magnitude,owner);
                float firstHit=contacts.Count==0?step.magnitude:contacts[0].distance;
                bool chainHit=CrestEnemy.TraceHookChain(transform.position,step.normalized,firstHit,out var hooker,out _,out var chainPoint);
                if(CrestEnemy.ShootModule(transform.position,step.normalized,chainHit?Vector3.Distance(transform.position,chainPoint):firstHit,0,out var part)){
                    Impact(part);return;
                }
                if(chainHit && hooker && hooker.IsHookActive){hooker.BreakHookAt(chainPoint);Impact(chainPoint);return;}
                if(contacts.Count>0){Impact(contacts[0].point);return;}
                transform.position+=step;if(Time.time>=end)Impact(transform.position);return;
            }
            var hits=Physics.RaycastAll(transform.position,step.normalized,step.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits)
            {
                if(owner && hit.transform.IsChildOf(owner))continue;
                if(acid && hit.collider.GetComponentInParent<CrestEnemy>())continue;
                Impact(hit.point);return;
            }
            transform.position+=step;if(Time.time>=end)Impact(transform.position);
        }
        void Impact(Vector3 at){using(var scope=CrestTalentEventLedger.Enter(eventToken)){ImpactCore(at);}}
        void ImpactCore(Vector3 at)
        {if(acid){CrestSession.Instance.Effect(66,at,velocity,streamId,.34f,radius);foreach(var p in CrestPlayer.All)if(p.Alive && !CrestPlayer.TalentNeutralizesAcid(p.transform.position) && Vector3.Distance(at,p.transform.position)<Mathf.Max(radius,1.2f) && CrestCombat.Visible(at-velocity.normalized*.04f,p.transform.position))p.Hurt(damage*(p.Survival&&p.Role.Value==2?.60f:1),attacker:owner?owner.GetComponent<CrestEnemy>():null);Vector3 ground=new Vector3(at.x,at.y-0.8f,at.z);var surfaces=Physics.RaycastAll(at+Vector3.up*0.2f,Vector3.down,20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);System.Array.Sort(surfaces,(a,b)=>a.distance.CompareTo(b.distance));foreach(var surface in surfaces)if(!surface.collider.GetComponentInParent<CrestEnemy>() && !surface.collider.GetComponentInParent<CrestPlayer>()){ground=surface.point+Vector3.up*0.03f;break;}CrestCombat.Cloud(ground,Mathf.Max(radius,1.3f),3,damage*0.25f,attacker:owner?owner.GetComponent<CrestEnemy>():null);}else
            {
                if(tracked)CrestSession.Instance.Effect(197,at,velocity,streamId,.15f,radius);
                if(granitZone)
                {
                    var cfg=CrestData.Weapon(System.Array.IndexOf(CrestData.WeaponIds,"granit"))["secondary"];
                    CrestSecondaryZone.Spawn(credit,CrestSecondaryZone.GroundPoint(at),false,cfg,damage*cfg["damageScale"].F(.22f));
                }
                else CrestCombat.Explosion(at,radius,damage,CrestData.Load("config/network.json")["friendlyFire"].B(),owner,grenadeSound:true,talentPrimary:talentPrimary,talentSecondary:!talentPrimary);
            }
            Destroy(gameObject);
        }
    }
}

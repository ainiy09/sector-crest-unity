using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public sealed class CrestTalentField:MonoBehaviour
    {
        static readonly List<CrestTalentField> fields=new List<CrestTalentField>();
        CrestPlayer owner;Vector3 at;float radius,end,next,damage;bool fire;CrestTalentEventLedger.Token token;
        internal static void Spawn(CrestPlayer p,Vector3 at,float radius,float duration,float damage,bool fire,int max)
        {
            if(!CrestTalentCombat.Playing||!p||!p.IsSpawned||!p.Alive)return;fields.RemoveAll(f=>!f);
            int count=fields.FindAll(f=>f.owner==p&&f.fire==fire).Count;if(count>=max)return;
            var go=new GameObject(fire?"Talent fire field":"Talent epidemic field");go.transform.SetParent(CrestSession.Instance.transform);var f=go.AddComponent<CrestTalentField>();f.owner=p;f.at=at;f.radius=radius;f.end=Time.time+duration;f.next=Time.time+.5f;f.damage=damage;f.fire=fire;f.token=CrestTalentEventLedger.Capture(CrestTalentEventLedger.Kind.Field,p.NetworkObjectId);fields.Add(f);
            CrestSession.Instance.Effect(fire?CrestClassVfx.FireField:CrestClassVfx.ToxicField,CrestSecondaryZone.GroundPoint(at),Vector3.zero,unchecked((int)p.NetworkObjectId),duration,radius);
        }
        void Update()
        {
            if(!CrestTalentCombat.Playing||!owner||!owner.IsSpawned||!owner.Alive||Time.time>=end){Destroy(gameObject);return;}if(Time.time<next)return;next=Time.time+.5f;
            foreach(var e in CrestTalentCombat.Near(at,radius,owner.transform)){
                if(!e||!e.Alive)continue;bool strongest=true;foreach(var f in fields){if(f==this||!f||!f.owner||!f.owner.IsSpawned||!f.owner.Alive||f.fire!=fire||Time.time>=f.end)continue;if((f.damage>damage||Mathf.Approximately(f.damage,damage)&&f.GetInstanceID()<GetInstanceID())&&CrestTalentCombat.Reach(f.at,e.transform.position,f.radius)){strongest=false;break;}}
                if(strongest)using(var scope=CrestTalentEventLedger.Enter(token)){CrestTalentCombat.Proc(()=>e.Hurt(damage*.5f,Vector3.zero,false,false,source:owner),true);}
            }
        }
        void OnDestroy(){fields.Remove(this);}
    }
}

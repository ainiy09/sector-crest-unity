using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public sealed class CrestTalentDelayed:MonoBehaviour
    {
        CrestPlayer owner;Vector3 at;float radius,damage,due;int color;CrestTalentEventLedger.Token token;
        internal static void Spawn(CrestPlayer p,Vector3 at,float radius,float damage,int color){if(!CrestTalentCombat.Playing||!p||!p.IsSpawned||!p.Alive)return;var go=new GameObject("Talent delayed pulse");go.transform.SetParent(CrestSession.Instance.transform);var d=go.AddComponent<CrestTalentDelayed>();d.owner=p;d.at=at;d.radius=radius;d.damage=damage;d.color=color;d.token=CrestTalentEventLedger.Capture(CrestTalentEventLedger.Kind.Secondary,p.NetworkObjectId);d.due=Time.time+.5f;}
        void Update(){if(!CrestTalentCombat.Playing||!owner||!owner.IsSpawned||!owner.Alive){Destroy(gameObject);return;}if(Time.time<due)return;using(var scope=CrestTalentEventLedger.Enter(token)){CrestTalentCombat.Splash(owner,at,radius,damage,color);}Destroy(gameObject);}
    }

}

using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public sealed class CrestTalentDelayed:MonoBehaviour
    {
        CrestPlayer owner;Vector3 at;float radius,damage,due;int color;
        internal static void Spawn(CrestPlayer p,Vector3 at,float radius,float damage,int color){var go=new GameObject("Talent delayed pulse");go.transform.SetParent(CrestSession.Instance.transform);var d=go.AddComponent<CrestTalentDelayed>();d.owner=p;d.at=at;d.radius=radius;d.damage=damage;d.color=color;d.due=Time.time+.5f;}
        void Update(){if(!CrestTalentCombat.Playing||!owner||!owner.IsSpawned||!owner.Alive){Destroy(gameObject);return;}if(Time.time<due)return;CrestTalentCombat.Splash(owner,at,radius,damage,color);Destroy(gameObject);}
    }

}

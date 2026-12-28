using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
public class CrestCloud:MonoBehaviour
    {
        public Vector3 at;public CrestEnemy attacker;public float radius,end,damage,heal;float next;
        void Update()
        {
            if(!CrestEnemyHazard.Active || Time.time>end){Destroy(gameObject);return;}if(Time.time<next)return;next=Time.time+0.5f;
            foreach(var p in CrestPlayer.All)if(p.Alive && (heal>0 || !CrestPlayer.TalentNeutralizesAcid(p.transform.position)) && Mathf.Abs((p.transform.position.y-1)-at.y)<1.9f && Vector3.Distance(p.transform.position,at)<radius && CrestCombat.Visible(at+Vector3.up*0.25f,p.transform.position))p.Hurt(damage*(p.Survival&&p.Role.Value==2?.60f:1),attacker:attacker);
            if(heal>0)foreach(var e in CrestEnemy.All)if(e.Alive && Vector3.Distance(e.transform.position,at)<radius && CrestCombat.Visible(at+Vector3.up*0.25f,e.transform.position))e.Heal(heal*0.5f);
        }
    }
}

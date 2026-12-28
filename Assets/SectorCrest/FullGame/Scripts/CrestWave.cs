using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
public class CrestWave:MonoBehaviour
    {
        public Vector3 at;public CrestEnemy attacker;public float range,speed,damage;float age;readonly HashSet<CrestPlayer> hit=new HashSet<CrestPlayer>();
        void Update(){if(!CrestEnemyHazard.Active){Destroy(gameObject);return;}float old=age*speed;age+=Time.deltaTime;float r=age*speed;foreach(var p in CrestPlayer.All)if(p.Alive && !hit.Contains(p) && Mathf.Abs(p.transform.position.y-at.y)<1.9f){float dist=Vector2.Distance(new Vector2(at.x,at.z),new Vector2(p.transform.position.x,p.transform.position.z));if(dist>=old-1 && dist<=r+0.6f && CrestCombat.Visible(at+Vector3.up*.2f,p.transform.position)){hit.Add(p);p.Hurt(damage,attacker:attacker);p.ImpulseRpc(Vector3.zero,0.48f);}}if(r>range)Destroy(gameObject);}
    }
}

using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.AI;
namespace SectorCrest
{
    public class ZombieActor : NetworkBehaviour
    {
        public static readonly HashSet<ZombieActor> Alive=new HashSet<ZombieActor>();
        public NetworkVariable<int> Health=new NetworkVariable<int>(100);
        NavMeshAgent agent;
        float nextAttack, nextPath;
        bool dying;
        public override void OnNetworkSpawn()
        {
            agent=GetComponent<NavMeshAgent>(); agent.enabled=IsServer;
            Alive.Add(this);
            if (IsServer)
            {
                Health.Value=Settings.Grunt.hp; agent.speed=Settings.Grunt.speed;
                agent.stoppingDistance=Settings.Grunt.attackRange*0.75f;
            }
        }
        public override void OnNetworkDespawn() { Alive.Remove(this); }
        void Update()
        {
            if (!IsSpawned || !IsServer || dying || !agent.isOnNavMesh) return;
            PlayerActor target=null; float nearest=float.MaxValue;
            foreach(var client in NetworkManager.ConnectedClientsList)
            {
                if (!client.PlayerObject) continue;
                var player=client.PlayerObject.GetComponent<PlayerActor>();
                if (!player || player.Health.Value<=0) continue;
                float d=(player.transform.position-transform.position).sqrMagnitude;
                if (d<nearest) { nearest=d; target=player; }
            }
            if (!target) { agent.ResetPath(); return; }
            if (Time.time>=nextPath) { nextPath=Time.time+0.2f; agent.SetDestination(target.transform.position); }
            Vector3 offset=target.transform.position-transform.position;
            if (nearest<=Settings.Grunt.attackRange*Settings.Grunt.attackRange && Time.time>=nextAttack)
            {
                Vector3 from=transform.position+Vector3.up*0.5f;
                if (Physics.Raycast(from,offset.normalized,out var hit,Settings.Grunt.attackRange+0.3f) && hit.collider.GetComponentInParent<PlayerActor>()==target)
                { nextAttack=Time.time+Settings.Grunt.attackInterval; target.Hurt(Settings.Grunt.damage); }
            }
        }
        public void Hurt(int damage)
        {
            if (!IsServer || dying) return;
            Health.Value=Mathf.Max(0,Health.Value-damage);
            if (Health.Value==0) { dying=true; agent.enabled=false; NetworkObject.Despawn(true); }
        }
    }
}

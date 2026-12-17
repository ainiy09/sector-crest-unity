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
        public NetworkVariable<byte> Motion=new NetworkVariable<byte>(0);
        public NetworkVariable<int> ActionSequence=new NetworkVariable<int>(0);
        NavMeshAgent agent;
        Collider hitbox;
        float actionUntil, corpseUntil;
        Vector3 deathVelocity;
        PlayerActor attackTarget;
        float impactAt;
        float nextAttack, nextPath;
        bool dying;
        public override void OnNetworkSpawn()
        {
            agent=GetComponent<NavMeshAgent>(); agent.enabled=IsServer;
            hitbox=GetComponent<Collider>();
            if(Health.Value>0)Alive.Add(this);else if(hitbox)hitbox.enabled=false;
            if (IsServer)
            {
                Health.Value=Settings.Grunt.hp; agent.speed=Settings.Grunt.speed;
                agent.stoppingDistance=Settings.Grunt.attackRange*0.75f;
            }
        }
        public override void OnNetworkDespawn() { Alive.Remove(this); }
        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            if(dying)
            {
                Vector3 delta=deathVelocity*Time.deltaTime;
                if(delta.sqrMagnitude>0.000001f && !Physics.CapsuleCast(transform.position+Vector3.up*0.5f,transform.position-Vector3.up*0.5f,0.35f,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))transform.position+=delta;
                deathVelocity=Vector3.MoveTowards(deathVelocity,Vector3.zero,Time.deltaTime*6);
                if(Time.time>=corpseUntil)NetworkObject.Despawn(true);
                return;
            }
            if(!agent.isOnNavMesh)return;
            if(attackTarget && Time.time>=impactAt)
            {
                var victim=attackTarget;attackTarget=null;
                Vector3 aim=victim.transform.position+Vector3.up*0.4f-(transform.position+Vector3.up*0.5f);
                if(victim.Health.Value>0 && aim.magnitude<=Settings.Grunt.attackRange+0.25f && Physics.Raycast(transform.position+Vector3.up*0.5f,aim.normalized,out var impact,aim.magnitude+0.1f) && impact.collider.GetComponentInParent<PlayerActor>()==victim)victim.Hurt(Settings.Grunt.damage);
            }
            if(Time.time<actionUntil){agent.isStopped=true;return;}
            agent.isStopped=false;
            PlayerActor target=null; float nearest=float.MaxValue;
            foreach(var client in NetworkManager.ConnectedClientsList)
            {
                if (!client.PlayerObject) continue;
                var player=client.PlayerObject.GetComponent<PlayerActor>();
                if (!player || player.Health.Value<=0) continue;
                float d=(player.transform.position-transform.position).sqrMagnitude;
                if (d<nearest) { nearest=d; target=player; }
            }
            if (!target) { agent.ResetPath(); Motion.Value=0; return; }
            Motion.Value=nearest>Settings.Grunt.attackRange*Settings.Grunt.attackRange?(byte)1:(byte)0;
            if (Time.time>=nextPath) { nextPath=Time.time+0.2f; agent.SetDestination(target.transform.position); }
            Vector3 offset=target.transform.position-transform.position;
            if (nearest<=Settings.Grunt.attackRange*Settings.Grunt.attackRange && Time.time>=nextAttack)
            {
                Vector3 from=transform.position+Vector3.up*0.5f;
                if (Physics.Raycast(from,offset.normalized,out var hit,Settings.Grunt.attackRange+0.3f) && hit.collider.GetComponentInParent<PlayerActor>()==target)
                { nextAttack=Time.time+Settings.Grunt.attackInterval; attackTarget=target;impactAt=Time.time+0.35f; Motion.Value=2;ActionSequence.Value++;actionUntil=Time.time+0.8f;agent.isStopped=true; }
            }
        }
        [Rpc(SendTo.ClientsAndHost, InvokePermission=RpcInvokePermission.Server)]
        void DeathHitboxRpc() { if(hitbox)hitbox.enabled=false; }
        public void Hurt(int damage,Vector3 direction)
        {
            if (!IsServer || dying) return;
            Health.Value=Mathf.Max(0,Health.Value-damage);
            if (Health.Value==0)
            {
                dying=true;attackTarget=null;agent.enabled=false;if(hitbox)hitbox.enabled=false;
                Alive.Remove(this);corpseUntil=Time.time+8;
                Motion.Value=ActionSequence.Value%2==0?(byte)5:(byte)4;ActionSequence.Value++;
                direction.y=0;deathVelocity=direction.normalized*2.0f;
                DeathHitboxRpc();
            }
            else if(Time.time>=actionUntil && Time.time>=nextAttack-0.8f)
            { Motion.Value=3;ActionSequence.Value++;actionUntil=Time.time+0.35f; }
        }
    }
}

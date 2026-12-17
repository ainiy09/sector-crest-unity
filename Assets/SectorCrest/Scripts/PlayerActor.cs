using System.Collections;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
namespace SectorCrest
{
    public class PlayerActor : NetworkBehaviour
    {
        public static PlayerActor Local { get; private set; }
        public Camera view;
        public AudioListener listener;
        public Renderer body;
        public Transform weapon;
        public NetworkVariable<int> Health=new NetworkVariable<int>(100);
        public NetworkVariable<int> Ammo=new NetworkVariable<int>(12);
        public NetworkVariable<int> Reserve=new NetworkVariable<int>(60);
        public NetworkVariable<bool> Reloading=new NetworkVariable<bool>(false);
        CharacterController controller;
        IskraView iskraView;
        float pitch, vertical, nextLocalShot, nextServerShot, kick;
        double respawnAt;
        bool dead;
        Vector3 weaponRest;
        public override void OnNetworkSpawn()
        {
            controller=GetComponent<CharacterController>();
            iskraView=GetComponentInChildren<IskraView>(true);
            controller.enabled=IsOwner;
            view.gameObject.SetActive(IsOwner); listener.enabled=IsOwner;
            if (body) { body.enabled=!IsOwner; body.GetComponent<Collider>().enabled=!IsOwner; }
            if (IsServer) ResetStats();
            if (IsOwner)
            {
                Local=this; transform.position=ArenaSession.SpawnPoint(OwnerClientId);
                weaponRest=weapon.localPosition;
                Cursor.lockState=CursorLockMode.Locked; Cursor.visible=false;
            }
        }
        public override void OnNetworkDespawn()
        {
            if (Local==this) { Local=null; Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
        }
        void ResetStats()
        { Health.Value=Settings.Player.hp; Ammo.Value=Settings.Iskra.magazine; Reserve.Value=Settings.Iskra.reserve; Reloading.Value=false; }
        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && dead && NetworkManager.ServerTime.Time>=respawnAt)
            {
                dead=false; ResetStats(); RespawnRpc(ArenaSession.SpawnPoint(OwnerClientId));
            }
            if (!IsOwner) return;
            var keys=Keyboard.current; var mouse=Mouse.current;
            if (keys==null || mouse==null) return;
            if (keys.escapeKey.wasPressedThisFrame)
            { bool locked=Cursor.lockState==CursorLockMode.Locked; Cursor.lockState=locked?CursorLockMode.None:CursorLockMode.Locked; Cursor.visible=locked; }
            if (Cursor.lockState!=CursorLockMode.Locked)
            { if (mouse.leftButton.wasPressedThisFrame && mouse.position.ReadValue().y<Screen.height-140) { Cursor.lockState=CursorLockMode.Locked; Cursor.visible=false; } return; }
            if (Health.Value<=0) return;
            Vector2 look=mouse.delta.ReadValue()*Settings.Player.sensitivity;
            transform.Rotate(0,look.x,0);
            pitch=Mathf.Clamp(pitch-look.y,-85,85); view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Vector2 input=new Vector2((keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0),(keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0));
            input=Vector2.ClampMagnitude(input,1);
            float speed=keys.leftShiftKey.isPressed?Settings.Player.sprint:Settings.Player.speed;
            if (controller.isGrounded && vertical<0) vertical=-2;
            if (controller.isGrounded && keys.spaceKey.wasPressedThisFrame) vertical=Mathf.Sqrt(2*Settings.Player.gravity*Settings.Player.jumpHeight);
            vertical-=Settings.Player.gravity*Time.deltaTime;
            controller.Move((transform.right*input.x*speed+transform.forward*input.y*speed+Vector3.up*vertical)*Time.deltaTime);
            if (transform.position.y<-10) FallRpc();
            if (keys.rKey.wasPressedThisFrame) ReloadRpc();
            if (mouse.leftButton.isPressed && Time.time>=nextLocalShot && Ammo.Value>0 && !Reloading.Value)
            { nextLocalShot=Time.time+Settings.Iskra.interval; FireRpc(view.transform.forward); }
            kick=Mathf.MoveTowards(kick,0,Time.deltaTime*6);
            if (!iskraView)
            { weapon.localPosition=weaponRest+Vector3.back*kick; weapon.localRotation=Quaternion.Euler(Reloading.Value?30:0,0,0); }
        }
        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Owner)]
        void FireRpc(Vector3 direction)
        {
            if (dead || Health.Value<=0 || Reloading.Value || Ammo.Value<=0 || Time.time<nextServerShot) return;
            if (!float.IsFinite(direction.x)||!float.IsFinite(direction.y)||!float.IsFinite(direction.z)||direction.sqrMagnitude<0.5f) return;
            nextServerShot=Time.time+Settings.Iskra.interval; Ammo.Value--;
            // Origin belongs to the server's replicated player, not arbitrary client coordinates.
            Vector3 start=transform.position+Vector3.up*0.65f;
            direction.Normalize(); Vector3 end=start+direction*Settings.Iskra.range;
            RaycastHit[] hits=Physics.RaycastAll(start,direction,Settings.Iskra.range,~0,QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                end=hit.point;
                var zombie=hit.collider.GetComponentInParent<ZombieActor>();
                if (zombie) zombie.Hurt(Settings.Iskra.damage,direction);
                // Friendly fire disabled; teammates still block bullets.
                break;
            }
            ShotRpc(start,end,Ammo.Value==0);
        }
        [Rpc(SendTo.ClientsAndHost, InvokePermission=RpcInvokePermission.Server)]
        void ShotRpc(Vector3 start,Vector3 end,bool lastRound)
        {
            if (IsOwner)
            {
                kick=0.12f;if(iskraView) {iskraView.Fire(lastRound);if(iskraView.muzzle)start=iskraView.muzzle.position;}
            }
            else
            {
                var clip=Resources.Load<AudioClip>("SectorCrest/Audio/iskra/v611-shot");
                if(clip)AudioSource.PlayClipAtPoint(clip,transform.position,0.55f);
            }
            var go=new GameObject("Iskra tracer"); var line=go.AddComponent<LineRenderer>();
            line.positionCount=2; line.SetPosition(0,start); line.SetPosition(1,end);
            line.startWidth=0.035f; line.endWidth=0.012f;
            line.sharedMaterial=Resources.Load<Material>("SectorCrest/Tracer");
            line.startColor=new Color(1,0.8f,0.25f); line.endColor=new Color(1,0.3f,0.05f);
            Destroy(go,0.065f);
        }
        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Owner)]
        void ReloadRpc()
        { if (!dead && !Reloading.Value && Ammo.Value<Settings.Iskra.magazine && Reserve.Value>0) StartCoroutine(Reload()); }
        IEnumerator Reload()
        {
            Reloading.Value=true; yield return new WaitForSeconds(Settings.Iskra.reloadSeconds);
            if (dead || !IsSpawned) yield break;
            int add=Mathf.Min(Settings.Iskra.magazine-Ammo.Value,Reserve.Value);
            Ammo.Value+=add; Reserve.Value-=add; Reloading.Value=false;
        }
        [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Owner)] void FallRpc() { if (transform.position.y<-8) Hurt(99999); }
        [Rpc(SendTo.Owner, InvokePermission=RpcInvokePermission.Server)]
        void RespawnRpc(Vector3 position)
        {
            controller.enabled=false; transform.SetPositionAndRotation(position,Quaternion.identity);
            controller.enabled=true; vertical=0; pitch=0;
            if(iskraView)iskraView.ResetView();
            // Teleport immediately; normal owner-authoritative transform updates then continue.
            GetComponent<OwnerNetworkTransform>().Teleport(position,Quaternion.identity,transform.localScale);
        }
        public void Hurt(int damage)
        {
            if (!IsServer || dead) return;
            Health.Value=Mathf.Max(0,Health.Value-damage);
            if (Health.Value==0)
            { dead=true; StopAllCoroutines(); Reloading.Value=false; respawnAt=NetworkManager.ServerTime.Time+Settings.Player.respawnSeconds; }
        }
    }
}

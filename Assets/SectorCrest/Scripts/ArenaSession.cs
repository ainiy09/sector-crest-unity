using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using System.Collections.Generic;
namespace SectorCrest
{
    public class ArenaSession : MonoBehaviour
    {
        public static ArenaSession Instance { get; private set; }
        public GameObject zombiePrefab;
        public Camera menuCamera;
        public AudioListener menuListener;
        public NetworkManager manager;
        string address="127.0.0.1", status="Choose Host or Join (LAN / direct IP).";
        float nextSpawn;
        int spawned;
        readonly HashSet<ulong> admitted=new HashSet<ulong>();
        public static Vector3 SpawnPoint(ulong id) => new Vector3(((int)(id%4)-1.5f)*3, 1, -8);
        void Awake()
        {
            Instance=this;
            Application.targetFrameRate=60;
            // Do not register the same prefab twice when the editor default list already contains it.
            bool registered=manager.NetworkConfig.Prefabs.Contains(zombiePrefab);
            if(!registered)
                foreach(var list in manager.NetworkConfig.Prefabs.NetworkPrefabsLists)
                    if(list && list.Contains(zombiePrefab)){registered=true;break;}
            if(!registered)manager.AddNetworkPrefab(zombiePrefab);
            manager.NetworkConfig.ConnectionApproval=true;
            manager.ConnectionApprovalCallback=Approve;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnTransportFailure += TransportFailed;
        }
        void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res)
        {
            bool room=admitted.Count<4;
            if (room) admitted.Add(req.ClientNetworkId);
            res.Approved=room; res.CreatePlayerObject=room;
            res.Position=SpawnPoint(req.ClientNetworkId); res.Rotation=Quaternion.identity;
            res.Pending=false; res.Reason=room?"":"Session is full (4 players).";
        }
        void Disconnected(ulong id)
        {
            admitted.Remove(id);
            if (id==manager.LocalClientId || !manager.IsClient)
                status="Disconnected. "+manager.DisconnectReason;
        }
        void TransportFailed() { status="Transport error. Check IP / port / firewall. See Console."; }
        void OnDestroy()
        {
            if (manager)
            { manager.OnClientDisconnectCallback-=Disconnected; manager.OnTransportFailure-=TransportFailed; manager.ConnectionApprovalCallback-=Approve; }
            if (Instance==this) Instance=null;
        }
        void Update()
        {
            var player=PlayerActor.Local;
            bool local=player && player.IsSpawned;
            if (menuCamera) menuCamera.enabled=!local;
            if (menuListener) menuListener.enabled=!local;
            if (!manager.IsListening) { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; spawned=0; return; }
            if (!manager.IsServer || Time.time<nextSpawn || !local && manager.ConnectedClientsIds.Count==0) return;
            nextSpawn=Time.time+Mathf.Max(0.25f,Settings.Grunt.spawnInterval);
            if (ZombieActor.Alive.Count>=Mathf.Clamp(Settings.Grunt.maxAlive,1,100)) return;
            float angle=(spawned++%12)*Mathf.PI*2/12;
            var enemy=Instantiate(zombiePrefab,new Vector3(Mathf.Cos(angle)*19,1,Mathf.Sin(angle)*19),Quaternion.identity);
            enemy.GetComponent<NetworkObject>().Spawn();
        }
        void OnGUI()
        {
            GUI.skin.label.fontSize=16;
            var local=PlayerActor.Local;
            if (manager.IsListening && local && local.IsSpawned)
            {
                GUI.Label(new Rect(15,10,650,30),$"HP {local.Health.Value}   ISKRA {local.Ammo.Value}/{local.Reserve.Value}   {(local.Reloading.Value?"RELOADING":"")}   Players {(manager.IsServer?manager.ConnectedClientsIds.Count.ToString():"client")}/4");
                GUI.Label(new Rect(15,40,750,30),"WASD / Shift / Space / LMB / R   |   Esc: cursor   |   Death: auto respawn");
                GUI.Label(new Rect(Screen.width/2-5,Screen.height/2-12,30,30),"+");
                if (Cursor.lockState!=CursorLockMode.Locked && GUI.Button(new Rect(15,80,160,35),"Disconnect")) manager.Shutdown();
                return;
            }
            GUILayout.BeginArea(new Rect(25,70,480,310),GUI.skin.box);
            GUILayout.Label("SECTOR CREST - network prototype 0.1");
            GUILayout.Label(status);
            if (!manager.IsListening)
            {
                address=GUILayout.TextField(address);
                if (GUILayout.Button("HOST (up to 4 players)",GUILayout.Height(40)))
                {
                    admitted.Clear();
                    manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",7777,"0.0.0.0");
                    status=manager.StartHost()?"Host started.":"Host could not start. See Console.";
                }
                if (GUILayout.Button("JOIN",GUILayout.Height(40)))
                {
                    manager.GetComponent<UnityTransport>().SetConnectionData(address.Trim(),7777);
                    status=manager.StartClient()?"Connecting...":"Client could not start. See Console.";
                }
            }
            else if (GUILayout.Button("Cancel / Disconnect")) manager.Shutdown();
            GUILayout.EndArea();
        }
    }
}

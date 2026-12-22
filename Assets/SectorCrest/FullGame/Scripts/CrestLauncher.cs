using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
namespace SectorCrest.FullGame
{
    public class CrestLauncher:MonoBehaviour
    {
        public Material fxTemplate;
        public NetworkManager manager;public GameObject sessionPrefab;public Camera menuCamera;public AudioListener menuListener;
        string ip="127.0.0.1",status="СЕКТОР КРЕСТ · Unity";int difficulty=1;bool continueCampaign;readonly HashSet<ulong> admitted=new HashSet<ulong>();byte[] fingerprint;
        AudioSource music;readonly List<AudioClip> playlist=new List<AudioClip>();int lastTrack=-1;readonly List<int> musicBag=new List<int>();float musicVolume=0.25f;
        void Awake()
        {
            CrestEffects.Template=fxTemplate;
            Application.runInBackground=true;Application.targetFrameRate=60;manager.NetworkConfig.ProtocolVersion=3;manager.NetworkConfig.ConnectionApproval=true;
            manager.ConnectionApprovalCallback=Approve;manager.OnClientDisconnectCallback+=Disconnected;
            fingerprint=Fingerprint();manager.NetworkConfig.ConnectionData=fingerprint;
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.loop=false;
            foreach(var track in CrestData.Load("config/audio/music.json").Items){string path=track["file"].S().Replace("assets/audio/","");int dot=path.LastIndexOf('.');if(dot>=0)path=path.Substring(0,dot);var clip=Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/"+path);if(clip)playlist.Add(clip);}
        }
        byte[] Fingerprint()
        {
            var files=Resources.LoadAll<TextAsset>("SectorCrest/FullGame");System.Array.Sort(files,(a,b)=>{int name=string.CompareOrdinal(a.name,b.name);return name!=0?name:string.CompareOrdinal(a.text,b.text);});var text=new StringBuilder("SectorCrest-Unity-arena-0.6.6");foreach(var f in files)text.Append(f.name).Append(f.text);
            using(var sha=SHA256.Create())return sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            bool same=request.Payload!=null && request.Payload.Length==fingerprint.Length;if(same)for(int i=0;i<fingerprint.Length;i++)if(request.Payload[i]!=fingerprint[i]){same=false;break;}
            bool room=admitted.Count<CrestData.Load("config/network.json")["maxPlayers"].I(4);
            response.Approved=same && room && (!CrestAILab.Current || admitted.Count==0);
            response.CreatePlayerObject=response.Approved;
            response.Pending=false;
            Vector3 spawnPosition=CrestMap.Start+Vector3.right*(request.ClientNetworkId%4)*1.1f;
            if(spawnPosition.y<0.7f)spawnPosition+=Vector3.up;
            response.Position=spawnPosition;
            response.Reason=!same?"Разные версии игры или JSON баланса":!room?"Сессия заполнена (4 игрока)":"";if(response.Approved)admitted.Add(request.ClientNetworkId);
        }
        void Disconnected(ulong id){admitted.Remove(id);if(id==manager.LocalClientId)status="Отключено. "+manager.DisconnectReason;}
        void OnDestroy(){hud.Dispose();if(manager){manager.OnClientDisconnectCallback-=Disconnected;manager.ConnectionApprovalCallback-=Approve;}}
        void Host(bool campaign)
        {
            if(campaign && continueCampaign)CrestCampaignSave.Load();else CrestCampaignSave.Pending=null;
            admitted.Clear();ushort port=(ushort)CrestData.Load("config/network.json")["port"].I(7777);manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",port,CrestAILab.Current?"127.0.0.1":"0.0.0.0");
            if(!manager.StartHost()){status="Не удалось запустить хост. Проверьте Console.";return;}
            var world=Instantiate(sessionPrefab).GetComponent<CrestSession>();world.Mode.Value=campaign?1:0;world.DifficultyIndex.Value=difficulty;world.Mission.Value=campaign && continueCampaign?Mathf.Clamp(CrestCampaignSave.Pending!=null?CrestCampaignSave.Pending.mission:PlayerPrefs.GetInt("SectorCrestFullCampaign",0),0,CrestData.Load("config/modes/campaign.json").Items.Count-1):0;world.NetworkObject.Spawn();status="Хост запущен";
        }
        void Update()
        {
            bool local=CrestPlayer.Local && CrestPlayer.Local.IsSpawned;if(menuCamera)menuCamera.enabled=!local;if(menuListener)menuListener.enabled=!local;
            if(!manager.IsListening){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(music.isPlaying)music.Stop();return;}
            if(!music.isPlaying && playlist.Count>0 && local){if(musicBag.Count==0){for(int i=0;i<playlist.Count;i++)musicBag.Add(i);for(int i=musicBag.Count-1;i>0;i--){int j=Random.Range(0,i+1);int temp=musicBag[i];musicBag[i]=musicBag[j];musicBag[j]=temp;}if(musicBag.Count>1 && musicBag[musicBag.Count-1]==lastTrack){int temp=musicBag[0];musicBag[0]=musicBag[musicBag.Count-1];musicBag[musicBag.Count-1]=temp;}}
                int next=musicBag[musicBag.Count-1];musicBag.RemoveAt(musicBag.Count-1);lastTrack=next;music.clip=playlist[next];music.volume=musicVolume;music.Play();}
        }
        void OnGUI()
        {
            if(CrestAILab.Current){
                if(!manager.IsListening && GUI.Button(new Rect(20,20,280,42),"AI Lab · Запустить локально"))Host(false);
                return;
            }
            GUI.skin.label.fontSize=15;GUI.skin.button.fontSize=15;var player=CrestPlayer.Local;var session=CrestSession.Instance;
            if(manager.IsListening && player && session && session.Ready)
            {
                hud.Draw(player,session);
                if(Cursor.lockState!=CursorLockMode.Locked){if(GUI.Button(new Rect(40,180,180,35),"Отключиться"))manager.Shutdown();musicVolume=GUI.HorizontalSlider(new Rect(40,235,180,25),musicVolume,0,1);music.volume=musicVolume;}
                return;
            }
            GUILayout.BeginArea(new Rect(45,65,500,390),GUI.skin.box);GUILayout.Label(status);
            if(!manager.IsListening)
            {
                difficulty=GUILayout.Toolbar(difficulty,new[]{"ЛЕГКО","НОРМАЛЬНО","СЛОЖНО"});
                if(GUILayout.Button("ХОСТ · ВЫЖИВАНИЕ",GUILayout.Height(42)))Host(false);
                continueCampaign=GUILayout.Toggle(continueCampaign,"Продолжить кампанию с сохранённой миссии");
                if(GUILayout.Button("ХОСТ · КАМПАНИЯ",GUILayout.Height(42)))Host(true);
                ip=GUILayout.TextField(ip);
                if(GUILayout.Button("ПОДКЛЮЧИТЬСЯ ПО IP",GUILayout.Height(42))){manager.GetComponent<UnityTransport>().SetConnectionData(ip.Trim(),(ushort)CrestData.Load("config/network.json")["port"].I(7777));status=manager.StartClient()?"Подключение…":"Ошибка запуска клиента";}
            }
            else if(GUILayout.Button("Отмена"))manager.Shutdown();GUILayout.EndArea();
        }
        readonly CrestHud hud=new CrestHud();
    }
}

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
            var files=Resources.LoadAll<TextAsset>("SectorCrest/FullGame");System.Array.Sort(files,(a,b)=>{int name=string.CompareOrdinal(a.name,b.name);return name!=0?name:string.CompareOrdinal(a.text,b.text);});var text=new StringBuilder("SectorCrest-Unity-arena-0.6.1");foreach(var f in files)text.Append(f.name).Append(f.text);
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
        void OnDestroy(){if(manager){manager.OnClientDisconnectCallback-=Disconnected;manager.ConnectionApprovalCallback-=Approve;}}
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
                GUILayout.BeginArea(new Rect(40,35,Mathf.Min(900,Screen.width-80),125));
                GUILayout.Label("HP "+Mathf.CeilToInt(player.HP.Value)+" / "+player.MaxHP+"   БРОНЯ "+Mathf.CeilToInt(player.Armor.Value)+"   УБИТО "+session.Kills.Value+"   "+Mathf.FloorToInt(session.Clock.Value/60).ToString("00")+":"+Mathf.FloorToInt(session.Clock.Value%60).ToString("00"));
                if(player.Magazines.Count>player.Selected.Value)GUILayout.Label(player.Gun["name"].S()+"   "+player.Magazines[player.Selected.Value]+" / "+player.Reserves[player.Selected.Value]+(player.Reloading.Value?"   ПЕРЕЗАРЯДКА":"")+"   Q: "+(player.AmmoMode.Value==1?"ОТТАЛКИВАЮЩИЕ "+player.PushCharges.Value:player.AmmoMode.Value==2?"ВЗРЫВНЫЕ "+player.BlastCharges.Value:"ОБЫЧНЫЕ"));
                string phase=session.Phase.Value==1?"МОБЫ "+session.Spawned.Value+" / "+session.Total.Value:session.Phase.Value==2?"БОСС":session.Phase.Value==3?"ПЕРЕДЫШКА":session.Phase.Value==4?"ЗАВЕРШЕНО":session.Phase.Value==6?"ЗАЧИСТКА "+session.Spawned.Value+" / "+session.Total.Value+"   УДЕРЖАНИЕ "+Mathf.CeilToInt(session.Hold.Value)+" с":session.Phase.Value==7?"К ВЫХОДУ · E":"К ТЕРМИНАЛУ · E";
                GUILayout.Label((session.Campaign?"МИССИЯ "+(session.Mission.Value+1)+" / "+CrestData.Load("config/modes/campaign.json").Items.Count+" · "+session.Plan["title"].S():"ВОЛНА "+(session.Wave.Value+1)+" / "+CrestData.Load("config/modes/waves.json").Items.Count)+"   "+phase);
                if(session.Campaign && session.Task.Value<session.Plan["tasks"].Items.Count)GUILayout.Label(session.Plan["tasks"][session.Task.Value]["label"].S());
                GUILayout.EndArea();GUI.Label(new Rect(Screen.width/2-5,Screen.height/2-12,30,30),"+");
                GUILayout.BeginArea(new Rect(40,Screen.height-120,Mathf.Min(1000,Screen.width-80),95));
                GUILayout.Label("WASD · Shift · Space · R · колесо/1–0: оружие · Q: патроны · E: терминал · Esc: меню");
                string guns="";for(int i=0;i<CrestData.WeaponIds.Length;i++)if((player.Owned.Value&(1<<i))!=0)guns+=(i==player.Selected.Value?"[":"")+CrestData.Weapon(i)["name"].S()+(i==player.Selected.Value?"]":"")+"  ";GUILayout.Label(guns);GUILayout.EndArea();
                if(session.Phase.Value==4)GUI.Box(new Rect(Screen.width/2-180,Screen.height/2-75,360,70),session.Campaign?"КАМПАНИЯ ЗАВЕРШЕНА":"СЕКТОР ЗАЧИЩЕН");
                for(int i=0;i<session.Pickups.Count && i<CrestMap.Loot.Count;i++)if(session.Pickups[i]/100==4 && Vector3.Distance(player.transform.position,CrestMap.Loot[i])<2)GUI.Label(new Rect(Screen.width/2-140,Screen.height/2+35,350,35),"E · ВЗЯТЬ "+CrestData.Weapon(session.Pickups[i]%100)["name"].S());
                if(!session.Campaign && Vector3.Distance(player.transform.position,CrestSession.Siren)<2.5f)GUI.Label(new Rect(Screen.width/2-140,Screen.height/2+35,350,35),"E · СИРЕНА "+(session.Clock.Value<session.SirenCooldown.Value?Mathf.CeilToInt(session.SirenCooldown.Value-session.Clock.Value)+" с":""));
                if(!player.Alive)GUI.Box(new Rect(Screen.width/2-160,Screen.height/2+30,320,45),"ВОЗРОЖДЕНИЕ");
                if(Cursor.lockState!=CursorLockMode.Locked){if(GUI.Button(new Rect(40,180,180,35),"Отключиться"))manager.Shutdown();musicVolume=GUI.HorizontalSlider(new Rect(40,235,180,25),musicVolume,0,1);music.volume=musicVolume;}
                foreach(var e in CrestEnemy.All)if(e.Alive && e.MainBoss.Value){GUI.Box(new Rect(Screen.width/2-190,150,380,45),e.Data["name"].S()+" · ФАЗА "+e.Phase.Value+" · "+Mathf.CeilToInt(e.HP.Value)+" / "+Mathf.CeilToInt(e.MaxHP.Value));GUI.HorizontalSlider(new Rect(Screen.width/2-180,183,360,15),e.HP.Value,0,e.MaxHP.Value);break;}
                if(player.Alive && !string.IsNullOrEmpty(player.LadderHint))
                    GUI.Box(new Rect(Screen.width*.5f-182,Screen.height*.68f,364,27),player.LadderHint);
                DrawEnemyLabels(player);DrawMap(player,session);return;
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
        void DrawEnemyLabels(CrestPlayer p)
        {foreach(var e in CrestEnemy.All)if(e.Alive && e.Revealed.Value){Vector3 at=p.view.WorldToScreenPoint(e.transform.position+Vector3.up*e.Height*0.7f);if(at.z<=0 || at.z>45)continue;GUI.Label(new Rect(at.x-65,Screen.height-at.y-20,160,40),e.Data["name"].S()+" "+Mathf.CeilToInt(e.HP.Value));}}
        Texture2D dot;
        void DrawMap(CrestPlayer player,CrestSession session)
        {
            if(!dot){dot=new Texture2D(1,1);dot.SetPixel(0,0,Color.white);dot.Apply();}
            var rect=new Rect(Screen.width-205,Screen.height-280,160,160);GUI.Box(rect,"");
            float scale=session.Campaign?1:3.75f;
            if(!session.Campaign)
            {
                GUI.color=new Color(.25f,.37f,.43f,.65f);
                GUI.DrawTexture(new Rect(rect.center.x-75,rect.center.y-63.75f,150,127.5f),dot);
                GUI.color=new Color(.48f,.65f,.73f,.6f);
                foreach(int side in new[]{-1,1})
                {
                    GUI.DrawTexture(new Rect(rect.center.x-75,rect.center.y+side*14*scale-3*scale,150,6*scale),dot);
                    GUI.DrawTexture(new Rect(rect.center.x+(12*side-2.5f)*scale,rect.center.y+(4.5f*side-6.5f)*scale,5*scale,13*scale),dot);
                }
                GUI.DrawTexture(new Rect(rect.center.x-2.4f*scale,rect.center.y-11*scale,4.8f*scale,22*scale),dot);
                GUI.color=Color.white;
            }
            foreach(var p in CrestPlayer.All)if(p.Alive){var point=new Vector2(rect.center.x+p.transform.position.x*scale,rect.center.y+p.transform.position.z*scale);GUI.color=p==player?Color.cyan:Color.white;GUI.DrawTexture(new Rect(point.x-2,point.y-2,4,4),dot);}
            foreach(var e in CrestEnemy.All)if(e.Alive && e.Revealed.Value){var point=new Vector2(rect.center.x+e.transform.position.x*scale,rect.center.y+e.transform.position.z*scale);GUI.color=e.Boss?Color.magenta:Color.red;GUI.DrawTexture(new Rect(point.x-1,point.y-1,3,3),dot);}
            if(session.Campaign){Vector3 target=session.Phase.Value==7?CrestMap.Exit:CrestMap.Terminals[Mathf.Clamp(session.Task.Value,0,CrestMap.Terminals.Count-1)];GUI.color=Color.green;GUI.DrawTexture(new Rect(rect.center.x+target.x-3,rect.center.y+target.z-3,6,6),dot);}
            GUI.color=Color.yellow;foreach(var ladder in CrestMap.Ladders)GUI.Label(new Rect(rect.center.x+ladder.bottom.x*scale-4,rect.center.y+ladder.bottom.z*scale-6,14,18),"H");
            GUI.color=Color.white;
        }
    }
}

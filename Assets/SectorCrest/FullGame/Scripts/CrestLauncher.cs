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
        string ip="127.0.0.1",status="СЕКТОР КРЕСТ · Unity";int difficulty=1,selectedMap;bool continueCampaign;readonly HashSet<ulong> admitted=new HashSet<ulong>();byte[] fingerprint;
        AudioSource music;readonly List<AudioClip> playlist=new List<AudioClip>();int lastTrack=-1;readonly List<int> musicBag=new List<int>();float musicVolume=0.25f;
        void Awake()
        {
            CrestEffects.Template=fxTemplate;
            Application.runInBackground=true;Application.targetFrameRate=60;manager.NetworkConfig.ProtocolVersion=4;manager.NetworkConfig.ConnectionApproval=true;
            manager.ConnectionApprovalCallback=Approve;manager.OnClientDisconnectCallback+=Disconnected;
            fingerprint=Fingerprint();Debug.Log("[SC] Network 0.7.2-ArsenalVFX1-Flashlight1-IndustrialMaps6 "+System.BitConverter.ToString(fingerprint,0,6));manager.NetworkConfig.ConnectionData=fingerprint;
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.loop=false;
            oldGain=AudioListener.volume;
            selectedMap=Mathf.Clamp(PlayerPrefs.GetInt(MapKey,0),0,Maps.Length-1);
            if(!CrestAILab.Current){
                music.ignoreListenerVolume=true;
                musicVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey,.25f));
                sfx=Mathf.Clamp01(PlayerPrefs.GetFloat(SoundKey,1f));
                ApplyGain();
            }
            foreach(var track in CrestData.Load("config/audio/music.json").Items){string path=track["file"].S().Replace("assets/audio/","");int dot=path.LastIndexOf('.');if(dot>=0)path=path.Substring(0,dot);var clip=Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/"+path);if(clip && !playlist.Contains(clip))playlist.Add(clip);}
            var library=Resources.Load<CrestSoundtrack>("CrestSoundtrack");
            if(library){
                theme=library.menu;
                playlist.RemoveAll(c=>c==theme || (theme && c.name==theme.name));
                foreach(var c in library.battle)if(c && c!=theme && !playlist.Exists(old=>old.name==c.name))playlist.Add(c);
            }
            playlist.RemoveAll(CrestRoster.Voice);
        }
        static void Canon(StringBuilder b,J j){
            if(j.Value is Dictionary<string,J> map){
                b.Append('{');
                var keys=new List<string>(map.Keys);keys.Sort(System.StringComparer.Ordinal);
                foreach(var k in keys){Canon(b,new J(k));Canon(b,map[k]);}
                b.Append('}');
            }else if(j.Value is List<J> list){
                b.Append('[');foreach(var v in list)Canon(b,v);b.Append(']');
            }else if(j.Value is string value)b.Append('s').Append(value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(value);
            else if(j.Value is double number)b.Append('d').Append(number.ToString("R",System.Globalization.CultureInfo.InvariantCulture)).Append(',');
            else b.Append(j.Value==null?'n':j.B()?'t':'f');
        }
        byte[] Fingerprint(){
            var text=new StringBuilder("SectorCrest-Unity-arena-0.7.2-ArsenalVFX1-Flashlight1-IndustrialMaps6");
            foreach(string path in new string[]{
                "config/ammo/blast",
                "config/ammo/push",
                "config/bosses/armor",
                "config/bosses/crusher",
                "config/bosses/oracle",
                "config/bosses/phantom",
                "config/bosses/titan",
                "config/bosses/venom",
                "config/catalog",
                "config/impact",
                "config/mobs/biohead",
                "config/mobs/bomber",
                "config/mobs/brute",
                "config/mobs/drummer",
                "config/mobs/grunt",
                "config/mobs/healer",
                "config/mobs/healer-beam",
                "config/mobs/healer-bug",
                "config/mobs/hook",
                "config/mobs/mimic",
                "config/mobs/mimic-armor",
                "config/mobs/runner",
                "config/mobs/screecher",
                "config/mobs/screecher-support",
                "config/mobs/shield",
                "config/mobs/shield-heavy",
                "config/mobs/spitter",
                "config/mobs/stalker",
                "config/modes/campaign",
                "config/modes/difficulties",
                "config/modes/mob-pools",
                "config/modes/special-roster",
                "config/modes/waves",
                "config/network",
                "config/pace",
                "config/physics",
                "config/player",
                "config/upgrades/armor",
                "config/upgrades/damage",
                "config/upgrades/drone",
                "config/upgrades/health",
                "config/upgrades/mag",
                "config/upgrades/mobility",
                "config/upgrades/reload",
                "config/upgrades/resist",
                "config/weapons/granit",
                "config/weapons/grom",
                "config/weapons/grozovoy-kontur",
                "config/weapons/impuls",
                "config/weapons/iskra",
                "config/weapons/kriostaz",
                "config/weapons/peklo",
                "config/weapons/plazmator",
                "config/weapons/razlom",
                "config/weapons/relsa",
                "config/weapons/shmel",
                "config/weapons/vihr",
                "survival-map"
            }){
                var asset=Resources.Load<TextAsset>("SectorCrest/FullGame/"+path);
                text.Append(path).Append('|');
                if(asset)Canon(text,J.Parse(asset.text.TrimStart('\uFEFF')));
                else text.Append("missing");
            }
            foreach(string id in CrestData.MobIds)text.Append(CrestRoster.Has(id)?'1':'0');
            // Actual arena dressing geometry is a separate Resource, not a balance config.
            // Include its digest, normalizing BOM and CRLF so Git checkout settings do not split peers.
            var dressing=Resources.Load<TextAsset>("SectorCrest/Industrial/DressingV2");
            using(var sha=SHA256.Create()){
                text.Append("|Industrial/DressingV2|");
                if(dressing){var normalized=dressing.text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n").Trim();text.Append(System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))));}
                else text.Append("missing");
                var yard=Resources.Load<TextAsset>("SectorCrest/Industrial/DressingOutdoorV3");
                text.Append("|Industrial/DressingOutdoorV3|");
                if(yard){var normalized=yard.text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n").Trim();text.Append(System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))));}
                else text.Append("missing");
                var portalArt=Resources.Load<TextAsset>("SectorCrest/Industrial/PortalArt");
                text.Append("|Industrial/PortalArt|");
                if(portalArt){var normalized=portalArt.text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n").Trim();text.Append(System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))));}
                else text.Append("missing");
                var atmos=Resources.Load<TextAsset>("SectorCrest/Industrial/DressingAtmosphereV6");
                text.Append("|Industrial/DressingAtmosphereV6|");
                if(atmos){var normalized=atmos.text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n").Trim();text.Append(System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))));}
                else text.Append("missing");
                var weather=Resources.Load<TextAsset>("SectorCrest/Industrial/WeatheringV6");
                text.Append("|Industrial/WeatheringV6|");
                if(weather){var normalized=weather.text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n").Trim();text.Append(System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))));}
                else text.Append("missing");
                return sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
            }
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            bool same=request.Payload!=null && request.Payload.Length==fingerprint.Length;if(same)for(int i=0;i<fingerprint.Length;i++)if(request.Payload[i]!=fingerprint[i]){same=false;break;}
            bool room=admitted.Count<CrestData.Load("config/network.json")["maxPlayers"].I(4);
            var activeSession=CrestSession.Instance;
            // Host creates its player first; remote joins always use an already-built authoritative level.
            bool levelReady=request.ClientNetworkId==NetworkManager.ServerClientId ||
                (activeSession && activeSession.IsSpawned && activeSession.Ready);
            if(!same)Debug.LogWarning("[SC] Incompatible network build. Host "+System.BitConverter.ToString(fingerprint,0,6)+" client "+(request.Payload!=null && request.Payload.Length>=6?System.BitConverter.ToString(request.Payload,0,6):"missing"));
            response.Approved=same && room && levelReady && (!CrestAILab.Current || admitted.Count==0);
            response.CreatePlayerObject=response.Approved;
            response.Pending=false;
            Vector3 spawnPosition=(activeSession && activeSession.Ready?CrestMap.Start:Vector3.up)+Vector3.right*(request.ClientNetworkId%4)*1.1f;
            response.Position=spawnPosition;
            response.Reason=!same?"Разные версии игры или JSON баланса":!room?"Сессия заполнена (4 игрока)":!levelReady?"Хост загружает карту, попробуйте ещё раз":"";if(response.Approved)admitted.Add(request.ClientNetworkId);
        }
        void Disconnected(ulong id){admitted.Remove(id);if(!manager.IsServer || id==manager.LocalClientId){status="Отключено. "+manager.DisconnectReason;Debug.LogWarning("[SC] "+status);}}
        void OnDestroy(){SaveGain();AudioListener.volume=oldGain;hud.Dispose();if(manager){manager.OnClientDisconnectCallback-=Disconnected;manager.ConnectionApprovalCallback-=Approve;}}
        void Host(bool campaign)
        {
            if(campaign && continueCampaign)CrestCampaignSave.Load();else CrestCampaignSave.Pending=null;
            admitted.Clear();ushort port=(ushort)CrestData.Load("config/network.json")["port"].I(7777);manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",port,CrestAILab.Current?"127.0.0.1":"0.0.0.0");
            if(!manager.StartHost()){status="Не удалось запустить хост. Проверьте Console.";return;}
            var world=Instantiate(sessionPrefab).GetComponent<CrestSession>();world.Mode.Value=campaign?1:0;world.MapId.Value=campaign?0:selectedMap;world.DifficultyIndex.Value=difficulty;world.Mission.Value=campaign && continueCampaign?Mathf.Clamp(CrestCampaignSave.Pending!=null?CrestCampaignSave.Pending.mission:PlayerPrefs.GetInt("SectorCrestFullCampaign",0),0,CrestData.Load("config/modes/campaign.json").Items.Count-1):0;world.NetworkObject.Spawn();status=campaign?"Хост запущен":"Хост запущен · "+MapName(world.MapId.Value);
        }
        void Update()
        {
            bool local=CrestPlayer.Local && CrestPlayer.Local.IsSpawned;if(menuCamera)menuCamera.enabled=!local;if(menuListener)menuListener.enabled=!local;
            if(dirty && Time.unscaledTime>=saveAt)SaveGain();
            if(!manager.IsListening || Cursor.lockState==CursorLockMode.Locked)confirm=0;
            if(!manager.IsListening){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(!CrestAILab.Current)PlayTheme();else if(music.isPlaying)music.Stop();return;}
            if(local)PlayTrack();
        }
        AudioClip theme;
        bool combatMusic;
        readonly System.Random shuffle=new System.Random(System.Guid.NewGuid().GetHashCode());
        void PlayTheme(){
            if(combatMusic){music.Stop();musicBag.Clear();combatMusic=false;}
            if(!theme || music.isPlaying)return;
            music.loop=true;music.clip=theme;music.volume=musicVolume;music.Play();
        }
        void PlayTrack(){
            if(!combatMusic){music.Stop();music.loop=false;combatMusic=true;}
            if(music.isPlaying||playlist.Count==0)return;
            if(musicBag.Count==0){
                for(int i=0;i<playlist.Count;i++)musicBag.Add(i);
                for(int i=playlist.Count-1;i>0;i--){
                    int j=shuffle.Next(i+1);int v=musicBag[i];musicBag[i]=musicBag[j];musicBag[j]=v;
                }
                int end=musicBag.Count-1;
                if(end>0 && musicBag[end]==lastTrack){
                    int j=shuffle.Next(end);musicBag[end]=musicBag[j];musicBag[j]=lastTrack;
                }
            }
            lastTrack=musicBag[musicBag.Count-1];musicBag.RemoveAt(musicBag.Count-1);
            music.clip=playlist[lastTrack];music.volume=musicVolume;music.Play();
        }
        void OnGUI()
        {
            if(CrestAILab.Current){
                // Exercise each procedural map from the existing AI Lab entry point.
                if(!manager.IsListening){
                    float width=Mathf.Max(40,Mathf.Min(440,Screen.width-40));
                    GUI.Label(new Rect(20,20,width,24),"AI Lab · Карта:");
                    selectedMap=GUI.SelectionGrid(new Rect(20,45,width,36),selectedMap,MapChoices,3);
                    if(GUI.Button(new Rect(20,88,width,42),"AI Lab · Запустить локально"))Host(false);
                }
                return;
            }
            var player=CrestPlayer.Local;
            var session=CrestSession.Instance;
            bool busy=manager.ShutdownInProgress;
            bool battle=!busy && manager.IsListening && player && session && session.Ready;
            if(battle && Cursor.lockState==CursorLockMode.Locked){hud.Draw(player,session);return;}
            if(battle){Cursor.visible=true;hud.Draw(player,session);}
            var matrix=GUI.matrix;var tint=GUI.color;var content=GUI.contentColor;
            try{
                Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.018f,.04f,.068f,battle?.76f:.98f));
                float height=battle?554f:650f;
                float scale=Mathf.Max(.01f,Mathf.Min(1.45f,Screen.width/520f,Screen.height/(height+42)));
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3((Screen.width-464*scale)/2,(Screen.height-height*scale)/2,0),Quaternion.identity,Vector3.one*scale);
                GUI.contentColor=Color.white;
                Panel(battle,busy);
            }finally{GUI.matrix=matrix;GUI.color=tint;GUI.contentColor=content;}
        }
        readonly CrestHud hud=new CrestHud();
        const string MusicKey="Crest.Audio.Music",SoundKey="Crest.Audio.SFX",MapKey="Crest.Survival.Map";
        float oldGain=1,sfx=1,saveAt;
        bool dirty;
        int confirm;
        static readonly string[] Levels={"Легко","Нормально","Сложно"};
        static readonly string[] Maps={"Литейный комбинат","Химический завод","Машиностроительный завод"};
        static readonly string[] MapChoices={"Литейный","Химический","Машиностр."};
        static readonly string[] MapDescriptions={"Печи · цеха · грузовой двор","Насосная · резервуары · лаборатории","Прессы · конвейеры · склад"};
        internal static string MapName(int id)=>Maps[Mathf.Clamp(id,0,Maps.Length-1)];
        static readonly Color Mint=new Color32(111,245,177,255),LightText=new Color32(193,212,222,255);
        GUIStyle label;
        void ApplyGain(){AudioListener.volume=sfx;music.volume=musicVolume;}
        void SaveGain(){
            if(!dirty)return;
            PlayerPrefs.SetFloat(MusicKey,musicVolume);
            PlayerPrefs.SetFloat(SoundKey,sfx);
            PlayerPrefs.Save();dirty=false;
        }
        void OnApplicationQuit(){SaveGain();}
        void Fill(Rect area,Color color){
            GUI.color=color;GUI.DrawTexture(area,Texture2D.whiteTexture);GUI.color=Color.white;
        }
        void Line(Rect area,string title,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft){
            if(label==null)label=new GUIStyle(GUI.skin.label){padding=new RectOffset(),wordWrap=true};
            label.fontSize=size;label.fontStyle=size>=16?FontStyle.Bold:FontStyle.Normal;
            label.alignment=anchor;label.normal.textColor=color;GUI.Label(area,title,label);
        }
        bool Button(float x,float y,float width,string title,bool primary=false,bool chosen=false){
            Rect r=new Rect(x,y,width,39);
            bool hover=r.Contains(Event.current.mousePosition);
            Fill(r,primary?Mint:hover?new Color(.22f,.33f,.39f):new Color(.115f,.174f,.222f));
            if(chosen||hover)Fill(new Rect(x,y+36,width,3),primary?Color.white:Mint);
            Line(r,title,16,primary?new Color(.03f,.1f,.12f):Color.white,TextAnchor.MiddleCenter);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        void Gain(int y,string title,ref float value){
            Line(new Rect(30,y,105,30),title,16,LightText);
            float next=GUI.HorizontalSlider(new Rect(137,y+8,236,20),value,0,1);
            if(next!=value){
                value=next;ApplyGain();dirty=true;saveAt=Time.unscaledTime+.5f;
            }
            Line(new Rect(376,y,58,30),Mathf.RoundToInt(value*100)+"%",15,Mint,TextAnchor.MiddleRight);
        }
        void Leave(bool quit){
            SaveGain();confirm=0;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(manager.IsListening && !manager.ShutdownInProgress)manager.Shutdown();
            status="СЕКТОР КРЕСТ · Unity";
            if(!quit)return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        void Panel(bool battle,bool busy){
            Fill(new Rect(0,0,464,battle?554:650),new Color(.045f,.084f,.12f,.99f));
            Fill(new Rect(0,0,464,3),Mint);
            Line(new Rect(30,18,404,45),"СЕКТОР КРЕСТ",31,Color.white);
            Line(new Rect(30,65,404,22),battle?(CrestSession.Instance.Campaign?"КАМПАНИЯ":MapName(CrestSession.Instance.MapId.Value).ToUpperInvariant()):"ВЫЖИВАНИЕ     /     1–4 ИГРОКА",14,Mint);
            if(busy){Line(new Rect(30,150,404,50),"Завершение сеанса…",18,LightText);return;}
            if(confirm!=0){
                Line(new Rect(30,130,404,44),confirm==1?"Выйти в главное меню?":"Закрыть игру?",22,Color.white);
                if(manager.IsHost)Line(new Rect(30,185,404,50),"Вы хост. Бой завершится для всего отряда.",16,LightText);
                if(Button(30,262,196,"Отмена",true)){confirm=0;return;}
                if(Button(238,262,196,"Выйти"))Leave(confirm==2);
                return;
            }
            if(battle){
                if(Button(30,115,404,"ПРОДОЛЖИТЬ",true)){
                    GUI.FocusControl(null);Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;SaveGain();return;
                }
                if(Button(30,169,404,"В ГЛАВНОЕ МЕНЮ")){confirm=1;return;}
                if(manager.IsHost)Line(new Rect(30,220,404,48),"При выходе хоста отключатся все игроки.",15,LightText);
            }else if(manager.IsListening){
                Line(new Rect(30,125,404,50),"Подключение…",18,LightText);
                if(Button(30,190,404,"ОТМЕНИТЬ")){Leave(false);return;}
            }else{
                for(int i=0;i<3;i++)if(Button(30+i*137,101,130,Levels[i],false,i==difficulty))difficulty=i;
                Line(new Rect(30,149,404,21),"КАРТА ВЫЖИВАНИЯ",14,Mint);
                for(int i=0;i<Maps.Length;i++)if(Button(30+i*137,173,130,MapChoices[i],false,i==selectedMap)){
                    selectedMap=i;PlayerPrefs.SetInt(MapKey,selectedMap);PlayerPrefs.Save();
                }
                Line(new Rect(30,214,404,28),MapName(selectedMap)+" · "+MapDescriptions[selectedMap],13,LightText);
                if(Button(30,249,404,"НАЧАТЬ ВЫЖИВАНИЕ",true)){Host(false);return;}
                if(Button(30,298,196,"КАМПАНИЯ")){Host(true);return;}
                continueCampaign=GUI.Toggle(new Rect(242,308,195,26),continueCampaign," С сохранения");
                GUI.SetNextControlName("HostAddress");
                ip=GUI.TextField(new Rect(30,352,189,34),ip,64);
                if(Button(230,349,204,"ПОДКЛЮЧИТЬСЯ")){
                    if(string.IsNullOrWhiteSpace(ip)){status="Введите IP хоста";return;}
                    CrestCampaignSave.Pending=null;
                    var parts=ip.Trim().Split(':');
                    ushort port=(ushort)CrestData.Load("config/network.json")["port"].I(7777);
                    if(parts.Length>2 || (parts.Length==2 && (!ushort.TryParse(parts[1],out port)||port==0)) ||
                        !System.Net.IPAddress.TryParse(parts[0].Trim(),out var address) || address.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork){
                        status="Введите IPv4 или IPv4:порт";return;
                    }
                    manager.NetworkConfig.ConnectionData=fingerprint;
                    manager.GetComponent<UnityTransport>().SetConnectionData(address.ToString(),port);
                    status=manager.StartClient()?"Подключение…":"Ошибка запуска клиента";return;
                }
                Line(new Rect(30,392,404,44),status=="СЕКТОР КРЕСТ · Unity"?"Введите IP хоста. Карта выбирается хостом.":status,14,LightText);
            }
            int offset=battle?0:96;
            Fill(new Rect(30,346+offset,404,1),new Color(.2f,.3f,.35f));
            Gain(366+offset,"Звуки",ref sfx);
            Gain(411+offset,"Музыка",ref musicVolume);
            if(Button(30,482+offset,404,"ВЫЙТИ ИЗ ИГРЫ"))confirm=2;
        }
    }
}

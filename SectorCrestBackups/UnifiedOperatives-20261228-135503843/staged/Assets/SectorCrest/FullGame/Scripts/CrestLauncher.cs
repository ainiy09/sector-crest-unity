using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
namespace SectorCrest.FullGame
{
    public partial class CrestLauncher:MonoBehaviour
    {
        public Material fxTemplate;
        public NetworkManager manager;public GameObject sessionPrefab;public Camera menuCamera;public AudioListener menuListener;
        string ip="127.0.0.1",status="СЕКТОР КРЕСТ · Unity";int difficulty=1,selectedMap;bool continueCampaign;readonly HashSet<ulong> admitted=new HashSet<ulong>();byte[] fingerprint;
        AudioSource music;readonly List<AudioClip> playlist=new List<AudioClip>();int lastTrack=-1;readonly List<int> musicBag=new List<int>();float musicVolume=0.25f;
        void Awake()
        {
            CrestEffects.Template=fxTemplate;
            Application.runInBackground=true;Application.targetFrameRate=60;manager.NetworkConfig.ProtocolVersion=10;manager.NetworkConfig.ConnectionApproval=true;
            manager.ConnectionApprovalCallback=Approve;manager.OnClientDisconnectCallback+=Disconnected;manager.OnClientConnectedCallback+=LobbyConnected;
            fingerprint=Fingerprint();Debug.Log("[SC] Network 0.9.0-UnifiedOperatives "+System.BitConverter.ToString(fingerprint,0,6));roleChoice=CrestClassLab.Active?CrestClassLab.Role:Mathf.Clamp(PlayerPrefs.GetInt(RoleKey,0),0,RoleNames.Length-1);manager.NetworkConfig.ConnectionData=JoinPayload();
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
            var text=new StringBuilder("SectorCrest-Unity-arena-0.9.0-UnifiedOperatives");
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
                "config/operatives-draft",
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
                foreach(var key in new[]{"MapV8Foundry","MapV8Quarantine","MapV8Cargo"}){
                    var data=Resources.Load<TextAsset>("SectorCrest/Industrial/"+key);
                    text.Append("|").Append(key).Append("|");
                    if(data){var normalized=data.text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n").Trim();text.Append(System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))));}
                    else text.Append("missing");
                }
                return sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
            }
        }
        void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            bool same=request.Payload!=null && request.Payload.Length==fingerprint.Length+CrestTalentProfile.PayloadBytes;
            if(same)for(int i=0;i<fingerprint.Length;i++)if(request.Payload[i]!=fingerprint[i]){same=false;break;}
            int role=-1,level=0;ulong build=0;
            bool validBuild=same && CrestTalentProfile.TryReadPayload(request.Payload,fingerprint.Length,out role,out level,out build);
            bool room=admitted.Count<Mathf.Clamp(CrestData.Load("config/network.json")["maxPlayers"].I(4),1,4);
            var activeSession=CrestSession.Instance;
            bool localHost=request.ClientNetworkId==NetworkManager.ServerClientId;
            bool open=lobbyHost && !lobbyLocked;
            // Keep the existing campaign and Lab entry points; survival never accepts a new
            // player after the lobby is locked (no fresh inventory/XP via reconnect).
            bool direct=!lobbyHost && (localHost || (activeSession && activeSession.IsSpawned && activeSession.Ready && activeSession.Campaign));
            bool allowed=(open || direct)&&(!CrestClassLab.Active||localHost);
            response.Approved=same && validBuild && room && allowed && (!CrestAILab.Current || admitted.Count==0);
            response.CreatePlayerObject=response.Approved && !open;
            response.Pending=false;
            response.Position=(activeSession && activeSession.Ready?CrestMap.Start:Vector3.up)+Vector3.right*(request.ClientNetworkId%4)*1.1f;
            response.Reason=!same?"Разные версии игры или JSON баланса":!validBuild?"Неверный класс, уровень или боевой билд":!room?"Сессия заполнена (4 игрока)":!allowed?"Матч уже начался. Дождитесь нового лобби.":"";
            if(response.Approved){
                admitted.Add(request.ClientNetworkId);
                if(open)lobbyMembers[request.ClientNetworkId]=new LobbyMember{Id=request.ClientNetworkId,Role=role,Level=level,Build=build,Ready=localHost};
            }
        }
        void Disconnected(ulong id){admitted.Remove(id);lobbyMembers.Remove(id);lobbySynced.Remove(id);if(!manager.IsServer || id==manager.LocalClientId){status="Отключено. "+manager.DisconnectReason;Debug.LogWarning("[SC] "+status);}}
        void OnDestroy(){SaveGain();AudioListener.volume=oldGain;hud.Dispose();if(manager){UnregisterLobby();manager.OnClientDisconnectCallback-=Disconnected;manager.OnClientConnectedCallback-=LobbyConnected;manager.ConnectionApprovalCallback-=Approve;}}
        void Host(bool campaign)
        {
            if(CrestClassLab.Active&&campaign){status="Class Lab: только локальное выживание";return;}
            if(!campaign && !CrestAILab.Current){OpenLobby();return;}
            ResetLobby();manager.NetworkConfig.ConnectionData=JoinPayload();
            if(campaign && continueCampaign)CrestCampaignSave.Load();else CrestCampaignSave.Pending=null;
            admitted.Clear();ushort port=(ushort)CrestData.Load("config/network.json")["port"].I(7777);manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",port,CrestAILab.Current?"127.0.0.1":"0.0.0.0");
            if(!manager.StartHost()){status="Не удалось запустить хост. Проверьте Console.";return;}
            var world=Instantiate(sessionPrefab).GetComponent<CrestSession>();world.Mode.Value=campaign?1:0;world.MapId.Value=campaign?0:selectedMap;world.DifficultyIndex.Value=difficulty;world.Mission.Value=campaign && continueCampaign?Mathf.Clamp(CrestCampaignSave.Pending!=null?CrestCampaignSave.Pending.mission:PlayerPrefs.GetInt("SectorCrestFullCampaign",0),0,CrestData.Load("config/modes/campaign.json").Items.Count-1):0;world.NetworkObject.Spawn();status=campaign?"Хост запущен":"Хост запущен · "+MapName(world.MapId.Value);
        }
        void Update()
        {
            LobbyTick();
            bool local=CrestPlayer.Local && CrestPlayer.Local.IsSpawned;if(menuCamera)menuCamera.enabled=!local;if(menuListener)menuListener.enabled=!local;
            if(dirty && Time.unscaledTime>=saveAt)SaveGain();
            if(Cursor.lockState==CursorLockMode.Locked)confirm=0;
            if(!manager.IsListening){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(!CrestAILab.Current)PlayTheme();else if(music.isPlaying)music.Stop();return;}
            if(local)PlayTrack();else if(!CrestAILab.Current)PlayTheme();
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
            if(battle && (player.InStore || Cursor.lockState==CursorLockMode.Locked)){hud.Draw(player,session);player.DrawField();return;}
            if(!battle){if(!player || busy){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}ArenaDrawMenu(busy);return;}
            if(battle){Cursor.visible=true;hud.Draw(player,session);}
            var matrix=GUI.matrix;var tint=GUI.color;var content=GUI.contentColor;
            try{
                Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.06f,.045f,.025f,battle?.76f:.98f));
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
        static readonly string[] Maps={"Литейный комбинат","Карантинный комплекс","Грузовой терминал"};
        static readonly string[] MapChoices={"Литейный","Карантин","Терминал"};
        static readonly string[] MapDescriptions={"Оборона · ворота · прорывы","Заражение · шлюзы · обходы","Контейнеры · мосты · подземный ход"};
        internal static string MapName(int id)=>Maps[Mathf.Clamp(id,0,Maps.Length-1)];
        static readonly Color Mint=new Color32(221,164,92,255),LightText=new Color32(192,182,157,255);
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
            Fill(r,primary?Mint:hover?new Color(.30f,.24f,.16f):new Color(.20f,.17f,.12f));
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
            SaveGain();confirm=0;arenaPage=0;operatorMenu=false;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            UnregisterLobby();if(manager.IsListening && !manager.ShutdownInProgress)manager.Shutdown();ResetLobby();
            status="СЕКТОР КРЕСТ · Unity";
            if(!quit)return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        void Panel(bool battle,bool busy){
            Fill(new Rect(0,0,464,battle?554:650),new Color(.12f,.10f,.075f,.99f));
            Fill(new Rect(0,0,464,3),Mint);
            Line(new Rect(30,18,404,45),"СЕКТОР КРЕСТ",31,Color.white);
            Line(new Rect(30,65,404,22),battle?(CrestSession.Instance.Campaign?"КАМПАНИЯ":MapName(CrestSession.Instance.MapId.Value).ToUpperInvariant()):operatorMenu?(maxPreview?"ПРИМЕРКА НАВЫКОВ  /  БОНУСЫ НЕ АКТИВНЫ":"БОЕВЫЕ НАВЫКИ"):"ВЫЖИВАНИЕ     /     1–4 ИГРОКА",14,Mint);
            if(busy){Line(new Rect(30,150,404,50),"Завершение сеанса…",18,LightText);return;}
            if(confirm!=0){
                Line(new Rect(30,130,404,44),confirm==1?"Выйти в главное меню?":"Закрыть игру?",22,Color.white);
                if(manager.IsHost)Line(new Rect(30,185,404,50),battle?"Вы хост. Бой завершится для всего отряда.":"Лобби будет закрыто для всего отряда.",16,LightText);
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
            }
            int offset=battle?0:96;
            Fill(new Rect(30,346+offset,404,1),new Color(.39f,.30f,.19f));
            Gain(366+offset,"Звуки",ref sfx);
            Gain(411+offset,"Музыка",ref musicVolume);
            if(Button(30,482+offset,404,"ВЫЙТИ ИЗ ИГРЫ"))confirm=2;
        }
    }
}

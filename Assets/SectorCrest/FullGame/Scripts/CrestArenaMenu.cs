using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace SectorCrest.FullGame
{
    // Visual layer only. Lobby/connection/role rules stay in CrestLobby and CrestField.
    public partial class CrestLauncher
    {
        const string ArenaRoot="SectorCrest/FullGame/ArenaUI/";
        static readonly Color ArenaGold=new Color32(221,164,92,255),ArenaInk=new Color32(26,20,13,255);
        static readonly Color ArenaText=new Color32(232,223,205,255),ArenaSoft=new Color32(192,182,157,255),ArenaDim=new Color32(137,128,108,255);
        static readonly Color ArenaBorder=new Color32(119,96,63,255),ArenaPlateColor=new Color32(44,37,29,255),ArenaDark=new Color32(32,27,20,255);
        static readonly Color[] ArenaBranches={new Color32(223,159,85,255),new Color32(158,184,94,255),new Color32(207,98,90,255)};
        static readonly string[] ArenaCallsigns={"Громовержец","Цитадель","Лазарь","Механик","Фантом","Катаклизм"};
        static readonly int[] ArenaClassIcons={0,13,10,5,1,8};
        Texture2D arenaBackground,arenaPlate,arenaHazard,arenaDisc,arenaRing,arenaLock,arenaBio,arenaStain;
        readonly Texture2D[] arenaIcons=new Texture2D[15];
        Font arenaRegular,arenaBold;
        GUIStyle arenaLabel,arenaInput;
        bool arenaLoaded;
        int arenaPage; // 0 main, 1 join, 2 campaign, 3 settings
        void LoadArenaSkin()
        {
            if(arenaLoaded)return;
            arenaLoaded=true;
            arenaBackground=Resources.Load<Texture2D>(ArenaRoot+"Background");
            arenaPlate=Resources.Load<Texture2D>(ArenaRoot+"Plate");
            arenaHazard=Resources.Load<Texture2D>(ArenaRoot+"Hazard");
            arenaDisc=Resources.Load<Texture2D>(ArenaRoot+"Disc");
            arenaRing=Resources.Load<Texture2D>(ArenaRoot+"Ring");
            arenaLock=Resources.Load<Texture2D>(ArenaRoot+"Lock");
            arenaBio=Resources.Load<Texture2D>(ArenaRoot+"Bio");
            arenaStain=Resources.Load<Texture2D>(ArenaRoot+"Stain");
            for(int i=0;i<arenaIcons.Length;i++)arenaIcons[i]=Resources.Load<Texture2D>(ArenaRoot+"Icon"+i.ToString("00"));
            arenaRegular=Resources.Load<Font>(ArenaRoot+"NotoSans-Regular");
            arenaBold=Resources.Load<Font>(ArenaRoot+"NotoSans-Bold");
            Debug.Log("[SC] Arena UI 0.8.1 · quarantine");
        }
        void ArenaImage(Rect r,Texture2D texture,Color color)
        {
            if(!texture)return;
            var old=GUI.color;GUI.color=color;GUI.DrawTexture(r,texture,ScaleMode.StretchToFill,true);GUI.color=old;
        }
        void ArenaSolid(Rect r,Color color)
        {
            var old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
        }
        void ArenaTextAt(Rect r,string value,int size,Color color,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft,bool wrap=false)
        {
            if(arenaLabel==null)arenaLabel=new GUIStyle(GUI.skin.label){padding=new RectOffset(),margin=new RectOffset(),richText=false};
            arenaLabel.font=bold?(arenaBold?arenaBold:GUI.skin.font):(arenaRegular?arenaRegular:GUI.skin.font);
            arenaLabel.fontStyle=bold && !arenaBold?FontStyle.Bold:FontStyle.Normal;
            arenaLabel.fontSize=size;arenaLabel.wordWrap=wrap;arenaLabel.alignment=anchor;
            arenaLabel.normal.textColor=color;GUI.Label(r,value,arenaLabel);
        }
        void ArenaStroke(Rect r,Color color,float width=1.5f)
        {
            ArenaSolid(new Rect(r.x,r.y,r.width,width),color);ArenaSolid(new Rect(r.x,r.yMax-width,r.width,width),color);
            ArenaSolid(new Rect(r.x,r.y,width,r.height),color);ArenaSolid(new Rect(r.xMax-width,r.y,width,r.height),color);
        }
        void ArenaCable(Vector2 a,Vector2 b,Color color,float width)
        {
            var diff=b-a;if(diff.sqrMagnitude<.01f)return;
            var old=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(diff.y,diff.x)*Mathf.Rad2Deg,a);
            ArenaSolid(new Rect(a.x,a.y-width*.5f,diff.magnitude,width),color);GUI.matrix=old;
        }
        void ArenaPlate(Rect r,bool bolts=true)
        {
            ArenaSolid(r,ArenaPlateColor);ArenaImage(r,arenaPlate,Color.white);ArenaStroke(r,ArenaBorder,2);
            ArenaStroke(new Rect(r.x+5,r.y+5,r.width-10,r.height-10),new Color32(53,45,33,255),1);
            if(!bolts)return;
            foreach(var p in new[]{new Vector2(r.x+12,r.y+12),new Vector2(r.xMax-12,r.y+12),new Vector2(r.x+12,r.yMax-12),new Vector2(r.xMax-12,r.yMax-12)}){
                ArenaImage(new Rect(p.x-5,p.y-5,10,10),arenaDisc,ArenaInk);
                ArenaImage(new Rect(p.x-5,p.y-5,10,10),arenaRing,ArenaBorder);
                ArenaCable(p+new Vector2(-3,3),p+new Vector2(3,-3),ArenaDim,1);
            }
        }
        bool ArenaButton(Rect r,string title,bool primary=false,bool chosen=false,bool allowed=true,int size=24)
        {
            bool old=GUI.enabled;bool active=allowed && old;GUI.enabled=active;
            bool hover=active && r.Contains(Event.current.mousePosition);
            Color fill=primary && active?ArenaGold:chosen?new Color32(69,52,30,255):new Color32(53,43,30,255);
            if(hover && !primary)fill=Color.Lerp(fill,ArenaGold,.16f);if(!active)fill=ArenaDark;
            ArenaSolid(r,fill);ArenaStroke(r,active && (chosen || primary || hover)?ArenaGold:ArenaBorder,chosen?2:1.5f);
            ArenaTextAt(r,title,size,!active?ArenaDim:primary?ArenaInk:ArenaText,true,TextAnchor.MiddleCenter);
            bool pressed=GUI.Button(r,GUIContent.none,GUIStyle.none);GUI.enabled=old;return pressed;
        }
        void ArenaLogo(float x,float y,float size)
        {
            var r=new Rect(x,y,size,size);ArenaSolid(r,ArenaDark);ArenaStroke(r,ArenaGold,2);
            ArenaSolid(new Rect(x+size*.39f,y+size*.15f,size*.22f,size*.7f),ArenaGold);
            ArenaSolid(new Rect(x+size*.15f,y+size*.39f,size*.7f,size*.22f),ArenaGold);
        }
        void ArenaBadge(Vector2 at,float radius,int icon,Color tint,bool lit=true)
        {
            Rect box=new Rect(at.x-radius,at.y-radius,radius*2,radius*2);
            if(arenaDisc)ArenaImage(box,arenaDisc,lit?new Color32(42,34,23,255):ArenaDark);
            else ArenaSolid(box,ArenaDark);
            if(arenaRing)ArenaImage(box,arenaRing,tint);else ArenaStroke(box,tint);
            var ir=new Rect(at.x-radius*.62f,at.y-radius*.62f,radius*1.24f,radius*1.24f);
            if(arenaIcons[Mathf.Clamp(icon,0,14)])ArenaImage(ir,arenaIcons[Mathf.Clamp(icon,0,14)],tint);
            else ArenaTextAt(ir,"+",Mathf.RoundToInt(radius),tint,true,TextAnchor.MiddleCenter);
        }
        void ArenaDrawMenu(bool busy)
        {
            LoadArenaSkin();EnsurePreviewDrafts();
            var matrix=GUI.matrix;var tint=GUI.color;var content=GUI.contentColor;var enabled=GUI.enabled;
            try{
                GUI.color=Color.white;GUI.contentColor=Color.white;
                ArenaSolid(new Rect(0,0,Screen.width,Screen.height),ArenaInk);
                float scale=Mathf.Max(.01f,Mathf.Min(Screen.width/1920f,Screen.height/1080f));
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3((Screen.width-1920*scale)*.5f,(Screen.height-1080*scale)*.5f,0),Quaternion.identity,Vector3.one*scale);
                ArenaImage(new Rect(0,0,1920,1080),arenaBackground,Color.white);
                if(!busy && Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape){
                    if(confirm!=0)confirm=0;
                    else if(manager.IsListening)confirm=1;
                    else if(operatorMenu)operatorMenu=false;
                    else if(arenaPage!=0)arenaPage=0;
                    else confirm=2;
                    GUI.FocusControl(null);Event.current.Use();return;
                }
                if(busy){ArenaDialog("Завершение сеанса…");return;}
                if(confirm!=0){
                    ArenaDialog(confirm==2?"Закрыть игру?":"Покинуть лобби?");
                    if(manager.IsHost)ArenaTextAt(new Rect(570,450,780,58),"Лобби будет закрыто для всего отряда.",24,ArenaSoft,false,TextAnchor.MiddleCenter);
                    if(ArenaButton(new Rect(620,560,325,70),"ОТМЕНА",true)){confirm=0;return;}
                    if(ArenaButton(new Rect(975,560,325,70),"ВЫЙТИ")){Leave(confirm==2);return;}
                    return;
                }
                if(manager.IsListening){ArenaLobbyScreen();return;}
                if(operatorMenu){OperatorPanel();return;}
                switch(arenaPage){
                    case 1:ArenaJoinScreen();break;
                    case 2:ArenaCampaignScreen();break;
                    case 3:ArenaSettingsScreen();break;
                    default:ArenaHomeScreen();break;
                }
            }finally{GUI.matrix=matrix;GUI.color=tint;GUI.contentColor=content;GUI.enabled=enabled;}
        }
        void ArenaDialog(string title)
        {
            ArenaPlate(new Rect(520,305,880,420));
            ArenaTextAt(new Rect(570,350,780,90),title,38,ArenaText,true,TextAnchor.MiddleCenter,true);
        }
        void ArenaHomeScreen()
        {
            ArenaPlate(new Rect(40,40,1840,1000));ArenaImage(new Rect(58,56,460,14),arenaHazard,Color.white);
            ArenaImage(new Rect(1548,1009,310,14),arenaHazard,Color.white);
            ArenaPlate(new Rect(90,104,794,864));ArenaPlate(new Rect(909,104,921,864));
            ArenaLogo(132,157,120);
            ArenaTextAt(new Rect(285,140,540,84),"СЕКТОР",56,ArenaText,true);
            ArenaTextAt(new Rect(285,215,540,89),"КРЕСТ",68,ArenaText,true);
            ArenaSolid(new Rect(132,320,709,2),ArenaBorder);
            string[] items={"СОЗДАТЬ ЛОББИ","ПОДКЛЮЧИТЬСЯ","КАМПАНИЯ","НАСТРОЙКИ","ВЫХОД"};
            for(int i=0;i<items.Length;i++){
                if(!ArenaButton(new Rect(132,357+i*103,709,77),items[i],i==0))continue;
                if(i==0){OpenLobby();return;}if(i==4){confirm=2;return;}arenaPage=i;GUI.FocusControl(null);return;
            }
            ArenaTextAt(new Rect(132,870,708,64),status=="СЕКТОР КРЕСТ · Unity"?"":status,20,ArenaSoft,false,TextAnchor.MiddleLeft,true);
            ArenaTextAt(new Rect(956,145,827,42),CrestClassLab.Active?"CLASS LAB · ТЕСТОВЫЙ ПРОФИЛЬ":"ОПЕРАТИВНИК",19,ArenaSoft,true);
            ArenaTextAt(new Rect(956,190,827,62),RoleNames[roleChoice].ToUpperInvariant(),42,ArenaText,true);
            ArenaTextAt(new Rect(956,252,827,40),CrestClassLab.Active?"Тестовый уровень "+CrestClassLab.Level+"  •  XP НЕ СОХРАНЯЕТСЯ":"Уровень "+CrestTalentProfile.Rank(roleChoice)+"  •  "+(CrestTalentProfile.XpForNext(roleChoice)==0?"Максимум":CrestTalentProfile.XpIntoRank(roleChoice)+" / "+CrestTalentProfile.XpForNext(roleChoice)+" XP"),22,ArenaGold,true);
            ArenaSolid(new Rect(956,306,826,2),ArenaBorder);
            Vector2 core=new Vector2(1370,528);
            foreach(float radius in new[]{197f,160f})ArenaImage(new Rect(core.x-radius,core.y-radius,2*radius,2*radius),arenaRing,new Color32(95,75,42,90));
            ArenaBadge(core,120,ArenaClassIcons[roleChoice],ArenaGold);
            ArenaTextAt(new Rect(956,667,826,52),ArenaCallsigns[roleChoice].ToUpperInvariant(),25,ArenaText,true,TextAnchor.MiddleCenter);
            ArenaImage(new Rect(1710,364,78,78),arenaBio,new Color32(115,89,44,125));
            if(CrestClassLab.Active){ArenaTextAt(new Rect(956,763,826,74),"Тестовый билд: редактировать через меню Class Lab",24,ArenaGold,true);return;}
            if(ArenaButton(new Rect(956,763,826,74),"ОПЕРАТИВНИКИ И НАВЫКИ",true)){operatorMenu=true;return;}
            ArenaTextAt(new Rect(956,857,410,40),"Выбранный билд",20,ArenaSoft);
            ArenaTextAt(new Rect(1350,857,432,40),"Билд "+(CrestTalentProfile.SelectedSlot(roleChoice)+1),20,ArenaText,true,TextAnchor.MiddleRight);
            ArenaTextAt(new Rect(956,900,410,40),"Свободные очки",19,ArenaSoft);
            ArenaTextAt(new Rect(1350,900,432,40),LiveFree(roleChoice).ToString(),24,ArenaGold,true,TextAnchor.MiddleRight);
        }
        void ArenaSection(string title)
        {
            ArenaPlate(new Rect(300,130,1320,820));
            ArenaLogo(350,170,76);
            ArenaTextAt(new Rect(452,164,1110,92),title,41,ArenaText,true);
            ArenaImage(new Rect(1250,151,330,13),arenaHazard,Color.white);
        }
        void ArenaJoinScreen()
        {
            ArenaSection("ПОДКЛЮЧИТЬСЯ");
            ArenaTextAt(new Rect(392,325,1110,51),"IP хоста",25,ArenaSoft,true);
            if(arenaInput==null){
                arenaInput=new GUIStyle(GUI.skin.textField){font=arenaRegular?arenaRegular:GUI.skin.font,fontSize=30,padding=new RectOffset(16,16,10,10)};
                arenaInput.normal.textColor=ArenaText;arenaInput.focused.textColor=ArenaText;arenaInput.hover.textColor=ArenaText;
            }
            ArenaSolid(new Rect(392,383,1136,70),ArenaDark);GUI.SetNextControlName("HostAddress");
            ip=GUI.TextField(new Rect(392,383,1136,70),ip,64,arenaInput);
            ArenaTextAt(new Rect(392,478,1136,66),status=="СЕКТОР КРЕСТ · Unity"?"IPv4 или IPv4:порт. "+RoleNames[roleChoice]+" · ур. "+CrestTalentProfile.Rank(roleChoice):status,22,ArenaSoft,false,TextAnchor.MiddleLeft,true);
            if(ArenaButton(new Rect(392,580,1136,76),"ПОДКЛЮЧИТЬСЯ",true)){ConnectArenaClient();return;}
            if(ArenaButton(new Rect(392,780,350,70),"НАЗАД")){arenaPage=0;GUI.FocusControl(null);}
        }
        void ConnectArenaClient()
        {
            if(CrestClassLab.Active){status="CLASS LAB · подключение запрещено";return;}
            if(string.IsNullOrWhiteSpace(ip)){status="Введите IP хоста";return;}
            var parts=ip.Trim().Split(':');
            ushort port=(ushort)CrestData.Load("config/network.json")["port"].I(7777);
            if(parts.Length>2 || (parts.Length==2 && (!ushort.TryParse(parts[1],out port)||port==0)) ||
                !System.Net.IPAddress.TryParse(parts[0].Trim(),out var address) || address.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork){status="Введите IPv4 или IPv4:порт";return;}
            CrestCampaignSave.Pending=null;ResetLobby();manager.NetworkConfig.ConnectionData=JoinPayload();
            manager.GetComponent<UnityTransport>().SetConnectionData(address.ToString(),port);
            if(manager.StartClient()){RegisterLobby();status="Подключение…";}else status="Ошибка запуска клиента";
        }
        void ArenaCampaignScreen()
        {
            ArenaSection("КАМПАНИЯ");
            ArenaTextAt(new Rect(392,315,1136,48),"Сложность",25,ArenaSoft,true);
            for(int i=0;i<3;i++)if(ArenaButton(new Rect(392+i*384,380,368,65),Levels[i],false,i==difficulty))difficulty=i;
            bool next=ArenaButton(new Rect(392,490,1136,65),continueCampaign?"Продолжить сохранение":"Новая кампания",false,continueCampaign);
            if(next)continueCampaign=!continueCampaign;
            if(ArenaButton(new Rect(392,600,1136,75),"НАЧАТЬ",true)){Host(true);return;}
            if(ArenaButton(new Rect(392,780,350,70),"НАЗАД"))arenaPage=0;
        }
        void ArenaGain(float y,string title,ref float value)
        {
            ArenaTextAt(new Rect(392,y,280,52),title,28,ArenaText,true);
            var next=GUI.HorizontalSlider(new Rect(700,y+17,640,35),value,0,1);
            if(next!=value){value=next;ApplyGain();dirty=true;saveAt=Time.unscaledTime+.5f;}
            ArenaTextAt(new Rect(1356,y,172,52),Mathf.RoundToInt(value*100)+"%",25,ArenaGold,true,TextAnchor.MiddleRight);
        }
        void ArenaSettingsScreen()
        {
            ArenaSection("НАСТРОЙКИ");ArenaGain(360,"Звуки",ref sfx);ArenaGain(510,"Музыка",ref musicVolume);
            if(ArenaButton(new Rect(392,780,350,70),"НАЗАД")){SaveGain();arenaPage=0;}
        }
        void ArenaLobbyScreen()
        {
            bool host=manager.IsHost && lobbyHost;ArenaSection("ЛОББИ");
            if(!host && !lobbyReceived){
                ArenaTextAt(new Rect(392,365,1136,90),"Подключение к хосту…",33,ArenaText,true,TextAnchor.MiddleCenter);
                if(ArenaButton(new Rect(760,590,400,70),"ОТМЕНИТЬ"))Leave(false);return;
            }
            var list=host?ConnectedLobby():lobbyView;bool edit=host && !lobbyLocked;
            ArenaTextAt(new Rect(355,278,710,45),"Карта",23,ArenaSoft,true);
            for(int i=0;i<3;i++)if(ArenaButton(new Rect(355+i*232,330,220,68),MapChoices[i],false,selectedMap==i,edit,20) && selectedMap!=i){selectedMap=i;LobbySettingsChanged();}
            ArenaTextAt(new Rect(355,418,710,52),MapName(selectedMap),27,ArenaText,true);
            ArenaTextAt(new Rect(355,473,710,55),MapDescriptions[selectedMap],20,ArenaSoft,false,TextAnchor.MiddleLeft,true);
            ArenaTextAt(new Rect(355,552,710,45),"Сложность",23,ArenaSoft,true);
            for(int i=0;i<3;i++)if(ArenaButton(new Rect(355+i*232,604,220,60),Levels[i],false,difficulty==i,edit,20) && difficulty!=i){difficulty=i;LobbySettingsChanged();}
            ArenaTextAt(new Rect(1090,278,472,45),"ОТРЯД   "+list.Count+" / 4",23,ArenaGold,true);
            bool myReady=false;
            for(int i=0;i<4;i++){
                Rect row=new Rect(1090,330+i*88,472,76);ArenaSolid(row,ArenaDark);ArenaStroke(row,ArenaBorder);
                if(i>=list.Count){ArenaTextAt(new Rect(row.x+18,row.y,430,76),"Свободное место",21,ArenaDim);continue;}
                var member=list[i];bool local=member.Id==manager.LocalClientId;if(local)myReady=member.Ready;
                ArenaTextAt(new Rect(row.x+16,row.y+7,280,32),RoleNames[member.Role]+" · ур. "+member.Level,22,ArenaText,true);
                ArenaTextAt(new Rect(row.x+16,row.y+39,280,28),(member.Id==NetworkManager.ServerClientId?"Хост":"Боец "+member.Id)+(local?" (вы)":""),17,ArenaSoft);
                ArenaTextAt(new Rect(row.x+307,row.y,148,76),member.Ready?"ГОТОВ":"ЖДЁМ",19,member.Ready?ArenaBranches[1]:ArenaDim,true,TextAnchor.MiddleRight);
            }
            ArenaTextAt(new Rect(355,690,710,52),status.StartsWith("Ошибка") || status.StartsWith("Отсутствует")?status:(host?"Все бойцы должны быть готовы.":"Карту и сложность выбирает хост."),20,ArenaSoft,false,TextAnchor.MiddleLeft,true);
            if(host){
                if(ArenaButton(new Rect(355,780,710,70),"НАЧАТЬ МАТЧ",true,false,CanLaunch(list)))LaunchLobby();
            }else if(ArenaButton(new Rect(355,780,710,70),myReady?"ОТМЕНИТЬ ГОТОВНОСТЬ":"ГОТОВ",true))SetReady(!myReady);
            if(ArenaButton(new Rect(1090,780,472,70),"ПОКИНУТЬ ЛОББИ")){if(host)confirm=1;else Leave(false);}
        }
    }
}

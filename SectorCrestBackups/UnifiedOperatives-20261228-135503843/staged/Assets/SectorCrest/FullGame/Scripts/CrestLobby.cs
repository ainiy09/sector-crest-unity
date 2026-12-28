using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SectorCrest.FullGame
{
    // Lobby is a connection-only phase. No arena, player object or wave clock exists until Start.
    public partial class CrestLauncher
    {
        const string LobbySnapshot="SC.Lobby.v2.Snapshot",LobbyReady="SC.Lobby.v2.Ready";
        sealed class LobbyMember
        {
            public ulong Id;public int Role,Level;public ulong Build;public bool Ready;
        }
        readonly Dictionary<ulong,LobbyMember> lobbyMembers=new Dictionary<ulong,LobbyMember>();
        readonly HashSet<ulong> lobbySynced=new HashSet<ulong>();
        readonly List<LobbyMember> lobbyView=new List<LobbyMember>();
        bool lobbyHost,lobbyLocked,lobbyReceived,lobbyHandlers,operatorMenu;
        int roleChoice,branchChoice;
        uint lobbyRevision;
        float lobbyNextSnapshot;
        const string RoleKey="SC.Menu.Role";
        static readonly string[] RoleNames={"Штурмовик","Бастион","Медик","Инженер","Призрак","Подрывник"};
        static readonly string[] RoleInfo={"110 HP / 25 броня / 100% скорость / Форсаж","150 HP / 75 броня / 85% скорость / Таран","100 HP / 20 броня / 105% скорость / Биополе","100 HP / 40 броня / 95% скорость / Турель","80 HP / 15 броня / 120% скорость / Сдвиг","120 HP / 40 броня / 95% скорость / Кассета"};

        byte[] JoinPayload()
        {
            var bytes=new byte[fingerprint.Length+CrestTalentProfile.PayloadBytes];
            System.Array.Copy(fingerprint,bytes,fingerprint.Length);
            int role=CrestClassLab.Active?CrestClassLab.Role:roleChoice;int level=CrestClassLab.Active?CrestClassLab.Level:CrestTalentProfile.Rank(role);ulong build=CrestClassLab.Active?CrestClassLab.Build:CrestTalentProfile.Selected(role);
            CrestTalentProfile.WritePayload(bytes,fingerprint.Length,role,level,build);
            return bytes;
        }
        void ResetLobby()
        {
            lobbyMembers.Clear();lobbyView.Clear();lobbySynced.Clear();lobbyHost=false;lobbyLocked=false;lobbyReceived=false;
            lobbyHandlers=false;lobbyRevision=0;lobbyNextSnapshot=0;
        }
        void RegisterLobby()
        {
            if(lobbyHandlers || manager.CustomMessagingManager==null)return;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(LobbySnapshot,ReceiveSnapshot);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(LobbyReady,ReceiveReady);
            lobbyHandlers=true;
        }
        void UnregisterLobby()
        {
            if(!lobbyHandlers)return;
            var messaging=manager.CustomMessagingManager;
            if(messaging!=null){messaging.UnregisterNamedMessageHandler(LobbySnapshot);messaging.UnregisterNamedMessageHandler(LobbyReady);}
            lobbyHandlers=false;
        }
        void OpenLobby()
        {
            ResetLobby();admitted.Clear();lobbyHost=true;lobbyRevision=1;
            CrestCampaignSave.Pending=null;
            manager.NetworkConfig.ConnectionData=JoinPayload();
            ushort port=(ushort)CrestData.Load("config/network.json")["port"].I(7777);
            manager.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>().SetConnectionData("127.0.0.1",port,CrestClassLab.Active?"127.0.0.1":"0.0.0.0");
            if(!manager.StartHost()){ResetLobby();status="Не удалось создать лобби. Проверьте порт и Console.";return;}
            // A local host may be approved internally before the connect callback.
            ulong host=NetworkManager.ServerClientId;admitted.Add(host);lobbySynced.Add(host);
            // Even if NGO did not invoke local-host approval, use the same validated payload.
            if(!CrestTalentProfile.TryReadPayload(manager.NetworkConfig.ConnectionData,fingerprint.Length,out int localRole,out int localLevel,out ulong localBuild)){
                manager.Shutdown();ResetLobby();status="Некорректный боевой билд хоста";return;
            }
            lobbyMembers[host]=new LobbyMember{Id=host,Role=localRole,Level=localLevel,Build=localBuild,Ready=true};
            RegisterLobby();status=CrestClassLab.Active?"CLASS LAB · профиль тестовый · только локально":"Лобби создано. Передайте IP хоста друзьям.";
        }
        void LobbyConnected(ulong id){if(lobbyHost && !lobbyLocked && manager.IsHost)lobbySynced.Add(id);}
        void LobbyTick()
        {
            if(!manager.IsListening){if(lobbyHandlers)UnregisterLobby();if(lobbyHost || lobbyReceived || lobbyMembers.Count>0)ResetLobby();return;}
            if(!lobbyHandlers && !CrestAILab.Current && !CrestPlayer.Local && !manager.ShutdownInProgress)RegisterLobby();
            if(manager.ShutdownInProgress || !lobbyHost || lobbyLocked || !manager.IsHost)return;
            if(Time.unscaledTime<lobbyNextSnapshot)return;
            lobbyNextSnapshot=Time.unscaledTime+.5f;BroadcastLobby();
        }
        List<LobbyMember> ConnectedLobby()
        {
            var list=new List<LobbyMember>();
            foreach(ulong id in manager.ConnectedClientsIds)
                if(lobbySynced.Contains(id) && lobbyMembers.TryGetValue(id,out var member))list.Add(member);
            list.Sort((a,b)=>a.Id.CompareTo(b.Id));
            return list;
        }
        void BroadcastLobby()
        {
            if(!lobbyHost || lobbyLocked || !manager.IsHost || manager.ShutdownInProgress || !lobbyHandlers)return;
            var list=ConnectedLobby();
            using(var writer=new FastBufferWriter(128,Allocator.Temp))
            {
                writer.WriteValueSafe(lobbyRevision);
                writer.WriteValueSafe((byte)selectedMap);writer.WriteValueSafe((byte)difficulty);
                writer.WriteValueSafe((byte)list.Count);
                foreach(var member in list){writer.WriteValueSafe(member.Id);writer.WriteValueSafe((byte)member.Role);writer.WriteValueSafe((byte)member.Level);writer.WriteValueSafe(member.Build);writer.WriteValueSafe((byte)(member.Ready?1:0));}
                foreach(var member in list)if(member.Id!=NetworkManager.ServerClientId)
                    manager.CustomMessagingManager.SendNamedMessage(LobbySnapshot,member.Id,writer,NetworkDelivery.ReliableSequenced);
            }
        }
        void ReceiveSnapshot(ulong sender,FastBufferReader reader)
        {
            int remaining=reader.Length-reader.Position;
            if(sender!=NetworkManager.ServerClientId || manager.IsServer || !manager.IsListening || remaining<7)return;
            reader.ReadValueSafe(out uint revision);reader.ReadValueSafe(out byte map);reader.ReadValueSafe(out byte level);reader.ReadValueSafe(out byte count);
            if(map>=Maps.Length || level>=Levels.Length || count>4 || remaining!=7+19*count)return;
            var list=new List<LobbyMember>();
            var ids=new HashSet<ulong>();
            for(int i=0;i<count;i++){
                reader.ReadValueSafe(out ulong id);reader.ReadValueSafe(out byte role);reader.ReadValueSafe(out byte memberLevel);
                reader.ReadValueSafe(out ulong build);reader.ReadValueSafe(out byte ready);
                if(!CrestTalentProfile.Valid(role,memberLevel,build) || ready>1 || !ids.Add(id))return;
                list.Add(new LobbyMember{Id=id,Role=role,Level=memberLevel,Build=build,Ready=ready==1});
            }
            lobbyRevision=revision;selectedMap=map;difficulty=level;lobbyReceived=true;lobbyView.Clear();lobbyView.AddRange(list);
        }
        void ReceiveReady(ulong sender,FastBufferReader reader)
        {
            if(!manager.IsHost || !lobbyHost || lobbyLocked || sender==NetworkManager.ServerClientId || reader.Length-reader.Position!=5 ||
                !lobbyMembers.TryGetValue(sender,out var member) || !lobbySynced.Contains(sender) || !manager.ConnectedClients.ContainsKey(sender))return;
            reader.ReadValueSafe(out uint revision);reader.ReadValueSafe(out byte ready);
            if(revision!=lobbyRevision || ready>1)return;
            member.Ready=ready==1;BroadcastLobby();
        }
        void SetReady(bool ready)
        {
            if(manager.IsHost || !manager.IsConnectedClient || !lobbyReceived)return;
            using(var writer=new FastBufferWriter(5,Allocator.Temp)){
                writer.WriteValueSafe(lobbyRevision);writer.WriteValueSafe((byte)(ready?1:0));
                manager.CustomMessagingManager.SendNamedMessage(LobbyReady,NetworkManager.ServerClientId,writer,NetworkDelivery.ReliableSequenced);
            }
        }
        void LobbySettingsChanged()
        {
            lobbyRevision++;
            foreach(var member in lobbyMembers.Values)member.Ready=member.Id==NetworkManager.ServerClientId;
            PlayerPrefs.SetInt(MapKey,selectedMap);PlayerPrefs.Save();BroadcastLobby();
        }
        bool CanLaunch(List<LobbyMember> list)
        {
            if(!manager.IsHost || !lobbyHost || lobbyLocked || manager.ShutdownInProgress ||
                list.Count<1 || list.Count!=admitted.Count || list.Count!=manager.ConnectedClientsIds.Count)return false;
            foreach(var member in list)if(!member.Ready || !CrestTalentProfile.Valid(member.Role,member.Level,member.Build))return false;
            return true;
        }
        void LaunchLobby()
        {
            var list=ConnectedLobby();if(!CanLaunch(list))return;
            var prefab=manager.NetworkConfig.PlayerPrefab;
            if(!prefab || !prefab.GetComponent<CrestPlayer>() || !prefab.GetComponent<NetworkObject>() || !sessionPrefab || !sessionPrefab.GetComponent<CrestSession>()){status="Отсутствует префаб игрока или сессии.";return;}
            lobbyLocked=true; // reject new joins before any world creation
            try{
                var world=Instantiate(sessionPrefab).GetComponent<CrestSession>();
                world.Mode.Value=0;world.MapId.Value=selectedMap;world.DifficultyIndex.Value=difficulty;world.NetworkObject.Spawn();
                if(!world.Ready)throw new System.InvalidOperationException("Arena not ready");
                for(int i=0;i<list.Count;i++){
                    var member=list[i];
                    if(!manager.ConnectedClients.ContainsKey(member.Id))continue;
                    var obj=Instantiate(prefab,CrestMap.Start+Vector3.right*i*1.1f,Quaternion.identity);
                    var player=obj.GetComponent<CrestPlayer>();player.Role.Value=member.Role;
                    // Career build is immutable for this match and authority lives on the server.
                    player.TalentLevel.Value=member.Level;player.TalentBuild.Value=member.Build;
                    player.NetworkObject.SpawnAsPlayerObject(member.Id,true);
                    if(!player.IsSpawned)throw new System.InvalidOperationException("Player spawn failed");
                }
                status="Матч запущен · "+MapName(selectedMap);
            }catch(System.Exception ex){
                Debug.LogException(ex);status="Ошибка запуска карты. Проверьте Console.";manager.Shutdown();
            }
        }
        void LobbyPanel()
        {
            bool host=manager.IsHost && lobbyHost;
            if(!host && !lobbyReceived){Line(new Rect(30,120,404,58),"Подключение к хосту…",19,LightText);if(Button(30,195,404,"ОТМЕНИТЬ"))Leave(false);return;}
            Line(new Rect(30,95,404,25),host?"ВЫ ХОСТ  /  НАСТРОЙКИ МАТЧА":"ЛОББИ  /  НАСТРОЙКИ ХОСТА",15,Mint);
            bool original=GUI.enabled;GUI.enabled=original && host && !lobbyLocked;
            for(int i=0;i<3;i++)if(Button(30+i*137,124,130,Levels[i],false,i==difficulty) && i!=difficulty){difficulty=i;LobbySettingsChanged();}
            for(int i=0;i<3;i++)if(Button(30+i*137,173,130,MapChoices[i],false,i==selectedMap) && i!=selectedMap){selectedMap=i;LobbySettingsChanged();}
            GUI.enabled=original;
            Line(new Rect(30,216,404,36),MapName(selectedMap)+" · "+MapDescriptions[selectedMap],13,LightText);
            var list=host?ConnectedLobby():lobbyView;
            Line(new Rect(30,258,404,26),"ОТРЯД   "+list.Count+" / 4",16,Mint);
            bool myReady=false;
            for(int i=0;i<4;i++){
                int y=292+i*42;
                Fill(new Rect(30,y,404,38),new Color(.075f,.13f,.17f));
                if(i>=list.Count){Line(new Rect(43,y,378,38),"Свободное место",14,LightText);continue;}
                var m=list[i];bool local=m.Id==manager.LocalClientId;
                if(local)myReady=m.Ready;
                string who=m.Id==NetworkManager.ServerClientId?"Хост":("Боец "+m.Id);
                Line(new Rect(42,y,300,38),who+(local?" (вы)":"")+"  /  "+RoleNames[m.Role]+" · ур. "+m.Level,14,Color.white);
                Line(new Rect(330,y,95,38),m.Ready?"ГОТОВ":"ЖДЁМ",13,m.Ready?Mint:LightText,TextAnchor.MiddleRight);
            }
            if(host){
                GUI.enabled=original && CanLaunch(list);
                if(Button(30,474,404,"НАЧАТЬ МАТЧ",true))LaunchLobby();
                GUI.enabled=original;
                Line(new Rect(30,518,404,38),status.StartsWith("Ошибка") || status.StartsWith("Отсутствует")?status:"Можно стартовать одному. Все подключённые бойцы должны быть готовы.",13,LightText);
            }else{
                if(Button(30,474,404,myReady?"ОТМЕНИТЬ ГОТОВНОСТЬ":"ГОТОВ",true))SetReady(!myReady);
                Line(new Rect(30,518,404,36),"Класс выбран в главном меню. Карту и сложность задаёт хост.",13,LightText);
            }
            if(Button(30,565,404,"ПОКИНУТЬ ЛОББИ")){if(host)confirm=1;else Leave(false);}
        }
    }
}

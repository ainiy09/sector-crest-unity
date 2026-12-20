using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
namespace SectorCrest.FullGame
{
    public class CrestSession:NetworkBehaviour
    {
        public static CrestSession Instance;
        public GameObject enemyPrefab;
        public NetworkVariable<int> Mode=new NetworkVariable<int>(0),Mission=new NetworkVariable<int>(0),Wave=new NetworkVariable<int>(0),Phase=new NetworkVariable<int>(1),Task=new NetworkVariable<int>(0),Spawned=new NetworkVariable<int>(0),Total=new NetworkVariable<int>(36),Kills=new NetworkVariable<int>(0),DifficultyIndex=new NetworkVariable<int>(1);
        public NetworkVariable<float> Clock=new NetworkVariable<float>(0),Hold=new NetworkVariable<float>(0),SirenUntil=new NetworkVariable<float>(0),SirenCooldown=new NetworkVariable<float>(0);
        public static Vector3 Siren=>CrestMap.Beacon;
        public bool SirenActive=>!Campaign && SirenUntil.Value>Clock.Value;
        public NetworkList<int> Pickups;
        void Awake(){Pickups=new NetworkList<int>();}
        public bool Ready{get;private set;}public bool Campaign=>Mode.Value==1;
        public J Difficulty=>CrestData.Load("config/modes/difficulties.json")[DifficultyIndex.Value==0?"easy":DifficultyIndex.Value==2?"hard":"normal"];
        public J Plan=>CrestData.Load("config/modes/campaign.json")[Mission.Value];
        int bossKind=-1;float bossHP;
        float nextSpawn,nextLoot,nextUpgrade,breakUntil,clockAt,startTime;int patrolSpawned,shovnikCycle,formerCounter;bool bossSpawned;
        readonly List<KeyValuePair<int,float>> defeated=new List<KeyValuePair<int,float>>();CrestEnemy activeBoss;
        readonly Dictionary<int,GameObject> visuals=new Dictionary<int,GameObject>();readonly Dictionary<int,int> visualStates=new Dictionary<int,int>();
        public override void OnNetworkSpawn()
        {
            Instance=this;if(CrestPhysicsLab.Current){Ready=true;return;}Mission.OnValueChanged+=MissionChanged;BuildLevel();startTime=Time.time;nextLoot=Time.time+30;nextUpgrade=Time.time+65;
            if(IsServer)
            {
                Begin();
                if(Campaign && CrestCampaignSave.Pending!=null && CrestCampaignSave.Pending.mission==Mission.Value)
                {
                    var save=CrestCampaignSave.Pending;Clock.Value=save.elapsed;startTime=Time.time-save.elapsed;Kills.Value=save.kills;Task.Value=Mathf.Clamp(save.task,0,CrestMap.Terminals.Count);Hold.Value=Mathf.Max(0,save.hold);
                    if(Task.Value>=CrestMap.Terminals.Count)Phase.Value=7;
                    else if(save.phase==6){Phase.Value=6;Total.Value=Mathf.RoundToInt(Plan["counts"][Task.Value].F(20)*Difficulty["count"].F(1));Spawned.Value=0;}
                    else if(save.phase==2){SpawnBoss(Plan["boss"].S());Phase.Value=2;bossSpawned=true;}
                    else Phase.Value=5;
                    foreach(var player in CrestPlayer.All)CrestCampaignSave.RestorePlayer(player);
                }
                FillLoot();
            }
        }
        public override void OnNetworkDespawn(){Mission.OnValueChanged-=MissionChanged;if(Instance==this)Instance=null;if(CrestMap.Root){CrestMap.Root.SetActive(false);Destroy(CrestMap.Root);}}
        void MissionChanged(int oldValue,int newValue){BuildLevel();}
        void BuildLevel()
        {Ready=false;visuals.Clear();visualStates.Clear();CrestMap.Build(Campaign,Mission.Value,IsServer);Ready=true;}
        void Begin()
        {
            Spawned.Value=0;Task.Value=0;Hold.Value=0;patrolSpawned=0;bossSpawned=false;nextSpawn=Time.time+1;
            Phase.Value=Campaign?5:1;
            Total.Value=Mathf.RoundToInt((Campaign?Plan["patrol"].F(8):CrestData.Load("config/modes/waves.json")[Wave.Value]["count"].F(36))*Difficulty["count"].F(1));
            if(Campaign || Wave.Value==0)foreach(var p in CrestPlayer.All)if(p.IsSpawned)p.TeleportRpc(CrestMap.Start+Vector3.right*(p.OwnerClientId%4)*1.1f);
        }
        int AliveCount(){int n=0;foreach(var e in CrestEnemy.All)if(e && e.Alive)n++;return n;}
        void Update()
        {
            if(CrestPhysicsLab.Current || !IsSpawned || !Ready)return;ShowLoot();if(!IsServer || CrestAILab.Current)return;
            if(Time.time>=clockAt){Clock.Value=Time.time-startTime;clockAt=Time.time+0.2f;}
            if(Phase.Value==4)return;
            if(Time.time>=nextLoot){FillLoot();nextLoot=Time.time+30;}
            if(!Campaign && Time.time>=nextUpgrade){SpawnUpgrade();nextUpgrade=Time.time+Random.Range(55,80);}
            CollectLoot();
            int alive=AliveCount(),cap=Mathf.Clamp(CrestData.Load("config/network.json")["maxAlive"].I(40),8,120);
            if(Campaign)
            {
                if(Phase.Value==5 && patrolSpawned<Plan["patrol"].I(8) && Time.time>=nextSpawn && alive<cap){SpawnRegular();patrolSpawned++;nextSpawn=Time.time+0.45f;}
                if(Phase.Value==6)
                {
                    if(Hold.Value>0 && Task.Value<CrestMap.Terminals.Count){foreach(var p in CrestPlayer.All)if(p.Alive && Vector3.Distance(p.transform.position,CrestMap.Terminals[Task.Value])<9){Hold.Value=Mathf.Max(0,Hold.Value-Time.deltaTime);break;}}
                    if(Spawned.Value<Total.Value && alive<cap && Time.time>=nextSpawn){SpawnRegular();Spawned.Value++;nextSpawn=Time.time+Plan["delay"].F(0.6f);}
                    if(Spawned.Value>=Total.Value && alive==0 && Hold.Value<=0)
                    {
                        string boss=Plan["boss"].S();
                        if(Task.Value==CrestMap.Terminals.Count-1 && boss!="" && !bossSpawned){bossSpawned=true;SpawnBoss(boss);Phase.Value=2;}else AdvanceTask();
                    }
                }
                if(Phase.Value==2 && alive==0)AdvanceTask();
                return;
            }
            var wave=CrestData.Load("config/modes/waves.json")[Wave.Value];
            if(Phase.Value==1)
            {
                if(Spawned.Value<Total.Value && alive<cap && Time.time>=nextSpawn){SpawnRegular();Spawned.Value++;nextSpawn=Time.time+wave["delay"].F(0.68f)*Random.Range(0.85f,1.15f);}
                if(Spawned.Value>=Total.Value && alive<=(wave["boss"].S()=="titan"?0:6)){SpawnBoss(wave["boss"].S());Phase.Value=2;}
            }
            else if(Phase.Value==2 && alive==0)
            {
                if(bossKind>=CrestData.MobCount)defeated.Add(new KeyValuePair<int,float>(bossKind,bossHP));
                if(Wave.Value>=CrestData.Load("config/modes/waves.json").Items.Count-1){Phase.Value=4;return;}
                Phase.Value=3;breakUntil=Time.time+8;foreach(var p in CrestPlayer.All)if(p.Alive){p.HP.Value=Mathf.Min(p.MaxHP,p.HP.Value+20);p.Armor.Value=Mathf.Min(p.MaxArmor,p.Armor.Value+15);p.Reserves[p.Selected.Value]=Mathf.Min(p.Gun["reserve"].I()*2,p.Reserves[p.Selected.Value]+p.Capacity(p.Selected.Value)*3);}
            }
            else if(Phase.Value==3 && Time.time>=breakUntil){Wave.Value++;Begin();FillLoot();}
        }
        public void Interact(CrestPlayer player)
        {
            if(!IsServer || !player.Alive)return;
            if(!Campaign)
            {
                if(Vector3.Distance(player.transform.position,Siren)<2 && Clock.Value>=SirenCooldown.Value){SirenUntil.Value=Clock.Value+12;SirenCooldown.Value=Clock.Value+42;Effect(3,Siren,Vector3.zero,0xff8844,1,6);}
                else CollectGun(player);
                return;
            }
            if(Phase.Value==5 && Task.Value<CrestMap.Terminals.Count && Vector3.Distance(player.transform.position,CrestMap.Terminals[Task.Value])<2.8f)
            {Phase.Value=6;Spawned.Value=0;Total.Value=Mathf.RoundToInt(Plan["counts"][Task.Value].F(20)*Difficulty["count"].F(1));Hold.Value=Plan["tasks"][Task.Value]["hold"].F();nextSpawn=Time.time+0.2f;FillLoot();CrestCampaignSave.Write(this);}
            else if(Phase.Value==7 && Vector3.Distance(player.transform.position,CrestMap.Exit)<3)
            {
                foreach(var reward in Plan["rewards"].Items)foreach(var p in CrestPlayer.All)if(p.Alive)p.Collect(4,reward.I());
                if(Mission.Value>=CrestData.Load("config/modes/campaign.json").Items.Count-1){Phase.Value=4;PlayerPrefs.DeleteKey("SectorCrestFullCampaign");CrestCampaignSave.Complete();return;}
                foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.IsSpawned)e.NetworkObject.Despawn(true);
                Mission.Value++;PlayerPrefs.SetInt("SectorCrestFullCampaign",Mission.Value);PlayerPrefs.Save();Begin();FillLoot();CrestCampaignSave.Write(this,true);
            }
            else CollectGun(player);
        }
        void CollectGun(CrestPlayer player)
        {for(int i=0;i<Pickups.Count && i<CrestMap.Loot.Count;i++)if(Pickups[i]/100==4 && !MimicBlocks(i) && Vector3.Distance(player.transform.position,CrestMap.Loot[i])<1.6f){if(player.Collect(4,Pickups[i]%100))Pickups[i]=0;return;}}
        void AdvanceTask()
        {Task.Value++;Phase.Value=Task.Value>=CrestMap.Terminals.Count?7:5;Hold.Value=0;foreach(var p in CrestPlayer.All)if(p.Alive){p.HP.Value=Mathf.Min(p.MaxHP,p.HP.Value+15);p.Reserves[p.Selected.Value]=Mathf.Min(p.Gun["reserve"].I()*2,p.Reserves[p.Selected.Value]+p.Capacity(p.Selected.Value)*2);}CrestCampaignSave.Write(this);}
        int CountKind(int kind){int count=0;foreach(var e in CrestEnemy.All)if(e.Alive && e.Kind.Value==kind)count++;return count;}
        int ChooseKind()
        {
            int level=Campaign?Mission.Value:Wave.Value,slot=Spawned.Value+patrolSpawned+1;
            if(level>=2 && slot%17==0){string[] healerIds={"healer","healer-bug","healer-beam"};return System.Array.IndexOf(CrestData.MobIds,healerIds[shovnikCycle++%3]);}
            int formerAlive=0;foreach(var e in CrestEnemy.All)if(e.Alive && e.Boss && !e.MainBoss.Value)formerAlive++;
            if(!Campaign && defeated.Count>0 && formerAlive<2 && slot>=12 && slot%12==0 && formerCounter++%2==0)return defeated[(formerCounter/2)%defeated.Count].Key;
            if((slot==7 || slot==19 || slot>19 && slot%14==7) && CountKind(System.Array.IndexOf(CrestData.MobIds,"biohead"))<2)return System.Array.IndexOf(CrestData.MobIds,"biohead");
            var pool=CrestData.Load("config/modes/mob-pools.json")[Mathf.Min(level,2)].Items;
            for(int tries=0;tries<20;tries++)
            {
                string id=pool[Random.Range(0,pool.Count)].S();
                if(id=="shield")id=Random.value<0.5f?"shield":"shield-heavy";
                if(id=="mimic")id=Random.value<0.5f?"mimic":"mimic-armor";
                if(slot%11==0){var special=CrestData.Load("config/modes/special-roster.json")[Mathf.Min(level,CrestData.Load("config/modes/special-roster.json").Items.Count-1)].Items;if(special.Count>0)id=special[Random.Range(0,special.Count)].S();}
                int index=System.Array.IndexOf(CrestData.MobIds,id);if(index<0)continue;
                int cap=CrestData.Enemy(index)["maxAlive"].I(CrestData.Enemy(index)["special"].B()?2:1000);if(CountKind(index)<cap)return index;
            }return 0;
        }
        Vector3 SpawnPoint()
        {
            int chosen=0;float best=float.NegativeInfinity;
            for(int k=0;k<CrestMap.Spawns.Count;k++)
            {int index=k;float nearest=float.MaxValue;foreach(var p in CrestPlayer.All)if(p.Alive)nearest=Mathf.Min(nearest,Vector3.Distance(p.transform.position,CrestMap.Spawns[index]));if(!Campaign)
                {
                    nearest=Mathf.Min(nearest,22)+Random.value*3;
                    foreach(var enemy in CrestEnemy.All)if(enemy && enemy.Alive)
                    {
                        float gap=Vector3.Distance(enemy.transform.position,CrestMap.Spawns[index]);
                        if(gap<2.1f)nearest-=32;else if(gap<4)nearest-=3;
                    }
                }
                if(nearest>best){best=nearest;chosen=index;}}
            return CrestMap.Spawns[chosen];
        }
        void SpawnRegular()
        {
            int kind=ChooseKind();float factor=Difficulty["hp"].F(1)*(Campaign?0.76f+Mathf.Min(0.36f,Mission.Value*0.075f):CrestData.Load("config/modes/waves.json")[Wave.Value]["hpMultiplier"].F(1));
            Spawn(kind,factor,false);
        }
        void SpawnBoss(string id){int kind=System.Array.IndexOf(CrestData.MobIds,id);if(kind<CrestData.MobCount)return;activeBoss=Spawn(kind,Difficulty["hp"].F(1)*Difficulty["boss"].F(1),true);bossKind=kind;bossHP=activeBoss.MaxHP.Value;}
        public void LabSpawn(int kind)
        {
            if(CrestAILab.Current && IsServer && Ready && kind>=0 && kind<CrestData.MobIds.Length)
                Spawn(kind,1,kind>=CrestData.MobCount);
        }
        CrestEnemy Spawn(int kind,float factor,bool boss)
        {
            var from=SpawnPoint();float height=CrestData.Enemy(kind)["height"].F(1.9f);float floor=Campaign?0:from.y-1;
            if(!Campaign && UnityEngine.AI.NavMesh.SamplePosition(new Vector3(from.x,floor,from.z),out var spawn,1,UnityEngine.AI.NavMesh.AllAreas))
            {from=spawn.position;floor=from.y;}
            from.y=floor+(CrestData.MobIds[kind]=="biohead"?2.45f:height/2+.05f);
            var go=Instantiate(enemyPrefab,from,Quaternion.identity);var enemy=go.GetComponent<CrestEnemy>();enemy.Configure(kind,factor,boss,Campaign);
            if(!boss && kind>=CrestData.MobCount)foreach(var old in defeated)if(old.Key==kind){enemy.MaxHP.Value=enemy.HP.Value=old.Value;break;}
            go.GetComponent<NetworkObject>().Spawn();return enemy;
        }
        void FillLoot()
        {
            Pickups.Clear();int count=CrestMap.Loot.Count;
            for(int i=0;i<count;i++)
            {
                if(!Campaign && i>=28){Pickups.Add(0);continue;}
                int type=i%6==0?4:i%6==1?1:i%6==2?3:i%6==3?2:i%6==4?6:7;
                int weapon=Campaign?Mathf.Min(11,Mission.Value*2+Random.Range(0,3)):Mathf.Min(11,1+Mathf.FloorToInt(Clock.Value/60)+Random.Range(0,3));
                if(!Campaign)
                {
                    int minute=Mathf.FloorToInt(Clock.Value/60),best=Mathf.Min(6,1+minute);
                    if(i==0){type=4;weapon=best;}if(i==1)type=1;if(i==2)type=3;if(i==3)type=Random.value<0.5f?6:7;
                    if(i==4 && minute>=1){type=4;weapon=minute>=2 && Mathf.FloorToInt(Clock.Value/30)%2==0?8:7;}
                    if(i==5 && minute>=2){type=4;weapon=9+Mathf.FloorToInt(Clock.Value/30)%3;}
                    if(i==7)type=2;if(i==24)type=1;if(i==25)type=3;if(i==26)type=2;if(i==27){type=4;weapon=minute>=2?9+Mathf.FloorToInt(Clock.Value/30)%3:Mathf.Min(8,best+1);}
                }
                Pickups.Add(type*100+(type==4?weapon:0));
            }
        }
        void SpawnUpgrade(){if(Pickups.Count<32)return;for(int tries=0;tries<8;tries++){int slot=28+Random.Range(0,4);if(Pickups[slot]==0){Pickups[slot]=500+Random.Range(0,8);return;}}}
        bool MimicBlocks(int index){foreach(var e in CrestEnemy.All)if(e.Alive && !e.Revealed.Value && e.LootSlot.Value==index)return true;return false;}
        void CollectLoot()
        {
            for(int i=0;i<Pickups.Count;i++)if(Pickups[i]>0 && Pickups[i]/100!=4 && i<CrestMap.Loot.Count && !MimicBlocks(i))foreach(var p in CrestPlayer.All)if(p.Alive && Vector3.Distance(p.transform.position,CrestMap.Loot[i])<1.6f)
            {if(p.Collect(Pickups[i]/100,Pickups[i]%100)){Pickups[i]=0;break;}}
        }
        void ShowLoot()
        {
            for(int i=0;i<Pickups.Count && i<CrestMap.Loot.Count;i++)
            {
                int value=MimicBlocks(i)?0:Pickups[i];if(visualStates.TryGetValue(i,out var old) && old==value)continue;visualStates[i]=value;
                if(visuals.TryGetValue(i,out var previous) && previous)Destroy(previous);if(value==0)continue;
                var go=CrestVisualFactory.Pickup(value/100,value%100,CrestMap.Root.transform);go.name="Loot";go.transform.position=CrestMap.Loot[i];visuals[i]=go;
            }
        }
        public void Line(Vector3 a,Vector3 b,int color){EffectRpc(0,a,b,color,0.065f,0.03f);}
        public void Effect(int kind,Vector3 at,Vector3 direction,int color,float seconds,float radius){EffectRpc(kind,at,direction,color,seconds,radius);}
        public void Projectile(Vector3 at,Vector3 velocity,int color,float life,bool gravity){ProjectileRpc(at,velocity,color,life,gravity);}
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]void EffectRpc(int kind,Vector3 a,Vector3 b,int color,float seconds,float radius){CrestEffects.Show(kind,a,b,color,seconds,radius);}
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]void ProjectileRpc(Vector3 at,Vector3 velocity,int color,float life,bool gravity){CrestEffects.Projectile(at,velocity,color,life,gravity);}
    }
}

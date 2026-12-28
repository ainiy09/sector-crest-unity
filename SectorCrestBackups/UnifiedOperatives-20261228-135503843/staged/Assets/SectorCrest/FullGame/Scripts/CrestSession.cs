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
        // Server initializes this before NetworkObject.Spawn. Initial synchronization sends it to
        // new and late-joining clients before OnNetworkSpawn, so they build the same geometry once.
        public NetworkVariable<int> MapId=new NetworkVariable<int>(0,NetworkVariableReadPermission.Everyone,NetworkVariableWritePermission.Server);
        // V8 map-specific state is server-authored and automatically seeded for late joiners.
        // Doors: 4 bytes, 0=open/ready; 1..100=closed durability; 255=breached.
        public NetworkVariable<int> V8Doors=new NetworkVariable<int>(0),V8Hazard=new NetworkVariable<int>(0);
        public NetworkVariable<float> V8HazardUntil=new NetworkVariable<float>(0);
        internal CrestV8Mechanics MapMechanics {get;private set;}
        float v8RouteRefreshAt;
        public NetworkVariable<float> Clock=new NetworkVariable<float>(0),Hold=new NetworkVariable<float>(0),SirenUntil=new NetworkVariable<float>(0),SirenCooldown=new NetworkVariable<float>(0);
        public static Vector3 Siren=>CrestMap.Beacon;
        public bool SirenActive=>!Campaign && SirenUntil.Value>Clock.Value;
        public NetworkList<int> Pickups;
        void Awake(){Pickups=new NetworkList<int>();}
        public bool Ready{get;private set;}public bool Campaign=>Mode.Value==1;
        public J Difficulty=>CrestData.Load("config/modes/difficulties.json")[DifficultyIndex.Value==0?"easy":DifficultyIndex.Value==2?"hard":"normal"];
        public J Plan=>CrestData.Load("config/modes/campaign.json")[Mission.Value];
        
        float nextSpawn,nextLoot,nextUpgrade,breakUntil,clockAt,startTime;int patrolSpawned,shovnikCycle,replacementCredits,bossEscortRemaining,bossEscortSpawned;bool bossSpawned;
        
        readonly Dictionary<CrestEnemy,Vector3> upgradeGuards=new Dictionary<CrestEnemy,Vector3>();
        readonly Dictionary<int,GameObject> visuals=new Dictionary<int,GameObject>();readonly Dictionary<int,int> visualStates=new Dictionary<int,int>();
        public override void OnNetworkSpawn()
        {
            Instance=this;CrestBurst.Warm();if(CrestPhysicsLab.Current){Ready=true;return;}Mission.OnValueChanged+=MissionChanged;BuildLevel();startTime=Time.time;nextLoot=Time.time+30;nextUpgrade=Time.time+65;
            if(IsServer)
            {
                Begin();
                if(!Campaign && !CrestAILab.Current){
                    Phase.Value=8;Hold.Value=10;breakUntil=Time.time+10;
                }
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
        {Ready=false;visuals.Clear();visualStates.Clear();upgradeGuards.Clear();CrestMap.Build(Campaign,Mission.Value,IsServer,Campaign?0:Mathf.Clamp(MapId.Value,0,2));
            MapMechanics=CrestV8Mechanics.Build(Campaign?null:CrestMap.ActiveV8,CrestMap.Root?CrestMap.Root.transform:null,IsServer);
            if(MapMechanics)MapMechanics.Apply(this,false);
            v8RouteRefreshAt=0;
            gateCache.Clear();lastGateAt.Clear();spawnTurn=0;CrestVisualLibrary.BeginStock();CrestBurst.Prepare();
            if(IsServer && !Campaign)CrestEnemy.BuildAir();
            Ready=true;}
        void Begin()
        {
            queuedKind=-1;replacementCredits=0;bossEscortRemaining=0;bossEscortSpawned=0;Spawned.Value=0;Task.Value=0;Hold.Value=0;patrolSpawned=0;bossSpawned=false;nextSpawn=Time.time+1;
            Phase.Value=Campaign?5:1;
            Total.Value=Mathf.RoundToInt((Campaign?Plan["patrol"].F(8):CrestData.Load("config/modes/waves.json")[Wave.Value]["count"].F(36))*Difficulty["count"].F(1));
            if(Campaign || Wave.Value==0)foreach(var p in CrestPlayer.All)if(p.IsSpawned)p.TeleportRpc(CrestMap.Start+Vector3.right*(p.OwnerClientId%4)*1.1f);
        }
        int stockFrame;
        void LateUpdate(){
            if(!Ready || !IsSpawned || CrestPhysicsLab.Current || Time.frameCount<stockFrame)return;
            if(Time.deltaTime>.035f && Time.frameCount%12!=0)return;
            stockFrame=Time.frameCount+3;
            CrestVisualLibrary.WarmOne();
        }
        public int AliveLimit=>Mathf.Clamp(CrestData.Load("config/network.json")["maxAlive"].I(100),8,100);
        int AliveCount(){int n=0;foreach(var e in CrestEnemy.All)if(e && e.Alive)n++;return n;}
        void RefreshV8Mechanics()
        {
            if(!MapMechanics)return;
            if(MapMechanics.Apply(this)&&IsServer)
            {
                // Invalidate immediately and once more after Unity has processed the
                // asynchronous carve. No level-wide NavMesh rebake is performed.
                Physics.SyncTransforms();gateCache.Clear();v8RouteRefreshAt=Time.time+.25f;
            }
            if(IsServer&&v8RouteRefreshAt>0&&Time.time>=v8RouteRefreshAt)
            {
                v8RouteRefreshAt=0;gateCache.Clear();CrestEnemy.BuildAir();
            }
        }
        internal void OnEnemyKilled()
        {
            if(!IsServer||!Ready||Campaign||CrestPhysicsLab.Current||CrestAILab.Current||Phase.Value!=1||Spawned.Value>=Total.Value)return;
            replacementCredits=Mathf.Min(Total.Value-Spawned.Value,replacementCredits+1);
            // Wake the spawner on the next update, not at the next periodic interval.
            nextSpawn=Time.time;
        }
        // Once the current batch has finished spawning, remaining mimics must not hide indefinitely.
        internal bool LastMimicsOnly()
        {
            if(!IsServer || !Ready || CrestPhysicsLab.Current)return false;
            if(!CrestAILab.Current)
            {
                if(Phase.Value==1 || Phase.Value==6){if(Spawned.Value<Total.Value)return false;}
                else if(Campaign && Phase.Value==5){if(patrolSpawned<Plan["patrol"].I(8))return false;}
                else if(Phase.Value!=2)return false;
            }
            bool any=false;
            foreach(var e in CrestEnemy.All)
            {
                if(!e || !e.Alive)continue;
                if(!e.Id.StartsWith("mimic",System.StringComparison.Ordinal))return false;
                any=true;
            }
            return any;
        }
        void Update()
        {
            if(CrestPhysicsLab.Current || !IsSpawned || !Ready)return;ShowLoot();
            if(!IsServer || CrestAILab.Current){RefreshV8Mechanics();return;}
            if(Time.time>=clockAt){Clock.Value=Time.time-startTime;clockAt=Time.time+0.2f;}
            if(CrestClassLab.Active&&!Campaign){
                if(CrestPlayer.All.Exists(p=>p&&p.IsSpawned)){Phase.Value=1;Hold.Value=0;}
                if(MapMechanics)MapMechanics.TickServer(this);RefreshV8Mechanics();return;
            }
            // The final phase is observed by map mechanics as well as Field.
            if(Phase.Value==4 || Phase.Value==9)
            {
                if(MapMechanics)MapMechanics.TickServer(this);
                RefreshV8Mechanics();
                return;
            }
            if(MapMechanics)MapMechanics.TickServer(this);
            if(!Campaign && Phase.Value!=3 && Phase.Value!=8 && CrestPlayer.All.Exists(p=>p && p.IsSpawned) &&
                !CrestPlayer.All.Exists(p=>p && (p.Alive||p.TalentPendingSoloRevive||p.TalentPendingUltRevive))){
                Phase.Value=9;
                Hold.Value=0;
                // A toxic room may cause the last death in this tick. Clear its state
                // and restore shutters before returning, not on the next combat tick.
                if(MapMechanics)MapMechanics.TickServer(this);
                RefreshV8Mechanics();
                return;
            }
            RefreshV8Mechanics();
            if(!Campaign && (Phase.Value==8 || Phase.Value==3)){
                int left=Mathf.Max(0,Mathf.CeilToInt(breakUntil-Time.time));
                if(Hold.Value!=left)Hold.Value=left;
                CollectLoot();if(left>0)return;
                if(Phase.Value==3){Wave.Value++;Begin();FillLoot();}
                else Phase.Value=1;
                foreach(var member in CrestPlayer.All){if(member && member.IsSpawned && !member.Alive)member.Stand(true);}
                nextSpawn=Time.time;
            }
            if(Time.time>=nextLoot){FillLoot();nextLoot=Time.time+30;}
            if(!Campaign && Time.time>=nextUpgrade){SpawnUpgrade();nextUpgrade=Time.time+Random.Range(55,80);}
            CollectLoot();
            int alive=AliveCount(),cap=AliveLimit;
            if(!Campaign && Phase.Value==1 && Spawned.Value>=Total.Value && upgradeGuards.Count>0)
            {
                bool other=false;
                foreach(var e in CrestEnemy.All)if(e && e.Alive && !upgradeGuards.ContainsKey(e) && !e.Id.StartsWith("mimic",System.StringComparison.Ordinal)){other=true;break;}
                if(!other)upgradeGuards.Clear(); // Never leave the last wave enemies waiting at an unclaimed bonus.
            }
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
                if(Spawned.Value<Total.Value && alive<cap && Time.time>=nextSpawn){if(!SpawnRegular()){nextSpawn=Time.time+.12f;return;}Spawned.Value++;if(replacementCredits>0)replacementCredits--;nextSpawn=replacementCredits>0?Time.time:Time.time+wave["delay"].F(0.68f)*Random.Range(0.85f,1.15f);}
                if(Spawned.Value>=Total.Value && alive==0){if(Time.time>=bossRetry){if(SpawnBoss(wave["boss"].S())){Phase.Value=2;int bossKind=System.Array.IndexOf(CrestData.MobIds,wave["boss"].S());bossEscortRemaining=bossKind>=CrestData.MobCount&&CrestRoster.Has(wave["boss"].S())?40:0;bossEscortSpawned=0;nextSpawn=Time.time;}else bossRetry=Time.time+.15f;}}
            }
            else if(Phase.Value==2 && (bossEscortRemaining>0 || bossEscortSpawned>0))
            {
                bool mainBossAlive=false;
                foreach(var e in CrestEnemy.All)if(e && e.Alive && e.MainBoss.Value){mainBossAlive=true;break;}
                if(!mainBossAlive){bossEscortRemaining=0;bossEscortSpawned=0;queuedKind=-1;return;}
                float refillDelay=wave["bossEscortRespawnDelay"].F(3f);
                if(Time.time>=nextSpawn)
                {
                    if(bossEscortRemaining>0 && alive<cap)
                    {
                        // The first forty form the boss entrance group.
                        if(SpawnRegular(bossEscortSpawned)){bossEscortSpawned++;bossEscortRemaining--;nextSpawn=Time.time+(bossEscortRemaining>0?0:refillDelay);}
                        else nextSpawn=Time.time+.12f;
                    }
                    else if(bossEscortRemaining==0)
                    {
                        // While a real boss lives, gradually replace fallen escorts; never exceed the global cap.
                        if(alive<Mathf.Min(cap,41))
                        {if(SpawnRegular(bossEscortSpawned,true)){bossEscortSpawned++;nextSpawn=Time.time+refillDelay;}else nextSpawn=Time.time+.12f;}
                        else nextSpawn=Time.time+refillDelay;
                    }
                }
            }
            else if(Phase.Value==2 && alive==0)
            {
                foreach(var member in CrestPlayer.All)if(member && member.IsSpawned)member.WavePay(Wave.Value+1);
                if(Wave.Value>=CrestData.Load("config/modes/waves.json").Items.Count-1){Phase.Value=4;return;}
                Phase.Value=3;Hold.Value=25;breakUntil=Time.time+25;foreach(var p in CrestPlayer.All)if(p.Alive){p.HP.Value=Mathf.Min(p.MaxHP,p.HP.Value+20);p.Armor.Value=Mathf.Min(p.MaxArmor,p.Armor.Value+15);p.Reserves[p.Selected.Value]=Mathf.Min(p.Gun["reserve"].I()*2,p.Reserves[p.Selected.Value]+p.Capacity(p.Selected.Value)*3);}
            }

        }
        public void Interact(CrestPlayer player)
        {
            if(!IsServer || !player.Alive || Phase.Value==4 || Phase.Value==9)return;
            if(!Campaign)
            {
                if(player.TryFieldRevive())return;
                if(!CrestAILab.Current&&MapMechanics&&MapMechanics.Interact(this,player)){player.MotionInteractRpc();RefreshV8Mechanics();return;}
                if(Vector3.Distance(player.transform.position,Siren)<2 && Clock.Value>=SirenCooldown.Value){SirenUntil.Value=Clock.Value+12;SirenCooldown.Value=Clock.Value+42;player.MotionInteractRpc();Effect(3,Siren,Vector3.zero,0xff8844,1,6);}
                
                return;
            }
            if(Phase.Value==5 && Task.Value<CrestMap.Terminals.Count && Vector3.Distance(player.transform.position,CrestMap.Terminals[Task.Value])<2.8f)
            {player.MotionInteractRpc();Phase.Value=6;Spawned.Value=0;Total.Value=Mathf.RoundToInt(Plan["counts"][Task.Value].F(20)*Difficulty["count"].F(1));Hold.Value=Plan["tasks"][Task.Value]["hold"].F();nextSpawn=Time.time+0.2f;FillLoot();CrestCampaignSave.Write(this);}
            else if(Phase.Value==7 && Vector3.Distance(player.transform.position,CrestMap.Exit)<3)
            {
                foreach(var reward in Plan["rewards"].Items)foreach(var p in CrestPlayer.All)if(p.Alive)p.Collect(4,reward.I());
                if(Mission.Value>=CrestData.Load("config/modes/campaign.json").Items.Count-1){Phase.Value=4;PlayerPrefs.DeleteKey("SectorCrestFullCampaign");CrestCampaignSave.Complete();return;}
                foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.IsSpawned)e.NetworkObject.Despawn(true);
                Mission.Value++;PlayerPrefs.SetInt("SectorCrestFullCampaign",Mission.Value);PlayerPrefs.Save();Begin();FillLoot();CrestCampaignSave.Write(this,true);
            }
            
        }
        void AdvanceTask()
        {Task.Value++;Phase.Value=Task.Value>=CrestMap.Terminals.Count?7:5;Hold.Value=0;foreach(var p in CrestPlayer.All)if(p.Alive){p.HP.Value=Mathf.Min(p.MaxHP,p.HP.Value+15);p.Reserves[p.Selected.Value]=Mathf.Min(p.Gun["reserve"].I()*2,p.Reserves[p.Selected.Value]+p.Capacity(p.Selected.Value)*2);}CrestCampaignSave.Write(this);}
        int CountKind(int kind){int count=0;foreach(var e in CrestEnemy.All)if(e.Alive && e.Kind.Value==kind)count++;return count;}
        int ChooseKind(int slotOffset=0)
        {
            int level=Campaign?Mission.Value:Wave.Value,slot=Spawned.Value+patrolSpawned+1+slotOffset;
            if(level>=2 && slot%17==0){string[] healerIds={"healer","healer-bug","healer-beam"};return System.Array.IndexOf(CrestData.MobIds,healerIds[shovnikCycle++%3]);}
            if((slot==7 || slot==19 || slot>19 && slot%14==7) && CountKind(System.Array.IndexOf(CrestData.MobIds,"biohead"))<2)return System.Array.IndexOf(CrestData.MobIds,"biohead");
            var pool=CrestData.Load("config/modes/mob-pools.json")[Mathf.Min(level,2)].Items;
            for(int tries=0;tries<20;tries++)
            {
                string id=pool[Random.Range(0,pool.Count)].S();
                if(id=="shield")id=Random.value<0.5f?"shield":"shield-heavy";
                if(id=="mimic")id=Random.value<0.5f?"mimic":"mimic-armor";
                if(slot%11==0){var special=CrestData.Load("config/modes/special-roster.json")[Mathf.Min(level,CrestData.Load("config/modes/special-roster.json").Items.Count-1)].Items;if(special.Count>0)id=special[Random.Range(0,special.Count)].S();}
                int index=System.Array.IndexOf(CrestData.MobIds,id);if(index<0 || index>=CrestData.MobCount || !CrestRoster.Has(id))continue;
                int cap=CrestData.Enemy(index)["maxAlive"].I(CrestData.Enemy(index)["special"].B()?2:1000);if(CountKind(index)<cap)return index;
            }return 0;
        }
        float bossRetry;int spawnTurn;
        struct GateCandidate
        {
            public int index;
            public CrestPlayer target;
            public float bias,lowerBound;
        }
        readonly List<GateCandidate> gates=new List<GateCandidate>();
        readonly Dictionary<int,float> lastGateAt=new Dictionary<int,float>();
        readonly List<CrestPlayer> group=new List<CrestPlayer>();
        readonly Vector3[] corners=new Vector3[96];
        UnityEngine.AI.NavMeshPath probe;
        float Closest(Vector3 point)
        {
            float distance=float.MaxValue;
            foreach(var p in group)distance=Mathf.Min(distance,Vector3.Distance(point,p.transform.position));
            return distance;
        }
        float WalkDistance(Vector3 gate,Vector3 aim)
        {
            if(probe==null)probe=new UnityEngine.AI.NavMeshPath();
            if(!UnityEngine.AI.NavMesh.SamplePosition(gate-Vector3.up,out var a,1, -1) ||
               Mathf.Abs(a.position.y-(gate.y-1f))>.35f ||
               !UnityEngine.AI.NavMesh.SamplePosition(aim-Vector3.up,out var b,2,-1) ||
               !UnityEngine.AI.NavMesh.CalculatePath(a.position,b.position,-1,probe) ||
               probe.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete)return float.PositiveInfinity;
            int n=probe.GetCornersNonAlloc(corners);
            if(n<2)return float.PositiveInfinity;
            float length=0;
            var routeCorners=n<corners.Length?corners:probe.corners;
            if(routeCorners!=corners)n=routeCorners.Length;
            for(int i=1;i<n;i++)length+=Vector3.Distance(routeCorners[i-1],routeCorners[i]);
            return length;
        }
        static readonly RaycastHit[] sightHits=new RaycastHit[48];
        static bool Obstructed(Vector3 eye,Vector3 to){
            var v=to-eye;
            int n=Physics.RaycastNonAlloc(eye,v.normalized,sightHits,v.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=sightHits.Length)return false;
            for(int i=0;i<n;i++)if(sightHits[i].transform && sightHits[i].transform.IsChildOf(CrestMap.Root.transform) && !sightHits[i].rigidbody)return true;
            return false;
        }
        internal bool HiddenLoot(Vector3 point){
            if(Campaign)return true;
            group.Clear();foreach(var player in CrestPlayer.All)if(player && player.Alive)group.Add(player);
            return Closest(point)>7 && Hidden(point-Vector3.up*.6f,1.35f,.7f);
        }
        bool Hidden(Vector3 ground,float height,float width)
        {
            foreach(var player in group){
                var eye=player.transform.position+Vector3.up*.65f;
                var side=Vector3.Cross(Vector3.up,ground-eye).normalized*width;
                var center=ground+Vector3.up*(height*.5f);
                if(!Obstructed(eye,center))return false;
                for(int j=0;j<3;j++){
                    var row=ground+Vector3.up*Mathf.Lerp(.17f,height,j*.5f);
                    if(!Obstructed(eye,row-side) || !Obstructed(eye,row+side) || (j!=1 && !Obstructed(eye,row)))return false;
                }
            }
            return true;
        }
        struct RouteSample {public Vector3 goal;public float expires,length;}
        // Route caches are local to the server and to the particular living target.
        // Never reuse another player's path just because they occupy a nearby room.
        readonly Dictionary<(int,ulong),RouteSample> gateCache=new Dictionary<(int,ulong),RouteSample>();
        float GateDistance(int index,CrestPlayer target,out bool computed)
        {
            Vector3 aim=target.transform.position;
            var key=(index,target.OwnerClientId);
            if(gateCache.TryGetValue(key,out var v) && v.expires>Time.time &&
               Mathf.Abs(aim.y-v.goal.y)<.65f && (aim-v.goal).sqrMagnitude<1.44f)
            {
                computed=false;return v.length;
            }
            computed=true;
            float d=WalkDistance(CrestMap.Spawns[index],aim);
            gateCache[key]=new RouteSample{goal=aim,length=d,expires=Time.time+(float.IsInfinity(d)?1.8f:1.15f)};
            return d;
        }
        // The soft distance ceiling penalizes a long hike, never prevents a safe fallback.
        // Early waves prioritize nearby entrances; dense later waves spread across more routes.
        static float RouteCost(float length,float nearLimit,float spread)
            =>length*Mathf.Lerp(1f,.72f,spread)+Mathf.Max(0,length-nearLimit)*Mathf.Lerp(.9f,.42f,spread);
        CrestPlayer NearestGateTarget(Vector3 point,out float distance)
        {
            CrestPlayer best=null;float nearest=float.PositiveInfinity;
            foreach(var player in group)
            {
                float d=(point-player.transform.position).sqrMagnitude;
                if(d<nearest){nearest=d;best=player;}
            }
            distance=Mathf.Sqrt(nearest);return best;
        }
        Vector3 SpawnPoint(bool boss,int kind)
        {
            var points=CrestMap.Spawns;
            group.Clear();
            foreach(var player in CrestPlayer.All)if(player && player.Alive)group.Add(player);
            if(points.Count==0)return Vector3.positiveInfinity;
            if(group.Count==0){
                // During a survival round, wait rather than accumulate a remote invisible horde
                // while all players are down. Manual lab and campaign keep their prior behavior.
                if(!Campaign && !CrestAILab.Current)return Vector3.positiveInfinity;
                if(!Campaign && (boss || CrestData.MobIds[kind]=="biohead")){
                    foreach(var pos in points)if(CrestMap.BossSpawnAllowed(pos))return pos;
                    return Vector3.positiveInfinity;
                }
                return points[0];
            }
            if(Campaign){
                float best=-1;var far=points[0];
                foreach(var pos in points){float d=Closest(pos);if(d>best){best=d;far=pos;}}
                return far;
            }
            // Stable co-op rotation. Only an accepted entrance consumes a turn.
            group.Sort((a,b)=>a.OwnerClientId.CompareTo(b.OwnerClientId));
            CrestPlayer preferred=group[spawnTurn%group.Count];
            Vector3 preferredAim=preferred.transform.position;
            bool wing=CrestData.MobIds[kind]=="biohead";
            float height=wing?3.5f:CrestData.Enemy(kind)["height"].F(1.9f)+.22f;
            float width=wing?1.6f:Mathf.Max(.73f,height*.4f);
            float spread=Mathf.Max(Mathf.InverseLerp(1f,6f,Wave.Value),
                Mathf.InverseLerp(36f,100f,Total.Value)*.6f);
            float nearLimit=boss?42f:wing?Mathf.Lerp(28f,43f,spread):Mathf.Lerp(25f,42f,spread);
            CrestPlayer crucibleTarget=NearestGateTarget(CrestMap.Crucible,out float crucibleDistance);
            if(boss && crucibleDistance>14 && !CrestEnemy.Nearest(CrestMap.Crucible,3) &&
               Hidden(CrestMap.Crucible-Vector3.up,height,width) &&
               Mathf.Abs(CrestMap.Crucible.y-crucibleTarget.transform.position.y)<3 &&
               WalkDistance(CrestMap.Crucible,crucibleTarget.transform.position)<65)
            {
                spawnTurn++;return CrestMap.Crucible;
            }

            // Evaluate actual path to the nearest living player, not a random distant teammate.
            // A modest preference for the current co-op turn shifts pressure between separated
            // players, but a long/reachable path cannot beat a nearby one by rotation alone.
            gates.Clear();
            for(int i=0;i<points.Count;i++)
            {
                Vector3 pos=points[i];
                CrestPlayer target=NearestGateTarget(pos,out float direct);
                if(direct<(boss?14f:10f) || ((boss || wing) && !CrestMap.BossSpawnAllowed(pos)) ||
                   !CrestMap.PortalFits(pos,height,width))continue;
                float floorPenalty=Mathf.Abs(pos.y-target.transform.position.y)>3?10f:0f;
                float teamPenalty=Mathf.Min(Mathf.Lerp(13f,25f,spread),
                    Mathf.Max(0,Vector3.Distance(pos,preferredAim)-direct)*Mathf.Lerp(.48f,.70f,spread));
                float repeat=0;
                if(lastGateAt.TryGetValue(i,out float used))
                    repeat=Mathf.Lerp(7f,12f,spread)*Mathf.Clamp01(1f-(Time.time-used)/3f);
                // Open points are valid only out of sight. Favor real occluded portals when
                // an otherwise equal alternative exists, including scripted fissure jumps.
                float hazardPenalty=MapMechanics&&MapMechanics.InActiveHazard(this,pos)?5f:0f;
                float bias=floorPenalty+teamPenalty+repeat+hazardPenalty+(i<CrestMap.OpenGates?1.25f:0f)+
                    Random.value*Mathf.Lerp(1.75f,8f,spread);
                // The endpoints can snap up to 3m total to NavMesh, and a cached goal may
                // be 1.2m away. The 5m slack makes this an optimistic score for early-out.
                float bound=RouteCost(Mathf.Max(0,direct-5f),nearLimit,spread)+bias;
                gates.Add(new GateCandidate{index=i,target=target,bias=bias,lowerBound=bound});
            }
            gates.Sort((a,b)=>a.lowerBound.CompareTo(b.lowerBound));

            int pick=-1,newQueries=0;float low=float.PositiveInfinity;
            foreach(var candidate in gates)
            {
                // Prune distant options once a safe route has been found. Path query budget
                // bounds expensive alternatives only after a valid pick; if none yet, continue
                // through the list so a handful of blocked entrances cannot stall an entire wave.
                if(pick>=0 && (candidate.lowerBound>=low || newQueries>=18))break;
                int index=candidate.index;
                Vector3 pos=points[index];
                if(CrestEnemy.Nearest(pos,2.35f))continue;
                if(CrestMap.TryFissureLaunch(pos,out _))
                {
                    bool reserved=false;
                    foreach(var enemy in CrestEnemy.All)
                        if(enemy&&enemy.ReservesFissureLanding(pos,2.35f)){reserved=true;break;}
                    if(reserved)continue;
                }
                if(index<CrestMap.OpenGates && !Hidden(pos-Vector3.up,height,width))continue;
                float dist=GateDistance(index,candidate.target,out bool computed);
                if(computed)newQueries++;
                if(float.IsInfinity(dist))continue;
                float score=RouteCost(dist,nearLimit,spread)+candidate.bias;
                if(score<low){low=score;pick=index;}
            }
            // Do not turn a blocked entrance into an unsafe visible spawn. The existing
            // 0.12s retry keeps queuedKind/count intact until a player moves or a gate clears.
            if(pick<0)return Vector3.positiveInfinity;
            lastGateAt[pick]=Time.time;spawnTurn++;
            return points[pick];
        }
        int queuedKind=-1;
        bool SpawnRegular(int slotOffset=0,bool suppressRewards=false)
        {
            int kind=queuedKind>=0?queuedKind:ChooseKind(slotOffset);float factor=Difficulty["hp"].F(1)*(Campaign?0.76f+Mathf.Min(0.36f,Mission.Value*0.075f):CrestData.Load("config/modes/waves.json")[Wave.Value]["hpMultiplier"].F(1));
            // Basic enemies stay fragile at the start; special and heavy types get an extra survival bonus.
            if(!Campaign){string id=CrestData.MobIds[kind];if(id!="grunt" && id!="runner" && id!="biohead")factor*=1.20f;}
            var enemy=Spawn(kind,factor,false);bool ok=enemy!=null;if(ok&&suppressRewards)enemy.TalentRewardSuppressed=true;queuedKind=ok?-1:kind;return ok;
        }
        internal void Hatch(Vector3 at){
            if(!IsServer || CrestRoster.Entry(9)==null || AliveCount()>=AliveLimit)return;
            if(!UnityEngine.AI.NavMesh.SamplePosition(at,out var spot,2.5f,UnityEngine.AI.NavMesh.AllAreas))return;
            var go=Instantiate(enemyPrefab,spot.position+Vector3.up*.36f,Quaternion.identity);
            var e=go.GetComponent<CrestEnemy>();
            e.Configure(System.Array.IndexOf(CrestData.MobIds,"healer-bug"),1,false,Campaign,true);
            go.GetComponent<NetworkObject>().Spawn();
        }
        bool SpawnBoss(string id){int kind=System.Array.IndexOf(CrestData.MobIds,id);if(kind<CrestData.MobCount || !CrestRoster.Has(id))return true;float multiplier=Difficulty["hp"].F(1)*Difficulty["boss"].F(1);if(!Campaign)multiplier*=CrestData.Load("config/modes/waves.json")[Wave.Value]["bossHpMultiplier"].F(1);var activeBoss=Spawn(kind,multiplier,true);if(!activeBoss)return false;return true;}
#if UNITY_EDITOR
        public bool SpawnClassLab(int kind)
        {
            if(!CrestClassLab.Active||!IsServer||!Ready||Campaign||kind<0||kind>=CrestData.MobIds.Length)return false;
            if(AliveCount()>=Mathf.Min(20,AliveLimit))return false;
            return Spawn(kind,1,kind>=CrestData.MobCount)!=null;
        }
#endif
        public bool LabSpawn(int kind)
        {
            if(CrestAILab.Current && IsServer && Ready && kind>=0 && kind<CrestData.MobIds.Length)
                return Spawn(kind,1,kind>=CrestData.MobCount)!=null;
            return false;
        }
        static readonly Unity.Profiling.ProfilerMarker gateTime=new Unity.Profiling.ProfilerMarker("SectorCrest.SelectEntrance");
        static readonly Unity.Profiling.ProfilerMarker spawnTime=new Unity.Profiling.ProfilerMarker("SectorCrest.InstantiateEnemy");
        CrestEnemy Spawn(int kind,float factor,bool boss)
        {
            if(!boss && kind>=CrestData.MobCount)return null;
            if(!CrestRoster.Has(CrestData.MobIds[kind])){
                if(boss || CrestAILab.Current)return null;
                kind=System.Array.FindIndex(CrestData.MobIds,id=>System.Array.IndexOf(CrestData.MobIds,id)<CrestData.MobCount && CrestRoster.Has(id));
                if(kind<0)return null;
            }
            Vector3 from;using(gateTime.Auto()){from=SpawnPoint(boss,kind);}
            if(float.IsInfinity(from.x))return null;
            float height=CrestData.Enemy(kind)["height"].F(1.9f);float floor=Campaign?0:from.y-1;
            // Registration uses the original, exact CrestMap.Spawns key, not the sampled NavMesh coordinates.
            Vector3 launchFeet=default;
            bool fissure=!Campaign&&!boss&&CrestData.MobIds[kind]!="biohead"&&CrestMap.TryFissureLaunch(from,out launchFeet);
            UnityEngine.AI.NavMeshHit spawn=default;
            bool onFloor=!Campaign&&UnityEngine.AI.NavMesh.SamplePosition(new Vector3(from.x,floor,from.z),out spawn,1,UnityEngine.AI.NavMesh.AllAreas);
            if(fissure&&(!onFloor||Mathf.Abs(spawn.position.y-floor)>.4f))return null;
            if(onFloor){from=spawn.position;floor=from.y;}
            from.y=floor+(CrestData.MobIds[kind]=="biohead"?2.45f:height/2+.05f);
            using(spawnTime.Auto())
            {
                var go=Instantiate(enemyPrefab,from,Quaternion.identity);
                var enemy=go.GetComponent<CrestEnemy>();enemy.Configure(kind,factor,boss,Campaign);
                if(enemy.Variant.Value==9)go.transform.position=new Vector3(from.x,floor+enemy.Height/2+.05f,from.z);
                if(fissure)enemy.PrepareFissureLaunch(launchFeet,go.transform.position);
                go.GetComponent<NetworkObject>().Spawn();return enemy;
            }
        }
        void FillLoot()
        {
            // Keep the single uncollected upgrade across ordinary loot refreshes and wave transitions.
            int upgradeSlot=-1,upgradeValue=0;
            if(!Campaign)foreach(int slot in CrestMap.UpgradeLootSlots)
            {
                if(slot<Pickups.Count && Pickups[slot]/100==5){upgradeSlot=slot;upgradeValue=Pickups[slot];break;}
            }
            Pickups.Clear();int count=CrestMap.Loot.Count;
            for(int i=0;i<count;i++)
            {
                if(!Campaign && CrestMap.UpgradeLootSlots.Contains(i)){Pickups.Add(i==upgradeSlot?upgradeValue:0);continue;}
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
        internal int ActiveUpgradeSlot()
        {
            if(Campaign)return -1;
            foreach(int slot in CrestMap.UpgradeLootSlots)
                if(slot<Pickups.Count && slot<CrestMap.Loot.Count && Pickups[slot]/100==5)return slot;
            return -1;
        }
        internal bool TryUpgradeGuard(CrestEnemy enemy,out Vector3 goal,out Vector3 center)
        {
            goal=center=Vector3.zero;
            if(!IsServer || !upgradeGuards.TryGetValue(enemy,out goal))return false;
            int slot=ActiveUpgradeSlot();if(slot<0)return false;
            center=CrestMap.Loot[slot];
            return true;
        }
        static bool CanGuardUpgrade(CrestEnemy e)
        {
            if(!e || !e.Alive || e.Boss || !e.Revealed.Value)return false;
            switch(e.Id){
                case "brute":case "shield":case "shield-heavy":case "stalker":case "runner":case "grunt":return true;
                default:return false;
            }
        }
        static int GuardPriority(CrestEnemy e)=>e.Id=="brute"||e.Id=="shield-heavy"?0:e.Id=="shield"||e.Id=="stalker"||e.Id=="runner"?1:2;
        void AssignUpgradeGuards(int slot)
        {
            upgradeGuards.Clear();
            if(slot<0 || slot>=CrestMap.Loot.Count)return;
            var center=CrestMap.Loot[slot]-Vector3.up*.6f;
            var candidates=new List<CrestEnemy>();
            int alive=0;
            foreach(var e in CrestEnemy.All)if(e && e.Alive){alive++;if(CanGuardUpgrade(e))candidates.Add(e);}
            // Choose a substantial challenge but leave other enemies hunting normally.
            int wanted=Mathf.Min(16,Mathf.Min(Mathf.Max(0,alive-1),Mathf.CeilToInt(alive*.5f)));
            if(wanted==0)return;
            candidates.Sort((a,b)=>{
                int p=GuardPriority(a).CompareTo(GuardPriority(b));
                return p!=0?p:(a.transform.position-center).sqrMagnitude.CompareTo((b.transform.position-center).sqrMagnitude);
            });
            var path=new UnityEngine.AI.NavMeshPath();
            var used=new List<Vector3>();
            foreach(var e in candidates){
                if(upgradeGuards.Count>=wanted)break;
                if(!UnityEngine.AI.NavMesh.SamplePosition(e.transform.position-Vector3.up*e.Height*.5f,out var from,2f,UnityEngine.AI.NavMesh.AllAreas))continue;
                for(int i=0;i<32;i++){
                    int k=upgradeGuards.Count+i;
                    float angle=k*137.508f*Mathf.Deg2Rad,r=k%3==0?2.8f:k%3==1?4.1f:5.4f;
                    var around=center+new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r);
                    if(!UnityEngine.AI.NavMesh.SamplePosition(around,out var dest,1.35f,UnityEngine.AI.NavMesh.AllAreas) || Mathf.Abs(dest.position.y-center.y)>1.0f)continue;
                    bool occupied=false;foreach(var q in used)if((q-dest.position).sqrMagnitude<2.1f){occupied=true;break;}
                    if(occupied||!UnityEngine.AI.NavMesh.CalculatePath(from.position,dest.position,UnityEngine.AI.NavMesh.AllAreas,path)||path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete)continue;
                    upgradeGuards.Add(e,dest.position);used.Add(dest.position);break;
                }
            }
            Debug.Log("[SC] Upgrade event: "+upgradeGuards.Count+" of "+alive+" enemies guarding loot slot "+slot);
        }
        void SpawnUpgrade()
        {
            int chosen=-1,free=0;
            foreach(int slot in CrestMap.UpgradeLootSlots)
            {
                if(slot>=Pickups.Count)continue;
                if(Pickups[slot]/100==5)return; // Only one upgrade can exist on the map.
                if(Pickups[slot]==0 && Random.Range(0,++free)==0)chosen=slot;
            }
            if(chosen>=0){Pickups[chosen]=500+Random.Range(0,8);AssignUpgradeGuards(chosen);}
        }
        bool MimicBlocks(int index){foreach(var e in CrestEnemy.All)if(e.Alive && !e.Revealed.Value && e.LootSlot.Value==index)return true;return false;}
        void CollectLoot()
        {
            for(int i=0;i<Pickups.Count;i++)if(Pickups[i]>0 && i<CrestMap.Loot.Count && !MimicBlocks(i))foreach(var p in CrestPlayer.All)if(p.Alive && p.CanTakeLoot && Vector3.Distance(p.transform.position,CrestMap.Loot[i])<1.6f)
            {if(p.Collect(Pickups[i]/100,Pickups[i]%100)){int kind=Pickups[i]/100;p.PickupSoundRpc(kind);Pickups[i]=0;if(!Campaign && kind==5){upgradeGuards.Clear();nextUpgrade=Time.time+Random.Range(55,80);}break;}}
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
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void EffectRpc(int kind,Vector3 a,Vector3 b,int color,float seconds,float radius)
        {
            if(kind==CrestDeviceArt.TurretCue || kind==CrestDeviceArt.DroneCue){CrestDeviceArt.PresentCue(kind,a,b,color,seconds,radius);return;}
            if(CrestItemArt.TryShow(kind,a,b,color,seconds,radius))return;
            CrestSoundBank.Fx(kind,a,b,color,seconds);
            if(CrestClassVfx.Handles(kind)){if(kind==CrestClassVfx.Electric)CrestSoundBank.Play("grozovoy-kontur_chain",b,.16f,false,2);if(kind==CrestClassVfx.StrikeImpact||kind==CrestClassVfx.DeviceBreak)CrestBurst.PlayBlastAudio(a);CrestClassVfx.Show(kind,a,b,color,seconds,radius);return;}
            if(kind==181){CrestBurst.Show(kind,a,b,color,seconds,radius);return;}
            if(kind==183){CrestSoundBank.Play("phantom/ability_hatch",a);return;}
            if(kind==182){CrestSoundBank.Play(color==1?"ground_slam_boss":"ground_slam_mob",a,.46f);return;}
            // The new presentation events are cosmetic. Mode decisions, ammo, zones and
            // projectile contacts remain authoritative on the server.
            if(kind==197){CrestGranitVisual.Impact(color,a);return;}
            if(kind>=190 && kind<=196)
            {
                if(kind==193 && color==0x7cffac)CrestSoundBank.Play("grozovoy-kontur_chain",b,.16f,false,2);
                if(kind==195)CrestSoundBank.Play("granit_explosion",a,.32f,false,3);
                if(kind==194 || kind==191 || kind==196 || kind==190)
                {
                    // Beam key is the sender NetworkObjectId, not a color. For the rail
                    // preview, resolve only a nearby player actually holding the rail.
                    CrestPlayer source=null;float best=.36f;
                    foreach(var player in CrestPlayer.All)if(player && player.Alive)
                    {
                        int slot=player.Selected.Value;
                        if(slot<0||slot>=CrestData.WeaponIds.Length)continue;
                        if(kind==194){if(unchecked((int)player.NetworkObjectId)==color && CrestData.WeaponIds[slot]=="plazmator"){source=player;break;}}
                        else if(CrestData.WeaponIds[slot]=="relsa")
                        {float sq=(player.transform.position+Vector3.up*.65f-a).sqrMagnitude;if(sq<best){best=sq;source=player;}}
                    }
                    if(source){var appearance=source.GetComponent<CrestWeaponAppearance>();if(appearance && appearance.TryShotMuzzle(source.Selected.Value,out var point) && point)a=point.position;}
                }
                CrestShotFx.Secondary(kind,a,b,color,seconds,radius);return;
            }
            // Visual routes only; the server's damage, timers and projectile code retain their authority.
            if(kind>=170 && kind<=172){CrestCinematicWaves.Show(kind,a,b,color,seconds,radius);return;}
            if(kind==174)
            {
                if(CrestCinematicBomber.Show(a,b,color,seconds,radius))CrestBurst.PlayBlastAudio(a);
                else CrestBurst.Show(1,a,b,color,seconds,radius*1.33f);
                return;
            }
            if(kind==65 || kind==66 || (kind==4 && color==0x9dff21))
            {CrestCinematicAcid.Show(kind,a,b,color,seconds,radius);return;}
            if(kind==1)CrestBurst.Show(kind,a,b,color,seconds,radius);
            else CrestEffects.Show(kind,a,b,color,seconds,radius);
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]void ProjectileRpc(Vector3 at,Vector3 velocity,int color,float life,bool gravity){CrestEffects.Projectile(at,velocity,color,life,gravity);}
    }
}

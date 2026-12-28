using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
namespace SectorCrest.FullGame
{
    public struct LadderInfo {public Vector3 bottom,top,exit;}
    public static partial class CrestMap
    {
        public static GameObject Root;
        public static readonly List<Vector3> Spawns=new List<Vector3>(),Loot=new List<Vector3>();
        public static readonly List<LadderInfo> Ladders=new List<LadderInfo>();
        public static readonly List<Vector3> Terminals=new List<Vector3>();
        public static Vector3 Start,Exit;
        static readonly Dictionary<int,Material> materials=new Dictionary<int,Material>();
        static Transform geo;
        public static Material Material(int color)
        {
            if(materials.TryGetValue(color,out var m) && m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=CrestData.Color(color);materials[color]=m;return m;
        }
        static GameObject Box(string name,Vector3 position,Vector3 size,int color=0x53616b,bool collision=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(geo,false);go.transform.position=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=Material(color);
            if(!collision){var c=go.GetComponent<Collider>();c.enabled=false;Object.Destroy(c);}return go;
        }
        static void Tile(float x,float z,float y=0,float w=4,float d=4)=>Box("Floor",new Vector3(x,y-0.15f,z),new Vector3(w,0.3f,d),y>1?0x3c505e:0x566162);
        public static void Build(bool campaign,int mission,bool bake,int mapId=0)
        {
            if(Root){Root.SetActive(false);Object.Destroy(Root);}
            Root=new GameObject("CrestMap");geo=Root.transform;Spawns.Clear();Loot.Clear();Ladders.Clear();Terminals.Clear();AirNodes.Clear();Ground.Clear();Gallery.Clear();Rises.Clear();Machinery.Clear();
            stops.Clear();coverLinks.Clear();ResetIndustrial(campaign,mapId);Root.AddComponent<CrestArenaGravity>();
            ActiveV8=null;UniqueCenterX=0;UniqueCenterZ=0;
            if(campaign)Campaign(mission);else if(!TryBuildUniqueV8())BuildIndustrial();
            if(bake)
            {
                Physics.SyncTransforms();var surface=Root.AddComponent<NavMeshSurface>();surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.overrideVoxelSize=true;surface.voxelSize=campaign?.11f:.18f;surface.BuildNavMesh();
                // Shared geometry is deterministic; only the host requires navigation data.
                foreach(var ladder in Ladders)Link(ladder.bottom,ladder.exit,true);
                foreach(var box in coverLinks)
                    for(int i=0;i<4;i++){Vector3 dir=Quaternion.Euler(0,i*90,0)*Vector3.forward;Vector3 edge=box.center+Vector3.Scale(dir,box.extents+Vector3.one*0.7f);Vector3 from=new Vector3(edge.x,0.05f,edge.z);if(Physics.Raycast(new Vector3(edge.x,box.max.y+0.5f,edge.z),Vector3.down,out var source,box.max.y+1))from.y=source.point.y+0.05f;Vector3 to=new Vector3(box.center.x,box.max.y+0.05f,box.center.z);if(Mathf.Abs(to.y-from.y)<=1.84f)Link(from,to,true);}
            }
            // Install after baking. Layer 2 blocks the player controller only, never projectile rays.
            foreach(var stop in stops){
                var gate=new GameObject("Player gate");gate.layer=2;
                gate.transform.SetParent(geo,false);gate.transform.position=stop.center;
                gate.AddComponent<BoxCollider>().size=stop.size;
            }
            coverLinks.Clear();
            if(bake && !campaign)
            {
                var route=new NavMeshPath();
                int failed=0;
                NavMesh.SamplePosition(Start-Vector3.up,out var startGround,1.3f,NavMesh.AllAreas);
                foreach(var point in Spawns)
                {
                    if(!NavMesh.SamplePosition(point-Vector3.up,out var start,.7f,NavMesh.AllAreas) ||
                       !NavMesh.CalculatePath(start.position,startGround.position,NavMesh.AllAreas,route) ||
                       route.status!=NavMeshPathStatus.PathComplete)
                    {failed++;Debug.LogWarning("Arena route missing at "+point);}
                }
                foreach(var gate in Ladders)
                    if(!NavMesh.CalculatePath(gate.exit,startGround.position,NavMesh.AllAreas,route) || route.status!=NavMeshPathStatus.PathComplete)
                        Debug.LogWarning("Arena ladder exit isolated "+gate.exit);
                foreach(var pos in Loot)
                    if(!NavMesh.SamplePosition(pos-Vector3.up*.6f,out var floor,.8f,NavMesh.AllAreas) ||
                       !NavMesh.CalculatePath(floor.position,startGround.position,NavMesh.AllAreas,route) || route.status!=NavMeshPathStatus.PathComplete)
                        Debug.LogWarning("Arena loot isolated "+pos);
                foreach(var stairs in StairLandings)
                    if(!NavMesh.SamplePosition(stairs,out var landing,.85f,NavMesh.AllAreas) || !NavMesh.CalculatePath(landing.position,startGround.position,NavMesh.AllAreas,route) || route.status!=NavMeshPathStatus.PathComplete)
                        Debug.LogWarning("Arena staircase landing isolated "+stairs);
                Debug.Log($"Sector Crest arena {MapId} • reachable spawns {Spawns.Count-failed}/{Spawns.Count}");
            }
        }
        static readonly List<Bounds> coverLinks=new List<Bounds>();
        static void Cover(float x,float z,float w,float d,float height,float baseY=0)
        {
            var center=new Vector3(x,baseY+height/2,z);Box("Cover",center,new Vector3(w,height,d),0x6a7470);
            if(baseY==0)coverLinks.Add(new Bounds(center,new Vector3(w,height,d)));
        }
        static void Link(Vector3 from,Vector3 to,bool bidirectional)
        {
            if(!NavMesh.SamplePosition(from,out var a,1.3f,NavMesh.AllAreas) || !NavMesh.SamplePosition(to,out var b,1.0f,NavMesh.AllAreas))return;
            if(Mathf.Abs(a.position.y-b.position.y)<0.2f)return;
            var go=new GameObject("Traversal");go.transform.SetParent(geo,false);var link=go.AddComponent<NavMeshLink>();link.startPoint=a.position;link.endPoint=b.position;link.bidirectional=bidirectional;link.width=0.22f;link.costModifier=1.5f;
        }
        public const float Deck=5f;
        public static Vector3 Beacon=new Vector3(-1,Deck+1,25);
        public static Vector3 Crucible=new Vector3(-3,1,0);
        public static readonly List<Vector3> AirNodes=new List<Vector3>();
        public static readonly List<Rect> Ground=new List<Rect>(),Gallery=new List<Rect>(),Rises=new List<Rect>(),Machinery=new List<Rect>();
        static readonly List<Bounds> stops=new List<Bounds>();
        public static int OpenGates{get;private set;}
        static void Campaign(int index)
        {
            var plan=CrestData.Load("config/modes/campaign.json")[index];var cells=new HashSet<Vector2Int>();
            foreach(var r in plan["rooms"].Items)for(int x=r[0].I();x<=r[2].I();x++)for(int z=r[1].I();z<=r[3].I();z++)cells.Add(new Vector2Int(x,z));
            foreach(var p in cells)
            {
                Vector3 at=new Vector3(p.x*4+2,0,p.y*4+2);Tile(at.x,at.z);Ground.Add(new Rect(at.x-2,at.z-2,4,4));
                foreach(var dir in new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right})if(!cells.Contains(p+dir))Box("Wall",at+new Vector3(dir.x*2,2.5f,dir.y*2),new Vector3(dir.x==0?4.1f:0.3f,5,dir.x==0?0.3f:4.1f),0x3b4853);
            }
            foreach(var p in plan["cover"].Items){var at=CrestData.CampaignPoint(p);Cover(at.x,at.z,1.8f,1.6f,1.2f);Machinery.Add(new Rect(at.x-.9f,at.z-.8f,1.8f,1.6f));}
            foreach(var p in plan["spawns"].Items)Spawns.Add(CrestData.CampaignPoint(p,1));foreach(var p in plan["loot"].Items)Loot.Add(CrestData.CampaignPoint(p,0.6f));foreach(var p in plan["terminals"].Items)
            {var at=CrestData.CampaignPoint(p);Terminals.Add(at);Box("Terminal",at+Vector3.up*0.7f,new Vector3(0.7f,1.4f,0.6f),0x21c8b7);}
            Start=CrestData.CampaignPoint(plan["start"],1);Exit=CrestData.CampaignPoint(plan["exit"]);Box("Exit",Exit+Vector3.up*1.5f,new Vector3(2.4f,3,0.3f),0x307068,false);
        }
    }
}

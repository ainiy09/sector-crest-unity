using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
namespace SectorCrest.FullGame
{
    public struct LadderInfo {public Vector3 bottom,top,exit;}
    public static class CrestMap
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
        public static void Build(bool campaign,int mission,bool bake)
        {
            if(Root){Root.SetActive(false);Object.Destroy(Root);}
            Root=new GameObject("CrestMap");geo=Root.transform;Spawns.Clear();Loot.Clear();Ladders.Clear();Terminals.Clear();
            if(campaign)Campaign(mission);else Survival();
            if(bake)
            {
                Physics.SyncTransforms();var surface=Root.AddComponent<NavMeshSurface>();surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.overrideVoxelSize=true;surface.voxelSize=.11f;surface.BuildNavMesh();
                // Shared geometry is deterministic; only the host requires navigation data.
                foreach(var ladder in Ladders)Link(ladder.bottom,ladder.exit,true);
                foreach(var box in coverLinks)
                    for(int i=0;i<4;i++){Vector3 dir=Quaternion.Euler(0,i*90,0)*Vector3.forward;Vector3 edge=box.center+Vector3.Scale(dir,box.extents+Vector3.one*0.7f);Vector3 from=new Vector3(edge.x,0.05f,edge.z);if(Physics.Raycast(new Vector3(edge.x,box.max.y+0.5f,edge.z),Vector3.down,out var source,box.max.y+1))from.y=source.point.y+0.05f;Vector3 to=new Vector3(box.center.x,box.max.y+0.05f,box.center.z);if(Mathf.Abs(to.y-from.y)<=1.84f)Link(from,to,true);}
            }
            coverLinks.Clear();
            if(bake && !campaign)
            {
                var route=new NavMeshPath();
                int failed=0;
                foreach(var point in Spawns)
                {
                    if(!NavMesh.SamplePosition(point-Vector3.up,out var start,.7f,NavMesh.AllAreas) ||
                       !NavMesh.CalculatePath(start.position,Start-Vector3.up,NavMesh.AllAreas,route) ||
                       route.status!=NavMeshPathStatus.PathComplete)
                    {failed++;Debug.LogWarning("Arena route missing at "+point);}
                }
                Debug.Log($"Sector Crest arena • reachable spawns {Spawns.Count-failed}/{Spawns.Count}");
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
        public static readonly Vector3 Beacon=new Vector3(0,Deck+1,-15.8f);
        static void Survival()
        {
            // Ground, two galleries and a continuous central crossing.
            Tile(0,0,0,40,34);
            Tile(0,0,Deck,4.8f,22);
            for(int s=-1;s<=1;s+=2)
            {
                int accent=s>0?0x18b6bf:0xf28a34;
                Tile(0,14*s,Deck,40,6);
                for(int bay=-2;bay<=2;bay++)
                {
                    Box("Wall rib",new Vector3(19.94f*s,5,bay*6.5f),new Vector3(.1f,10,.5f),0x1d303b,false);
                    Box("Wall light",new Vector3(19.86f*s,6.6f,bay*6.5f),new Vector3(.07f,2.4f,.16f),accent,false);
                }
                Box("Lane",new Vector3(s*8,.009f,0),new Vector3(.1f,.018f,21),accent,false);
                Box("Track",new Vector3(s*1.9f,Deck+.009f,0),new Vector3(.085f,.018f,22),0xe5b753,false);
                Box("End wall",new Vector3(0,5,17.3f*s),new Vector3(41.2f,10,.6f),0x293943);
                Box("Side wall",new Vector3(20.3f*s,5,0),new Vector3(.6f,10,34),0x354858);
                Box("Gallery band",new Vector3(0,4.86f,10.98f*s),new Vector3(40,.19f,.04f),accent,false);
                Box("End band",new Vector3(0,6.45f,16.98f*s),new Vector3(40,.32f,.04f),accent,false);
                Box("Side band",new Vector3(19.98f*s,2.1f,0),new Vector3(.04f,.3f,34),accent,false);
                Box("Bridge trim",new Vector3(2.4f*s,Deck-.11f,0),new Vector3(.04f,.2f,22),0xe5b753,false);
                for(int j=-1;j<=1;j+=2)
                {
                    Box("Pier",new Vector3(2*j,2.35f,7*s),new Vector3(.7f,4.7f,.8f),0x293946);
                    Box("Buttress",new Vector3(8.5f*j,2.35f,14*s),new Vector3(.9f,4.7f,1.3f),0x34434f);
                    Ladder(j*6,s);
                    Cover(5*j,4*s,2.4f,2.1f,1.18f);
                    Cover(16.6f*j,8*s,2.3f,2.3f,1.32f);
                    Box("Deck crate",new Vector3(j*3.4f,Deck+.52f,14.6f*s),new Vector3(2.1f,1.04f,2.2f),0x667783);
                    Spawns.Add(new Vector3(17.6f*j,1,14.8f*s));
                    Spawns.Add(new Vector3(18*j,1,4.5f*s));
                }
                // Top plane runs from z=-2 to z=11, mirrored on the opposite side.
                // Solid depth prevents both agents and players entering the low underside.
                var rot=Quaternion.Euler(-s*Mathf.Atan2(Deck,13)*Mathf.Rad2Deg,0,0);
                var center=new Vector3(s*12,Deck/2,4.5f*s);
                float run=Mathf.Sqrt(169+Deck*Deck);
                var ramp=Box("Ramp",center+rot*Vector3.down*3,new Vector3(5,6,run),0x4b616d);
                ramp.transform.rotation=rot;
                for(int i=1;i<17;i++)
                {
                    var mark=Box("Tread",center+rot*new Vector3(0,.006f,run*(i/17f-.5f)),new Vector3(4.85f,.012f,.064f),accent,false);
                    mark.transform.rotation=rot;
                }
                foreach(int side in new[]{-1,1})
                {
                    Spawns.Add(new Vector3(side*16,Deck+1,14*s));
                    var door=new Vector3(side*17.6f,2,16.96f*s);
                    Box("Spawn shutter",door,new Vector3(3.9f,4,.06f),0x172630,false);
                    Box("Spawn light",door+new Vector3(0,1.85f,-.05f*s),new Vector3(3.8f,.14f,.05f),accent,false);
                }
            }
            Start=new Vector3(-1.65f,1,-3);Exit=Vector3.zero;
            Box("Siren",Beacon-Vector3.up*.35f,new Vector3(.65f,1.3f,.65f),0xf3aa38);
            foreach(var pos in new[]{new Vector3(0,.6f,3),new Vector3(-7.6f,.6f,0),new Vector3(7.6f,.6f,0),
                new Vector3(0,Deck+.6f,0),new Vector3(-12,Deck+.6f,14),new Vector3(12,Deck+.6f,-14),
                new Vector3(-16,.6f,0),new Vector3(0,.6f,-12),new Vector3(0,.6f,12),
                new Vector3(16,.6f,0),new Vector3(0,Deck+.6f,12.7f),new Vector3(0,Deck+.6f,-12.7f)})
                Loot.Add(pos);
        }
        static void Ladder(float x,int s)
        {
            Vector3 foot=new Vector3(x,0,10*s);
            Ladders.Add(new LadderInfo{bottom=foot,top=foot+Vector3.up*Deck,exit=new Vector3(x,Deck,12.35f*s)});
            var face=new Vector3(x,0,10.83f*s);
            Box("Ladder backing",new Vector3(x,2.38f,11.02f*s),new Vector3(1.34f,4.76f,.24f),0x1e333d);
            for(int j=-1;j<=1;j+=2)
            {
                Box("Ladder rail",face+new Vector3(.56f*j,2.52f,0),new Vector3(.087f,5.04f,.09f),0xffb439,false);
                Box("Landing mark",new Vector3(x+j*.66f,Deck+.008f,11.73f*s),new Vector3(.09f,.016f,1.46f),0xffb439,false);
            }
            for(int i=1;i<=15;i++)Box("Rung",face+Vector3.up*(i*.32f),new Vector3(1.09f,.068f,.085f),0xd6e0e5,false);
        }
        static void Campaign(int index)
        {
            var plan=CrestData.Load("config/modes/campaign.json")[index];var cells=new HashSet<Vector2Int>();
            foreach(var r in plan["rooms"].Items)for(int x=r[0].I();x<=r[2].I();x++)for(int z=r[1].I();z<=r[3].I();z++)cells.Add(new Vector2Int(x,z));
            foreach(var p in cells)
            {
                Vector3 at=new Vector3(p.x*4+2,0,p.y*4+2);Tile(at.x,at.z);
                foreach(var dir in new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right})if(!cells.Contains(p+dir))Box("Wall",at+new Vector3(dir.x*2,2.5f,dir.y*2),new Vector3(dir.x==0?4.1f:0.3f,5,dir.x==0?0.3f:4.1f),0x3b4853);
            }
            foreach(var p in plan["cover"].Items){var at=CrestData.CampaignPoint(p);Cover(at.x,at.z,1.8f,1.6f,1.2f);}
            foreach(var p in plan["spawns"].Items)Spawns.Add(CrestData.CampaignPoint(p,1));foreach(var p in plan["loot"].Items)Loot.Add(CrestData.CampaignPoint(p,0.6f));foreach(var p in plan["terminals"].Items)
            {var at=CrestData.CampaignPoint(p);Terminals.Add(at);Box("Terminal",at+Vector3.up*0.7f,new Vector3(0.7f,1.4f,0.6f),0x21c8b7);}
            Start=CrestData.CampaignPoint(plan["start"],1);Exit=CrestData.CampaignPoint(plan["exit"]);Box("Exit",Exit+Vector3.up*1.5f,new Vector3(2.4f,3,0.3f),0x307068,false);
        }
    }
}

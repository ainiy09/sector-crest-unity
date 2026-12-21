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
            Root=new GameObject("CrestMap");geo=Root.transform;Spawns.Clear();Loot.Clear();Ladders.Clear();Terminals.Clear();AirNodes.Clear();Ground.Clear();Gallery.Clear();Rises.Clear();Machinery.Clear();
            stops.Clear();Root.AddComponent<CrestArenaGravity>();
            if(campaign)Campaign(mission);else Survival();
            if(bake)
            {
                Physics.SyncTransforms();var surface=Root.AddComponent<NavMeshSurface>();surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.overrideVoxelSize=true;surface.voxelSize=.11f;surface.BuildNavMesh();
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
                foreach(var point in Spawns)
                {
                    if(!NavMesh.SamplePosition(point-Vector3.up,out var start,.7f,NavMesh.AllAreas) ||
                       !NavMesh.CalculatePath(start.position,Start-Vector3.up,NavMesh.AllAreas,route) ||
                       route.status!=NavMeshPathStatus.PathComplete)
                    {failed++;Debug.LogWarning("Arena route missing at "+point);}
                }
                foreach(var gate in Ladders)
                    if(!NavMesh.CalculatePath(gate.exit,Start-Vector3.up,NavMesh.AllAreas,route) || route.status!=NavMeshPathStatus.PathComplete)
                        Debug.LogWarning("Foundry ladder exit isolated "+gate.exit);
                foreach(var pos in Loot)
                    if(!NavMesh.SamplePosition(pos-Vector3.up*.6f,out var floor,.8f,NavMesh.AllAreas) ||
                       !NavMesh.CalculatePath(floor.position,Start-Vector3.up,NavMesh.AllAreas,route) || route.status!=NavMeshPathStatus.PathComplete)
                        Debug.LogWarning("Foundry loot isolated "+pos);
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
        public static readonly Vector3 Beacon=new Vector3(-1,Deck+1,25);
        public static readonly Vector3 Crucible=new Vector3(-3,1,0);
        public static readonly List<Vector3> AirNodes=new List<Vector3>();
        public static readonly List<Rect> Ground=new List<Rect>(),Gallery=new List<Rect>(),Rises=new List<Rect>(),Machinery=new List<Rect>();
        static readonly int[] steel={0xe6993b,0x3ec7c9,0xdc7046,0x7d99ea};
        static void Slab(float a,float b,float c,float d,bool upper=false)
        {
            (upper?Gallery:Ground).Add(Rect.MinMaxRect(a,b,c,d));
            Tile((a+c)/2,(b+d)/2,upper?Deck:0,c-a,d-b);
        }
        static void Wall(float x,float z,float X,float Z)
        {
            var mid=new Vector3((x+X)*.5f,0,(z+Z)*.5f);
            float w=Mathf.Abs(x-X),d=Mathf.Abs(z-Z);
            Box("Mill perimeter",mid+Vector3.up*6,new Vector3(w+.36f,12,d+.36f),0x293d4b);
            int tint=mid.z>31?0xff7634:mid.z< -31?0xd8ae4a:mid.x>44?0x8a98fd:0x39b4ba;
            Box("Bay stripe",mid+Vector3.up*3,new Vector3(w+.39f,.28f,d+.39f),tint,false);
            int n=Mathf.FloorToInt((w+d)/9);
            for(int i=0;i<n;i++)
                Box("Steel upright",mid+new Vector3(w,0,d)*((i+.5f)/n-.5f)+Vector3.up*6,new Vector3(.56f,12,.56f),0x192a34,false);
        }
        static void Plant(float a,float b,float c,float d,int style)
        {
            Machinery.Add(Rect.MinMaxRect(a,b,c,d));
            var mid=new Vector3((a+c)/2,0,(b+d)/2);
            float h=style==2?9:7;
            Box("Machine housing",mid+Vector3.up*(h/2),new Vector3(c-a,h,d-b),0x304350);
            foreach(float y in new[]{.42f,2.85f,h-.28f})
                Box("Safety band",mid+Vector3.up*y,new Vector3(c-a+.04f,.18f,d-b+.04f),steel[style],false);
        }
        static void Pier(float x,float z)
        {
            Box("Gantry leg",new Vector3(x,2.35f,z),new Vector3(1,4.7f,1),0x253945);
            Box("Footing",new Vector3(x,.26f,z),new Vector3(1.04f,.52f,1.04f),0xe39736,false);
        }
        static void Ascent(float x,float z,float X,float Z,int index)
        {
            var bottom=new Vector3(x,0,z);var top=new Vector3(X,Deck,Z);
            var rot=Quaternion.LookRotation(top-bottom);
            var center=(bottom+top)*.5f;float run=Vector3.Distance(bottom,top);
            float w=x==X?3:0,d=z==Z?3:0;
            Rises.Add(Rect.MinMaxRect(Mathf.Min(x,X)-w,Mathf.Min(z,Z)-d,Mathf.Max(x,X)+w,Mathf.Max(z,Z)+d));
            var ramp=Box("Ramp "+(char)('A'+index),center+rot*Vector3.down*3,new Vector3(6,6,run),0x465964);
            ramp.transform.rotation=rot;
            for(int i=1;i<17;i++)
                Box("Anti-slip",center+rot*new Vector3(0,.009f,run*(i/17f-.5f)),new Vector3(5.96f,.018f,.095f),steel[index],false).transform.rotation=rot;
        }
        static readonly List<Bounds> stops=new List<Bounds>();
        public static int OpenGates{get;private set;}
        static void Tunnel(float x,float z,int dx,int dz)
        {
            Vector3 n=new Vector3(dx,0,dz),t=new Vector3(dz,0,-dx),origin=new Vector3(x,0,z);
            Vector3 P(float u,float v,float y)=>origin+t*u+n*v+Vector3.up*y;
            Vector3 Size(float w,float d,float h)=>dx==0?new Vector3(w,h,d):new Vector3(d,h,w);
            void Room(float u,float v,float w,float d){
                var pos=P(u,v,0);var size=Size(w,d,.3f);
                Slab(pos.x-size.x/2,pos.z-size.z/2,pos.x+size.x/2,pos.z+size.z/2);
                Box("Tunnel roof",pos+Vector3.up*8.2f,Size(w,d,.4f),0x1b2c37);
            }
            Room(0,4,8,8);Room(7.5f,12,23,8);
            Box("Baffle",P(-4,8,5),Size(.36f,16,10),0x172b36);
            Box("Baffle",P(4,4,5),Size(.36f,8,10),0x172b36);
            Box("Baffle",P(11.5f,8,5),Size(15,.36f,10),0x172b36);
            Box("Baffle",P(7.5f,16,5),Size(23,.36f,10),0x172b36);
            Box("Baffle",P(19,12,5),Size(.36f,8,10),0x172b36);
            for(int i=-3;i<=3;i++)
                Box("Warning",P(i,0,.014f),Size(.55f,.52f,.028f),0xff8832,false);
            foreach(int s in new[]{-1,1})
                Box("Gate beacon",P(3.84f*s,-.2f,2),Size(.25f,.2f,4),0xff5020,false);
            stops.Add(new Bounds(P(0,.1f,4),Size(8,.3f,8)));
            Spawns.Add(P(14,12,1));
            AirNodes.Add(P(14,12,2.85f));AirNodes.Add(P(0,12,2.85f));AirNodes.Add(P(0,-2,2.85f));
        }
        static void Survival()
        {
            Start=new Vector3(-7.65f,1,-2);Exit=Vector3.zero;
            // Rectangles use (west, south, east, north), in metres. +Z points north.
            Slab(-75,-31,44,31);
            Slab(-38,35,32,50);
            Slab(-32,31,-22,35);
            Slab(16,31,26,35);
            Slab(-32,-50,30,-35);
            Slab(-27,-35,-17,-31);
            Slab(16,-35,26,-31);
            Slab(52,-31,75,25);
            Slab(44,9,52,18);
            Slab(44,-21,52,-12);
            Wall(-32,-50,-32,-35);
            Wall(-32,-35,-27,-35);
            Wall(-27,-35,-27,-31);
            Wall(-27,-31,-75,-31);
            Wall(-75,-31,-75,-7);Wall(-75,1,-75,31);
            Wall(-75,31,-32,31);
            Wall(-32,31,-32,35);
            Wall(-32,35,-38,35);
            Wall(-38,35,-38,50);
            Wall(-38,50,4,50);Wall(12,50,32,50);
            Wall(32,50,32,35);
            Wall(32,35,26,35);
            Wall(26,35,26,31);
            Wall(26,31,44,31);
            Wall(44,31,44,18);
            Wall(44,18,52,18);
            Wall(52,18,52,25);
            Wall(52,25,75,25);
            Wall(75,25,75,3);Wall(75,-5,75,-31);
            Wall(75,-31,52,-31);
            Wall(52,-31,52,-21);
            Wall(52,-21,44,-21);
            Wall(44,-21,44,-31);
            Wall(44,-31,26,-31);
            Wall(26,-31,26,-35);
            Wall(26,-35,30,-35);
            Wall(30,-35,30,-50);
            Wall(30,-50,-10,-50);Wall(-18,-50,-32,-50);
            Wall(-17,-35,16,-35);
            Wall(16,-35,16,-31);
            Wall(16,-31,-17,-31);
            Wall(-17,-31,-17,-35);
            Wall(52,9,44,9);
            Wall(44,-12,44,-2);
            Wall(44,5,44,9);
            Wall(44,-12,52,-12);
            Wall(52,-12,52,-2);
            Wall(52,5,52,9);
            Wall(16,35,-22,35);
            Wall(-22,35,-22,31);
            Wall(-22,31,16,31);
            Wall(16,31,16,35);
            Slab(-30,-3,-20,29,true);
            Slab(-20,21,32,29,true);
            Slab(24,-13,32,21,true);
            Slab(-20,-3,19,3,true);
            Slab(12,-7,19,-3,true);
            Slab(12,-13,24,-7,true);
            Slab(32,-2,56,5,true);
            Slab(56,-16,64,5,true);
            Plant(-20,5,-10,11,0);
            Plant(-2,5,11,11,1);
            Plant(-20,-11,-10,-5,2);
            Plant(-2,-11,11,-5,3);
            Plant(-66,8,-57,16,0);
            Plant(-56,-20,-47,-13,1);
            Plant(-50,20,-42,25,2);
            Plant(-39,-6,-34,3,3);
            Plant(34,9,39,18,0);
            Plant(35,-20,40,-12,1);
            Plant(-11,40,1,44,2);
            Plant(-7,-47,6,-43,3);
            Plant(62,8,69,17,0);
            Ascent(-44,14,-30,14,0);
            Ascent(16,-27,16,-13,1);
            Ascent(28,-27,28,-13,2);
            Ascent(60,-28,60,-16,3);
            Ladder(-25,-4,1);
            Ladder(3,20,1);
            Ladder(39,6,-1);
            Cover(-68,-8,3,7,1.2f);
            Cover(-60,-2,6,3,1.2f);
            Cover(-53,9,3,5,1.2f);
            Cover(-55,26,7,3,1.2f);
            Cover(-41,-22,6,3,1.2f);
            Cover(-32,-15,3,5,1.2f);
            Cover(-28,7,3,3,1.2f);
            Cover(-15,16,6,3,1.2f);
            Cover(-7,26,3,3,1.2f);
            Cover(12,17,5,3,1.2f);
            Cover(21,7,3,5,1.2f);
            Cover(18,-2,3,3,1.2f);
            Cover(37,-5,3,4,1.2f);
            Cover(-15,-21,7,3,1.2f);
            Cover(-2,-15,3,3,1.2f);
            Cover(5,-24,5,3,1.2f);
            Cover(33,26,5,3,1.2f);
            Cover(-19,44,4,3,1.2f);
            Cover(13,40,4,3,1.2f);
            Cover(-15,-39,3,3,1.2f);
            Cover(12,-44,3,3,1.2f);
            Cover(57,18,3,4,1.2f);
            Cover(70,-9,4,3,1.2f);
            Cover(55,-8,3,4,1.2f);
            Cover(68,-24,4,3,1.2f);
            Pier(-28,25);
            Pier(-18,24);
            Pier(12,25);
            Pier(30,24);
            Pier(-19,2);
            Pier(7,2);
            Pier(26,4);
            Pier(30,-9);
            Pier(13,-9);
            Pier(37,4);
            Pier(55,4);
            Pier(63,-11);
            Spawns.Add(new Vector3(-27,1,10));
            Spawns.Add(new Vector3(-27,1,-10));
            Spawns.Add(new Vector3(16,1,8));
            Spawns.Add(new Vector3(17,1,-8));
            Spawns.Add(new Vector3(-48,1,3));
            Spawns.Add(new Vector3(-54,1,-24));
            Spawns.Add(new Vector3(-68,1,21));
            Spawns.Add(new Vector3(-70,1,-25));
            Spawns.Add(new Vector3(-34,1,26));
            Spawns.Add(new Vector3(-27,1,45));
            Spawns.Add(new Vector3(26,1,45));
            Spawns.Add(new Vector3(36,1,22));
            Spawns.Add(new Vector3(40,1,-26));
            Spawns.Add(new Vector3(-26,1,-45));
            Spawns.Add(new Vector3(25,1,-45));
            Spawns.Add(new Vector3(-30,1,-26));
            Spawns.Add(new Vector3(57,1,21));
            Spawns.Add(new Vector3(71,1,4));
            Spawns.Add(new Vector3(69,1,-18));
            Spawns.Add(new Vector3(54,1,-25));
            Spawns.Add(new Vector3(3,1,15));
            Spawns.Add(new Vector3(-7,1,-28));
            Spawns.Add(new Vector3(-25,Deck+1,25));
            Spawns.Add(new Vector3(22,Deck+1,25));
            Spawns.Add(new Vector3(60,Deck+1,-12));
            Spawns.Add(new Vector3(26,Deck+1,-9));
            Loot.Add(new Vector3(-6,.6f,4));
            Loot.Add(new Vector3(-32,.6f,25));
            Loot.Add(new Vector3(10,.6f,-19));
            Loot.Add(new Vector3(35,.6f,0));
            Loot.Add(new Vector3(26,.6f,-40));
            Loot.Add(new Vector3(66,.6f,-16));
            Loot.Add(new Vector3(-66,.6f,0));
            Loot.Add(new Vector3(-48,.6f,18));
            Loot.Add(new Vector3(-45,.6f,-16));
            Loot.Add(new Vector3(-25,.6f,33));
            Loot.Add(new Vector3(25,.6f,40));
            Loot.Add(new Vector3(-29,.6f,-40));
            Loot.Add(new Vector3(57,.6f,11));
            Loot.Add(new Vector3(70,.6f,20));
            Loot.Add(new Vector3(46,.6f,-16));
            Loot.Add(new Vector3(-24,.6f,-17));
            Loot.Add(new Vector3(30,.6f,15));
            Loot.Add(new Vector3(-7,.6f,-8));
            Loot.Add(new Vector3(21,.6f,-21));
            Loot.Add(new Vector3(-57,.6f,-25));
            Loot.Add(new Vector3(-24,Deck+.6f,17));
            Loot.Add(new Vector3(-13,Deck+.6f,25));
            Loot.Add(new Vector3(18,Deck+.6f,25));
            Loot.Add(new Vector3(29,Deck+.6f,10));
            Loot.Add(new Vector3(15,Deck+.6f,-10));
            Loot.Add(new Vector3(60,Deck+.6f,-7));
            Loot.Add(new Vector3(-6,Deck+.6f,0));
            Loot.Add(new Vector3(48,Deck+.6f,1));
            AirNodes.Add(new Vector3(-70,2.85f,3));
            AirNodes.Add(new Vector3(-70,2.85f,24));
            AirNodes.Add(new Vector3(-70,2.85f,-25));
            AirNodes.Add(new Vector3(-55,2.85f,19));
            AirNodes.Add(new Vector3(-56,2.85f,-8));
            AirNodes.Add(new Vector3(-45,2.85f,0));
            AirNodes.Add(new Vector3(-45,2.85f,-24));
            AirNodes.Add(new Vector3(-37,2.85f,25));
            AirNodes.Add(new Vector3(-37,2.85f,8));
            AirNodes.Add(new Vector3(-27,2.85f,0));
            AirNodes.Add(new Vector3(-24,2.85f,16));
            AirNodes.Add(new Vector3(-24,2.85f,-17));
            AirNodes.Add(new Vector3(-25,2.85f,26));
            AirNodes.Add(new Vector3(-27,2.85f,42));
            AirNodes.Add(new Vector3(0,2.85f,38));
            AirNodes.Add(new Vector3(21,2.85f,42));
            AirNodes.Add(new Vector3(21,2.85f,27));
            AirNodes.Add(new Vector3(-6,2.85f,18));
            AirNodes.Add(new Vector3(-6,2.85f,0));
            AirNodes.Add(new Vector3(-6,2.85f,-17));
            AirNodes.Add(new Vector3(-21,2.85f,-27));
            AirNodes.Add(new Vector3(-22,2.85f,-45));
            AirNodes.Add(new Vector3(0,2.85f,-39));
            AirNodes.Add(new Vector3(21,2.85f,-40));
            AirNodes.Add(new Vector3(21,2.85f,-26));
            AirNodes.Add(new Vector3(15,2.85f,0));
            AirNodes.Add(new Vector3(18,2.85f,13));
            AirNodes.Add(new Vector3(27,2.85f,17));
            AirNodes.Add(new Vector3(28,2.85f,0));
            AirNodes.Add(new Vector3(22,2.85f,-16));
            AirNodes.Add(new Vector3(40,2.85f,2));
            AirNodes.Add(new Vector3(40,2.85f,13));
            AirNodes.Add(new Vector3(41,2.85f,-16));
            AirNodes.Add(new Vector3(55,2.85f,-16));
            AirNodes.Add(new Vector3(54,2.85f,13));
            AirNodes.Add(new Vector3(59,2.85f,0));
            AirNodes.Add(new Vector3(70,2.85f,0));
            AirNodes.Add(new Vector3(71,2.85f,21));
            AirNodes.Add(new Vector3(72,2.85f,-22));
            AirNodes.Add(new Vector3(21,2.85f,33));
            AirNodes.Add(new Vector3(-27,2.85f,33));
            AirNodes.Add(new Vector3(21,2.85f,-33));
            AirNodes.Add(new Vector3(-22,2.85f,-33));
            AirNodes.Add(new Vector3(48,2.85f,13));
            AirNodes.Add(new Vector3(48,2.85f,-16));
            AirNodes.Add(new Vector3(-36,2.85f,38));
            AirNodes.Add(new Vector3(-34,2.85f,19));
            AirNodes.Add(new Vector3(8,2.85f,15));
            AirNodes.Add(new Vector3(57,2.85f,7));
            AirNodes.Add(new Vector3(27,2.85f,-7));
            AirNodes.Add(new Vector3(3,2.85f,-1));
            AirNodes.Add(new Vector3(54,2.85f,-26));
            AirNodes.Add(new Vector3(0,2.85f,25));
            AirNodes.Add(new Vector3(-3,2.85f,-27));
            AirNodes.Add(new Vector3(-47,2.85f,27));
            AirNodes.Add(new Vector3(-24,8,24));
            AirNodes.Add(new Vector3(12,8,24));
            AirNodes.Add(new Vector3(28,8,14));
            AirNodes.Add(new Vector3(-6,8,0));
            AirNodes.Add(new Vector3(28,8,-9));
            AirNodes.Add(new Vector3(60,8,1));
            AirNodes.Add(new Vector3(60,8,-13));
            AirNodes.Add(new Vector3(39,8,2));
            Box("Overpass abutment",new Vector3(48,2.35f,1.5f),new Vector3(8,4.7f,7),0x253744);
            foreach(float edge in new[]{-2f,5f}){
                Box("Overpass side",new Vector3(48,8.5f,edge),new Vector3(8,7,.35f),0x293d4b);
                Box("Overpass stripe",new Vector3(48,6.1f,edge),new Vector3(8,.32f,.39f),0xe6993b,false);
            }
            Box("Siren",Beacon-Vector3.up*.35f,new Vector3(.65f,1.3f,.65f),0xf3aa38);
            for(int i=0;i<2;i++){
                float s=i==0?-1:1;
                Box("Rail",new Vector3(-18+s,.014f,-42),new Vector3(.12f,.028f,15),0x222f3b,false);
                Box("Rail",new Vector3(19+s,.014f,-42),new Vector3(.12f,.028f,15),0x222f3b,false);
                Box("Crane runner",new Vector3(6,Deck+.012f,25+s*3.7f),new Vector3(52,.024f,.14f),0xf1b649,false);
                Box("Bridge guide",new Vector3(-.5f,Deck+.012f,s*2.85f),new Vector3(39,.024f,.13f),0x57cccb,false);
            }
            for(int i=-2;i<=2;i++){
                var face=new Vector3(-4+i*5,2.5f,49.75f);
                Box("Furnace",face,new Vector3(4.5f,5,.14f),0x172531,false);
                for(int j=0;j<4;j++)Box("Furnace vent",face+new Vector3(0,j*.63f-1.6f,-.09f),new Vector3(3.8f,.3f,.06f),0xfa6425,false);
            }
            OpenGates=Spawns.Count;
            Tunnel(-75,-3,-1,0);Tunnel(75,-1,1,0);Tunnel(8,50,0,1);Tunnel(-14,-50,0,-1);
            foreach(var door in Spawns){
                float y=door.y-.99f;
                for(int side=-1;side<=1;side+=2)
                    Box("Entry line",new Vector3(door.x+side*1.35f,y,door.z),new Vector3(.1f,.02f,2.7f),0xca5645,false);
            }
        }
        static void Ladder(float x,float z,int s)
        {
            Vector3 foot=new Vector3(x,0,z);
            Ladders.Add(new LadderInfo{bottom=foot,top=foot+Vector3.up*Deck,exit=new Vector3(x,Deck,z+2.35f*s)});
            var face=new Vector3(x,0,z+.83f*s);
            Box("Ladder backing",new Vector3(x,2.38f,z+1.02f*s),new Vector3(1.34f,4.76f,.24f),0x1e333d);
            for(int j=-1;j<=1;j+=2)
            {
                Box("Ladder rail",face+new Vector3(.56f*j,2.52f,0),new Vector3(.087f,5.04f,.09f),0xffb439,false);
                Box("Landing mark",new Vector3(x+j*.66f,Deck+.008f,z+1.73f*s),new Vector3(.09f,.016f,1.46f),0xffb439,false);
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

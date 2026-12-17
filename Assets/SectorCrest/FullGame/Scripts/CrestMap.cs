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
            if(!collision)Object.Destroy(go.GetComponent<Collider>());return go;
        }
        static void Tile(float x,float z,float y=0,float w=4,float d=4)=>Box("Floor",new Vector3(x,y-0.15f,z),new Vector3(w,0.3f,d),y>1?0x3c505e:0x566162);
        public static void Build(bool campaign,int mission,bool bake)
        {
            if(Root){Root.SetActive(false);Object.Destroy(Root);}
            Root=new GameObject("CrestMap");geo=Root.transform;Spawns.Clear();Loot.Clear();Ladders.Clear();Terminals.Clear();
            if(campaign)Campaign(mission);else Survival();
            if(bake)
            {
                Physics.SyncTransforms();var surface=Root.AddComponent<NavMeshSurface>();surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.BuildNavMesh();
                // Shared geometry is deterministic; only the host requires navigation data.
                foreach(var ladder in Ladders)Link(ladder.bottom,ladder.exit,true);
                if(!campaign)foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1}){Link(new Vector3(31.3f*sx,7.3f,24*sz),new Vector3(33*sx,0.05f,24*sz),false);Link(new Vector3(24*sx,7.3f,31.3f*sz),new Vector3(24*sx,0.05f,33*sz),false);}
                foreach(var box in coverLinks)
                    for(int i=0;i<4;i++){Vector3 dir=Quaternion.Euler(0,i*90,0)*Vector3.forward;Vector3 edge=box.center+Vector3.Scale(dir,box.extents+Vector3.one*0.7f);Vector3 from=new Vector3(edge.x,0.05f,edge.z);if(Physics.Raycast(new Vector3(edge.x,box.max.y+0.5f,edge.z),Vector3.down,out var source,box.max.y+1))from.y=source.point.y+0.05f;Vector3 to=new Vector3(box.center.x,box.max.y+0.05f,box.center.z);if(Mathf.Abs(to.y-from.y)<=1.84f)Link(from,to,true);}
            }
            coverLinks.Clear();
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
            var go=new GameObject("Traversal");go.transform.SetParent(geo,false);var link=go.AddComponent<NavMeshLink>();link.startPoint=a.position;link.endPoint=b.position;link.bidirectional=bidirectional;link.width=0.7f;link.costModifier=1.5f;
        }
        static void Survival()
        {
            var data=CrestData.Load("survival-map.json");
            foreach(var cell in data["floor"].Items)Tile(cell["x"].F(),cell["z"].F());
            foreach(var wall in data["walls"].Items)
            {
                float x=wall["x"].F(),z=wall["z"].F();bool side=wall["dx"].I()!=0;float h=Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))>=56?1:5.36f;
                Box("Boundary",new Vector3(x,h/2,z),new Vector3(side?0.25f:4.05f,h,side?4.05f:0.25f),0x3b4b55);
            }
            var holes=data["ladders"].Items;
            foreach(var cell in data["upper"].Items)
            {
                float x=cell["x"].F(),z=cell["z"].F();var rectangles=new List<Vector4>{new Vector4(x-2,z-2,x+2,z+2)};
                foreach(var hole in holes)
                {
                    var next=new List<Vector4>();float hx=hole["x"].F(),hz=hole["z"].F();
                    foreach(var r in rectangles)
                    {
                        float l=Mathf.Max(r.x,hx-0.91f),rr=Mathf.Min(r.z,hx+0.91f),b=Mathf.Max(r.y,hz-0.91f),t=Mathf.Min(r.w,hz+0.91f);
                        if(l>=rr || b>=t){next.Add(r);continue;}
                        if(r.x<l)next.Add(new Vector4(r.x,r.y,l,r.w));if(rr<r.z)next.Add(new Vector4(rr,r.y,r.z,r.w));
                        if(r.y<b)next.Add(new Vector4(l,r.y,rr,b));if(t<r.w)next.Add(new Vector4(l,t,rr,r.w));
                    }rectangles=next;
                }
                foreach(var r in rectangles)Tile((r.x+r.z)/2,(r.y+r.w)/2,7.25f,r.z-r.x,r.w-r.y);
            }
            foreach(var ramp in data["ramps"].Items)
            {
                bool alongZ=ramp["axis"].S()=="z";int sign=ramp["sign"].I();
                var slope=Box("Ramp",alongZ?new Vector3(0,3.485f,46*sign):new Vector3(46*sign,3.485f,0),new Vector3(5.2f,0.28f,21.28f),0x5c6e7c);
                slope.transform.rotation=alongZ?Quaternion.Euler(sign*19.93f,0,0):Quaternion.Euler(0,0,-sign*19.93f);
                if(!alongZ)slope.transform.localScale=new Vector3(21.28f,0.28f,5.2f);
            }
            Tile(0,0,3.5f,20,4.6f);
            for(int sign=-1;sign<=1;sign+=2)for(int step=0;step<14;step++)
            {float y=(step+1)*0.25f;Box("BridgeStep",new Vector3(sign*(18-(step+0.5f)*8/14),y-0.12f,0),new Vector3(8/14f+0.025f,0.24f,4.6f),0x63717b);}
            foreach(var hole in holes)
            {
                Vector3 bottom=new Vector3(hole["x"].F(),0.05f,hole["z"].F()),top=bottom+Vector3.up*7.25f,exit=new Vector3(hole["bx"].F(),7.25f,hole["bz"].F());
                Ladders.Add(new LadderInfo{bottom=bottom,top=top,exit=exit});
                bool xAxis=Mathf.Abs(bottom.x-exit.x)>0.1f;
                for(int s=-1;s<=1;s+=2)Box("LadderRail",(bottom+top)/2+(xAxis?Vector3.forward:Vector3.right)*s*0.42f,new Vector3(0.07f,7.5f,0.07f),0x91b3ad,false);
                for(float y=0.3f;y<7.6f;y+=0.33f)Box("LadderRung",bottom+Vector3.up*y,xAxis?new Vector3(0.08f,0.05f,0.85f):new Vector3(0.85f,0.05f,0.08f),0x91b3ad,false);
            }
            foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})
            {
                float x=sx*14,z=sz*14;Cover(x+sx*3,z-sz*2,1.65f,1.55f,0.65f);Cover(x+sx*3,z,1.65f,1.55f,1.32f);Cover(x+sx*3,z+sz*2,2,1.95f,2.22f);Cover(x-sx*3,z+sz*3,1.8f,1,1.08f);
                x=sx*34;z=sz*34;Cover(x+sx*2.1f,z,1.55f,1.55f,0.68f);Cover(x+sx*2.1f,z+sz*1.75f,1.65f,1.55f,1.38f);Cover(x+sx*2.1f,z+sz*3.5f,1.7f,1.55f,2.15f);
            }
            foreach(float z in new[]{-19f,19,-39,39}){float x=z<0?-2.45f:2.45f;Cover(x,z-1.7f,1.75f,1.18f,0.68f);Cover(x,z-0.35f,1.75f,1.22f,1.39f);Cover(x,z+1.25f,1.9f,1.8f,2.37f);}
            foreach(var p in data["spawns"].Items)Spawns.Add(p.Point(1));foreach(var p in data["loot"].Items)Loot.Add(p.Point(0.6f));foreach(var p in data["upperLoot"].Items)Loot.Add(p.Point(7.85f));
            foreach(float x in new[]{-14f,14})foreach(float z in new[]{-22f,22})Loot.Add(new Vector3(x,7.85f,z));
            foreach(float x in new[]{-24f,24,-14,14})foreach(float z in new[]{-24f,24})Box("DeckSupport",new Vector3(x,3.5f,z),new Vector3(0.28f,7,0.28f),0x293d49);
            foreach(float x in new[]{-7f,7})foreach(float z in new[]{-2f,2})Box("BridgeSupport",new Vector3(x,1.6f,z),new Vector3(0.3f,3.2f,0.3f),0x293d49);
            Box("Siren",new Vector3(24,7.9f,-20),new Vector3(0.65f,1.3f,0.65f),0xe58a39);
            Start=new Vector3(0,1,-7);Exit=Vector3.zero;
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

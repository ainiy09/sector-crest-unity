using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // V8 maps share the renderer, authority and collision rules, NOT the previous rectangle.
    // These are explicit deterministic authored blueprints. V7 remains available as fallback.
    public static partial class CrestMap
    {
        [Serializable] internal sealed class V8Plan
        {
            public int id;public string name;
            public V8Floor[] floors;public V8Wall[] walls;public V8Gate[] gates;public V8Stair[] stairs;
            public V8Prop[] props;public V8Light[] lights;public V8Point[] loot;public V8Spawn[] spawns;
            public V8Point start,crucible,beacon;public V8Point[] fissures;
            public V8Shutter[] shutters;public V8Hazard[] hazards;
        }
        [Serializable] internal class V8Point {public float x,y,z;public Vector3 Feet=>new Vector3(x,y,z);}
        [Serializable] internal sealed class V8Spawn:V8Point {public bool boss;}
        [Serializable] internal sealed class V8Floor {public float y,x0,z0,x1,z1;public bool outdoor;public Rect Bounds=>R(x0,z0,x1,z1);}
        [Serializable] internal sealed class V8Wall {public float y,x,z,X,Z,h;}
        [Serializable] internal sealed class V8Gate:V8Point {public float nx,nz;public bool broad;}
        [Serializable] internal sealed class V8Stair:V8Point {public float X,Z,Y,width;public Flight Route=>new Flight(x,z,y,X,Z,Y,width);}
        [Serializable] internal sealed class V8Prop:V8Point {public string name,kind;public float w,d,h;}
        [Serializable] internal sealed class V8Light:V8Point {public int color;public float range,intensity;}
        [Serializable] internal sealed class V8Shutter:V8Point {public bool alongX;public float width,height,panelX,panelZ;}
        [Serializable] internal sealed class V8Hazard {public string name;public float y,x0,z0,x1,z1,panelX,panelZ;}
        internal static V8Plan ActiveV8{get;private set;}
        internal static float UniqueCenterX{get;private set;}
        internal static float UniqueCenterZ{get;private set;}
        static readonly string[] V8Resources={"MapV8Foundry","MapV8Quarantine","MapV8Cargo"};

        struct V8Edge
        {
            public int side;public float at,from,to,y;public bool outdoor;
            public V8Edge(int side,float at,float from,float to,float y,bool outdoor){this.side=side;this.at=at;this.from=from;this.to=to;this.y=y;this.outdoor=outdoor;}
            public bool AlongX=>side==0||side==2;
            public Vector3 Normal=>side==0?Vector3.forward:side==1?Vector3.right:side==2?Vector3.back:Vector3.left;
        }
        static bool V8Contains(Rect r,Vector2 p)=>p.x>=r.xMin-.001f&&p.x<=r.xMax+.001f&&p.y>=r.yMin-.001f&&p.y<=r.yMax+.001f;
        static bool V8Finite(float x)=>float.IsFinite(x)&&Mathf.Abs(x)<300f;
        static bool V8GoodPoint(V8Point p)=>p!=null&&V8Finite(p.x)&&V8Finite(p.y)&&V8Finite(p.z);
        static bool V8Level(float y)=>y==0||y==BasementY||y==Deck;

        // Sweep exact authored rectangular cells, find exposed segments of the union. Shared
        // edges disappear, exterior walls follow the irregular shape rather than its AABB.
        static List<V8Edge> V8Boundary(V8Plan plan,float y)
        {
            var edges=new List<V8Edge>();var panels=new List<V8Floor>();
            var xx=new List<float>();var zz=new List<float>();
            foreach(var r in plan.floors)if(r.y==y)
            {panels.Add(r);if(!xx.Contains(r.x0))xx.Add(r.x0);if(!xx.Contains(r.x1))xx.Add(r.x1);if(!zz.Contains(r.z0))zz.Add(r.z0);if(!zz.Contains(r.z1))zz.Add(r.z1);}
            xx.Sort();zz.Sort();int w=xx.Count-1,d=zz.Count-1;if(w<1||d<1)return edges;
            var grid=new V8Floor[w,d];
            for(int i=0;i<w;i++)for(int j=0;j<d;j++)
            {
                var point=new Vector2((xx[i]+xx[i+1])*.5f,(zz[j]+zz[j+1])*.5f);
                foreach(var r in panels)if(r.Bounds.Contains(point)){grid[i,j]=r;break;}
            }
            for(int i=0;i<w;i++)for(int j=0;j<d;j++)
            {
                var r=grid[i,j];if(r==null)continue;bool yard=r.outdoor;
                if(j==d-1||grid[i,j+1]==null)edges.Add(new V8Edge(0,zz[j+1],xx[i],xx[i+1],y,yard));
                if(i==w-1||grid[i+1,j]==null)edges.Add(new V8Edge(1,xx[i+1],zz[j],zz[j+1],y,yard));
                if(j==0||grid[i,j-1]==null)edges.Add(new V8Edge(2,zz[j],xx[i],xx[i+1],y,yard));
                if(i==0||grid[i-1,j]==null)edges.Add(new V8Edge(3,xx[i],zz[j],zz[j+1],y,yard));
            }
            edges.Sort((a,b)=>{int s=a.side.CompareTo(b.side);if(s!=0)return s;s=a.at.CompareTo(b.at);return s!=0?s:a.from.CompareTo(b.from);});
            var merged=new List<V8Edge>();foreach(var e in edges)
            {
                if(merged.Count>0)
                {
                    int i=merged.Count-1;var last=merged[i];
                    if(last.side==e.side&&Mathf.Abs(last.at-e.at)<.001f&&Mathf.Abs(last.to-e.from)<.001f)
                    {last.to=e.to;last.outdoor=last.outdoor&&e.outdoor;merged[i]=last;continue;}
                }
                merged.Add(e);
            }
            return merged;
        }
        static bool V8GateOn(V8Gate gate,V8Edge edge)
        {
            if(gate.y!=edge.y||Mathf.Abs(gate.nx-edge.Normal.x)>.01f||Mathf.Abs(gate.nz-edge.Normal.z)>.01f)return false;
            float fixedAt=edge.AlongX?gate.z:gate.x,along=edge.AlongX?gate.x:gate.z,width=IngressWidth(gate.broad);
            return Mathf.Abs(fixedAt-edge.at)<.01f&&along-width*.5f>=edge.from-.01f&&along+width*.5f<=edge.to+.01f;
        }
        static bool V8Validate(V8Plan plan,List<V8Edge> edges)
        {
            if(plan==null||plan.id!=MapId||plan.floors==null||plan.floors.Length<2||plan.floors.Length>128
               ||plan.gates==null||plan.gates.Length<4||plan.loot==null||plan.loot.Length<32
               ||!V8GoodPoint(plan.start)||!V8GoodPoint(plan.crucible)||!V8GoodPoint(plan.beacon))return false;
            foreach(var r in plan.floors)
                if(r==null||!V8Level(r.y)||!V8Finite(r.x0)||!V8Finite(r.z0)||!V8Finite(r.x1)||!V8Finite(r.z1)||r.x1-r.x0<1f||r.z1-r.z0<1f)return false;
            for(int i=0;i<plan.floors.Length;i++)for(int j=i+1;j<plan.floors.Length;j++)
                if(plan.floors[i].y==plan.floors[j].y&&plan.floors[i].Bounds.Overlaps(plan.floors[j].Bounds))return false;
            foreach(var g in plan.gates)
                if(!V8GoodPoint(g)||g.y==Deck||!edges.Exists(e=>V8GateOn(g,e)))return false;
            if(plan.stairs!=null)foreach(var s in plan.stairs)
                if(!V8GoodPoint(s)||!V8Finite(s.X)||!V8Finite(s.Z)||!V8Level(s.y)||!V8Level(s.Y)||s.Y<=s.y||s.width<5f||s.width>10f||
                    (Mathf.Abs(s.X-s.x)>.01f&&Mathf.Abs(s.Z-s.z)>.01f)||Vector2.Distance(new Vector2(s.x,s.z),new Vector2(s.X,s.Z))<12f)return false;
            return true;
        }

        static void V8SolidWall(string name,float x,float z,float X,float Z,float y,float h)
        {
            if(Mathf.Abs(X-x)+Mathf.Abs(Z-z)<.03f)return;
            var at=new Vector3((x+X)*.5f,y+h*.5f,(z+Z)*.5f);
            var size=new Vector3(Mathf.Abs(X-x)+.42f,h,Mathf.Abs(Z-z)+.42f);
            var go=IBox(name,at,size,Concrete,true,"wall");Unwalkable(go);Obstacles(y).Add(Foot(at,size));
            bool alongX=size.x>size.z;
            // Small surface trim is a decal-like band; the wall owns the collision.
            IBox("Service wall painted lower band",new Vector3(at.x,y+1.23f,at.z),
                 alongX?new Vector3(size.x-.05f,.14f,size.z+.012f):new Vector3(size.x+.012f,.14f,size.z-.05f),
                 accent[MapId],false,"rust");
        }
        static void V8Perimeter(V8Plan p,List<V8Edge> edges)
        {
            foreach(var edge in edges)
            {
                bool ax=edge.AlongX;float at=edge.at,y=edge.y,h=y< -2?5.62f:edge.outdoor?8f:MapId==1?7.2f:10.4f;
                var gates=new List<V8Gate>();foreach(var g in p.gates)if(V8GateOn(g,edge))gates.Add(g);
                gates.Sort((a,b)=>(ax?a.x:a.z).CompareTo(ax?b.x:b.z));float pos=edge.from;
                void Segment(float a,float b)
                {
                    if(ax)V8SolidWall(edge.outdoor?"Factory yard wall":"Factory perimeter",a,at,b,at,y,h);
                    else V8SolidWall(edge.outdoor?"Factory yard wall":"Factory perimeter",at,a,at,b,y,h);
                }
                foreach(var g in gates)
                {
                    float t=ax?g.x:g.z,w=IngressWidth(g.broad),ap=IngressHeight(g.broad,y);
                    if(t-w*.5f>pos)Segment(pos,t-w*.5f);pos=Mathf.Max(pos,t+w*.5f);
                    if(h-ap>.05f)
                    {
                        Vector3 size=ax?new Vector3(w,h-ap,.42f):new Vector3(.42f,h-ap,w);
                        Unwalkable(IBox("Ingress lintel",g.Feet+Vector3.up*(h+ap)*.5f,size,Concrete,true,"wall"));
                    }
                    GateTunnel(g.Feet,edge.Normal,w,ap,g.broad);
                }
                if(edge.to>pos)Segment(pos,edge.to);
            }
        }

        // Re-use the original detailed textured V6 equipment models and exact V7 colliders,
        // uniformly scaled/rotated into the new authored equipment reservations. No invisible huge
        // collision volume is created for the empty space around a detailed machine.
        sealed class V8Art
        {
            readonly CrestIndustrialDressingResources owner;
            readonly Dictionary<(string cat,int color,int x,int y,int z),DressingBatch> batches=new Dictionary<(string cat,int color,int x,int y,int z),DressingBatch>();
            readonly List<DressingModule> templates=new List<DressingModule>();
            Mesh small,large;
            public V8Art(int map)
            {
                owner=Root.GetComponent<CrestIndustrialDressingResources>();if(!owner)owner=Root.AddComponent<CrestIndustrialDressingResources>();
                foreach(string resource in new[]{"DressingV2","DressingOutdoorV3"})
                {
                    var a=Resources.Load<TextAsset>("SectorCrest/Industrial/"+resource);if(!a)continue;
                    try{var pack=JsonUtility.FromJson<DressingPack>(a.text);foreach(var m in pack.maps)if(m.id==map&&m.modules!=null)templates.AddRange(m.modules);}
                    catch(Exception ex){Debug.LogWarning("V8 equipment template: "+ex.Message);}
                }
            }
            void Visual(DressingCollider part,string cat,int color,Vector3 anchor)
            {
                string kind=CrestIndustrialLook.ArtCategory(part.name,cat,anchor);
                var key=(kind,color,Mathf.FloorToInt(part.p.x/48f),Mathf.RoundToInt(anchor.y/5.5f),Mathf.FloorToInt(part.p.z/48f));
                if(!batches.TryGetValue(key,out var b)){b=new DressingBatch(DressingPeriod(kind));batches.Add(key,b);}
                b.Add(part,true);
            }
            Mesh Round(int sides)
            {
                var unit=new DressingBatch(1,sides);unit.Add(new DressingCollider{shape=1,p=Vector3.zero,s=Vector3.one,rot=Quaternion.identity});
                return owner.Own(unit.Build("Factory V8 cylinder collider "+sides,false));
            }
            void Collider(DressingCollider p)
            {
                if(p.s.x<=.001f||p.s.y<=.001f||p.s.z<=.001f)return;
                var go=new GameObject("V8 equipment collision "+p.name);go.transform.SetParent(geo,false);go.transform.SetPositionAndRotation(p.p,p.rot);
                if(p.shape==1)
                {
                    bool big=p.s.x>1f||p.s.z>1f;if(big&&!large)large=Round(20);if(!big&&!small)small=Round(12);
                    go.transform.localScale=p.s;go.AddComponent<MeshCollider>().sharedMesh=big?large:small;
                }
                else go.AddComponent<BoxCollider>().size=p.s;
                if(p.support||p.s.y>2.6f)Unwalkable(go);
            }
            void BoxPart(string name,Vector3 at,Vector3 size,string category,int color,Vector3 anchor,bool collide)
            {
                var part=new DressingCollider{name=name,p=at,s=size,rot=Quaternion.identity,shape=0,support=collide};Visual(part,category,color,anchor);
                if(collide)Collider(part);
            }
            void CargoBox(V8Prop p)
            {
                var a=p.Feet;bool ax=p.w>=p.d;var size=new Vector3(p.w,p.h,p.d);var center=a+Vector3.up*p.h*.5f;
                int color=MapId==0?0x75634d:MapId==1?0x50665f:0x697688;
                if(p.kind=="crate")color=0x665d49;
                BoxPart(p.name,center,size,"rust",color,a,true);
                for(float h=.18f;h<p.h;h+=Mathf.Max(.4f,p.h-.36f))
                    BoxPart("Container structural frame",a+Vector3.up*h,new Vector3(p.w+.026f,.16f,p.d+.026f),"metal",Iron,a,false);
                int n=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p.w,p.d)/1.1f),2,18);
                for(int i=0;i<n;i++)foreach(float sign in new[]{-1f,1f})
                {
                    float u=(i+.5f)/n-.5f;
                    Vector3 pos=ax?new Vector3(a.x+u*p.w,a.y+p.h*.5f,a.z+sign*p.d*.5f):
                                      new Vector3(a.x+sign*p.w*.5f,a.y+p.h*.5f,a.z+u*p.d);
                    Vector3 rib=ax?new Vector3(.11f,p.h-.40f,.032f):new Vector3(.032f,p.h-.40f,.11f);
                    if(rib.y>.01f)BoxPart("Container side rib",pos,rib,"metal",DarkSteel,a,false);
                }
            }
            public void Place(V8Prop p)
            {
                if(p==null||p.w<=0||p.d<=0||p.h<=0)return;
                var a=p.Feet;var rect=R(p.x-p.w*.5f,p.z-p.d*.5f,p.x+p.w*.5f,p.z+p.d*.5f);
                if(p.kind=="support")
                {
                    BoxPart("Bridge steel support",a+Vector3.up*p.h*.5f,new Vector3(p.w,p.h,p.d),"metal",Iron,a,true);
                    BoxPart("Bridge footing band",a+Vector3.up*.12f,new Vector3(p.w+.02f,.24f,p.d+.02f),"metal",DarkSteel,a,false);
                    Obstacles(p.y).Add(rect);return;
                }
                if(p.kind=="container"||p.kind=="crate"){CargoBox(p);Obstacles(p.y).Add(rect);return;}
                string[] kinds=p.kind=="machine"?new[]{MapId==0?"Press":MapId==1?"FilterRack":"CNC","CNC","Press","RobotCell","Compressor","Casting"}:
                    p.kind=="tank"?new[]{"TankBank","Ladle","External reagent vessels","External chemical vessels","External slag vessels"}:
                    p.kind=="rack"?new[]{"Rack","Service pallet racks"}:
                    p.kind=="pipebank"?new[]{"PipeSkid","DuctBay","Fuel/maintenance skid"}:
                    new[]{"Switchboard","Workbench","Security checkpoint"};
                DressingModule best=null;float factor=0,bestScore=-1;bool turn=false;
                foreach(var t in templates)
                {
                    int rank=Array.IndexOf(kinds,t.kind);if(rank<0||t.parts==null||t.colliders==null||t.w<=0||t.d<=0||t.h<=0)continue;
                    for(int i=0;i<2;i++)
                    {
                        float w=i==0?t.w:t.d,d=i==0?t.d:t.w;
                        float f=Mathf.Min(1.7f,Mathf.Min(p.h/t.h,Mathf.Min(p.w/w,p.d/d)));
                        float score=f*f*w*d/(p.w*p.d)*(1f-.035f*rank);
                        if(score>bestScore){bestScore=score;best=t;factor=f;turn=i==1;}
                    }
                }
                if(best==null||factor<.30f||bestScore<.25f)
                {
                    // Accurate fallback box rather than a phantom filler in the reserved slot.
                    PlantBox(p.name,p.x,p.z,p.y,p.w,p.d,p.h,0x535c59);return;
                }
                Quaternion q=turn?Quaternion.Euler(0,90,0):Quaternion.identity;
                Vector3 origin=new Vector3(best.x,best.y,best.z);
                DressingCollider Fit(DressingCollider b)=>new DressingCollider{name=b.name,p=a+q*((b.p-origin)*factor),
                    s=b.s*factor,rot=q*b.rot,shape=b.shape,support=b.support};
                foreach(var part in best.parts)if(part!=null)Visual(Fit(part),part.cat,part.color,a);
                foreach(var collider in best.colliders)if(collider!=null)Collider(Fit(collider));
                Obstacles(p.y).Add(rect);
            }
            public void Complete()
            {
                foreach(var item in batches)
                {
                    var key=item.Key;var mesh=owner.Own(item.Value.Build("SC mapped Factory V8 "+key.cat,true));if(mesh.vertexCount==0)continue;
                    var go=new GameObject("Factory V8 equipment "+key.cat);go.transform.SetParent(geo,false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>();CrestIndustrialLook.Apply(go,key.color,key.cat);
                }
                Debug.Log($"Sector Crest V8 art: {batches.Count} spatial material chunks");
            }
        }

        static void V8LocalSpawns(V8Plan p)
        {
            // Fixed regular spawn candidates, independently on each storey and nowhere in a
            // shutter or fissure. The V7 server validates hidden position + actual route.
            int added=0;
            foreach(var f in p.floors)
            {
                for(float z=f.z0+3;z<f.z1-2;z+=9)
                for(float x=f.x0+3;x<f.x1-2;x+=9)
                {
                    var feet=new Vector3(x,f.y,z);var point=feet+Vector3.up;
                    if(!ClearPoint(feet,1.55f)||IsNearFissure(feet,3f)||
                        Spawns.Exists(s=>(s-point).sqrMagnitude<100f)||gatedSpawns.Exists(s=>(s-point).sqrMagnitude<36f))continue;
                    bool panel=false;if(p.shutters!=null)foreach(var shutter in p.shutters)
                        if(shutter.y==f.y&&Vector2.Distance(new Vector2(x,z),new Vector2(shutter.x,shutter.z))<shutter.width*.5f+2){panel=true;break;}
                    if(panel)continue;
                    Spawns.Add(point);added++;
                }
            }
            Debug.Log($"Sector Crest V8 local spawns {MapId}: +{added}");
        }

        static void V8Weather(V8Plan p)
        {
            // Local stains derived from this blueprint, never coordinates from the old arena.
            var marks=new List<CrestIndustrialWeathering.Mark>();Physics.SyncTransforms();
            if(p.props!=null)foreach(var prop in p.props)
            {
                int i=0;foreach(var o in new[]{new Vector2(prop.w*.5f+1.5f,0),new Vector2(-prop.w*.5f-1.5f,0),new Vector2(0,prop.d*.5f+1.5f),new Vector2(0,-prop.d*.5f-1.5f)})
                {
                    var at=prop.Feet+new Vector3(o.x,.019f,o.y);
                    if(!ClearPoint(at,1.15f)||IsNearFissure(at,1.4f)||IsNearWeatherPortal(at,2f))continue;
                    bool real=Physics.Raycast(at+Vector3.up*.27f,Vector3.down,out var hit,.40f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                         hit.collider&&hit.collider.transform.IsChildOf(geo)&&Mathf.Abs(hit.point.y-prop.y)<.06f;
                    if(!real)continue;
                    float angle=(CrestIndustrialLook.ArtHash(at,93)%360u)*Mathf.Deg2Rad;
                    Vector3 u=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)),v=Vector3.Cross(Vector3.up,u);
                    int tile=(int)(CrestIndustrialLook.ArtHash(at,61)%8u);
                    marks.Add(new CrestIndustrialWeathering.Mark(at,u,v,Vector3.up,2.1f,1.65f,tile,false));if(++i>=2)break;
                }
            }
            if(p.walls!=null)foreach(var w in p.walls)
            {
                float len=Vector2.Distance(new Vector2(w.x,w.z),new Vector2(w.X,w.Z));if(len<3.2f)continue;
                Vector3 u=new Vector3(w.X-w.x,0,w.Z-w.z).normalized,n=Vector3.Cross(u,Vector3.up);
                for(int i=0;i<2;i++)
                {
                    float t=i==0?.33f:.71f;float h=Mathf.Min(w.h*.54f,2.35f);var normal=i==0?n:-n;
                    Vector3 at=new Vector3(Mathf.Lerp(w.x,w.X,t),w.y+h,Mathf.Lerp(w.z,w.Z,t))+normal*.223f;
                    int tile=(int)(CrestIndustrialLook.ArtHash(at,17)%8u);
                    marks.Add(new CrestIndustrialWeathering.Mark(at,i==0?u:-u,Vector3.up,normal,Mathf.Min(len*.22f,3.8f),Mathf.Min(w.h*.62f,2.7f),tile,true));
                }
            }
            if(marks.Count>0)Root.AddComponent<CrestIndustrialWeathering>().Build(marks);
        }

        // V9: no luminous white objects floating in the yard. A ceiling fixture
        // is fixed to a real slab; exposed ones use a wall arm or an occupied equipment
        // footprint. If there is no suitable mount, the non-physical static pool can
        // remain, but there is no floating visible lens. No dynamic Light is created.
        static void V9MountedFixture(V8Plan plan,Vector3 position,int color,float range,float intensity,
                                     List<V8Edge> edges,HashSet<V8Prop> usedPoles)
        {
            Vector2 xz=new Vector2(position.x,position.z);
            V8Floor ground=null,cellar=null,deck=null;
            foreach(var f in plan.floors)if(V8Contains(f.Bounds,xz))
            {
                if(f.y==0)ground=f;else if(f.y==BasementY)cellar=f;else if(f.y==Deck)deck=f;
            }
            float ceiling=float.NaN;
            if(position.y<0&&cellar!=null)
            {
                bool hole=false;
                foreach(var c in basementCuts)if(Inflate(c,.2f).Contains(xz)){hole=true;break;}
                if(!hole)ceiling=ground!=null?-.36f:-.335f;
            }
            else if(position.y>=0)
            {
                if(deck!=null&&position.y<4.55f)ceiling=Deck-.36f;
                else if(ground!=null&&!ground.outdoor)ceiling=MapId==1?7.10f:10.30f;
            }
            if(float.IsFinite(ceiling))
            {
                var mount=new Vector3(position.x,ceiling-.22f,position.z);
                IBox("Ceiling lamp housing",mount+Vector3.up*.1675f,new Vector3(1.02f,.105f,.28f),DarkSteel,false,"metal");
                CrestIndustrialLook.Fixture(mount,color,range,intensity,true,true);
                return;
            }
            float y=position.y<0?BasementY:0f;
            bool upper=deck!=null&&position.y>=Deck+.25f;
            // Gallery railing already exists around its outer edge; an arm can mount
            // on a rail post without creating a new obstacle. Do not mount at stair exits.
            if(upper)
            {
                V8Edge bestEdge=default;Vector3 best=Vector3.zero;float nearest=7.5f;
                foreach(var e in V8Boundary(plan,Deck))
                {
                    if(e.to-e.from<1.6f)continue;
                    float t=Mathf.Clamp(e.AlongX?position.x:position.z,e.from+.65f,e.to-.65f);
                    var a=e.AlongX?new Vector3(t,Deck,e.at):new Vector3(e.at,Deck,t);
                    float d=Vector2.Distance(xz,new Vector2(a.x,a.z));if(d>=nearest)continue;
                    bool stair=false;foreach(var landing in galleryLandings)if(Vector2.Distance(new Vector2(landing.x,landing.z),new Vector2(a.x,a.z))<4.5f){stair=true;break;}
                    if(stair)continue;nearest=d;best=a;bestEdge=e;
                }
                if(best!=Vector3.zero)
                {
                    var top=best+Vector3.up*3.1f;
                    var light=top-bestEdge.Normal*.62f-Vector3.up*.16f;
                    IBox("Gallery lamp upright",best+Vector3.up*1.55f,new Vector3(.13f,3.10f,.13f),DarkSteel,false,"metal");
                    Pipe("Gallery lamp arm",top,light+Vector3.up*.16f,.12f,Iron);
                    IBox("Gallery lamp housing",light+Vector3.up*.16f,new Vector3(1.02f,.10f,.29f),DarkSteel,false,"metal");
                    CrestIndustrialLook.Fixture(light,color,range,intensity,true,true);return;
                }
            }
            // On any exposed floor try a real perimeter edge, never a gate mouth.
            Vector3 wall=Vector3.zero;Vector3 normal=Vector3.zero;float nearestWall=11f;bool found=false;
            foreach(var edge in edges)
            {
                if(edge.y!=y||edge.to-edge.from<2f)continue;
                float t=Mathf.Clamp(edge.AlongX?position.x:position.z,edge.from+.8f,edge.to-.8f);
                bool doorway=false;foreach(var g in plan.gates)
                {
                    if(!V8GateOn(g,edge))continue;
                    float center=edge.AlongX?g.x:g.z;if(Mathf.Abs(t-center)<IngressWidth(g.broad)*.5f+1.2f){doorway=true;break;}
                }
                if(doorway)continue;
                var a=edge.AlongX?new Vector3(t,y,edge.at):new Vector3(edge.at,y,t);
                float d=Vector2.Distance(xz,new Vector2(a.x,a.z));if(d>=nearestWall)continue;
                nearestWall=d;wall=a;normal=edge.Normal;found=true;
            }
            if(found)
            {
                var attach=wall+Vector3.up*(y<0?4.7f:6.4f)-normal*.22f;
                var light=attach-normal*.73f-Vector3.up*.16f;
                Pipe("Wall practical support arm",attach,light+Vector3.up*.16f,.16f,DarkSteel);
                IBox("Wall practical housing",light+Vector3.up*.16f,new Vector3(1.02f,.10f,.29f),DarkSteel,false,"metal");
                CrestIndustrialLook.Fixture(light,color,range,intensity,true,true);return;
            }
            // Central exterior: a lamp post only over a reserved solid prop footprint,
            // never a new obstacle in an aisle or on a staircase. Uniform physical pole.
            V8Prop pole=null;float bestDistance=9f;
            if(plan.props!=null)foreach(var prop in plan.props)
            {
                if(prop.y!=y||prop.h<1.2f||prop.w<1.3f||prop.d<1.3f||prop.kind=="support"||usedPoles.Contains(prop))continue;
                var q=new Vector2(prop.x,prop.z);float d=Vector2.Distance(xz,q);
                if(d>=bestDistance)continue;
                bool bridge=false;foreach(var f in plan.floors)if(f.y==Deck&&Inflate(f.Bounds,.6f).Contains(q)){bridge=true;break;}
                if(bridge)continue;
                pole=prop;bestDistance=d;
            }
            if(pole!=null)
            {
                usedPoles.Add(pole);
                float h=Mathf.Max(pole.h+1.1f,Mathf.Clamp(position.y-y,4.7f,7.0f));
                var basePoint=pole.Feet;var top=basePoint+Vector3.up*h;
                // Inside the previously reserved equipment rectangle: no new occupied area.
                Unwalkable(IBox("Equipment mounted lamp pole",basePoint+Vector3.up*h*.5f,new Vector3(.18f,h,.18f),Iron,true,"metal"));
                var light=top+Vector3.right*.65f-Vector3.up*.16f;
                Pipe("Equipment mounted lamp arm",top,light+Vector3.up*.16f,.12f,Iron);
                IBox("Equipment mounted lamp housing",light+Vector3.up*.16f,new Vector3(1.02f,.10f,.29f),DarkSteel,false,"metal");
                CrestIndustrialLook.Fixture(light,color,range,intensity,true,true);return;
            }
            CrestIndustrialLook.Fixture(position,color,range,intensity,true,false);
        }

        static bool TryBuildUniqueV8()
        {
            ActiveV8=null;var asset=Resources.Load<TextAsset>("SectorCrest/Industrial/"+V8Resources[MapId]);if(!asset)return false;
            V8Plan plan;
            try{plan=JsonUtility.FromJson<V8Plan>(asset.text);}
            catch(Exception e){Debug.LogWarning("V8 layout parse: "+e.Message);return false;}
            if(plan==null||plan.floors==null||plan.floors.Length>128)return false;
            foreach(var f in plan.floors)if(f==null)return false;
            var edges=V8Boundary(plan,0);edges.AddRange(V8Boundary(plan,BasementY));
            if(!V8Validate(plan,edges)){Debug.LogWarning("V8 invalid layout; using legacy arena");return false;}
            ActiveV8=plan;CrestIndustrialLook.Begin(MapId,geo);
            var cutGround=new List<Rect>();var cutCellar=new List<Rect>();
            if(plan.stairs!=null)foreach(var s in plan.stairs)if(s.y==BasementY&&s.Y==0)
            {var rect=FlightRect(s.Route);cutGround.Add(rect);basementCuts.Add(rect);}
            if(plan.fissures!=null)foreach(var f in plan.fissures)if(V8GoodPoint(f)&&f.y!=Deck)
                AddFissureCuts(f.x,f.z,f.y< -2?cutCellar:cutGround);
            float minX=999,maxX=-999,minZ=999,maxZ=-999;
            foreach(var f in plan.floors)
            {
                Rect r=f.Bounds;
                minX=Mathf.Min(minX,r.xMin);maxX=Mathf.Max(maxX,r.xMax);minZ=Mathf.Min(minZ,r.yMin);maxZ=Mathf.Max(maxZ,r.yMax);
                if(f.y==0&&f.outdoor)OutdoorPavementCut(r,cutGround);
                else if(f.y==0)FloorCut(r,cutGround,0);
                else if(f.y==BasementY)FloorCut(r,cutCellar,BasementY);
                else FloorSlab(r,Deck);
                if(f.y==0&&!f.outdoor)RoofRect(r,MapId==1?7.42f:10.62f,"Factory roof");
            }
            // Cellar sections outside the ground footprint are covered with inaccessible roof,
            // not an accidental extra playable rectangle. Ground/stair openings remain intact.
            foreach(var f in plan.floors)if(f.y==BasementY)
            {
                var exposed=new List<Rect>{f.Bounds};
                foreach(var g in plan.floors)if(g.y==0)
                {
                    var next=new List<Rect>();
                    foreach(var r in exposed)
                    {
                        float x0=Mathf.Max(r.xMin,g.x0),x1=Mathf.Min(r.xMax,g.x1),z0=Mathf.Max(r.yMin,g.z0),z1=Mathf.Min(r.yMax,g.z1);
                        if(x0>=x1||z0>=z1){next.Add(r);continue;}
                        next.Add(R(r.xMin,r.yMin,x0,r.yMax));next.Add(R(x1,r.yMin,r.xMax,r.yMax));
                        next.Add(R(x0,r.yMin,x1,z0));next.Add(R(x0,z1,x1,r.yMax));
                    }
                    exposed=next;
                }
                foreach(var r in exposed)if(r.width>.001f&&r.height>.001f)RoofRect(r,-.015f,"Cellar inaccessible roof");
            }
            MapWidth=maxX-minX;MapDepth=maxZ-minZ;UniqueCenterX=(maxX+minX)*.5f;UniqueCenterZ=(maxZ+minZ)*.5f;
            RadarExtent=Mathf.Max(new Vector2(minX-19,minZ-19).magnitude,new Vector2(maxX+19,maxZ+19).magnitude,
                new Vector2(minX-19,maxZ+19).magnitude,new Vector2(maxX+19,minZ-19).magnitude);
            V8Perimeter(plan,edges);
            if(plan.stairs!=null)foreach(var s in plan.stairs)OrdinaryStairs(s.Route,s.y==BasementY);
            if(plan.fissures!=null)foreach(var f in plan.fissures)if(V8GoodPoint(f)&&f.y!=Deck)Fissure(f.x,f.z,f.y);
            if(plan.walls!=null)foreach(var w in plan.walls)if(w!=null)V8SolidWall("Industrial interior partition",w.x,w.z,w.X,w.Z,w.y,w.h);
            var art=new V8Art(MapId);if(plan.props!=null)foreach(var prop in plan.props)art.Place(prop);art.Complete();
            CrestMapDetailV10.Build(MapId,Root,geo,asset,new Rect(minX,minZ,maxX-minX,maxZ-minZ));
            GalleryRails();
            Start=SafeAt(plan.start.x,plan.start.z,plan.start.y,4.7f)+Vector3.up;
            Crucible=SafeAt(plan.crucible.x,plan.crucible.z,plan.crucible.y,3f)+Vector3.up;
            Beacon=SafeAt(plan.beacon.x,plan.beacon.z,plan.beacon.y,1f)+Vector3.up;Exit=Vector3.zero;
            var usedPoles=new HashSet<V8Prop>();
            if(plan.lights!=null)foreach(var l in plan.lights)if(V8GoodPoint(l))V9MountedFixture(plan,l.Feet,l.color,l.range,l.intensity,edges,usedPoles);
            foreach(var f in plan.floors)
            {
                AirGrid(f.Bounds,f.y,f.y==Deck?9f:12f);
                // One stationary route light on small unlit cells; V7's bounded lighting
                // implementation caps fixtures and never adds realtime lights.
                if(f.y==0&&f.outdoor)continue;
                Vector3 c=new Vector3(f.Bounds.center.x,f.y+(f.y< -2?5.3f:f.y>2?4f:MapId==1?6.6f:9.5f),f.Bounds.center.y);
                if(f.Bounds.width*f.Bounds.height>150f)V9MountedFixture(plan,c,0xa0aaa1,14f,.72f,edges,usedPoles);
            }
            foreach(var l in plan.loot)if(V8GoodPoint(l))LootAt(l.x,l.z,l.y);
            // Reserve distant existing safe loot anchors for the rotating guarded module.
            // Keep the initial starter/ammo/medicine drops unchanged (slots 0–7).
            var upgradeChoices=new List<int>();
            for(int i=8;i<Loot.Count;i++)
                if(i!=24&&i!=25&&i!=26&&i!=27 && (Loot[i]-Start).sqrMagnitude>20f*20f)upgradeChoices.Add(i);
            while(UpgradeLootSlots.Count<3&&upgradeChoices.Count>0)
            {
                int best=upgradeChoices[0];float bestDistance=-1;
                foreach(int i in upgradeChoices)
                {
                    float d=(Loot[i]-Start).sqrMagnitude;
                    foreach(int chosen in UpgradeLootSlots)d=Mathf.Min(d,(Loot[i]-Loot[chosen]).sqrMagnitude);
                    if(d>bestDistance){bestDistance=d;best=i;}
                }
                UpgradeLootSlots.Add(best);upgradeChoices.Remove(best);
            }
            if(plan.spawns!=null)foreach(var s in plan.spawns)if(V8GoodPoint(s))OpenAt(s.x,s.z,s.y,s.boss);
            FinalizeFissureSpawns();V8LocalSpawns(plan);
            IBox("Siren beacon",Beacon-Vector3.up*.35f,new Vector3(.5f,1.3f,.5f),0xeaa23e,false,"emissive");
            CrestIndustrialLook.Complete();V8Weather(plan);Root.AddComponent<CrestPortalDarkness>();
            OpenGates=Spawns.Count;Spawns.AddRange(gatedSpawns);
            Debug.Log($"Sector Crest unique V9 {MapId} {plan.name}: {MapWidth}x{MapDepth}m, {Spawns.Count} spawn candidates, {Loot.Count} loot, {gatedSpawns.Count} hidden entrances");
            return true;
        }
    }
}

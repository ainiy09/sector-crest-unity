using System.Collections.Generic;
using UnityEngine;
using Unity.AI.Navigation;
namespace SectorCrest.FullGame
{
    // Deterministic factory geometry, all GameObjects are direct children of the map root.
    public static partial class CrestMap
    {
        public const float BasementY=-6f;
        public static int MapId {get;private set;}
        public static float MapWidth {get;private set;}
        public static float MapDepth {get;private set;}
        public static float RadarExtent {get;private set;}
        public static readonly List<Rect> Basement=new List<Rect>(),BasementMachinery=new List<Rect>(),BasementRises=new List<Rect>();
        internal static readonly List<int> UpgradeLootSlots=new List<int>(3);
        static readonly List<Rect> upperObstacles=new List<Rect>(), basementCuts=new List<Rect>();
        internal static IReadOnlyList<Rect> RadarUpperObstacles=>upperObstacles;
        static readonly List<Vector3> gatedSpawns=new List<Vector3>(), StairLandings=new List<Vector3>(),galleryLandings=new List<Vector3>();
        static readonly Dictionary<Vector3,float> galleryLandingWidths=new Dictionary<Vector3,float>();
        static readonly HashSet<Vector3> bossSpawns=new HashSet<Vector3>();
        static readonly int[] accent={0xd38942,0x69917f,0x918a72};
        const int Iron=0x505555, DarkSteel=0x303b40, Concrete=0x606769, Floor=0x55595a, Brass=0xc4a043;
        internal struct Flight
        {
            public Vector3 a,b;public float width;
            public Flight(float ax,float az,float ay,float bx,float bz,float by,float w=8)
            {a=new Vector3(ax,ay,az);b=new Vector3(bx,by,bz);width=w;}
        }
        struct Ingress
        {
            public float t;public int side;public bool broad,playerDoor;
            public Ingress(int side,float t,bool broad,bool playerDoor=false){this.side=side;this.t=t;this.broad=broad;this.playerDoor=playerDoor;}
        }
        public static bool BossSpawnAllowed(Vector3 point)=>bossSpawns.Contains(point);
        static Rect R(float a,float b,float c,float d)=>Rect.MinMaxRect(a,b,c,d);
        static Rect Inflate(Rect r,float x)=>R(r.xMin-x,r.yMin-x,r.xMax+x,r.yMax+x);
        static Rect Foot(Vector3 at,Vector3 size)=>R(at.x-size.x*.5f,at.z-size.z*.5f,at.x+size.x*.5f,at.z+size.z*.5f);
        static void ResetIndustrial(bool campaign,int id)
        {
            MapId=campaign?0:Mathf.Clamp(id,0,2);MapWidth=MapDepth=0;RadarExtent=92;
            Basement.Clear();BasementMachinery.Clear();BasementRises.Clear();UpgradeLootSlots.Clear();upperObstacles.Clear();
            gatedSpawns.Clear();bossSpawns.Clear();PortalShadeAreas.Clear();portalClearance.Clear();pendingFissures.Clear();fissureLaunchFeet.Clear();StairLandings.Clear();galleryLandings.Clear();galleryLandingWidths.Clear();basementCuts.Clear();OpenGates=0;
            Beacon=new Vector3(-1,Deck+1,25);Crucible=new Vector3(-3,1,0);
        }
        static List<Rect> Obstacles(float y)=>y< -2?BasementMachinery:y>2?upperObstacles:Machinery;
        static List<Rect> Floors(float y)=>y< -2?Basement:y>2?Gallery:Ground;
        static GameObject IBox(string name,Vector3 p,Vector3 size,int color=Iron,bool collide=true,string category=null)
        {
            var obj=Box(name,p,size,color,collide);CrestIndustrialLook.Apply(obj,color,category);return obj;
        }
        static GameObject ICylinder(string name,Vector3 p,Vector3 size,int color,bool collide=true,string category="metal")
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);obj.name=name;obj.transform.SetParent(geo,false);
            obj.transform.position=p;obj.transform.localScale=size;
            var old=obj.GetComponent<Collider>();old.enabled=false;Object.Destroy(old);
            // Primitive cylinders otherwise use a nonuniform capsule (much too large vertically for tanks).
            // Preserve the original mesh for physics before the material's UV-only render mesh replacement.
            if(collide)obj.AddComponent<MeshCollider>().sharedMesh=obj.GetComponent<MeshFilter>().sharedMesh;
            CrestIndustrialLook.Apply(obj,color,category);return obj;
        }
        static void Pipe(string name,Vector3 a,Vector3 b,float diameter,int color)
        {
            var v=b-a;var obj=ICylinder(name,(a+b)*.5f,new Vector3(diameter,v.magnitude*.5f,diameter),color,false,"pipe");
            obj.transform.rotation=Quaternion.FromToRotation(Vector3.up,v.normalized);
        }
        static void Unwalkable(GameObject obj){var m=obj.AddComponent<NavMeshModifier>();m.overrideArea=true;m.area=1;}
        static void FloorSlab(Rect r,float y)
        {
            if(r.width<.001f||r.height<.001f)return;
            IBox(y< -2?"Basement concrete floor":y>2?"Gallery steel floor":"Factory concrete floor",
                new Vector3(r.center.x,y-.18f,r.center.y),new Vector3(r.width,.36f,r.height),
                y< -2?0x484b4a:y>2?0x484f52:Floor,true,y>2?"grate":"floor");Floors(y).Add(r);
        }
        static void FloorCut(Rect bounds,List<Rect> cuts,float y)
        {
            var fragments=new List<Rect>{bounds};
            foreach(var c in cuts)
            {
                var next=new List<Rect>();
                foreach(var f in fragments)
                {
                    float x0=Mathf.Max(f.xMin,c.xMin),x1=Mathf.Min(f.xMax,c.xMax),z0=Mathf.Max(f.yMin,c.yMin),z1=Mathf.Min(f.yMax,c.yMax);
                    if(x0>=x1||z0>=z1){next.Add(f);continue;}
                    next.Add(R(f.xMin,f.yMin,x0,f.yMax));next.Add(R(x1,f.yMin,f.xMax,f.yMax));
                    next.Add(R(x0,f.yMin,x1,z0));next.Add(R(x0,z1,x1,f.yMax));
                }
                fragments=next;
            }
            foreach(var f in fragments)FloorSlab(f,y);
        }
        static Rect FlightRect(Flight f)
        {
            var dir=f.b-f.a;
            float w=Mathf.Abs(dir.x)<.01f?f.width*.5f:0,d=Mathf.Abs(dir.z)<.01f?f.width*.5f:0;
            return R(Mathf.Min(f.a.x,f.b.x)-w,Mathf.Min(f.a.z,f.b.z)-d,Mathf.Max(f.a.x,f.b.x)+w,Mathf.Max(f.a.z,f.b.z)+d);
        }
        static void WallLine(string name,float x,float z,float X,float Z,float y,float h,int color=Concrete,bool track=true)
        {
            if(Mathf.Abs(X-x)+Mathf.Abs(Z-z)<.03f)return;
            var at=new Vector3((x+X)*.5f,y+h*.5f,(z+Z)*.5f);var size=new Vector3(Mathf.Abs(X-x)+.42f,h,Mathf.Abs(Z-z)+.42f);
            IBox(name,at,size,color,true,"wall");if(track)Obstacles(y).Add(Foot(at,size));
        }
        static void WallHoles(string name,bool alongX,float fixedAt,float from,float to,float y,float h,float[] doors,float doorWidth=6.2f)
        {
            System.Array.Sort(doors);float p=from;
            foreach(float center in doors)
            {
                float a=Mathf.Max(from,center-doorWidth*.5f),b=Mathf.Min(to,center+doorWidth*.5f);
                if(a>p)Segment(p,a);p=Mathf.Max(p,b);
                if(h>4.1f)
                {
                    var q=alongX?new Vector3(center,y+(h+4.1f)*.5f,fixedAt):new Vector3(fixedAt,y+(h+4.1f)*.5f,center);
                    Unwalkable(IBox("Door lintel",q,alongX?new Vector3(b-a,h-4.1f,.42f):new Vector3(.42f,h-4.1f,b-a),DarkSteel,true,"metal"));
                }
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float t=center+sign*(doorWidth*.5f+.06f);
                    IBox("Door frame",alongX?new Vector3(t,y+2,fixedAt):new Vector3(fixedAt,y+2,t),
                         alongX?new Vector3(.14f,4,.55f):new Vector3(.55f,4,.14f),accent[MapId],false,"rust");
                }
                if(alongX){AirNodes.Add(new Vector3(center,y+2.55f,fixedAt-2));AirNodes.Add(new Vector3(center,y+2.55f,fixedAt+2));}
                else{AirNodes.Add(new Vector3(fixedAt-2,y+2.55f,center));AirNodes.Add(new Vector3(fixedAt+2,y+2.55f,center));}
            }
            if(to>p)Segment(p,to);
            void Segment(float a,float b){if(alongX)WallLine(name,a,fixedAt,b,fixedAt,y,h);else WallLine(name,fixedAt,a,fixedAt,b,y,h);}
        }
        static void RoofRect(Rect r,float top,string name)
        {
            Unwalkable(IBox(name,new Vector3(r.center.x,top-.16f,r.center.y),new Vector3(r.width,.32f,r.height),DarkSteel,true,"ceiling"));
        }
        static void Room(string name,Rect r,float y,bool northSouth=true)
        {
            float h=y< -2?5.62f:4.30f,cx=r.center.x,cz=r.center.y;
            if(northSouth)
            {
                WallHoles(name+" wall",true,r.yMin,r.xMin,r.xMax,y,h,new[]{cx});
                WallHoles(name+" wall",true,r.yMax,r.xMin,r.xMax,y,h,new[]{cx});
                WallLine(name+" wall",r.xMin,r.yMin,r.xMin,r.yMax,y,h);WallLine(name+" wall",r.xMax,r.yMin,r.xMax,r.yMax,y,h);
            }
            else
            {
                WallHoles(name+" wall",false,r.xMin,r.yMin,r.yMax,y,h,new[]{cz});
                WallHoles(name+" wall",false,r.xMax,r.yMin,r.yMax,y,h,new[]{cz});
                WallLine(name+" wall",r.xMin,r.yMin,r.xMax,r.yMin,y,h);WallLine(name+" wall",r.xMin,r.yMax,r.xMax,r.yMax,y,h);
            }
            if(y>=-2)RoofRect(r,h+y+.22f,name+" ceiling");
            PlantBox(name+" equipment",northSouth?r.xMin+2.5f:cx,northSouth?cz:r.yMin+2.5f,y,northSouth?2.1f:5,northSouth?5:2.1f,1.8f,DarkSteel);
            CrestIndustrialLook.Fixture(new Vector3(cx,y+(y< -2?5.25f:4.3f),cz),0x6a8993,7,.55f,true);
            AirNodes.Add(new Vector3(cx,y+2.55f,cz));
        }
        static void PlantBox(string name,float x,float z,float y,float w,float d,float h,int color)
        {
            var p=new Vector3(x,y+h*.5f,z);var size=new Vector3(w,h,d);
            var obj=IBox(name,p,size,color,true,"metal");if(h>2.6f)Unwalkable(obj);Obstacles(y).Add(Foot(p,size));
            IBox("Machine footing",new Vector3(x,y+.12f,z),new Vector3(w+.24f,.24f,d+.24f),DarkSteel,false,"metal");
            IBox("Machine stripe",new Vector3(x,y+Mathf.Min(h*.72f,2),z),new Vector3(w+.025f,.18f,d+.025f),accent[MapId],false,"hazard");
            for(int i=-1;i<=1;i++)IBox("Panel relief",new Vector3(x+i*w*.22f,y+Mathf.Min(h*.5f,1.3f),z-d*.5f-.025f),new Vector3(w*.18f,.55f,.08f),DarkSteel,false,"metal");
        }
        static void Vessel(string name,float x,float z,float y,float diameter,float h,int color,bool hot=false)
        {
            var at=new Vector3(x,y+h*.5f,z);var obj=ICylinder(name,at,new Vector3(diameter,h*.5f,diameter),color,true,"metal");Unwalkable(obj);
            // Conservative AABB for deterministic blueprint clearance; actual collision is the round mesh.
            Obstacles(y).Add(R(x-diameter*.5f,z-diameter*.5f,x+diameter*.5f,z+diameter*.5f));
            foreach(float level in new[]{.22f,h*.48f,h-.25f})ICylinder("Vessel rim",new Vector3(x,y+level,z),new Vector3(diameter+.18f,.11f,diameter+.18f),Iron,false,"rust");
            float p=diameter*.5f;
            Pipe("Overhead service pipe",new Vector3(x,y+h-.3f,z-p),new Vector3(x,y+h-.3f,z-p-3.5f),1.25f,Iron);
            if(hot)
            {
                IBox("Furnace mouth",new Vector3(x,y+1.45f,z-p-.04f),new Vector3(diameter*.56f,1.35f,.2f),0x542a1a,false,"rust");
                for(int i=0;i<3;i++)IBox("Furnace radiant slit",new Vector3(x,y+1.03f+i*.36f,z-p-.16f),new Vector3(diameter*.43f,.105f,.06f),0xf86b24,false,"emissive");
                CrestIndustrialLook.Fixture(new Vector3(x,y+3.1f,z-p-1f),0xff6327,12,2.1f,false);
            }
        }
        static void CoverBlock(float x,float z,float y)
        {
            var p=new Vector3(x,y+.575f,z);var size=new Vector3(3,1.15f,3);
            IBox("Cargo crate",p,size,0x504d43,true,"rust");Obstacles(y).Add(Foot(p,size));
            foreach(int i in new[]{-1,1})IBox("Crate frame",new Vector3(x+i*1.36f,y+.575f,z),new Vector3(.22f,1.175f,3.04f),DarkSteel,false,"metal");
        }
        static void RailAlong(Vector3 a,Vector3 b)
        {
            var d=b-a;float len=d.magnitude;if(len<.08f)return;var q=Quaternion.LookRotation(d.normalized);var mid=(a+b)*.5f;
            var bar=IBox("Railing collision",mid+q*Vector3.up*.63f,new Vector3(.13f,1.26f,len),DarkSteel,true,"metal");bar.transform.rotation=q;
            bar.GetComponent<Renderer>().enabled=false;Unwalkable(bar);
            foreach(float h in new[]{.52f,1.13f})IBox("Safety handrail",mid+q*Vector3.up*h,new Vector3(.095f,.095f,len),Brass,false,"hazard").transform.rotation=q;
            int n=Mathf.Max(1,Mathf.CeilToInt(len/3.5f));
            for(int i=0;i<=n;i++)IBox("Handrail upright",Vector3.Lerp(a,b,i/(float)n)+Vector3.up*.55f,new Vector3(.09f,1.1f,.09f),Brass,false,"metal");
        }
        static void OrdinaryStairs(Flight f,bool lower)
        {
            var v=f.b-f.a;float len=v.magnitude;var q=Quaternion.LookRotation(v);
            var flat=new Vector3(v.x,0,v.z).normalized;var side=Vector3.Cross(Vector3.up,flat);var yaw=Quaternion.LookRotation(flat);float run=new Vector2(v.x,v.z).magnitude;
            // Smooth, traversable collision surface under visible horizontal treads; no vertical ladder or jump link.
            var g=IBox("Stair ramp collider",(f.a+f.b)*.5f-q*Vector3.up*.16f,new Vector3(f.width,.32f,len),DarkSteel,true,"metal");g.transform.rotation=q;g.GetComponent<Renderer>().enabled=false;
            int n=Mathf.CeilToInt((f.b.y-f.a.y)/.24f);float rise=(f.b.y-f.a.y)/n,step=run/n;
            for(int i=0;i<n;i++)
            {
                var p=f.a+flat*((i+.5f)*step)+Vector3.up*((i+1)*rise-.1f);
                IBox("Stair tread",p,new Vector3(f.width,.20f,step+.009f),DarkSteel,false,"grate").transform.rotation=yaw;
                IBox("Stair nosing",p-flat*(step*.49f)+Vector3.up*.102f,new Vector3(f.width-.1f,.018f,.06f),Brass,false,"hazard").transform.rotation=yaw;
            }
            foreach(int s in new[]{-1,1})RailAlong(f.a+side*f.width*.5f*s,f.b+side*f.width*.5f*s);
            Rises.Add(FlightRect(f));if(lower)
            {
                BasementRises.Add(FlightRect(f));RailAlong(new Vector3(f.a.x,0,f.a.z)+side*f.width*.5f,new Vector3(f.a.x,0,f.a.z)-side*f.width*.5f);
                foreach(int s in new[]{-1,1})RailAlong(new Vector3(f.a.x,0,f.a.z)+side*f.width*.5f*s,new Vector3(f.b.x,0,f.b.z)+side*f.width*.5f*s);
            }
            else {galleryLandings.Add(f.b);galleryLandingWidths[f.b]=f.width;Machinery.Add(FlightRect(f));}
            StairLandings.Add(f.a-flat*1.1f+Vector3.up*.03f);StairLandings.Add(f.b+flat*1.1f+Vector3.up*.03f);
            AirNodes.Add(f.a-flat*2f+Vector3.up*2.7f);
            for(float t=.12f;t<1;t+=.23f)AirNodes.Add(Vector3.Lerp(f.a,f.b,t)+Vector3.up*2.7f);
            AirNodes.Add(f.b+flat*2f+Vector3.up*2.7f);
        }
        static void GallerySlab(float a,float b,float c,float d)=>FloorSlab(R(a,b,c,d),Deck);
        static void GalleryRails()
        {
            foreach(var g in Gallery)
            for(int k=0;k<4;k++)
            {
                bool alongX=k==0||k==2;float fixedAt=k==0?g.yMin:k==1?g.xMax:k==2?g.yMax:g.xMin;
                float lo=alongX?g.xMin:g.yMin,hi=alongX?g.xMax:g.yMax,outward=k==0||k==3?-1:1;
                var blocked=new List<Vector2>();
                foreach(var other in Gallery)
                {
                    if(other.Equals(g))continue;
                    float side=alongX?(outward<0?other.yMax:other.yMin):(outward<0?other.xMax:other.xMin);
                    if(Mathf.Abs(side-fixedAt)<.03f)blocked.Add(new Vector2(alongX?other.xMin:other.yMin,alongX?other.xMax:other.yMax));
                }
                foreach(var landing in galleryLandings)
                {
                    if(Mathf.Abs((alongX?landing.z:landing.x)-fixedAt)>.06f)continue;
                    float t=alongX?landing.x:landing.z;float gap=galleryLandingWidths.TryGetValue(landing,out float stairWidth)?stairWidth*.5f+.1f:4.1f;blocked.Add(new Vector2(t-gap,t+gap));
                }
                blocked.Sort((a,b)=>a.x.CompareTo(b.x));float pos=lo;
                foreach(var b in blocked){if(b.y<pos||b.x>hi)continue;float edge=Mathf.Clamp(b.x,lo,hi);if(edge>pos+.05f)Segment(pos,edge);pos=Mathf.Max(pos,Mathf.Min(hi,b.y));}
                if(hi>pos+.05f)Segment(pos,hi);
                void Segment(float a,float b){RailAlong(alongX?new Vector3(a,Deck,fixedAt):new Vector3(fixedAt,Deck,a),alongX?new Vector3(b,Deck,fixedAt):new Vector3(fixedAt,Deck,b));}
            }
        }
        static void Perimeter(Rect r,float y,Ingress[] ingress)
        {
            float h=y< -2?5.62f:12f;
            for(int side=0;side<4;side++)
            {
                bool alongX=side==0||side==2;float fixedAt=side==0?r.yMax:side==1?r.xMax:side==2?r.yMin:r.xMin;
                float lo=alongX?r.xMin:r.yMin,hi=alongX?r.xMax:r.yMax;
                var openings=new List<Ingress>();foreach(var item in ingress)if(item.side==side)openings.Add(item);openings.Sort((a,b)=>a.t.CompareTo(b.t));
                float pos=lo;
                foreach(var gate in openings)
                {
                    float w=gate.playerDoor?10f:IngressWidth(gate.broad);if(gate.t-w*.5f>pos)Segment(pos,gate.t-w*.5f);pos=gate.t+w*.5f;
                    float aperture=gate.playerDoor?6.2f:IngressHeight(gate.broad,y);
                    if(h-aperture>.05f)
                    {
                        Vector3 p=alongX?new Vector3(gate.t,y+(h+aperture)*.5f,fixedAt):new Vector3(fixedAt,y+(h+aperture)*.5f,gate.t);
                        Unwalkable(IBox("Ingress lintel",p,alongX?new Vector3(w,h-aperture,.42f):new Vector3(.42f,h-aperture,w),Concrete,true,"wall"));
                    }
                    var origin=alongX?new Vector3(gate.t,y,fixedAt):new Vector3(fixedAt,y,gate.t);
                    var direction=side==0?Vector3.forward:side==1?Vector3.right:side==2?Vector3.back:Vector3.left;
                    if(gate.playerDoor)OutdoorDoor(origin);else GateTunnel(origin,direction,w,aperture,gate.broad);
                }
                if(pos<hi)Segment(pos,hi);
                void Segment(float a,float b)
                {
                    if(alongX)WallLine("Perimeter factory wall",a,fixedAt,b,fixedAt,y,h);else WallLine("Perimeter factory wall",fixedAt,a,fixedAt,b,y,h);
                    if(y>=-2)IBox("Perimeter stripe",alongX?new Vector3((a+b)*.5f,y+3,fixedAt):new Vector3(fixedAt,y+3,(a+b)*.5f),alongX?new Vector3(b-a,.24f,.45f):new Vector3(.45f,.24f,b-a),accent[MapId],false,"rust");
                }
            }
        }
        static void GateTunnel(Vector3 origin,Vector3 n,float w,float h,bool broad)
        {
            var t=Vector3.Cross(Vector3.up,n);float y=origin.y;
            Vector3 P(float u,float v,float H)=>origin+t*u+n*v+Vector3.up*H;
            Vector3 D(float U,float H,float V)=>Mathf.Abs(n.x)<.05f?new Vector3(U,H,V):new Vector3(V,H,U);
            // Same physical L-shaped passage, now narrower. No fixture inside either chamber.
            // Dark textured structural faces keep their actual collision and NavMesh input.
            void Chamber(float u,float v,float width,float depth,string material)
            {
                var point=P(u,v,0);var slab=Foot(point,D(width,.36f,depth));
                IBox("Portal passage floor",point-Vector3.up*.18f,D(width,.36f,depth),0x6a6862,true,material);Floors(y).Add(slab);
                Unwalkable(IBox("Portal passage roof",point+Vector3.up*(h+.14f),D(width,.32f,depth),0x6a6862,true,material));
            }
            void Side(float ua,float va,float ub,float vb,string material="PortalDarkInterior")
            {
                if(Mathf.Abs(ua-ub)+Mathf.Abs(va-vb)<.03f)return;
                var a=P(ua,va,0);var b=P(ub,vb,0);
                // Only cross-section receives thickness. Segments meet without coplanar overlap.
                var size=new Vector3(Mathf.Abs(a.x-b.x)>.01f?Mathf.Abs(a.x-b.x):.42f,h,Mathf.Abs(a.z-b.z)>.01f?Mathf.Abs(a.z-b.z):.42f);
                IBox(broad?"Broken bay masonry":"Vent shaft side",(a+b)*.5f+Vector3.up*h*.5f,size,0x6a6862,true,material);
            }
            Chamber(0,.8f,w,1.6f,"PortalInteriorNear");
            Chamber(0,2.55f,w,1.9f,"PortalInteriorMid");
            Chamber(0,5.75f,w,4.5f,"PortalDarkInterior");
            Chamber(w*.5f,12,w*2,8,"PortalDarkInterior");
            foreach(float sign in new[]{-1f,1f})
            {
                float side=sign*(w*.5f+(broad?0f:.11f)); // ventilation liner sits just inside physical wall
                Side(side,0,side,1.6f,"PortalInteriorNear");
                Side(side,1.6f,side,3.5f,"PortalInteriorMid");
                Side(side,3.5f,side,8);
            }
            Side(-w*.5f,8,-w*.5f,16);Side(w*.5f,8,w*1.5f,8);
            Side(w*1.5f,8,w*1.5f,16);Side(-w*.5f,16,w*1.5f,16);
            bool styledPortal=PortalArt(origin,n,w,h,broad);
            if(!styledPortal)foreach(int s in new[]{-1,1})
            {
                IBox(broad?"Broken opening edge":"Vent frame",P(s*(w*.5f+.12f),0,h*.5f),D(.45f,h,.55f),DarkSteel,false,broad?"concrete":"grate");
                for(int i=0;i<5;i++)
                {
                    var g=IBox(broad?"Fractured masonry":"Bent vent slat",P(s*(w*.5f-.24f),-.15f,.5f+i*.73f),
                      broad?D(.55f,.52f,.72f):D(.75f,.15f,.12f),broad?Concrete:Iron,false,broad?"concrete":"rust");
                    g.transform.rotation=Quaternion.AngleAxis(s*(7+i*3),n)*g.transform.rotation;
                }
            }
            if(!broad||!styledPortal)IBox("Portal warning stripe",P(0,-.8f,.018f),D(w,.025f,.25f),Brass,false,"hazard");
            stops.Add(new Bounds(P(0,.15f,h*.5f),D(w+.28f,h+.3f,.28f)));
            var spawn=P(w*.92f,12,1f);gatedSpawns.Add(spawn);if(broad)bossSpawns.Add(spawn);
            RegisterPortalShade(origin,n,w,h,spawn,broad);
            // Only a weak wall light in front of the opening. The lamp is outside the tunnel;
            // it highlights the damaged edge without illuminating the spawn chamber.
            float lampSide=(Mathf.Abs(Mathf.RoundToInt(origin.x+origin.y+origin.z))%2==0?1f:-1f)*(w*.5f+.72f);
            float lampHeight=Mathf.Min(h*.77f,3.8f);
            IBox("Exterior portal lamp housing",P(lampSide,-.31f,lampHeight+.12f),D(.84f,.25f,.48f),DarkSteel,false,"metal");
            CrestIndustrialLook.Fixture(P(lampSide,-.61f,lampHeight),0xd9bf9f,8.5f,.46f,true);
            foreach(var p in new[]{P(w*.92f,12,2.65f),P(0,12,2.65f),P(0,4,2.65f),P(0,-3,2.65f)})AirNodes.Add(p);
        }
        static bool ClearPoint(Vector3 p,float clearance)
        {
            var q=new Vector2(p.x,p.z);var floors=Floors(p.y);
            // Floor slabs may meet on a seam; check the whole clearance square on their union.
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
            {
                var v=q+new Vector2(dx,dz)*clearance;bool found=false;
                foreach(var f in floors)if(v.x>=f.xMin&&v.x<=f.xMax&&v.y>=f.yMin&&v.y<=f.yMax){found=true;break;}
                if(!found)return false;
            }
            foreach(var r in Obstacles(p.y))if(Inflate(r,clearance).Contains(q))return false;
            if(p.y< -2)foreach(var cut in basementCuts)if(Inflate(cut,1f).Contains(q))return false;
            return true;
        }
        static Vector3 SafeAt(float x,float z,float floor,float clearance)
        {
            var origin=new Vector3(x,floor,z);if(ClearPoint(origin,clearance))return origin;
            for(int k=1;k<=10;k++)for(int dz=-k;dz<=k;dz++)for(int dx=-k;dx<=k;dx++)
            {
                if(Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz))!=k)continue;var candidate=origin+new Vector3(dx*1.5f,0,dz*1.5f);
                if(ClearPoint(candidate,clearance))return candidate;
            }
            Debug.LogWarning("Industrial blueprint has no clear sample near "+origin);return origin;
        }
        static void LootAt(float x,float z,float y=0)
        {
            var p=SafeAt(x,z,y,1)+Vector3.up*.6f;
            if(Loot.Exists(q=>(q-p).sqrMagnitude<2.5f))
            {
                bool placed=false;
                for(int k=1;k<=10&&!placed;k++)for(int dz=-k;dz<=k&&!placed;dz++)for(int dx=-k;dx<=k&&!placed;dx++)
                {
                    if(Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz))!=k)continue;
                    var candidate=new Vector3(x+dx*2,y,z+dz*2);
                    var item=candidate+Vector3.up*.6f;
                    if(ClearPoint(candidate,1)&&!Loot.Exists(q=>(q-item).sqrMagnitude<2.5f)){p=item;placed=true;}
                }
            }
            Loot.Add(p);
        }
        static void UpgradeAt(float x,float z,float y=0)
        {
            UpgradeLootSlots.Add(Loot.Count);LootAt(x,z,y);
        }
        static void OpenAt(float x,float z,float y=0,bool boss=false)
        {
            var p=SafeAt(x,z,y,boss?3f:1.55f)+Vector3.up;
            if(Spawns.Exists(q=>(q-p).sqrMagnitude<3f))return;
            Spawns.Add(p);if(boss)bossSpawns.Add(p);
        }
        static void AirGrid(Rect r,float y,float step=15)
        {
            for(float z=r.yMin+step*.5f;z<r.yMax;z+=step)
                for(float x=r.xMin+step*.5f;x<r.xMax;x+=step)
                {var p=new Vector3(x,y,z);if(ClearPoint(p,1.1f))AirNodes.Add(p+Vector3.up*2.7f);}
        }
        static void LootByBlueprint((float x,float z)[] ground,(float x,float z)[] cellar,(float x,float z)[] deck)
        {
            foreach(var p in ground)LootAt(p.x,p.z);foreach(var p in cellar)LootAt(p.x,p.z,BasementY);foreach(var p in deck)LootAt(p.x,p.z,Deck);
        }
        static void MainLight(float x,float z,float y,int color,float radius=25,float intensity=2)
            =>CrestIndustrialLook.Fixture(new Vector3(x,y,z),color,radius,intensity,true);
        static void FreightRails(float x,float z,float length)
        {
            foreach(int s in new[]{-1,1})IBox("Railway track",new Vector3(x+s*.88f,.055f,z),new Vector3(.14f,.11f,length),Iron,false,"metal");
            for(int i=0;i<Mathf.FloorToInt(length/2.2f);i++)IBox("Rail sleeper",new Vector3(x,.025f,z-length*.5f+1.1f+i*2.2f),new Vector3(2.4f,.05f,.24f),DarkSteel,false,"rust");
        }
        static void Crane(float z,float width)
        {
            IBox("Overhead crane bridge",new Vector3(0,10.4f,z),new Vector3(width,1.05f,1.8f),Brass,false,"rust");
            IBox("Crane trolley",new Vector3(-12,10,z),new Vector3(3.2f,.9f,2.4f),Iron,false,"metal");
            Pipe("Crane hanging cable",new Vector3(-12,9.7f,z),new Vector3(-12,7.8f,z),.075f,DarkSteel);
        }
        static void MainHallDetails(Rect r)
        {
            // Wall-aligned ribs and roof purlins: the roof and overhanging crane galleries are visibly supported.
            // These decorations are above actor clearance or mounted on already-colliding walls.
            for(float z=r.yMin+10;z<r.yMax-6;z+=19f)
            {
                IBox("Roof steel cross truss",new Vector3(0,11.38f,z),new Vector3(r.width-.4f,.55f,.42f),DarkSteel,false,"metal");
                foreach(float x in new[]{r.xMin+.35f,r.xMax-.35f})
                    IBox("Wall steel column",new Vector3(x,8.4f,z),new Vector3(.56f,7.1f,.55f),DarkSteel,false,"rust");
            }
            for(float x=r.xMin+12;x<r.xMax-8;x+=25f)
                IBox("Roof purlin",new Vector3(x,11.72f,0),new Vector3(.18f,.32f,r.height-.4f),Iron,false,"metal");
            foreach(var deck in Gallery)
            {
                if(deck.width>15||deck.height<20)continue;
                float wall=deck.center.x<0?r.xMin:r.xMax,inner=deck.center.x<0?deck.xMax:deck.xMin;
                for(float z=deck.yMin+5;z<deck.yMax-2;z+=16f)
                {
                    IBox("Gallery supporting cross girder",new Vector3((wall+inner)*.5f,4.27f,z),new Vector3(Mathf.Abs(wall-inner),.42f,.38f),DarkSteel,false,"metal");
                    Pipe("Cantilever brace",new Vector3(wall,3.8f,z),new Vector3(inner,4.48f,z),.18f,Iron);
                }
            }
            // Worn traffic markings and hazard boundaries lie flush on unoccupied floor only.
            foreach(float x in new[]{-10f,10f})
                for(float z=r.yMin+8;z<r.yMax-8;z+=8f)
                    if(ClearPoint(new Vector3(x,0,z),2f))
                        IBox("Painted traffic guide",new Vector3(x,.012f,z),new Vector3(.14f,.02f,2.2f),Brass,false,"hazard");
        }
        static void BuildIndustrial()
        {
            CrestIndustrialLook.Begin(MapId,geo);
            Flight[] lower;(float x,float z)[] fissures;Rect ground,cellar;Ingress[] upperGates,lowerGates;
            if(MapId==0)
            {
                ground=R(-100,-72,100,72);cellar=R(-80,-58,80,58);
                lower=new[]{new Flight(-65,-50,-6,-65,-34,0),new Flight(65,50,-6,65,34,0),new Flight(0,38,-6,0,54,0)};
                fissures=new[]{(-20f,-1f),(12f,-40f)};
                upperGates=new[]{new Ingress(0,-44,true),new Ingress(1,-34,true),new Ingress(2,34,true),new Ingress(3,14,true),new Ingress(0,44,false),new Ingress(2,-40,false),new Ingress(1,35,false),new Ingress(3,-39,false)};
                lowerGates=new[]{new Ingress(0,-37,true),new Ingress(1,1,true),new Ingress(2,36,true),new Ingress(3,-4,true),new Ingress(2,-35,false),new Ingress(0,38,false)};
            }
            else if(MapId==1)
            {
                ground=R(-98,-75,98,75);cellar=R(-78,-60,78,60);
                lower=new[]{new Flight(-64,49,-6,-64,33,0),new Flight(64,-49,-6,64,-33,0),new Flight(0,-53,-6,0,-37,0)};
                fissures=new[]{(-22f,45f),(44f,-19f)};
                upperGates=new[]{new Ingress(0,-42,true),new Ingress(1,22,true),new Ingress(2,36,true),new Ingress(3,-18,true),new Ingress(0,39,false),new Ingress(3,42,false),new Ingress(1,-42,false),new Ingress(2,-40,false)};
                lowerGates=new[]{new Ingress(0,36,true),new Ingress(1,-3,true),new Ingress(2,-38,true),new Ingress(3,-5,true),new Ingress(0,-35,false),new Ingress(2,36,false)};
            }
            else
            {
                ground=R(-108,-72,108,72);cellar=R(-86,-58,86,58);
                lower=new[]{new Flight(-70,49,-6,-70,33,0),new Flight(70,49,-6,70,33,0),new Flight(10,-52,-6,10,-36,0)};
                fissures=new[]{(-22f,44f),(41f,-16f)};
                upperGates=new[]{new Ingress(0,-52,true),new Ingress(1,8,true),new Ingress(2,46,true),new Ingress(3,-9,true),new Ingress(0,45,false),new Ingress(1,-43,false),new Ingress(2,-45,false),new Ingress(3,42,false)};
                lowerGates=new[]{new Ingress(0,-25,true),new Ingress(1,2,true),new Ingress(2,39,true),new Ingress(3,-3,true),new Ingress(0,39,false),new Ingress(2,-39,false)};
            }
            System.Array.Resize(ref upperGates,upperGates.Length+2);upperGates[upperGates.Length-2]=new Ingress(2,-7.5f,false,true);upperGates[upperGates.Length-1]=new Ingress(2,7.5f,false,true);
            MapWidth=ground.width;MapDepth=ground.height;RadarExtent=new Vector2(ground.width*.5f+20,ground.height*.5f+20).magnitude+2;
            var cuts=new List<Rect>();foreach(var f in lower){var hole=FlightRect(f);cuts.Add(hole);basementCuts.Add(hole);}
            var cellarFissureCuts=new List<Rect>();foreach(var fault in fissures)AddFissureCuts(fault.x,fault.z,cellarFissureCuts);
            FloorCut(ground,cuts,0);FloorCut(cellar,cellarFissureCuts,BasementY);RoofRect(ground,12.3f,"Factory roof");
            Perimeter(ground,0,upperGates);Perimeter(cellar,BasementY,lowerGates);
            foreach(var f in lower)OrdinaryStairs(f,true);foreach(var fault in fissures)Fissure(fault.x,fault.z,BasementY);
            if(MapId==0)FoundryLayout();else if(MapId==1)ChemicalLayout();else MachineLayout();
            BuildDressing();MainHallDetails(ground);GalleryRails();BuildOutdoor(ground);
            BuildCorridorsV7();FinalizeFissureSpawns();AddCorridorSpawnsV7();BuildAtmosphereV6();CrestIndustrialLook.Complete();BuildWeatheringV6(ground,cellar);Root.AddComponent<CrestPortalDarkness>();OpenGates=Spawns.Count;Spawns.AddRange(gatedSpawns);
            AirGrid(ground,0);AirGrid(cellar,BasementY);foreach(var r in Gallery)AirGrid(r,Deck,10);
            IBox("Siren beacon",Beacon-Vector3.up*.35f,new Vector3(.5f,1.3f,.5f),0xeaa23e,false,"emissive");Exit=Vector3.zero;
            Debug.Log($"Sector Crest layout {MapId}: {MapWidth}x{MapDepth}m, ground={Ground.Count} slabs, basement={Basement.Count}, gallery={Gallery.Count}, portals={gatedSpawns.Count}, air={AirNodes.Count}, loot={Loot.Count}");
        }
        static void FoundryLayout()
        {
            Vessel("Smelting furnace west",-24,3,0,15,8.2f,0x60443a,true);
            Vessel("Smelting furnace east",24,3,0,15,8.2f,0x60443a,true);
            PlantBox("Slag processing press",-42,-10,0,8,12,5.1f,0x554b44);PlantBox("Casting workstation",46,15,0,10,9,5.4f,0x4f5656);
            PlantBox("Casting mould rack",-28,32,0,14,7,3.4f,0x515553);PlantBox("Smelting controls",29,-36,0,9,7,3.2f,0x57534d);
            Crane(-9,101);Crane(26,101);FreightRails(-13,-49,36);FreightRails(13,-49,36);
            Room("Foreman office",R(-91,-66,-75,-50),0);Room("Electrical control",R(-92,-24,-73,-8),0,false);
            Room("Tool store",R(-91,19,-73,36),0,false);Room("Mechanical workshop",R(75,-66,92,-50),0);Room("Stores",R(75,10,93,26),0,false);
            GallerySlab(-91,-28,-80,52);GallerySlab(80,-28,91,52);GallerySlab(-91,52,91,62);
            OrdinaryStairs(new Flight(-85,-46,0,-85,-28,5),false);OrdinaryStairs(new Flight(85,-46,0,85,-28,5),false);
            Room("Basement transformer hall",R(-55,-34,-32,-12),-6,false);Room("Basement coolant control",R(30,10,55,32),-6);
            PlantBox("Basement pump bank",-17,16,-6,13,9,3.2f,0x405655);Vessel("Basement coolant vessel",18,-18,-6,9,4.6f,0x4d635c);
            PlantBox("Basement switchgear",46,-27,-6,6,9,2.8f,DarkSteel);
            Pipe("Basement main utility pipe",new Vector3(-71,-.9f,-7),new Vector3(71,-.9f,-7),.53f,Iron);
            foreach(var v in new[]{(-50f,-36f),(-26f,-20f),(17f,22f),(47f,36f),(-53f,44f),(58f,-3f),(-12f,46f)})CoverBlock(v.Item1,v.Item2,0);
            foreach(var v in new[]{(-26f,-37f),(14f,11f),(25f,37f),(-61f,15f),(53f,-4f)})CoverBlock(v.Item1,v.Item2,-6);
            MainLight(-30,-25,10,0x829ba6);MainLight(29,-24,10,0x819aa4);MainLight(-48,33,10,0xa6a0a0);MainLight(50,34,10,0x8c979b);MainLight(0,-52,10,0xd39855);MainLight(0,51,10,0x8e9da8);
            MainLight(-57,-40,-.7f,0x82948b,15,.9f);MainLight(55,41,-.7f,0xb88556,13,.85f);MainLight(-1,-30,-.7f,0x82948b,13,.7f);MainLight(0,35,-.7f,0x82948b,13,.7f);MainLight(35,0,-.7f,0x82948b,13,.7f);
            Start=SafeAt(-8,-17,0,5)+Vector3.up;Crucible=SafeAt(5,27,0,3)+Vector3.up;Beacon=new Vector3(0,6,57);
            OpenAt(-4,39,0,true);OpenAt(8,-48,0,true);OpenAt(-53,-8,0,true);OpenAt(58,29,0,true);
            OpenAt(-88,-56);OpenAt(84,-54);OpenAt(-83,-18);OpenAt(-83,28);OpenAt(85,18);
            OpenAt(-23,-24,-6,true);OpenAt(23,28,-6,true);OpenAt(64,-2,-6,true);OpenAt(-67,5,-6,true);
            OpenAt(-45,-21,-6);OpenAt(42,21,-6);OpenAt(-85,30,5);OpenAt(85,31,5);OpenAt(0,57,5);
            LootByBlueprint(new[]{(-10f,-13f),(10f,-12f),(-48f,-18f),(54f,29f),(-82f,-57f),(82f,-55f),(-83f,-18f),(84f,19f),(-46f,39f),(47f,-29f),(0f,34f),(0f,-48f),(58f,53f),(-58f,-54f)},
                new[]{(-45f,-24f),(42f,21f),(-64f,-27f),(60f,-35f),(-14f,-39f),(0f,27f),(65f,0f),(-62f,27f)},
                new[]{(-85f,-15f),(-85f,29f),(-40f,57f),(40f,57f),(85f,29f),(85f,-15f)});
            UpgradeAt(-56,-10);LootAt(56,8);UpgradeAt(-36,32,-6);UpgradeAt(0,57,5);
        }
        static void ChemicalLayout()
        {
            Vessel("Primary chemical tank",-21,16,0,15,8.7f,0x577469);Vessel("Primary chemical tank",21,16,0,15,8.7f,0x577469);
            Vessel("Neutralization tank",-21,-11,0,13,7.7f,0x64796f);Vessel("Neutralization tank",21,-11,0,13,7.7f,0x64796f);
            Vessel("Secondary receiver",-42,38,0,10,6.6f,0x4d665e);PlantBox("Pump station",52,-10,0,10,9,4.6f,0x456257);
            PlantBox("Filter bank",-51,-4,0,10,13,4.1f,0x4d665d);PlantBox("Waste treatment",44,-47,0,15,8,4.4f,0x566353);
            Pipe("Chemical main header",new Vector3(-52,10.3f,20),new Vector3(52,10.3f,20),1.65f,0x526962);
            Pipe("Treatment header",new Vector3(-32,8.8f,-11),new Vector3(34,8.8f,-11),1.2f,0x526962);
            Room("Specimen lab",R(-91,-65,-73,-45),0);Room("Filtration service",R(-91,10,-75,32),0,false);
            Room("Containment controls",R(74,38,91,61),0);Room("Hazmat storage",R(73,-16,91,5),0,false);Room("Decontamination",R(-49,51,-23,66),0);
            GallerySlab(-87,-24,-77,48);GallerySlab(77,-24,87,48);GallerySlab(-87,48,87,57);
            OrdinaryStairs(new Flight(-82,-42,0,-82,-24,5),false);OrdinaryStairs(new Flight(82,-42,0,82,-24,5),false);
            Room("Basement filter maintenance",R(-56,-30,-32,-8),-6,false);Room("Basement testing",R(31,-3,55,20),-6);
            Vessel("Underground reaction tank",-14,24,-6,9,4.4f,0x476259);Vessel("Underground reaction tank",12,24,-6,9,4.4f,0x476259);
            PlantBox("Basement compressor bank",-25,-15,-6,8,5,3.4f,0x4e6661);PlantBox("Basement transformer",44,-38,-6,9,8,2.8f,0x46514f);
            Pipe("Basement process header",new Vector3(-68,-.9f,-2),new Vector3(68,-.9f,-2),.65f,0x496960);
            foreach(var v in new[]{(-54f,-44f),(53f,19f),(-9f,29f),(10f,-24f),(-57f,46f),(62f,-23f),(-9f,-56f)})CoverBlock(v.Item1,v.Item2,0);
            foreach(var v in new[]{(-61f,18f),(58f,31f),(-18f,-32f),(11f,7f),(37f,-48f)})CoverBlock(v.Item1,v.Item2,-6);
            MainLight(-28,-26,10,0x88aa99,24);MainLight(27,-25,10,0x6c9a8b,24);MainLight(-33,33,10,0x8aaba0,24);MainLight(37,34,10,0x8aaba0,24);MainLight(0,-57,10,0xa5ad95,24);MainLight(0,60,10,0x71948d,24);
            MainLight(-53,-42,-.8f,0x6d9686,13,.7f);MainLight(55,43,-.8f,0x77938a,13,.7f);MainLight(-10,-40,-.8f,0x739588,13,.7f);MainLight(-4,35,-.8f,0x739588,13,.7f);MainLight(29,-12,-.8f,0x738a81,13,.7f);
            Start=SafeAt(-7,-22,0,5)+Vector3.up;Crucible=SafeAt(3,36,0,3)+Vector3.up;Beacon=new Vector3(0,6,52);
            OpenAt(-7,38,0,true);OpenAt(9,-62,0,true);OpenAt(-62,-5,0,true);OpenAt(60,40,0,true);
            OpenAt(-82,-55);OpenAt(-83,23);OpenAt(83,48);OpenAt(82,-6);OpenAt(-35,58);
            OpenAt(-10,6,-6,true);OpenAt(13,-37,-6,true);OpenAt(-64,22,-6,true);OpenAt(64,24,-6,true);
            OpenAt(-43,-20,-6);OpenAt(43,7,-6);OpenAt(-82,23,5);OpenAt(82,25,5);OpenAt(0,52,5);
            LootByBlueprint(new[]{(-10f,-21f),(6f,-25f),(-57f,-19f),(55f,16f),(-82f,-54f),(-83f,22f),(83f,-6f),(82f,48f),(-36f,58f),(-44f,36f),(57f,-55f),(0f,36f),(47f,52f),(-46f,-53f)},
                new[]{(-43f,-20f),(43f,7f),(-64f,-36f),(62f,36f),(-16f,-44f),(0f,1f),(-60f,39f),(58f,-23f)},
                new[]{(-82f,-12f),(-82f,30f),(-41f,52f),(42f,52f),(82f,24f),(82f,-12f)});
            UpgradeAt(-49,18);LootAt(49,4);UpgradeAt(0,-25,-6);UpgradeAt(0,52,5);
        }
        static void MachineLayout()
        {
            foreach(float z in new[]{-24f,13f,42f})
            {
                PlantBox("Assembly robot cell",-43,z,0,12,10,4.1f,0x666253);PlantBox("Hydraulic press",45,z,0,13,10,6.8f,0x4b5757);
                Pipe("Robot articulated column",new Vector3(-43,4.1f,z),new Vector3(-40,6.3f,z),.9f,Brass);
                Pipe("Robot articulated arm",new Vector3(-40,6.3f,z),new Vector3(-36,4.4f,z),.65f,Brass);
            }
            foreach(float x in new[]{-22f,23f})
            {
                PlantBox("Assembly conveyor",x,11,0,3.2f,29,1.4f,DarkSteel);
                for(int i=0;i<12;i++)Pipe("Conveyor roller",new Vector3(x-1.55f,1.47f,-2.5f+i*2.35f),new Vector3(x+1.55f,1.47f,-2.5f+i*2.35f),.2f,Iron);
                PlantBox("Loading conveyor",x,-29,0,3.2f,11,1.4f,DarkSteel);
            }
            WallHoles("Assembly divider",false,0,-45,50,0,4.5f,new[]{-33f,-4f,28f,43f},10);
            Crane(6,174);Crane(46,174);FreightRails(-71,-36,33);FreightRails(71,-36,33);
            Room("Cargo stockroom",R(-100,-65,-82,-45),0);Room("Machine repair shop",R(-99,-5,-81,14),0,false);
            Room("Quality control",R(70,-62,85,-36),0);Room("Power office",R(80,34,100,57),0,false);Room("Dispatch control",R(-16,52,16,66),0,false);
            GallerySlab(-99,-25,-89,50);GallerySlab(89,-25,99,50);GallerySlab(-89,-6,89,6);
            OrdinaryStairs(new Flight(-94,-43,0,-94,-25,5),false);OrdinaryStairs(new Flight(94,-43,0,94,-25,5),false);
            Room("Basement drive service",R(-56,-26,-31,-4),-6,false);Room("Basement switchboard",R(30,8,55,31),-6);
            PlantBox("Hydraulic accumulator bank",-18,18,-6,12,9,3.5f,0x526162);PlantBox("Hydraulic pump bank",20,-18,-6,12,9,3.1f,0x526162);
            Vessel("Compressed air receiver",61,-25,-6,8,4.5f,0x535f5d);
            Pipe("Basement pneumatic main",new Vector3(-76,-.85f,2),new Vector3(76,-.85f,2),.7f,Iron);
            foreach(var v in new[]{(-65f,-7f),(-63f,28f),(58f,-4f),(63f,26f),(-12f,-59f),(16f,46f),(64f,-47f)})CoverBlock(v.Item1,v.Item2,0);
            foreach(var v in new[]{(-62f,13f),(61f,33f),(-13f,-39f),(13f,17f),(26f,-45f)})CoverBlock(v.Item1,v.Item2,-6);
            MainLight(-55,-28,10,0xa7a0a0);MainLight(55,-27,10,0x8b9ba8);MainLight(-56,35,10,0x8b9ba8);MainLight(54,34,10,0x9ba0a2);MainLight(0,-57,10,0xd4a265);MainLight(0,56,10,0x8b9ba8);
            MainLight(-58,-38,-.7f,0x8b969a,15,.8f);MainLight(55,47,-.7f,0x9a8d7e,15,.8f);MainLight(-9,-32,-.7f,0x8b969a,13,.7f);MainLight(0,38,-.7f,0x8b969a,13,.7f);MainLight(34,-1,-.7f,0x8b969a,13,.7f);
            Start=SafeAt(-9,-41,0,5)+Vector3.up;Crucible=SafeAt(10,32,0,3)+Vector3.up;Beacon=new Vector3(0,6,0);
            OpenAt(-60,-43,0,true);OpenAt(55,-43,0,true);OpenAt(-63,47,0,true);OpenAt(63,47,0,true);
            OpenAt(-91,-53);OpenAt(-90,5);OpenAt(91,46);OpenAt(78,-45);OpenAt(0,59);
            OpenAt(-12,-25,-6,true);OpenAt(17,34,-6,true);OpenAt(-73,-3,-6,true);OpenAt(73,5,-6,true);
            OpenAt(-44,-16,-6);OpenAt(42,20,-6);OpenAt(-94,26,5);OpenAt(94,31,5);OpenAt(0,0,5);
            LootByBlueprint(new[]{(-9f,-40f),(11f,-41f),(-59f,-19f),(59f,20f),(-91f,-54f),(-90f,4f),(78f,-44f),(90f,46f),(0f,58f),(-69f,54f),(60f,-54f),(8f,30f),(-56f,26f),(72f,53f)},
                new[]{(-43f,-15f),(43f,21f),(-68f,-37f),(67f,40f),(-16f,-43f),(0f,37f),(-62f,32f),(69f,-9f)},
                new[]{(-94f,-13f),(-94f,31f),(-45f,0f),(45f,0f),(94f,27f),(94f,-13f)});
            UpgradeAt(-64,0);LootAt(64,10);UpgradeAt(0,-22,-6);UpgradeAt(0,0,5);
        }
    }
}

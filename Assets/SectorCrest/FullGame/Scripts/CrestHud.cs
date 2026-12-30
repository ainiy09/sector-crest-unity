using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace SectorCrest.FullGame
{
    internal sealed class CrestHud
    {
        static readonly Color Green=new Color32(99,250,159,255), White=Color.white,
            Red=new Color32(255,74,63,255), Muted=new Color32(174,199,208,255),
            Ink=new Color32(5,15,23,215), Gold=new Color32(255,192,83,255);
        GUIStyle style;
        static GUIStyle fieldLabel;
        // Class HUD, objectives and shop use exactly the same coordinate system as the battle HUD.
        internal const float HudLeft=24f,HudTop=16f,HudColumn=300f;
        internal static float HudScale=>Mathf.Max(.01f,Mathf.Min(Screen.width/980f,Screen.height/760f));
        internal static float CentreWidth(float width,float desired)=>Mathf.Min(desired,width-2f*(HudLeft+HudColumn+12f));
        internal static void FieldPanel(Rect rect,string value,Color color,int size=15){
            if(fieldLabel==null)fieldLabel=new GUIStyle(GUI.skin.label){
                alignment=TextAnchor.MiddleLeft,wordWrap=true,clipping=TextClipping.Clip,padding=new RectOffset(8,8,2,2),fontStyle=FontStyle.Bold};
            var old=GUI.color;var content=GUI.contentColor;
            GUI.color=Ink;GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.contentColor=Color.white;
            fieldLabel.fontSize=size;fieldLabel.normal.textColor=color;
            GUI.Label(rect,value,fieldLabel);
            GUI.color=old;GUI.contentColor=content;
        }
        enum Glyph { Circle,Square,Diamond,Arrow,Cross,Triangle }
        readonly Dictionary<int,Texture2D> markers=new Dictionary<int,Texture2D>();
        Texture2D radar,disc;
        // The circular local crop is sampled from a cached floor raster, not a second camera.
        Color32[] floorPixels,localPixels;
        Vector3 rasterPosition;
        float rasterYaw,rasterRadius;
        bool rasterValid;
        GameObject map;
        int floor;
        float metres;
        Vector2 origin;
        GameObject upgradeNoticeMap; int lastUpgrade=-1; float upgradeNoticeUntil;
        float W,H;
        public void Dispose(){
            if(radar)Object.Destroy(radar);
            if(disc)Object.Destroy(disc);
            foreach(var t in markers.Values)if(t)Object.Destroy(t);
            markers.Clear();
        }
        void Box(float x,float y,float w,float h,Color c,Texture2D t=null){
            GUI.color=c;
            GUI.DrawTexture(new Rect(x,y,w,h),t?t:Texture2D.whiteTexture);
        }
        void Text(float x,float y,float w,string value,int size,Color c,TextAnchor anchor=TextAnchor.MiddleCenter){
            style.fontSize=size;
            style.alignment=anchor;
            var rect=new Rect(x,y-size*.8f,w,size*1.6f);
            GUI.color=White;
            style.normal.textColor=Color.black;
            GUI.Label(new Rect(rect.x+1,rect.y+1,w,rect.height),value,style);
            style.normal.textColor=c;
            GUI.Label(rect,value,style);
        }
        // Full floor is baked only when the map or floor changes; the HUD renders a moving crop.
        const int N=1024, CropN=256;
        const float RadarSize=210f;
        const float RadarRadiusMetres=24f;
        // High-contrast cartographic colors, not the environment's world-lighting colors.
        static readonly Color32 RadarBackground=new Color32(14,18,20,255),
            RadarInterior=new Color32(104,113,115,255),RadarOutdoor=new Color32(126,120,105,255),
            RadarWall=new Color32(40,47,50,255),RadarStairs=new Color32(176,155,106,255),
            RadarLower=new Color32(29,35,38,255);
        static readonly Color32 RadarRim=new Color32(149,139,112,255);
        static readonly Color32 RadarSelf=new Color32(239,249,245,255),RadarAlly=new Color32(255,201,60,255),
            RadarEnemy=new Color32(255,83,70,255),RadarGoal=new Color32(83,233,196,255),
            RadarUpgrade=new Color32(223,148,255,255);
        static int FloorAt(float y)=>y<-2.5f?-1:y>3.9f?1:0;
        void Bake(int level,bool campaign){
            floor=level;map=CrestMap.Root;rasterValid=false;
            if(!radar)radar=new Texture2D(CropN,CropN,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            if(floorPixels==null)floorPixels=new Color32[N*N];
            var pixels=floorPixels;
            var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            void Include(IEnumerable<Rect> cells){
                foreach(var cell in cells){min=Vector2.Min(min,cell.min);max=Vector2.Max(max,cell.max);}
            }
            Include(CrestMap.Ground);Include(CrestMap.Gallery);Include(CrestMap.Basement);
            if(float.IsInfinity(min.x)){min=new Vector2(-40,-40);max=-min;}
            origin=(min+max)*.5f;
            metres=Mathf.Max(12f,Mathf.Max(max.x-min.x,max.y-min.y)*.5f+4f);
            float k=N*.5f/metres;
            for(int i=0;i<pixels.Length;i++)pixels[i]=RadarBackground;
            void Paint(IEnumerable<Rect> cells,Color32 tint,int minPixels=1){
                foreach(var cell in cells){
                    float cx=N*.5f+(cell.center.x-origin.x)*k,cy=N*.5f+(cell.center.y-origin.y)*k;
                    float hx=Mathf.Max(minPixels*.5f,cell.width*k*.5f),hy=Mathf.Max(minPixels*.5f,cell.height*k*.5f);
                    int x0=Mathf.Clamp(Mathf.FloorToInt(cx-hx),0,N),y0=Mathf.Clamp(Mathf.FloorToInt(cy-hy),0,N);
                    int x1=Mathf.Clamp(Mathf.CeilToInt(cx+hx),0,N),y1=Mathf.Clamp(Mathf.CeilToInt(cy+hy),0,N);
                    for(int j=y0;j<y1;j++)for(int x=x0;x<x1;x++)pixels[j*N+x]=tint;
                }
            }
            if(level<0&&!campaign){
                Paint(CrestMap.Basement,RadarInterior);
                Paint(CrestMap.BasementMachinery,RadarWall,4);
                Paint(CrestMap.BasementRises,RadarStairs,4);
            }else if(level>0&&!campaign){
                Paint(CrestMap.Ground,RadarLower);
                Paint(CrestMap.Gallery,RadarInterior);
                Paint(CrestMap.RadarUpperObstacles,RadarWall,4);
                Paint(CrestMap.Rises,RadarStairs,4);
            }else{
                Paint(CrestMap.Ground,RadarInterior);
                if(!campaign){
                    // The authored V9 outdoor areas are intersected with ACTUAL cut floor
                    // fragments: no courtyard tint inside cracks, stair cuts or off-map void.
                    var outside=new List<Rect>();
                    var plan=CrestMap.ActiveV8;
                    if(plan!=null && plan.floors!=null)
                        foreach(var area in plan.floors){
                            if(area==null||area.y!=0||!area.outdoor)continue;
                            foreach(var cell in CrestMap.Ground){
                                float x0=Mathf.Max(area.x0,cell.xMin),x1=Mathf.Min(area.x1,cell.xMax);
                                float z0=Mathf.Max(area.z0,cell.yMin),z1=Mathf.Min(area.z1,cell.yMax);
                                if(x1>x0 && z1>z0)outside.Add(Rect.MinMaxRect(x0,z0,x1,z1));
                            }
                        }
                    else if(CrestMap.Root)
                        // Legacy map fallback: actual asphalt slabs are direct root children.
                        foreach(Transform child in CrestMap.Root.transform){
                            if(child.name!="Outdoor asphalt")continue;
                            var collider=child.GetComponent<BoxCollider>();if(!collider)continue;
                            var b=collider.bounds;
                            outside.Add(Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z));
                        }
                    Paint(outside,RadarOutdoor);
                }
                Paint(CrestMap.Machinery,RadarWall,4);
                if(!campaign){Paint(CrestMap.Rises,RadarStairs,4);Paint(CrestMap.BasementRises,RadarStairs,4);}
            }
            // The floor stays as CPU data; only the 256x256 clipped crop is sent to the GPU.
            if(!disc){
                disc=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                for(int j=0;j<32;j++)for(int i=0;i<32;i++)
                    disc.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(16-new Vector2(i-15.5f,j-15.5f).magnitude)));
                disc.Apply(false,true);
            }
        }
        // IMGUI's inherited GUI.color used to leave black backplates dominating the small
        // radar. Build the actual colored silhouettes once and draw opaque RGB + shape alpha
        // with a white GUI tint. No black-disc markers, and no per-frame texture allocations.
        Texture2D MarkerTexture(Color32 color,Glyph glyph){
            int key=((int)glyph<<24)|(color.r<<16)|(color.g<<8)|color.b;
            if(markers.TryGetValue(key,out var tex)&&tex)return tex;
            const int M=40;
            tex=new Texture2D(M,M,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[M*M];
            float Shape(float x,float y){
                switch(glyph){
                    case Glyph.Circle:return .91f-Mathf.Sqrt(x*x+y*y);
                    case Glyph.Square:return .78f-Mathf.Max(Mathf.Abs(x),Mathf.Abs(y));
                    case Glyph.Diamond:return 1.08f-Mathf.Abs(x)-Mathf.Abs(y);
                    case Glyph.Cross:return Mathf.Max(Mathf.Min(.31f-Mathf.Abs(x),.90f-Mathf.Abs(y)),
                        Mathf.Min(.90f-Mathf.Abs(x),.31f-Mathf.Abs(y)));
                    case Glyph.Triangle:return Mathf.Min(y+.78f,Mathf.Min(.88f-y,.48f*(.93f-y)-Mathf.Abs(x)));
                    default:
                        float head=Mathf.Min(y+.21f,Mathf.Min(.91f-y,.79f*(.95f-y)-Mathf.Abs(x)));
                        float shaft=Mathf.Min(.30f-Mathf.Abs(x),Mathf.Min(y+.87f,.1f-y));
                        return Mathf.Max(head,shaft);
                }
            }
            for(int j=0;j<M;j++)for(int i=0;i<M;i++){
                float x=(i+.5f)*2f/M-1f,y=(j+.5f)*2f/M-1f,dist=Shape(x,y);
                byte alpha=(byte)Mathf.RoundToInt(Mathf.Clamp01(dist*M*.5f+.5f)*255);
                // Subtle bright border remains visible at tiny Game View resolutions.
                float core=Mathf.Clamp01(dist*12f);
                var edge=Color32.Lerp(new Color32(238,244,246,255),color,core);edge.a=alpha;
                pixels[j*M+i]=edge;
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);markers[key]=tex;return tex;
        }
        void DrawMarker(Vector2 p,float d,Color32 color,Glyph glyph,float angle=0f){
            var matrix=GUI.matrix;var old=GUI.color;
            if(angle!=0f)GUIUtility.RotateAroundPivot(angle,p);
            GUI.color=Color.white;
            GUI.DrawTexture(new Rect(p.x-d*.5f,p.y-d*.5f,d,d),MarkerTexture(color,glyph),ScaleMode.StretchToFill,true);
            GUI.matrix=matrix;GUI.color=old;
        }
        void CropRadar(Vector3 pos,float yaw,float radius){
            if(rasterValid && (new Vector2(pos.x-rasterPosition.x,pos.z-rasterPosition.z)).sqrMagnitude<.015f*.015f
               && Mathf.Abs(Mathf.DeltaAngle(yaw,rasterYaw))<.2f && radius==rasterRadius)return;
            rasterValid=true;rasterPosition=pos;rasterYaw=yaw;rasterRadius=radius;
            if(localPixels==null)localPixels=new Color32[CropN*CropN];
            float c=Mathf.Cos(yaw*Mathf.Deg2Rad),sn=Mathf.Sin(yaw*Mathf.Deg2Rad);
            float k=N*.5f/metres,step=2*radius/CropN,half=CropN*.5f;
            float centreX=N*.5f+(pos.x-origin.x)*k,centreZ=N*.5f+(pos.z-origin.y)*k;
            // Each sample uses the inverse of the exact heading-up marker projection.
            // No camera, materials, RenderTexture, per-frame allocation or unclipped map corners.
            for(int j=0;j<CropN;j++){
                float v=j+.5f-half;
                float srcX=centreX+((.5f-half)*c+v*sn)*step*k;
                float srcZ=centreZ+(-(.5f-half)*sn+v*c)*step*k;
                float dx=c*step*k,dz=-sn*step*k;
                for(int x=0;x<CropN;x++,srcX+=dx,srcZ+=dz){
                    float u=x+.5f-half,rr=u*u+v*v;
                    if(rr>=half*half){localPixels[j*CropN+x]=new Color32(0,0,0,0);continue;}
                    int ix=(int)Mathf.Floor(srcX),iz=(int)Mathf.Floor(srcZ);
                    Color32 tint=(ix>=0&&ix<N&&iz>=0&&iz<N)?floorPixels[iz*N+ix]:RadarBackground;
                    // A restrained brass rim and antialiased edge; fully transparent outside.
                    if(rr>(half-2.1f)*(half-2.1f)){
                        float edge=half-Mathf.Sqrt(rr);
                        tint=RadarRim;tint.a=(byte)Mathf.RoundToInt(Mathf.Clamp01(edge)*255f);
                    }
                    localPixels[j*CropN+x]=tint;
                }
            }
            radar.SetPixels32(localPixels);radar.Apply(false);
        }
        void Radar(CrestPlayer me,CrestSession s){
            int level=s.Campaign?0:FloorAt(me.transform.position.y);
            if(radar && map==CrestMap.Root && !s.Campaign){
                float height=me.transform.position.y;
                if(floor<0 && height<-2.2f)level=-1;
                else if(floor>0 && height>3.6f)level=1;
                else if(floor==0 && height>-2.8f && height<4.2f)level=0;
            }
            if(!radar||map!=CrestMap.Root||floor!=level)Bake(level,s.Campaign);
            float size=RadarSize,x=W-24-size*.5f,y=46+size*.5f,half=size*.5f;
            // Heading-up circular radar, same physical footprint and 48 m view.
            Vector3 local=me.transform.position;
            float yaw=me.transform.eulerAngles.y;
            float viewMetres=Mathf.Min(RadarRadiusMetres,metres),scale=half/viewMetres;
            var centre=new Vector2(x,y);
            float cosYaw=Mathf.Cos(yaw*Mathf.Deg2Rad),sinYaw=Mathf.Sin(yaw*Mathf.Deg2Rad);
            CropRadar(local,yaw,viewMetres);
            GUI.color=White;
            GUI.DrawTexture(new Rect(x-half,y-half,size,size),radar,ScaleMode.StretchToFill,true);
            Vector2 Point(Vector3 pos){
                float dx=pos.x-local.x,dz=pos.z-local.z;
                return centre+new Vector2(dx*cosYaw-dz*sinYaw,-dx*sinYaw-dz*cosYaw)*scale;
            }
            bool Inside(Vector2 p,float margin=0)=>(p-centre).sqrMagnitude<=(half-margin)*(half-margin);
            Vector2 Edge(Vector2 p,float margin){
                var d=p-centre;
                float r=d.magnitude;
                return r>half-margin?centre+d*((half-margin)/r):p;
            }
            void Mark(Vector3 pos,Color32 c,float d,Glyph glyph,int actorFloor=int.MinValue,bool guide=true){
                var exact=Point(pos);
                bool other=!s.Campaign && actorFloor!=int.MinValue && actorFloor!=level;
                if(other)d=Mathf.Max(d,16);
                bool offscreen=!Inside(exact,other?30f:d*.5f+6);
                if(offscreen){
                    if(!guide)return;
                    var edge=Edge(exact,other?32f:20f);
                    var delta=exact-centre;
                    DrawMarker(edge,13,c,Glyph.Triangle,Mathf.Atan2(delta.x,-delta.y)*Mathf.Rad2Deg);
                    if(other)Text(edge.x-8,edge.y+13,16,actorFloor>level?"\u2191":"\u2193",12,White);
                    return;
                }
                // Above/below the player's exact position stays readable beside the centre arrow.
                if(other && me.Alive && (exact-centre).sqrMagnitude<23f*23f){
                    var dir=exact-centre;
                    if(dir.sqrMagnitude<.01f)dir=actorFloor>level?Vector2.down:Vector2.up;
                    exact=centre+dir.normalized*23f;
                }
                DrawMarker(exact,d,c,glyph);
                if(other)Text(exact.x-8,exact.y+d*.5f+7,16,actorFloor>level?"\u2191":"\u2193",12,White);
            }
            foreach(var l in CrestMap.Ladders)Mark(l.bottom,RadarGoal,8,Glyph.Diamond,guide:false);
            if(!s.Campaign)Mark(CrestMap.Beacon,RadarGoal,11,Glyph.Diamond,FloorAt(CrestMap.Beacon.y));
            if(!s.Campaign&&s.MapMechanics&&s.MapMechanics.HazardMarker(s,out var markedHazard))
                Mark(markedHazard,RadarEnemy,16,Glyph.Triangle,FloorAt(markedHazard.y));
            if(s.Campaign){
                if(s.Phase.Value==7)Mark(CrestMap.Exit,RadarGoal,14,Glyph.Diamond);
                else if(s.Task.Value>=0&&s.Task.Value<CrestMap.Terminals.Count)Mark(CrestMap.Terminals[s.Task.Value],RadarGoal,14,Glyph.Diamond);
            }
            int alive=0;
            foreach(var e in CrestEnemy.All)if(e&&e.Alive)alive++;
            bool complete=s.Phase.Value==2 || (s.Total.Value>0 && s.Spawned.Value>=s.Total.Value && (s.Phase.Value==1||s.Phase.Value==6));
            foreach(var p in CrestPlayer.All)if(p&&p!=me&&p.Alive)
                Mark(p.transform.position,RadarAlly,10,Glyph.Square,FloorAt(p.transform.position.y));
            // Reveal policy is unchanged.
            if((complete||CrestAILab.Current) && alive<=16)
                foreach(var e in CrestEnemy.All)if(e&&e.Alive)
                    Mark(e.transform.position,RadarEnemy,9,Glyph.Circle,FloorAt(e.transform.position.y-e.Height*.5f+1));
            int upgrade=s.ActiveUpgradeSlot();
            if(upgradeNoticeMap!=CrestMap.Root){upgradeNoticeMap=CrestMap.Root;lastUpgrade=-1;upgradeNoticeUntil=0;}
            if(upgrade!=lastUpgrade){
                lastUpgrade=upgrade;upgradeNoticeUntil=upgrade>=0?Time.unscaledTime+6f:0;
            }
            if(upgrade>=0){
                var pos=CrestMap.Loot[upgrade];
                int upgradeFloor=FloorAt(pos.y+.4f);
                var purple=RadarUpgrade;
                Mark(pos,purple,13,Glyph.Cross,upgradeFloor);
                if(Time.unscaledTime<upgradeNoticeUntil){
                    float bannerWidth=CentreWidth(W,344),bannerX=(W-bannerWidth)*.5f;
                    Box(bannerX,118,bannerWidth,52,Ink);
                    Box(bannerX,118,bannerWidth,3,purple);
                    Text(bannerX,134,bannerWidth,"\u041f\u041e\u042f\u0412\u0418\u041b\u0421\u042f \u0411\u041e\u041d\u0423\u0421 \u041f\u0420\u041e\u041a\u0410\u0427\u041a\u0418!",15,purple);
                    string levelName=upgradeFloor<0?"\u041f\u043e\u0434\u0432\u0430\u043b":upgradeFloor>0?"\u0413\u0430\u043b\u0435\u0440\u0435\u044f":"\u0426\u0435\u0445";
                    Text(bannerX,155,bannerWidth,levelName+"  |  "+Mathf.RoundToInt(Vector3.Distance(me.transform.position,pos))+" \u043c",14,White);
                }
            }
            if(me.Alive)DrawMarker(centre,21,RadarSelf,Glyph.Arrow);
            // North is kept on the rim, so rotating with the player never loses orientation.
            Vector2 north=centre+new Vector2(-sinYaw,-cosYaw)*(half-9f);
            Text(north.x-7,north.y,14,"N",11,Gold);
            Text(x-half,29,size,"ВРАГИ: "+alive,16,alive>0?Red:White);
            int t=Mathf.Max(0,Mathf.FloorToInt(s.Clock.Value));
            float footer=y+half+5;
            Text(x-half,footer+14,size,$"{t/60:00}:{t%60:00}   "+(s.Campaign?"\u041c\u0418\u0421\u0421\u0418\u042f "+(s.Mission.Value+1):"\u0412\u041e\u041b\u041d\u0410 "+(s.Wave.Value+1)),15,White);
            if(!s.Campaign){
                Text(x-half,footer+44,size,level<0?"\u041f\u041e\u0414\u0412\u0410\u041b (-1)":level>0?"\u0413\u0410\u041b\u0415\u0420\u0415\u042f (+1)":"\u0426\u0415\u0425 (0)",14,Gold);
            }
        }
        void Flashlight(CrestPlayer p){
            float x=24,y=H-122;
            int charge=p.FlashlightPercent.Value;
            Color color=charge<5?Red:charge<=20?Gold:p.FlashlightOn.Value?Green:Muted;
            Box(x,y,234,41,Ink);
            Text(x+8,y+12,154,"F · ФОНАРЬ "+(p.FlashlightOn.Value?"ВКЛ":"ВЫКЛ"),14,color,TextAnchor.MiddleLeft);
            Text(x+166,y+12,59,charge+"%",16,color,TextAnchor.MiddleRight);
            Box(x+8,y+27,218,6,new Color32(32,47,54,255));
            Box(x+8,y+27,218*Mathf.Clamp01(charge/100f),6,color);
        }
        void Weapon(CrestPlayer p){
            int slot=p.Selected.Value,n=0;
            var ids=CrestData.WeaponIds;
            for(int i=0;i<ids.Length;i++)if((p.Owned.Value&(1<<i))!=0)n++;
            if(slot<0||slot>=ids.Length||n==0)return;
            float x=(W-86-(n-1)*15)/2,y=H-47;
            for(int i=0;i<ids.Length;i++){
                if((p.Owned.Value&(1<<i))==0)continue;
                if(i!=slot){int number=p.WeaponSlotNumber(i);Box(x+4,y-3,7,7,Ink,disc);Box(x+5,y-2,5,5,Muted,disc);Text(x-2,y-14,18,number==10?"0":number.ToString(),11,Muted);x+=15;continue;}
                Box(x+3,y-20,80,40,Ink);
                Box(x+15,y+18,56,2,Green);
                void Part(float a,float b,float w,float h){Box(x+43+a,y+b,w,h,White);}
                string id=ids[i];
                if(id=="iskra"){Part(-17,-9,34,8);Part(-12,-1,8,13);Part(-5,3,9,2);Part(2,-1,2,5);}
                else{
                    Part(-19,-7,34,10);Part(-13,3,6,9);
                    Part(-29,-5,10,5);Part(-30,-6,4,11);
                    Part(15,-5,id=="shmel"?5:16,4);
                    switch(id){
                        case "grom":Part(2,2,23,3);Part(14,-1,17,2);break;
                        case "granit":Part(-5,-10,17,19);Part(15,-8,12,10);break;
                        case "relsa":Part(-12,-13,22,4);Part(-5,-9,6,3);Part(24,-7,9,7);break;
                        case "peklo":Part(-5,3,18,8);Part(25,-8,7,10);break;
                        case "grozovoy-kontur":Part(9,-10,22,3);Part(9,1,22,3);break;
                        case "plazmator":Part(-4,-10,14,17);Part(18,-8,5,11);break;
                        case "kriostaz":for(int j=0;j<4;j++)Part(j*5,-10,2,16);break;
                        case "shmel":Part(3,3,6,8);Part(-28,-5,9,11);break;
                        case "vihr":Part(-4,3,5,11);Part(9,-10,6,3);break;
                        case "razlom":Part(1,3,11,7);Part(13,-9,15,2);break;
                        default:Part(0,3,7,9);Part(-9,-11,15,4);break;
                    }
                }
                x+=86;
            }
            int activeNumber=p.WeaponSlotNumber(slot);Text(W/2-155,y-34,310,"["+(activeNumber==10?"0":activeNumber.ToString())+"] "+p.Gun["name"].S(),14,White);
            if(slot>=p.Magazines.Count||slot>=p.Reserves.Count)return;
            int ammo=p.Magazines[slot];
            Box(W-205,H-74,181,54,Ink);
            Text(W-202,y,89,ammo.ToString(),35,ammo>0?White:Red,TextAnchor.MiddleRight);
            Text(W-104,y+3,75,"/ "+p.Reserves[slot],20,Muted,TextAnchor.MiddleLeft);
            string mode=p.AmmoMode.Value==1?"ИМПУЛЬС  "+p.PushCharges.Value:p.AmmoMode.Value==2?"ВЗРЫВ  "+p.BlastCharges.Value:"";
            if(p.Reloading.Value||mode!="")Text(W-215,y-42,200,p.Reloading.Value?"ПЕРЕЗАРЯДКА":mode,15,Gold);
            string secondary="";
            switch(ids[slot])
            {
                case "iskra":case "shmel":case "impuls":case "razlom":case "vihr":secondary="ПРИЦЕЛ";break;
                case "grom":secondary="ДВОЙНОЙ ЗАЛП";break;
                case "relsa":secondary="ЗАРЯД";break;
                case "kriostaz":secondary="МОРОЗНОЙ КУПОЛ";break;
                case "grozovoy-kontur":secondary="ГРОЗОВОЙ РАЗРЫВ";break;
                case "plazmator":secondary="НЕПРЕРЫВНЫЙ ЛУЧ";break;
                case "granit":secondary="ОПАСНАЯ ЗОНА";break;
            }
            if(secondary!="")Text(W/2-160,y-52,320,"ПКМ · "+secondary,13,p.IsAiming?Green:Muted);
        }
        void Stats(CrestPlayer me){
            float x=W/2-300,y=H/2-122;
            Box(x,y,600,244,new Color32(6,15,23,247));
            Box(x,y,600,3,Green);
            Text(x+22,y+26,550,"СЕКТОР КРЕСТ   /   ОТРЯД",17,White,TextAnchor.MiddleLeft);
            void Row(float top,string who,string kills,string deaths,string damage,Color tint){
                Text(x+22,top,185,who,16,tint,TextAnchor.MiddleLeft);
                Text(x+200,top,108,kills,16,tint);
                Text(x+310,top,120,deaths,16,tint);
                Text(x+436,top,140,damage,16,tint);
            }
            Row(y+60,"ИГРОК","УБИТО","СМЕРТИ","УРОН",Muted);
            int i=0;
            foreach(var p in CrestPlayer.All){
                if(!p||!p.IsSpawned)continue;
                float top=y+97+39*i++;
                if(p==me)Box(x+8,top-17,584,34,new Color(0.13f,.32f,.25f,.6f));
                Row(top,"Игрок "+(p.OwnerClientId+1)+(p==me?"   ·   Вы":""),p.Frags.Value.ToString(),
                    p.Deaths.Value.ToString(),Mathf.RoundToInt(p.Dealt.Value).ToString(),p==me?Green:White);
            }
        }
        readonly RaycastHit[] hintHits=new RaycastHit[24];
        bool HintVisible(CrestPlayer p,Vector3 point){
            Vector3 from=p.view.transform.position,delta=point-from;
            if(delta.sqrMagnitude<.01f)return true;
            int n=Physics.RaycastNonAlloc(from,delta.normalized,hintHits,Mathf.Max(0,delta.magnitude-.35f),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==hintHits.Length)return false;
            for(int i=0;i<n;i++){
                var t=hintHits[i].transform;
                if(!t||t.IsChildOf(p.transform)||t.GetComponentInParent<CrestEnemy>()||t.GetComponentInParent<CrestPlayer>())continue;
                return false;
            }
            return true;
        }
        internal static bool WorldLabelAllowed(Vector2 p,float width,float height,float halfW,float halfH,bool survival){
            var box=new Rect(p.x-halfW,p.y-halfH,2*halfW,2*halfH);
            if(box.xMin<4||box.xMax>width-4||box.yMin<4||box.yMax>height-4)return false;
            if(box.Overlaps(new Rect(width-237,12,225,314)))return false; // Radar + notices
            if(survival && box.Overlaps(new Rect(HudLeft-4,HudTop-4,HudColumn+8,302)))return false;
            if(box.Overlaps(new Rect((width-CentreWidth(width,424))*.5f-4,12,CentreWidth(width,424)+8,200)))return false;
            if(box.Overlaps(new Rect(HudLeft-4,height-295,242,280)))return false; // HP, medic team, torch
            return true;
        }
        bool HintPoint(CrestPlayer p,Vector3 at,float scale,out Vector2 q){
            var v=p.view.WorldToScreenPoint(at);q=new Vector2(v.x/scale,H-v.y/scale);
            return v.z>0 && WorldLabelAllowed(q,W,H,40,16,p.Survival);
        }
        void WorldHints(CrestPlayer p,CrestSession s,float scale){
            if(!p.Alive||!p.view)return;
            // Pickups are identified by their actual models, without floating world-space labels.
            // Keep attack warnings and the separate close-range interaction prompt.
            int danger=0;double now=Unity.Netcode.NetworkManager.Singleton?Unity.Netcode.NetworkManager.Singleton.ServerTime.Time:0;
            foreach(var e in CrestEnemy.All){
                if(danger>=3)break;
                if(!e||!e.Alive||!e.Revealed.Value||(e.transform.position-p.transform.position).sqrMagnitude>16*16)continue;
                int a=e.Action.Value;
                bool special=a==20||a==22||a==CrestAuthoredMotion.ChargeStart||a==CrestAuthoredMotion.SlamTriple;
                if(!special && !(a==2 && (e.Id=="brute"||e.Id=="shield-heavy")))continue;
                float age=(float)(now-e.MotionStarted.Value);
                if(age<0||age>(e.MotionDuration.Value>0?Mathf.Min(e.MotionDuration.Value,.85f):.65f))continue;
                Vector3 at=e.transform.position+Vector3.up*(e.Height*.62f+.18f);
                if(!HintPoint(p,at,scale,out var q)||!HintVisible(p,e.transform.position))continue;
                string cue=e.Id=="bomber"?"\u0412\u0417\u0420\u042b\u0412":e.Id=="spitter"?"\u041f\u041b\u0415\u0412\u041e\u041a":e.Id=="stalker"?"\u041f\u0420\u042b\u0416\u041e\u041a":e.Id=="screecher"?"\u041a\u0420\u0418\u041a":e.Id=="hook"?"\u041a\u0420\u042e\u041a":"\u0410\u0422\u0410\u041a\u0410";
                var col=e.Id=="spitter"?Green:e.Id=="bomber"?Red:Gold;
                Box(q.x-40,q.y-13,80,23,Ink);Text(q.x-40,q.y-2,80,"! "+cue,12,col);danger++;
            }
        }
        public void Draw(CrestPlayer p,CrestSession s){
            if(Event.current.type!=EventType.Repaint)return;
            var old=GUI.matrix;var tint=GUI.color;var content=GUI.contentColor;var background=GUI.backgroundColor;
            try{
                GUI.color=GUI.contentColor=GUI.backgroundColor=Color.white;
                if(style==null)style=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Clip};
                float factor=HudScale;
                W=Screen.width/factor;H=Screen.height/factor;
                GUI.matrix=old*Matrix4x4.Scale(new Vector3(factor,factor,1));
                Radar(p,s);WorldHints(p,s,factor);
                if(!s.Campaign && (s.Phase.Value==8 || s.Phase.Value==3)){
                    float width=CentreWidth(W,316);
                    Box((W-width)*.5f,16,width,42,Ink);
                    Text((W-width)*.5f,37,width,(s.Phase.Value==8?"РАЗМИНКА":"ПЕРЕРЫВ")+"    "+Mathf.CeilToInt(s.Hold.Value)+" с",21,Green);
                }
                float y=H-47;
                Box(24,y-27,234,54,Ink);
                Box(40,y-4,26,8,Green);Box(49,y-13,8,26,Green);
                Text(76,y,72,Mathf.CeilToInt(p.HP.Value).ToString(),29,White,TextAnchor.MiddleLeft);
                Box(145,y-14,24,16,Green);
                for(int j=0;j<6;j++)Box(145+2*j,y+2+j*2,24-4*j,2,Green);
                Text(178,y,76,Mathf.CeilToInt(p.Armor.Value).ToString(),29,White,TextAnchor.MiddleLeft);
                Flashlight(p);Weapon(p);if(p.RespawnProtectionSeconds>0)Text(24,H-142,234,"ЗАЩИТА "+Mathf.CeilToInt(p.RespawnProtectionSeconds)+" с",14,Green,TextAnchor.MiddleLeft);
                if(p.Survival && p.Role.Value==2){
                    int allyRow=0;
                    foreach(var ally in CrestPlayer.All)if(ally && ally!=p && ally.IsSpawned && ally.Alive && allyRow<3){
                        float top=H-178-38*allyRow++;
                        Box(24,top,234,32,Ink);
                        Text(34,top+9,145,"Союзник "+(ally.OwnerClientId+1),14,White,TextAnchor.MiddleLeft);
                        Text(168,top+9,82,Mathf.CeilToInt(ally.HP.Value)+"/"+Mathf.CeilToInt(ally.MaxHP),13,White,TextAnchor.MiddleRight);
                        Box(34,top+23,214,4,Muted);
                        Box(34,top+23,214*Mathf.Clamp01(ally.HP.Value/Mathf.Max(1,ally.MaxHP)),4,ally.HP.Value<ally.MaxHP*.3f?Red:Green);
                    }
                }
                float cx=W/2,cy=H/2;
                foreach(var b in CrestEnemy.All)if(b&&b.Alive&&b.Boss){
                    float bw=CentreWidth(W,424),bx=cx-bw*.5f;
                    float by=!s.Campaign&&(s.Phase.Value==8||s.Phase.Value==3)?66:16;
                    Box(bx,by,bw,39,Ink);
                    Text(bx+2,by+16,bw-4,b.Data["name"].S()+"   ·   ФАЗА "+b.Phase.Value+(b.Modules.Value!=0 && b.Id=="crusher"?"   ЩИТ":b.Exposed.Value?"   УЯЗВИМ":""),bw<350?14:16,White);
                    Box(bx+2,by+32,(bw-4)*Mathf.Clamp01(b.HP.Value/Mathf.Max(1,b.MaxHP.Value)),5,Red);
                    break;
                }
                if(!s.Campaign&&!p.Survival&&s.MapMechanics)
                {
                    string mapStatus=s.MapMechanics.Status(s,out bool danger);
                    if(!string.IsNullOrEmpty(mapStatus))
                    {
                        FieldPanel(new Rect(HudLeft,HudTop,HudColumn,44),mapStatus,danger?Gold:Muted,14);
                    }
                }
                if(s.Campaign&&s.Task.Value<s.Plan["tasks"].Items.Count){
                    Text(24,93,W-255,s.Plan["tasks"][s.Task.Value]["label"].S(),16,White,TextAnchor.MiddleLeft);
                    if(s.Phase.Value==6)Text(24,120,350,"УДЕРЖАНИЕ  "+Mathf.CeilToInt(s.Hold.Value)+" с",16,Gold,TextAnchor.MiddleLeft);
                }
                if(p.Alive){
                    var appearance=p.GetComponent<CrestWeaponAppearance>();
                    float aiming=appearance?Mathf.SmoothStep(0,1,appearance.AimBlend):(p.IsAiming?1:0);
                    if(aiming<.98f)
                    {
                        float gap=Mathf.Lerp(8,3,aiming),length=Mathf.Lerp(5,2,aiming);
                        Color reticle=new Color(1,1,1,1-aiming);
                        Box(cx-gap,cy-1,length,2,reticle);Box(cx+gap-length,cy-1,length,2,reticle);
                        Box(cx-1,cy-gap,2,length,reticle);Box(cx-1,cy+gap-length,2,length,reticle);
                    }
                    if(aiming>.30f)Box(cx-1,cy-1,2,2,new Color(Green.r,Green.g,Green.b,aiming));
                    if(p.IsAiming && p.Selected.Value>=0 && p.Selected.Value<CrestData.WeaponIds.Length && CrestData.WeaponIds[p.Selected.Value]=="relsa")
                    {
                        float charge=Mathf.Clamp01(p.SecondaryCharge01);
                        Box(cx-41,cy+18,82,5,Ink);Box(cx-40,cy+19,80*charge,3,charge>=.99f?Green:Gold);
                    }
                    string nearby="";
                    if(!s.Campaign&&Vector3.Distance(p.transform.position,CrestSession.Siren)<2.5f)
                        nearby="СИРЕНА"+(s.Clock.Value<s.SirenCooldown.Value?"   "+Mathf.CeilToInt(s.SirenCooldown.Value-s.Clock.Value)+" с":"");
                    for(int i=0;i<s.Pickups.Count&&i<CrestMap.Loot.Count;i++)
                        if(s.Pickups[i]/100==4&&Vector3.Distance(p.transform.position,CrestMap.Loot[i])<2){
                            nearby=CrestData.Weapon(s.Pickups[i]%100)["name"].S();break;
                        }
                    if(!s.Campaign&&s.MapMechanics)
                    {
                        string prompt=s.MapMechanics.Prompt(s,p);
                        if(!string.IsNullOrEmpty(prompt))nearby=prompt;
                    }
                    if(p.IsHookCaptured)
                    {
                        Box(cx-212,cy+36,424,54,Ink);
                        Box(cx-212,cy+36,424,3,Red);
                        Text(cx-208,cy+53,416,"ЗАХВАТ КРЮКАРЁМ",16,Red);
                        Text(cx-208,cy+74,416,"Стреляй в Крюкаря или цепь",14,White);
                    }
                    else if(nearby!="" && !p.CanFieldRevive)Text(cx-200,cy+52,400,nearby,16,Gold);
                }
                if(s.Phase.Value==4||!p.Alive||p.Defeated)
                    Text(cx-280,cy+40,560,s.Phase.Value==4?(s.Campaign?"КАМПАНИЯ ЗАВЕРШЕНА":"СЕКТОР ЗАЧИЩЕН"):(p.Defeated?"ОТРЯД ПОГИБ  ·  ESC":p.Survival?"ОЖИДАНИЕ ПОМОЩИ ИЛИ НОВОЙ ВОЛНЫ":"ВОЗРОЖДЕНИЕ"),22,White);
                if(Keyboard.current!=null&&Keyboard.current.tabKey.isPressed)Stats(p);
            }finally{GUI.matrix=old;GUI.color=tint;GUI.contentColor=content;GUI.backgroundColor=background;}
        }
    }
}

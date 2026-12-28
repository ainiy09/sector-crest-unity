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
        Texture2D radar,disc,arrow;
        GameObject map;
        int floor;
        float metres;
        Vector2 origin;
        GameObject upgradeNoticeMap; int lastUpgrade=-1; float upgradeNoticeUntil;
        float W,H;
        public void Dispose(){
            if(radar)Object.Destroy(radar);
            if(disc)Object.Destroy(disc);
            if(arrow)Object.Destroy(arrow);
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
        const int N=1024;
        const float RadarSize=210f;
        const float RadarRadiusMetres=24f;
        static readonly Color32 RadarBackground=new Color32(9,17,25,255);
        static int FloorAt(float y)=>y<-2.5f?-1:y>3.9f?1:0;
        void Bake(int level,bool campaign){
            floor=level;map=CrestMap.Root;
            if(!radar)radar=new Texture2D(N,N,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[N*N];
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
            var walkable=new Color32(118,153,167,255);
            var walls=new Color32(24,43,54,255);
            var stairs=new Color32(244,187,78,255);
            if(level<0&&!campaign){
                Paint(CrestMap.Basement,walkable);
                Paint(CrestMap.BasementMachinery,walls,4);
                Paint(CrestMap.BasementRises,stairs,4);
            }else if(level>0&&!campaign){
                Paint(CrestMap.Ground,new Color32(36,52,62,255));
                Paint(CrestMap.Gallery,walkable);
                Paint(CrestMap.RadarUpperObstacles,walls,4);
                Paint(CrestMap.Rises,stairs,4);
            }else{
                Paint(CrestMap.Ground,walkable);
                Paint(CrestMap.Machinery,walls,4);
                if(!campaign){Paint(CrestMap.Rises,stairs,4);Paint(CrestMap.BasementRises,stairs,4);}
            }
            radar.SetPixels32(pixels);radar.Apply(false);
            if(!disc){
                disc=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                for(int j=0;j<32;j++)for(int i=0;i<32;i++)
                    disc.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(16-new Vector2(i-15.5f,j-15.5f).magnitude)));
                disc.Apply(false,true);
            }
            if(!arrow){
                arrow=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                for(int j=0;j<32;j++)for(int i=0;i<32;i++){
                    float y=j/31f,x=Mathf.Abs(i-15.5f)/15.5f;
                    bool inside=y>.12f && y<.95f && x<(1-y)*.91f && (y>.3f || x<.26f);
                    arrow.SetPixel(i,j,inside?Color.white:Color.clear);
                }
                arrow.Apply(false,true);
            }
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
            Box(x-half-3,y-half-3,size+6,size+6,new Color32(180,213,225,255));
            // North-up local map. Same 210x210 HUD frame; player is always at its centre.
            // Draw only the intersection of the map and viewport: no clamped UV smearing at map edges.
            Vector3 local=me.transform.position;
            float viewMetres=Mathf.Min(RadarRadiusMetres,metres),scale=half/viewMetres;
            var centre=new Vector2(x,y);
            var view=new Rect(x-half,y-half,size,size);
            var whole=new Rect(x+(origin.x-local.x-metres)*scale,
                y+(local.z-origin.y-metres)*scale,2*metres*scale,2*metres*scale);
            Box(view.x,view.y,view.width,view.height,RadarBackground);
            float left=Mathf.Max(view.xMin,whole.xMin),right=Mathf.Min(view.xMax,whole.xMax);
            float top=Mathf.Max(view.yMin,whole.yMin),bottom=Mathf.Min(view.yMax,whole.yMax);
            if(right>left && bottom>top){
                var uv=new Rect((left-whole.xMin)/whole.width,(whole.yMax-bottom)/whole.height,
                    (right-left)/whole.width,(bottom-top)/whole.height);
                GUI.color=White;
                GUI.DrawTextureWithTexCoords(new Rect(left,top,right-left,bottom-top),radar,uv);
            }
            Vector2 Point(Vector3 pos)=>centre+new Vector2(pos.x-local.x,local.z-pos.z)*scale;
            bool Inside(Vector2 p,float margin=0)=>p.x>=view.xMin+margin && p.x<=view.xMax-margin &&
                p.y>=view.yMin+margin && p.y<=view.yMax-margin;
            // Keep any edge indicator's graphic within the frame, while preserving its true bearing.
            Vector2 Edge(Vector2 p,float margin){
                var d=p-centre;
                float r=Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.y));
                return r>half-margin?centre+d*((half-margin)/r):p;
            }
            void Mark(Vector3 pos,Color c,float d,int actorFloor=int.MinValue,bool guide=true){
                var exact=Point(pos);
                bool other=!s.Campaign && actorFloor!=int.MinValue && actorFloor!=level;
                if(other)d=Mathf.Max(d,15);
                bool offscreen=!Inside(exact,other?15f:d*.5f+4);
                if(offscreen){
                    if(!guide)return;
                    var edge=Edge(exact,other?24f:12f);
                    Box(edge.x-8,edge.y-8,16,16,Color.black,disc);
                    var delta=exact-centre;var matrix=GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.x,-delta.y)*Mathf.Rad2Deg,edge);
                    Box(edge.x-7,edge.y-7,14,14,c,arrow);
                    GUI.matrix=matrix;
                    if(other)Text(edge.x-8,edge.y+12,16,actorFloor>level?"\u2191":"\u2193",10,White);
                    return;
                }
                // Other-floor actor directly above/below the local player must remain readable.
                if(other && me.Alive && (exact-centre).sqrMagnitude<20f*20f){
                    var dir=exact-centre;
                    if(dir.sqrMagnitude<.01f)dir=actorFloor>level?Vector2.down:Vector2.up;
                    exact=centre+dir.normalized*20f;
                }
                float a=exact.x-d/2,b=exact.y-d/2;
                Box(a-2,b-2,d+4,d+4,Color.black,disc);Box(a,b,d,d,c,disc);
                if(other){
                    Box(a+3,b+3,d-6,d-6,Ink,disc);
                    Text(a-3,b+d*.45f,d+6,actorFloor>level?"\u2191":"\u2193",15,White);
                }
            }
            foreach(var l in CrestMap.Ladders)Mark(l.bottom,Gold,6,guide:false);
            if(!s.Campaign)Mark(CrestMap.Beacon,Gold,9,FloorAt(CrestMap.Beacon.y));
            if(!s.Campaign&&s.MapMechanics&&s.MapMechanics.HazardMarker(s,out var markedHazard))
                Mark(markedHazard,Red,9,FloorAt(markedHazard.y));
            if(s.Campaign){
                if(s.Phase.Value==7)Mark(CrestMap.Exit,Green,11);
                else if(s.Task.Value>=0&&s.Task.Value<CrestMap.Terminals.Count)Mark(CrestMap.Terminals[s.Task.Value],Green,11);
            }
            int alive=0;
            foreach(var e in CrestEnemy.All)if(e&&e.Alive)alive++;
            bool complete=s.Phase.Value==2 || (s.Total.Value>0 && s.Spawned.Value>=s.Total.Value && (s.Phase.Value==1||s.Phase.Value==6));
            foreach(var p in CrestPlayer.All)if(p&&p!=me&&p.Alive)Mark(p.transform.position,White,9,FloorAt(p.transform.position.y));
            // Remaining-enemy reveal rules are unchanged. Nearby enemies are plotted at their
            // actual points; distant ones receive bearing arrows rather than false edge positions.
            if((complete||CrestAILab.Current) && alive<=16)
                foreach(var e in CrestEnemy.All)if(e&&e.Alive)
                    Mark(e.transform.position,Red,6,FloorAt(e.transform.position.y-e.Height*.5f+1));
            if(me.Alive){
                Box(x-7,y-7,14,14,Color.black,disc);
                var f=me.transform.forward;
                var matrix=GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg,centre);
                Box(x-12,y-12,24,24,Color.cyan,arrow);
                GUI.matrix=matrix;
            }
            int upgrade=s.ActiveUpgradeSlot();
            if(upgradeNoticeMap!=CrestMap.Root){upgradeNoticeMap=CrestMap.Root;lastUpgrade=-1;upgradeNoticeUntil=0;}
            if(upgrade!=lastUpgrade){
                lastUpgrade=upgrade;upgradeNoticeUntil=upgrade>=0?Time.unscaledTime+6f:0;
            }
            if(upgrade>=0){
                var pos=CrestMap.Loot[upgrade];
                int upgradeFloor=FloorAt(pos.y+.4f);
                var purple=new Color32(209,103,255,255);
                Mark(pos,purple,13,upgradeFloor);
                if(upgradeFloor==level && Inside(Point(pos),11)){
                    var point=Point(pos);Text(point.x-7,point.y-.5f,14,"+",13,White);
                }
                if(Time.unscaledTime<upgradeNoticeUntil){
                    float bannerX=W*.5f-172;
                    Box(bannerX,83,344,52,Ink);
                    Box(bannerX,83,344,3,purple);
                    Text(bannerX,99,344,"\u041f\u041e\u042f\u0412\u0418\u041b\u0421\u042f \u0411\u041e\u041d\u0423\u0421 \u041f\u0420\u041e\u041a\u0410\u0427\u041a\u0418!",17,purple);
                    string levelName=upgradeFloor<0?"\u041f\u043e\u0434\u0432\u0430\u043b":upgradeFloor>0?"\u0413\u0430\u043b\u0435\u0440\u0435\u044f":"\u0426\u0435\u0445";
                    Text(bannerX,120,344,levelName+"  |  "+Mathf.RoundToInt(Vector3.Distance(me.transform.position,pos))+" \u043c",14,White);
                }
            }
            Box(x-half-3,16,size+6,27,Ink);
            Text(x-half,29,size,"\u0412\u0420\u0410\u0413\u041e\u0412 \u041d\u0410 \u041a\u0410\u0420\u0422\u0415: "+alive,16,alive>0?Red:White);
            int t=Mathf.Max(0,Mathf.FloorToInt(s.Clock.Value));
            float footer=y+half+5;
            Box(x-half-3,footer,size+6,29,Ink);
            Text(x-half,footer+14,size,$"{t/60:00}:{t%60:00}   "+(s.Campaign?"\u041c\u0418\u0421\u0421\u0418\u042f "+(s.Mission.Value+1):"\u0412\u041e\u041b\u041d\u0410 "+(s.Wave.Value+1)),15,White);
            if(!s.Campaign){
                Box(x-half-3,footer+31,size+6,26,Ink);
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
        bool HintPoint(CrestPlayer p,Vector3 at,float scale,out Vector2 q){
            var v=p.view.WorldToScreenPoint(at);q=new Vector2(v.x/scale,H-v.y/scale);
            return v.z>0 && q.x>35&&q.x<W-35&&q.y>65&&q.y<H-65;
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
            var old=GUI.matrix;var tint=GUI.color;
            try{
                if(style==null)style=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Clip};
                float factor=Mathf.Max(.01f,Mathf.Min(Screen.width/980f,Screen.height/760f));
                W=Screen.width/factor;H=Screen.height/factor;
                GUI.matrix=old*Matrix4x4.Scale(new Vector3(factor,factor,1));
                Radar(p,s);WorldHints(p,s,factor);
                if(!s.Campaign && (s.Phase.Value==8 || s.Phase.Value==3)){
                    Box(W/2-158,24,316,42,Ink);
                    Text(W/2-158,45,316,(s.Phase.Value==8?"РАЗМИНКА":"ПЕРЕРЫВ")+"    "+Mathf.CeilToInt(s.Hold.Value)+" с",21,Green);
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
                    Box(cx-212,22,424,39,Ink);
                    Text(cx-210,38,420,b.Data["name"].S()+"   ·   ФАЗА "+b.Phase.Value+(b.Modules.Value!=0 && b.Id=="crusher"?"   ЩИТ":b.Exposed.Value?"   УЯЗВИМ":""),16,White);
                    Box(cx-210,54,420*Mathf.Clamp01(b.HP.Value/Mathf.Max(1,b.MaxHP.Value)),5,Red);
                    break;
                }
                if(!s.Campaign&&s.MapMechanics)
                {
                    string mapStatus=s.MapMechanics.Status(s,out bool danger);
                    if(!string.IsNullOrEmpty(mapStatus))
                    {
                        float width=Mathf.Min(610f,W-255f);
                        Box(24,78,width,34,Ink);Text(34,95,width-20,mapStatus,14,danger?Gold:Muted,TextAnchor.MiddleLeft);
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
            }finally{GUI.matrix=old;GUI.color=tint;}
        }
    }
}

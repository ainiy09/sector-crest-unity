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
        Texture2D radar,disc;
        GameObject map;
        int floor;
        float metres;
        Vector2 origin;
        float W,H;
        public void Dispose(){
            if(radar)Object.Destroy(radar);
            if(disc)Object.Destroy(disc);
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
        const int N=384;
        // World-space actor center height, matching the game's 1m player root.
        static int FloorAt(float y)=>y<-2.5f?-1:y>3.9f?1:0;
        void Bake(int level,bool campaign){
            floor=level;map=CrestMap.Root;
            if(!radar)radar=new Texture2D(N,N,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[N*N];
            float extent=campaign?82:Mathf.Max(CrestMap.ActiveV8!=null?58f:92f,CrestMap.RadarExtent);
            origin=Vector2.zero;
            if(campaign){
                var min=new Vector2(CrestMap.Start.x,CrestMap.Start.z);
                var max=min;
                void Include(Vector3 v){
                    var q=new Vector2(v.x,v.z);min=Vector2.Min(min,q);max=Vector2.Max(max,q);
                }
                Include(CrestMap.Exit);
                foreach(var v in CrestMap.Terminals)Include(v);
                origin=(min+max)*.5f;
                extent=Mathf.Max(extent,(max-min).magnitude*.5f+12);
            }
            metres=extent;
            float k=N*.47f/extent;
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(6,19,28,218);
            void Paint(List<Rect> cells,Color32 tint){
                foreach(var cell in cells){
                    int x0=Mathf.Max(0,Mathf.FloorToInt(N/2+cell.xMin*k));
                    int y0=Mathf.Max(0,Mathf.FloorToInt(N/2+cell.yMin*k));
                    int x1=Mathf.Min(N,Mathf.CeilToInt(N/2+cell.xMax*k));
                    int y1=Mathf.Min(N,Mathf.CeilToInt(N/2+cell.yMax*k));
                    for(int j=y0;j<y1;j++)for(int x=x0;x<x1;x++)pixels[j*N+x]=tint;
                }
            }
            if(!campaign){
                var stairs=new Color32(206,151,72,255);
                if(level<0){
                    Paint(CrestMap.Basement,new Color32(60,79,91,255));
                    Paint(CrestMap.BasementMachinery,new Color32(19,31,40,255));
                    Paint(CrestMap.BasementRises,stairs);
                }else if(level>0){
                    Paint(CrestMap.Ground,new Color32(26,41,49,255));
                    Paint(CrestMap.Machinery,new Color32(14,26,34,255));
                    Paint(CrestMap.Gallery,new Color32(123,181,203,255));
                    Paint(CrestMap.Rises,stairs);
                }else{
                    Paint(CrestMap.Ground,new Color32(64,92,102,255));
                    Paint(CrestMap.Machinery,new Color32(19,36,47,255));
                    Paint(CrestMap.Rises,stairs);
                    Paint(CrestMap.BasementRises,stairs);
                }
            }
            for(int i=0;i<pixels.Length;i++){
                float x=i%N+.5f-N/2,y=i/N+.5f-N/2;
                float d=Mathf.Sqrt(x*x+y*y);
                if(d>N/2-1)pixels[i]=new Color32(0,0,0,0);
                else if(d>N/2-4)pixels[i]=new Color32(153,195,206,230);
                else if(Mathf.Abs(d-96)<1||Mathf.Abs(x)<1||Mathf.Abs(y)<1)
                    pixels[i]=Color.Lerp(pixels[i],White,.12f);
            }
            radar.SetPixels32(pixels);radar.Apply(false);
            if(disc)return;
            disc=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int j=0;j<32;j++)for(int i=0;i<32;i++)
                disc.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(16-new Vector2(i-15.5f,j-15.5f).magnitude)));
            disc.Apply(false,true);
        }
        void Radar(CrestPlayer me,CrestSession s){
            int level=s.Campaign?0:FloorAt(me.transform.position.y);
            // Hysteresis while crossing stair landings or jumping near a floor boundary.
            if(radar && map==CrestMap.Root && !s.Campaign){
                float height=me.transform.position.y;
                if(floor<0 && height<-2.2f)level=-1;
                else if(floor>0 && height>3.6f)level=1;
                else if(floor==0 && height>-2.8f && height<4.2f)level=0;
            }
            if(!radar||map!=CrestMap.Root||floor!=level)Bake(level,s.Campaign);
            float x=W-112,y=110;
            Box(x-89,y-89,178,178,White,radar);
            void Mark(Vector3 pos,Color c,float d,int actorFloor=int.MinValue){
                var v=new Vector2(pos.x-origin.x,(pos.z-origin.y)*(s.Campaign?1:-1));
                v=Vector2.ClampMagnitude(v*(83.66f/metres),82);
                bool other=!s.Campaign && actorFloor!=int.MinValue && actorFloor!=level;
                if(other)d=Mathf.Max(d,9);
                float a=x+v.x-d/2,b=y+v.y-d/2;
                Box(a-1,b-1,d+2,d+2,Ink,disc);Box(a,b,d,d,c,disc);
                if(other){
                    Box(a+2,b+2,d-4,d-4,Ink,disc);
                    Text(a-3,b+d*.45f,d+6,actorFloor>level?"↑":"↓",12,c);
                }
            }
            foreach(var l in CrestMap.Ladders)Mark(l.bottom,Gold,4);
            if(!s.Campaign)Mark(CrestMap.Beacon,Gold,6,FloorAt(CrestMap.Beacon.y));
            if(!s.Campaign&&s.MapMechanics&&s.MapMechanics.HazardMarker(s,out var markedHazard))
                Mark(markedHazard,Red,9,FloorAt(markedHazard.y));
            if(s.Campaign){
                if(s.Phase.Value==7)Mark(CrestMap.Exit,Green,9);
                else if(s.Task.Value>=0&&s.Task.Value<CrestMap.Terminals.Count)Mark(CrestMap.Terminals[s.Task.Value],Green,9);
            }
            bool complete=s.Phase.Value==2 || (s.Total.Value>0 && s.Spawned.Value>=s.Total.Value && (s.Phase.Value==1||s.Phase.Value==6));
            if(complete){
                int n=0;
                foreach(var e in CrestEnemy.All)if(e&&e.Alive&&++n>5)break;
                if(n>0&&n<=5)foreach(var e in CrestEnemy.All)if(e&&e.Alive)Mark(e.transform.position,Red,7,FloorAt(e.transform.position.y-e.Height*.5f+1));
            }
            foreach(var p in CrestPlayer.All)if(p&&p!=me&&p.Alive)Mark(p.transform.position,White,7,FloorAt(p.transform.position.y));
            if(me.Alive)Mark(me.transform.position,Color.cyan,9);
            int t=Mathf.Max(0,Mathf.FloorToInt(s.Clock.Value));
            Box(x-91,206,182,32,Ink);
            Text(x-90,222,180,$"{t/60:00}:{t%60:00}   "+(s.Campaign?"МИССИЯ "+(s.Mission.Value+1):"ВОЛНА "+(s.Wave.Value+1)),16,White);
            if(!s.Campaign){
                Box(x-91,240,182,24,Ink);
                Text(x-91,252,182,level<0?"ЦОКОЛЬ (−1)":level>0?"ГАЛЕРЕЯ (+1)":"ЦЕХ (0)",13,Gold);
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
                if(i!=slot){Box(x+4,y-3,7,7,Ink,disc);Box(x+5,y-2,5,5,Muted,disc);x+=15;continue;}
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
            Text(W/2-155,y-34,310,p.Gun["name"].S(),14,White);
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
        public void Draw(CrestPlayer p,CrestSession s){
            if(Event.current.type!=EventType.Repaint)return;
            var old=GUI.matrix;var tint=GUI.color;
            try{
                if(style==null)style=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Clip};
                float factor=Mathf.Max(.01f,Mathf.Min(Screen.width/980f,Screen.height/760f));
                W=Screen.width/factor;H=Screen.height/factor;
                GUI.matrix=old*Matrix4x4.Scale(new Vector3(factor,factor,1));
                Radar(p,s);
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
                Flashlight(p);Weapon(p);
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

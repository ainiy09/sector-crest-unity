using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SectorCrest.FullGame
{
    // One ordinary scene component per arena; no spawned network objects or prefabs.
    // The host alone writes the compact session state, and all peers reconstruct its visuals.
    public sealed class CrestV8Mechanics : MonoBehaviour
    {
        const int DoorLimit=4, Broken=255;
        const float InteractionDistance=2.2f, DoorTick=.25f, DoorThickness=.34f;
        const float WarningSeconds=5f, ToxicSeconds=18f, PurgeSeconds=20f, SafeSeconds=13f, ToxicDamage=6f;
        static readonly Color Amber=new Color(.97f,.54f,.10f,1);
        static readonly Color Green=new Color(.24f,.95f,.48f,1);
        static readonly Color Blue=new Color(.21f,.73f,.90f,1);
        static readonly Color Red=new Color(.97f,.18f,.12f,1);
        static readonly Color Steel=new Color(.30f,.35f,.38f,1);
        readonly List<Material> mats=new List<Material>();
        readonly List<Door> doors=new List<Door>();
        readonly List<Hazard> hazards=new List<Hazard>();
        bool authority;
        float doorAt, hazardAt, damageAt;
        int previousPhase=-1, nextHazard, previousDoors=int.MinValue, previousHazard=int.MinValue;
        Material steel,amber,green,blue,red,trim,amberFilm,greenFilm;
        sealed class Door
        {
            public CrestMap.V8Shutter data;
            public BoxCollider blocker;
            public NavMeshObstacle obstacle;
            public Transform slab, gauge;
            public MeshRenderer status, meter;
            public float travel;
            public bool closed;
            public Vector3 Center=>new Vector3(data.x,data.y+data.height*.5f,data.z);
            public Vector3 Panel=>new Vector3(data.panelX,data.y+1f,data.panelZ);
        }
        sealed class Hazard
        {
            public CrestMap.V8Hazard data;
            public GameObject warning, active;
            public MeshRenderer status;
            public Vector3 Panel=>new Vector3(data.panelX,data.y+1f,data.panelZ);
            public Vector3 Center=>new Vector3((data.x0+data.x1)*.5f,data.y+1,(data.z0+data.z1)*.5f);
        }

        internal static CrestV8Mechanics Build(CrestMap.V8Plan plan,Transform parent,bool server)
        {
            if(plan==null||!parent)return null;
            bool foundry=plan.id==0&&plan.shutters!=null&&plan.shutters.Length>0;
            bool quarantine=plan.id==1&&plan.hazards!=null&&plan.hazards.Length>0;
            if(!foundry&&!quarantine)return null;
            var go=new GameObject("V8 Map-specific mechanics");go.transform.SetParent(parent,false);
            var mech=go.AddComponent<CrestV8Mechanics>();mech.authority=server;
            mech.BuildVisuals(plan,foundry,quarantine);
            return mech;
        }
        Material Mat(Color color,bool emission,bool transparent=false)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)shader=Shader.Find("Standard");
            if(!shader)return null;
            var m=new Material(shader){hideFlags=HideFlags.DontSave,name="SC V8 map mechanism"};
            mats.Add(m);m.color=color;
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",emission?0f:.62f);
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",emission?.21f:.34f);
            if(emission&&m.HasProperty("_EmissionColor")){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*.65f);}
            if(transparent)
            {
                m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_AlphaClip",0);
                m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);m.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite",0);
                m.DisableKeyword("_ALPHATEST_ON");m.DisableKeyword("_ALPHAPREMULTIPLY_ON");m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType","Transparent");m.renderQueue=(int)RenderQueue.Transparent+8;m.SetShaderPassEnabled("ShadowCaster",false);
            }
            return m;
        }
        GameObject Visual(Transform parent,string label,Vector3 position,Vector3 size,Material mat)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=label;o.transform.SetParent(parent,false);
            o.transform.position=position;o.transform.localScale=size;
            var c=o.GetComponent<Collider>();c.enabled=false;Destroy(c);
            var renderer=o.GetComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            return o;
        }
        Transform Group(Transform parent,string label)
        {var o=new GameObject(label);o.transform.SetParent(parent,false);return o.transform;}
        MeshRenderer Panel(Transform group,Vector3 center,string name)
        {
            // Slim non-obstructing pedestal: entirely visual, does not alter approved aisles.
            Visual(group,name+" post",center-Vector3.up*.45f,new Vector3(.18f,1.05f,.18f),steel);
            Visual(group,name+" head",center+Vector3.up*.19f,new Vector3(.62f,.35f,.31f),trim);
            var status=Visual(group,name+" status",center+Vector3.up*.39f,new Vector3(.54f,.09f,.23f),blue);
            return status.GetComponent<MeshRenderer>();
        }
        void BuildVisuals(CrestMap.V8Plan plan,bool foundry,bool quarantine)
        {
            steel=Mat(Steel,false);trim=Mat(new Color(.10f,.13f,.15f),false);
            amber=Mat(Amber,true);green=Mat(Green,true);blue=Mat(Blue,true);red=Mat(Red,true);
            amberFilm=Mat(new Color(Amber.r,Amber.g,Amber.b,.13f),false,true);
            greenFilm=Mat(new Color(Green.r,Green.g,Green.b,.23f),false,true);
            if(foundry)
            {
                // Slots correspond EXACTLY to plan order on every peer; byte packing caps it.
                for(int i=0;i<Mathf.Min(DoorLimit,plan.shutters.Length);i++)
                {
                    var d=plan.shutters[i];
                    var door=new Door{data=d};
                    var parent=Group(transform,"Бронештора "+(i+1));
                    var center=door.Center;
                    Vector3 size=d.alongX?new Vector3(d.width,d.height,DoorThickness):new Vector3(DoorThickness,d.height,d.width);
                    var obstacleObject=new GameObject("Shutter collision and carving");obstacleObject.transform.SetParent(parent,false);
                    obstacleObject.transform.position=center;
                    door.blocker=obstacleObject.AddComponent<BoxCollider>();door.blocker.size=size;door.blocker.enabled=false;
                    if(authority)
                    {
                        door.obstacle=obstacleObject.AddComponent<NavMeshObstacle>();door.obstacle.shape=NavMeshObstacleShape.Box;
                        door.obstacle.size=size;door.obstacle.carving=true;door.obstacle.carveOnlyStationary=false;door.obstacle.enabled=false;
                    }
                    // The gate itself is a rolled steel slab; the render can retract into the
                    // header without ever moving a physical collider through a player.
                    var slab=Group(parent,"Rolled steel");
                    slab.position=center;door.slab=slab;
                    Visual(slab,"Steel shell",center,size,steel);
                    // Visual() works with world coordinates, so explicitly preserve
                    // world dimensions even under the animated slab group.
                    for(int j=1;j<=6;j++)
                    {
                        Vector3 ribSize=d.alongX?new Vector3(d.width,.095f,.41f):new Vector3(.41f,.095f,d.width);
                        Visual(slab,"Roll rib",center+Vector3.up*(d.height*(j/7f-.5f)),ribSize,trim);
                    }
                    Vector3 headSize=d.alongX?new Vector3(d.width,.17f,.43f):new Vector3(.43f,.17f,d.width);
                    Visual(parent,"Shutter header",new Vector3(d.x,d.y+d.height-.085f,d.z),headSize,trim);
                    door.status=Panel(parent,door.Panel,"Штора "+(i+1));
                    var gaugeParent=Group(parent,"Shutter durability meter");gaugeParent.position=door.Panel+Vector3.up*.30f;
                    door.gauge=gaugeParent;
                    Vector3 meterSize=new Vector3(.55f,.054f,.32f);
                    door.meter=Visual(gaugeParent,"Durability meter",gaugeParent.position,meterSize,green).GetComponent<MeshRenderer>();
                    door.travel=0;Pose(door);doors.Add(door);
                }
            }
            if(quarantine)
            {
                for(int i=0;i<plan.hazards.Length;i++)
                {
                    var d=plan.hazards[i];
                    var h=new Hazard{data=d};
                    var parent=Group(transform,"Карантинный отсек "+(i+1));
                    h.status=Panel(parent,h.Panel,"Очистка "+(i+1));
                    h.warning=Group(parent,"Утечка — предупреждение").gameObject;
                    h.active=Group(parent,"Токсичное облако").gameObject;
                    // Marker is an area volume, not a physical floor collider. The far
                    // edges are duplicated at waist height so it is readable through haze.
                    float w=d.x1-d.x0,z=d.z1-d.z0;
                    for(int stage=0;stage<2;stage++)
                    {
                        var root=stage==0?h.warning.transform:h.active.transform;
                        var m=stage==0?amber:green;var film=stage==0?amberFilm:greenFilm;
                        if(w<.2f||z<.2f)continue;
                        float x=(d.x0+d.x1)*.5f,cz=(d.z0+d.z1)*.5f;
                        Visual(root,"Зона риска",new Vector3(x,d.y+.028f,cz),new Vector3(w,.017f,z),film);
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            float sideZ=cz+sign*(z*.5f-.05f),sideX=x+sign*(w*.5f-.05f);
                            Visual(root,"Контур",new Vector3(x,d.y+.055f,sideZ),new Vector3(w,.055f,.13f),m);
                            Visual(root,"Контур",new Vector3(sideX,d.y+.055f,cz),new Vector3(.13f,.055f,z),m);
                            // Elevated haze bands are translucent, do not cast shadows,
                            // and never act as geometry, lights, or navigation blockers.
                            if(stage==1)
                            {
                                Visual(root,"Граница аэрозоля",new Vector3(x,d.y+1.15f,sideZ),new Vector3(w,2.2f,.018f),film);
                                Visual(root,"Граница аэрозоля",new Vector3(sideX,d.y+1.15f,cz),new Vector3(.018f,2.2f,z),film);
                            }
                            for(int side=-1;side<=1;side+=2)
                                Visual(root,"Метка опасности",new Vector3(sideX,d.y+.66f,cz+side*(z*.5f-.05f)),new Vector3(.11f,1.32f,.11f),m);
                        }
                    }
                    h.warning.SetActive(false);h.active.SetActive(false);hazards.Add(h);
                }
            }
        }

        static int DoorByte(int state,int i)=>(int)(((uint)state>>(i*8))&255u);
        static int SetDoorByte(int state,int i,int value)
        {uint shift=(uint)(i*8);return unchecked((int)(((uint)state&~(255u<<(int)shift))|((uint)(value&255)<<(int)shift)));}
        static bool Closed(int hp)=>hp>0&&hp<=100;
        static int HazardIndex(int state)=>state%100-1;
        static int HazardStage(int state)=>state/100;
        static int HazardCode(int index,int stage)=>stage*100+index+1;
        static bool CombatPhase(int phase)=>phase==1||phase==2;
        static bool Preparation(int phase)=>phase==8||phase==3;
        static bool At(Vector3 p,Vector3 q)=> (p-q).sqrMagnitude<=InteractionDistance*InteractionDistance;

        // Pose visual only (safety collision is separate and never sweeps a solid
        // through a player). A fully opened shutter is retracted above its head lip.
        static void Pose(Door d)
        {
            float t=Mathf.Clamp01(d.travel);
            d.slab.gameObject.SetActive(t>.015f);
            float scale=Mathf.Max(.015f,t);
            d.slab.localScale=new Vector3(1f,scale,1f);
            d.slab.position=d.Center+Vector3.up*(d.data.height*.5f*(1f-scale));
        }
        // Returns whether any obstruction changed (not durability-only).
        internal bool Apply(CrestSession session,bool animate=true)
        {
            if(!session)return false;
            bool changed=false;int state=session.V8Doors.Value;
            if(previousDoors!=state)
            {
                for(int i=0;i<doors.Count;i++)
                {
                    var d=doors[i];int hp=DoorByte(state,i);bool closed=Closed(hp);
                    if(d.closed!=closed)
                    {
                        d.closed=closed;
                        d.blocker.enabled=closed;
                        if(d.obstacle)d.obstacle.enabled=closed;
                        changed=true;
                    }
                    d.status.sharedMaterial=hp==Broken?red:closed?(hp<=25?red:amber):blue;
                    d.gauge.gameObject.SetActive(closed);
                    d.gauge.localScale=new Vector3(Mathf.Max(.02f,hp/100f),1f,1f);
                    d.meter.sharedMaterial=hp<=25?red:hp<=50?amber:green;
                }
                previousDoors=state;
            }
            foreach(var d in doors)
            {
                float target=d.closed?1f:0f;
                float t=animate?Mathf.MoveTowards(d.travel,target,Time.deltaTime*3.3f):target;
                if(Mathf.Abs(t-d.travel)>.0001f){d.travel=t;Pose(d);}
            }
            int hazardState=session.V8Hazard.Value;
            if(previousHazard!=hazardState)
            {
                for(int i=0;i<hazards.Count;i++)
                {
                    var h=hazards[i];int stage=HazardIndex(hazardState)==i?HazardStage(hazardState):0;
                    h.warning.SetActive(stage==1);h.active.SetActive(stage==2);
                    h.status.sharedMaterial=stage==1?amber:stage==2?green:blue;
                }
                previousHazard=hazardState;
            }
            return changed;
        }

        static bool InGap(Door d, Vector3 feet,float height,float alongMargin,float normalMargin)
        {
            float dx=Mathf.Abs(feet.x-d.data.x),dz=Mathf.Abs(feet.z-d.data.z);
            float along=d.data.alongX?dx:dz,normal=d.data.alongX?dz:dx;
            return feet.y<d.data.y+d.data.height && feet.y+height>d.data.y &&
                   along<d.data.width*.5f+alongMargin && normal<DoorThickness*.5f+normalMargin;
        }
        static bool Occupied(Door d)
        {
            // Extra clearance for client prediction/latency; never close if a living
            // actor is inside or immediately approaches the opening.
            foreach(var p in CrestPlayer.All)if(p&&p.Alive&&InGap(d,p.transform.position-Vector3.up,2.0f,1.1f,1.35f))return true;
            foreach(var e in CrestEnemy.All)if(e&&e.Alive&&InGap(d,e.transform.position-Vector3.up*e.Height*.5f,e.Height,1.1f,1.35f))return true;
            return false;
        }
        static bool Intrusion(Door d)
        {
            // A late owner-auth transform may be received after the closure check.
            // If an actor center intersects the solid slab, reopen rather than trap it.
            foreach(var p in CrestPlayer.All)
                if(p&&p.Alive&&InGap(d,p.transform.position-Vector3.up,2.0f,.03f,.035f))return true;
            foreach(var e in CrestEnemy.All)
                if(e&&e.Alive&&InGap(d,e.transform.position-Vector3.up*e.Height*.5f,e.Height,.03f,.035f))return true;
            return false;
        }
        static readonly RaycastHit[] approachHits=new RaycastHit[32];
        static bool CanReachDoor(Door d,CrestEnemy enemy)
        {
            // Pressure only from the actual door approach, not through an adjacent
            // concrete wall. Ignore actor/effect colliders and the slab itself.
            Vector3 from=enemy.transform.position;
            var target=d.Center;
            target.y=Mathf.Clamp(from.y,d.data.y+.18f,d.data.y+d.data.height-.18f);
            float extent=Mathf.Max(.1f,d.data.width*.5f-.18f);
            if(d.data.alongX)
            {
                target.x=Mathf.Clamp(from.x,d.data.x-extent,d.data.x+extent);
                target.z+=Mathf.Sign(from.z-d.data.z)*DoorThickness*.5f;
            }
            else
            {
                target.z=Mathf.Clamp(from.z,d.data.z-extent,d.data.z+extent);
                target.x+=Mathf.Sign(from.x-d.data.x)*DoorThickness*.5f;
            }
            var delta=target-from;float dist=delta.magnitude;
            if(dist<.08f)return true;
            int n=Physics.RaycastNonAlloc(from,delta/dist,approachHits,dist-.035f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=approachHits.Length)return false;
            for(int i=0;i<n;i++)
            {
                var hit=approachHits[i];var c=hit.collider;
                if(c&&c!=d.blocker&&CrestMap.Root&&c.transform.IsChildOf(CrestMap.Root.transform)&&!hit.rigidbody)return false;
            }
            return true;
        }
        static bool InZone(Hazard h,Vector3 p)
        {
            var d=h.data;
            // Match player center convention (+1m); distinguish adjacent floors.
            return p.y>d.y-.35f&&p.y<d.y+3.15f&&p.x>=d.x0&&p.x<=d.x1&&p.z>=d.z0&&p.z<=d.z1;
        }
        internal bool InActiveHazard(CrestSession s,Vector3 candidate)
        {
            int state=s.V8Hazard.Value,i=HazardIndex(state);
            return HazardStage(state)==2&&i>=0&&i<hazards.Count&&InZone(hazards[i],candidate);
        }
        void SetHazard(CrestSession s,int code,float seconds)
        {
            s.V8Hazard.Value=code;s.V8HazardUntil.Value=s.Clock.Value+seconds;
            hazardAt=Time.time+seconds;
        }
        void ObservePhase(CrestSession s)
        {
            int phase=s.Phase.Value;
            if(previousPhase==phase)return;
            int old=previousPhase;previousPhase=phase;
            if(doors.Count>0 && (phase==3||phase==4||phase==9))s.V8Doors.Value=0;
            if(hazards.Count==0)return;
            if(!CombatPhase(phase))
            {
                s.V8Hazard.Value=0;s.V8HazardUntil.Value=0;
                hazardAt=Time.time+7f;
            }
            else if(!CombatPhase(old))
            {
                hazardAt=Time.time+8f;
                s.V8Hazard.Value=0;s.V8HazardUntil.Value=s.Clock.Value+8f;
            }
        }
        internal void TickServer(CrestSession s)
        {
            if(!authority||!s||!s.IsServer||s.Campaign)return;
            ObservePhase(s);
            int phase=s.Phase.Value;
            if(doors.Count>0 && Time.time>=doorAt)
            {
                doorAt=Time.time+DoorTick;
                int state=s.V8Doors.Value;
                for(int i=0;i<doors.Count;i++)
                {
                    var d=doors[i];int hp=DoorByte(state,i);
                    if(!Closed(hp))continue;
                    if(Intrusion(d)){state=SetDoorByte(state,i,0);continue;}
                    if(!CombatPhase(phase))continue;
                    int pressure=0;
                    foreach(var enemy in CrestEnemy.All)
                    {
                        if(!enemy||!enemy.Alive||!enemy.Revealed.Value)continue;
                        if(InGap(d,enemy.transform.position-Vector3.up*enemy.Height*.5f,enemy.Height,.55f,2.5f)&&CanReachDoor(d,enemy))
                            pressure+=enemy.Boss?3:1;
                    }
                    // 4 durability/sec per nearby regular, 12/sec boss; heavily
                    // crowded doors break in ~4–5 seconds, lone mob ~25 seconds.
                    if(pressure>0)
                    {
                        hp-=Mathf.Min(6,pressure);
                        state=SetDoorByte(state,i,hp<=0?Broken:hp);
                    }
                }
                if(s.V8Doors.Value!=state)s.V8Doors.Value=state;
            }
            if(hazards.Count==0||!CombatPhase(phase))return;
            int code=s.V8Hazard.Value,index=HazardIndex(code),stage=HazardStage(code);
            if(stage==2&&index>=0&&index<hazards.Count&&Time.time>=damageAt&&Time.time<hazardAt)
            {
                damageAt=Time.time+1f;
                foreach(var player in CrestPlayer.All)
                    if(player&&player.Alive&&InZone(hazards[index],player.transform.position))player.Hurt(ToxicDamage,false);
            }
            if(Time.time<hazardAt)return;
            if(stage==0)
            {
                index=nextHazard%hazards.Count;nextHazard=(index+1)%hazards.Count;
                SetHazard(s,HazardCode(index,1),WarningSeconds);
            }
            else if(stage==1&&index>=0&&index<hazards.Count)
            {
                SetHazard(s,HazardCode(index,2),ToxicSeconds);
                damageAt=Time.time+1f;
            }
            else SetHazard(s,0,SafeSeconds);
        }
        internal bool Interact(CrestSession s,CrestPlayer p)
        {
            if(!authority||!s||!s.IsServer||!p||!p.Alive||s.Campaign||s.Phase.Value==4||s.Phase.Value==9)return false;
            ObservePhase(s);
            var pos=p.transform.position;
            int best=-1;float min=InteractionDistance*InteractionDistance;
            for(int i=0;i<doors.Count;i++)
            {
                float sq=(pos-doors[i].Panel).sqrMagnitude;
                if(sq<=min){best=i;min=sq;}
            }
            if(best>=0)
            {
                int state=s.V8Doors.Value,hp=DoorByte(state,best);
                if(Closed(hp))s.V8Doors.Value=SetDoorByte(state,best,0);
                else if(hp==0&&Preparation(s.Phase.Value)&&!Occupied(doors[best]))
                    s.V8Doors.Value=SetDoorByte(state,best,100);
                // Proximity picked the panel even when operation was blocked.
                return true;
            }
            best=-1;min=InteractionDistance*InteractionDistance;
            for(int i=0;i<hazards.Count;i++)
            {
                float sq=(pos-hazards[i].Panel).sqrMagnitude;
                if(sq<=min){best=i;min=sq;}
            }
            if(best<0)return false;
            int code=s.V8Hazard.Value;
            if(CombatPhase(s.Phase.Value)&&HazardIndex(code)==best&&HazardStage(code)>0)
                SetHazard(s,0,PurgeSeconds);
            return true;
        }

        internal string Prompt(CrestSession s,CrestPlayer p)
        {
            if(!s||!p||!p.Alive||(s.Phase.Value==4||s.Phase.Value==9))return "";
            for(int i=0;i<doors.Count;i++)
            {
                if(!At(p.transform.position,doors[i].Panel))continue;
                int hp=DoorByte(s.V8Doors.Value,i);
                if(hp==Broken)return "ШТОРА "+(i+1)+" ПРОБИТА · РЕМОНТ В ПЕРЕРЫВ";
                if(Closed(hp))return "E · ОТКРЫТЬ ШТОРУ "+(i+1)+"  /  "+hp+"%";
                if(!Preparation(s.Phase.Value))return "ШТОРА "+(i+1)+" · ЗАКРЫТИЕ В ПЕРЕРЫВ";
                return Occupied(doors[i])?"ПРОХОД ЗАНЯТ · ОТОЙДИТЕ":"E · ЗАКРЫТЬ ШТОРУ "+(i+1);
            }
            for(int i=0;i<hazards.Count;i++)if(At(p.transform.position,hazards[i].Panel))
                return HazardIndex(s.V8Hazard.Value)==i&&HazardStage(s.V8Hazard.Value)>0?
                    "E · ОЧИСТИТЬ СЕКТОР "+(i+1):"ПАНЕЛЬ "+(i+1)+" · СЕКТОР ЧИСТ";
            return "";
        }
        internal string Status(CrestSession s,out bool danger)
        {
            danger=false;if(!s)return "";
            if(doors.Count>0)
            {
                int shut=0,broken=0,minimum=100;
                for(int i=0;i<doors.Count;i++)
                {
                    int hp=DoorByte(s.V8Doors.Value,i);
                    if(Closed(hp)){shut++;minimum=Mathf.Min(minimum,hp);}
                    else if(hp==Broken)broken++;
                }
                danger=broken>0||shut>0&&minimum<=25;
                return $"БРОНЕШТОРЫ: {shut}/{doors.Count} · ПРОБИТО: {broken}"+(shut>0?$" · МИН. {minimum}%":"");
            }
            if(hazards.Count==0)return "";
            int code=s.V8Hazard.Value,index=HazardIndex(code),stage=HazardStage(code);
            if(index<0||index>=hazards.Count||stage==0)
                return "КАРАНТИН · УТЕЧЕК НЕТ";
            // Names originate from the authored map plan, not player-supplied data.
            string name=hazards[index].data.name;
            if(string.IsNullOrEmpty(name))name="СЕКТОР "+(index+1);
            int seconds=Mathf.Max(0,Mathf.CeilToInt(s.V8HazardUntil.Value-s.Clock.Value));
            danger=true;
            return (stage==1?"УТЕЧКА ЧЕРЕЗ ":"ЗАРАЖЕНИЕ · ")+seconds+" С · "+name;
        }
        internal bool HazardMarker(CrestSession s,out Vector3 center)
        {
            center=Vector3.zero;int state=s.V8Hazard.Value,i=HazardIndex(state);
            if(HazardStage(state)==0||i<0||i>=hazards.Count)return false;
            center=hazards[i].Center;return true;
        }
        void OnDestroy(){foreach(var m in mats)if(m)Destroy(m);mats.Clear();}
    }
}

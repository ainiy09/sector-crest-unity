using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Netcode;

namespace SectorCrest.FullGame
{
    // Cosmetic-only client presentation. No combat state writes, colliders, lights, physics or RPCs here.
    // Event ids 240-260 reserved for class atmosphere; 230-239 belong to common item presentation.
    public sealed class CrestClassVfx : MonoBehaviour
    {
        public const int Suppression=240, Undying=241, DomeImpact=242, Ram=243, Reactor=244, Heal=245,
            Revive=246, Repair=247, DeviceBreak=248, Mark=249, Electric=250, Teleport=251, DecoyBreak=252,
            FireField=253, ToxicField=254, StrikeWarning=255, StrikeImpact=256, MineMarker=257,
            Donation=258, Poison=259, ReviveStart=260, GhostShiftEnd=261;
        public static bool Handles(int k)=>k>=Suppression&&k<=GhostShiftEnd;
        static CrestClassVfx instance;
        static Material lineMat, fogMat, fireMat, domeMat, ghostMat, emberMat;
        static Mesh halfSphere;
        static readonly Color Amber=new Color(.91f,.41f,.12f), Mint=new Color(.24f,.62f,.48f),
            Steel=new Color(.42f,.63f,.86f), Toxic=new Color(.48f,.48f,.18f), Ash=new Color(.23f,.22f,.20f);
        const int EventBudget=40, MaxParticles=72;
        readonly List<Event> events=new List<Event>(EventBudget);
        readonly Stack<Event> recycled=new Stack<Event>(EventBudget);
        readonly Dictionary<ulong,ActorFx> actors=new Dictionary<ulong,ActorFx>();
        readonly List<ulong> dead=new List<ulong>();
        float nextActorCleanup;
        sealed class Event
        {
            public GameObject root; public ParticleSystem fog, flame, specks;
            public readonly List<LineRenderer> strokes=new List<LineRenderer>(8);
            public float start,end,emitAt,outer; public int kind; public Vector3 a,b;
            public Color color; public bool persistent; public int priority, actorKey;
        }
        sealed class ActorFx
        {
            public CrestPlayer owner; public GameObject dome; public Renderer domeRenderer;
            public Event buff,heal,energy,stim,swarm; public int lastBuff=-1; public double lastDecoy;
            public float nextTick,arrivalAt;
        }
        static bool Client=>NetworkManager.Singleton&&NetworkManager.Singleton.IsClient;
        static CrestClassVfx Get()
        {
            if(instance) return instance;
            if(!Client || !CrestSession.Instance) return null;
            var go=new GameObject("Class atmosphere (client pooled)");
            go.transform.SetParent(CrestSession.Instance.transform,false);
            instance=go.AddComponent<CrestClassVfx>(); return instance;
        }
        static Material Make(float style, Color tint)
        {
            var sh=Resources.Load<Shader>("SectorCrest/FullGame/CrestClassAtmosphere");
            if(!sh)sh=Shader.Find("SectorCrest/ClassAtmosphere");
            if(!sh||!sh.isSupported)return null;
            var m=new Material(sh){name="Class atmosphere "+style};m.SetFloat("_Style",style);
            m.SetColor("_Tint",tint);m.SetFloat("_DstBlend",(float)(style==1?BlendMode.OneMinusSrcAlpha:BlendMode.One));return m;
        }
        static void EnsureMaterials()
        {
            if(!lineMat)lineMat=Make(0,Color.white);
            if(!fogMat)fogMat=Make(1,Color.white);
            if(!fireMat)fireMat=Make(2,Color.white);
            if(!domeMat)domeMat=Make(3,new Color(.83f,.46f,.15f,.85f));
            if(!ghostMat)ghostMat=Make(4,new Color(.37f,.55f,.81f,.75f));
            if(!emberMat)emberMat=Make(5,Color.white);
        }
        public static Material HologramMaterial()
        { EnsureMaterials();return ghostMat; }
        static void RenderSetup(Renderer rr)
        {rr.shadowCastingMode=ShadowCastingMode.Off;rr.receiveShadows=false;rr.lightProbeUsage=LightProbeUsage.Off;rr.reflectionProbeUsage=ReflectionProbeUsage.Off;}
        static ParticleSystem CreateParticles(Transform parent,string name,Material material)
        {
            var go=new GameObject(name); go.transform.SetParent(parent,false);go.layer=2;
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.playOnAwake=false;main.duration=1;main.maxParticles=MaxParticles;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=0;main.startLifetime=1;
            var e=ps.emission;e.enabled=false;var shape=ps.shape;shape.enabled=false;
            var rr=ps.GetComponent<ParticleSystemRenderer>();rr.sharedMaterial=material;rr.renderMode=ParticleSystemRenderMode.Billboard;
            rr.sortMode=ParticleSystemSortMode.Distance;rr.maxParticleSize=.18f;RenderSetup(rr);
            rr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{
                ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV});
            var col=ps.colorOverLifetime;col.enabled=true;
            var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.17f),new GradientAlphaKey(.73f,.6f),new GradientAlphaKey(0,1)});
            col.color=new ParticleSystem.MinMaxGradient(grad);
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,.65f,1,1.35f));
            return ps;
        }
        Event Take(int kind,Vector3 a,Vector3 b,float seconds,float radius,Color color,bool persistent=false,int priority=1)
        {
            EnsureMaterials();if(!fogMat||!lineMat||!emberMat||!fireMat)return null;
            if(events.Count>=EventBudget)
            {
                int remove=-1;for(int i=0;i<events.Count;i++)if(!events[i].persistent&&events[i].priority<=priority&&(remove<0||events[i].start<events[remove].start))remove=i;
                if(remove<0)return null;Recycle(events[remove]);events.RemoveAt(remove);
            }
            Event p=recycled.Count>0?recycled.Pop():null;
            if(p==null)
            {
                p=new Event();p.root=new GameObject("Class VFX pooled");p.root.layer=2;p.root.transform.SetParent(transform,false);
                p.fog=CreateParticles(p.root.transform,"Feathered aerosol",fogMat);
                p.flame=CreateParticles(p.root.transform,"Turbulent flame",fireMat);
                p.specks=CreateParticles(p.root.transform,"Fine embers",emberMat);
            }
            p.actorKey=-1;p.kind=kind;p.a=a;p.b=b;p.color=color;p.outer=radius;p.start=Time.time;p.end=p.start+Mathf.Max(.08f,seconds);
            p.emitAt=0;p.priority=priority;p.persistent=persistent;p.root.SetActive(true);p.root.transform.position=a;
            p.fog.Play(false);p.flame.Play(false);p.specks.Play(false);events.Add(p);return p;
        }
        void Recycle(Event e)
        {
            if(e==null)return;
            e.fog.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);e.flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);e.specks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach(var stroke in e.strokes)if(stroke){stroke.enabled=false;stroke.positionCount=0;}
            e.root.SetActive(false);e.persistent=false;recycled.Push(e);
        }
        void Retire(Event e){if(e!=null&&events.Remove(e))Recycle(e);}
        static void Emit(ParticleSystem ps,Vector3 position,Vector3 velocity,float size,float life,Color color,float rotation=float.NaN)
        {
            if(!ps||ps.particleCount>=MaxParticles)return;
            var p=new ParticleSystem.EmitParams{position=position,velocity=velocity,startSize=size,startLifetime=life,startColor=color,
                rotation=float.IsNaN(rotation)?Random.Range(0,360):rotation,applyShapeToPosition=false};
            ps.Emit(p,1);
        }
        static Color Alpha(Color c,float a){c.a=a;return c;}
        static Vector3 Disk(float r)
        {var v=Random.insideUnitCircle*r;return new Vector3(v.x,0,v.y);}
        static Vector3 Ground(Vector3 a)=>CrestSecondaryZone.GroundPoint(a+Vector3.up*.25f);
        static void Motes(Event e,Vector3 pos,int n,float r,Color color,float life=.65f)
        {
            for(int i=0;i<n;i++)
            {var v=Random.insideUnitSphere;Emit(e.specks,pos+v*r,v*Random.Range(.2f,1.2f)+Vector3.up*.2f,Random.Range(.013f,.04f),Random.Range(life*.6f,life),Alpha(color,.65f));}
        }
        static void Haze(Event e,Vector3 at,int n,float r,Color color,float opacity,float life)
        {
            for(int i=0;i<n;i++)Emit(e.fog,at+Disk(r)+Vector3.up*Random.Range(.1f,.45f),
                Disk(.16f)+Vector3.up*Random.Range(.04f,.25f),Mathf.Clamp(r*.50f,.32f,1.25f)*Random.Range(.65f,1.1f),Random.Range(life*.75f,life),Alpha(color,opacity));
        }
        static void Heat(Event e,Vector3 at,int n,float r)
        {
            for(int i=0;i<n;i++)
            {Vector3 x=at+Disk(r);Emit(e.flame,x+Vector3.up*.24f,Vector3.up*Random.Range(.28f,.8f)+Disk(.10f),Random.Range(.38f,.76f),Random.Range(.6f,1.1f),Alpha(Color.white,.72f),Random.Range(-12f,12f));}
            Haze(e,at+Vector3.up*.35f,Mathf.Max(1,n/2),r, Ash,.24f,1.4f);
        }
        LineRenderer Stroke(Event e,int i,float width,Color color,Vector3[] points)
        {
            while(e.strokes.Count<=i)
            {
                var go=new GameObject("Fine cue fragment");go.layer=2;go.transform.SetParent(e.root.transform,false);
                var lr=go.AddComponent<LineRenderer>();lr.sharedMaterial=lineMat;lr.useWorldSpace=true;lr.numCapVertices=0;lr.numCornerVertices=0;lr.loop=false;RenderSetup(lr);e.strokes.Add(lr);
            }
            var l=e.strokes[i];l.enabled=true;l.startWidth=width;l.endWidth=width*.60f;l.startColor=color;l.endColor=Alpha(color,color.a*.55f);l.positionCount=points.Length;l.SetPositions(points);return l;
        }
        // Sparse boundary segments only (no solid neon rings).
        void Boundary(Event e,Vector3 center,float radius,Color color,int count)
        {
            for(int i=0;i<count;i++)
            {
                var pts=new Vector3[5];float a=2*Mathf.PI*i/count;
                for(int j=0;j<pts.Length;j++){float phi=a+j*.30f/count*2*Mathf.PI;pts[j]=center+new Vector3(Mathf.Cos(phi)*radius,.025f,Mathf.Sin(phi)*radius);}
                Stroke(e,i,.009f,Alpha(color,.33f),pts);
            }
        }
        void Arc(Event e,Vector3 a,Vector3 b,Color color,bool electric)
        {
            var delta=b-a;float len=Mathf.Min(delta.magnitude,32);if(len<.03f)return;var axis=delta.normalized;var u=Vector3.Cross(axis,Vector3.up).normalized;if(u.sqrMagnitude<.01f)u=Vector3.right;var v=Vector3.Cross(axis,u);
            int steps=Mathf.Clamp(Mathf.CeilToInt(len*9),8,30);var pts=new Vector3[steps+1];pts[0]=a;pts[steps]=a+axis*len;
            for(int i=1;i<steps;i++){float f=(float)i/steps;pts[i]=a+axis*(len*f)+(u*Random.Range(-.095f,.095f)+v*Random.Range(-.07f,.07f))*Mathf.Sin(f*Mathf.PI);}
            Stroke(e,0,electric?.007f:.004f,Alpha(color,.82f),pts);
            if(electric)
                for(int i=0;i<3;i++){int j=Mathf.Clamp((i+1)*steps/4,1,steps-1);var q=pts[j];Stroke(e,i+1,.003f,Alpha(color,.51f),new[]{q,q+axis*.14f+u*Random.Range(-.20f,.2f),q+axis*.30f+v*Random.Range(-.18f,.18f)});}
            Motes(e,b,electric?8:4,.13f,color);
        }
        void Fracture(Event e)
        {
            float radius=e.outer;Vector3 v=e.b.normalized;if(v.sqrMagnitude<.01f)v=Vector3.forward;v.y=Mathf.Clamp(v.y,.28f,.8f);v.Normalize();
            Vector3 x=Vector3.Cross(v,Vector3.up).normalized,y=Vector3.Cross(v,x);
            Vector3 hit=e.a+v*radius;
            for(int i=0;i<9;i++)
            {
                float rr=.17f+(i/3)*.28f, start=i*2.399f;var pts=new Vector3[11];
                for(int j=0;j<pts.Length;j++){float a=start+j*.085f;float r=rr*(1+.11f*Mathf.Sin(7*a+i));pts[j]=e.a+(v*radius+r*(x*Mathf.Cos(a)+y*Mathf.Sin(a))).normalized*(radius+.015f);}
                Stroke(e,i,.005f,Alpha(Amber,.28f),pts);
            }
            Motes(e,hit,12,.14f,Amber,.45f);
        }
        static Mesh DomeMesh()
        {
            if(halfSphere)return halfSphere;const int n=48,m=15;
            var p=new List<Vector3>();var norm=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
            for(int y=0;y<=m;y++)for(int x=0;x<=n;x++){float phi=2*Mathf.PI*x/n,th=Mathf.PI*.5f*y/m;var v=new Vector3(Mathf.Sin(th)*Mathf.Cos(phi),Mathf.Cos(th),Mathf.Sin(th)*Mathf.Sin(phi));p.Add(v);norm.Add(v);uv.Add(new Vector2((float)x/n,(float)y/m));}
            for(int y=0;y<m;y++)for(int x=0;x<n;x++){int a=y*(n+1)+x,b=a+n+1;ix.Add(a);ix.Add(b);ix.Add(a+1);ix.Add(a+1);ix.Add(b);ix.Add(b+1);}
            halfSphere=new Mesh{name="Class dome hemisphere"};halfSphere.SetVertices(p);halfSphere.SetNormals(norm);halfSphere.SetUVs(0,uv);halfSphere.SetTriangles(ix,0);halfSphere.RecalculateBounds();return halfSphere;
        }
        GameObject Dome(ActorFx a)
        {
            EnsureMaterials();if(!domeMat)return null;
            var go=new GameObject("Following protective membrane");go.layer=2;go.transform.SetParent(transform,false);
            var visual=CrestMetricArt.MakeRoot("Bastion membrane");
            var shell=new GameObject("Thin protective rim");shell.layer=2;shell.transform.SetParent(visual.transform,false);
            // Existing 6 m gameplay radius, in world metres independently of session scale.
            shell.transform.localScale=Vector3.one*6;
            var f=shell.AddComponent<MeshFilter>();f.sharedMesh=DomeMesh();var r=shell.AddComponent<MeshRenderer>();r.sharedMaterial=domeMat;
            RenderSetup(r);a.domeRenderer=r;CrestMetricArt.Bind(go.transform,visual.transform);return go;
        }
        public static void SyncPlayer(CrestPlayer p)
        {
            if(!p||!p.IsSpawned||!p.IsClient||!p.Survival)return;
            var fx=Get();if(fx)fx.Actor(p);
        }
        void Actor(CrestPlayer p)
        {
            if(!actors.TryGetValue(p.NetworkObjectId,out var a)){a=new ActorFx{owner=p};actors[p.NetworkObjectId]=a;}
            double now=NetworkManager.Singleton.ServerTime.Time;bool alive=p.Alive&&!p.Defeated;
            bool combat=CrestSession.Instance&&CrestSession.Instance.Ready&&(CrestSession.Instance.Phase.Value==1||CrestSession.Instance.Phase.Value==2);
            bool dome=alive&&combat&&p.Role.Value==1&&((p.TalentShield.Value>0&&p.TalentShieldUntil.Value>now)||p.TalentUltActive);
            if(dome&&!a.dome)a.dome=Dome(a);
            if(a.dome){a.dome.SetActive(dome);if(dome){a.dome.transform.position=p.transform.position-Vector3.up*.99f;}}
            if(Time.time<a.nextTick)return;a.nextTick=Time.time+.15f;
            int buff=alive&&combat?(p.Role.Value==0&&(p.BoostUntil.Value>now||p.TalentUltActive)?0:p.Role.Value==4&&p.TalentUltActive?4:-1):-1;
            if(buff!=a.lastBuff){Retire(a.buff);a.buff=null;a.lastBuff=buff;}
            if(buff>=0)
            {
                if(a.buff==null)a.buff=Take(Undying,p.transform.position,Vector3.zero,3600,.4f,buff==0?Amber:Steel,true,3);
                if(a.buff!=null){a.buff.a=p.transform.position;Motes(a.buff,p.transform.position+Vector3.up*.08f,p.IsOwner?2:5,.32f,a.buff.color,.6f);}
            }
            bool healing=alive&&combat&&p.Role.Value==2&&p.DeviceEnd.Value>now;
            if(healing)
            {
                if(a.heal==null){a.heal=Take(Heal,p.Device.Value,p.Device.Value,3600,5,Mint,true,3);if(a.heal!=null)Boundary(a.heal,p.Device.Value,5,Mint,12);}
                if(a.heal!=null){a.heal.a=p.Device.Value;if(a.heal.strokes.Count==0|| (a.heal.b-p.Device.Value).sqrMagnitude>.01f){a.heal.b=p.Device.Value;Boundary(a.heal,p.Device.Value,5,Mint,12);}}
            }
            else{Retire(a.heal);a.heal=null;}
            bool energy=alive&&combat&&p.Role.Value==1&&p.TalentEnergy.Value>=p.TalentEnergyCapacity-.01f;
            bool stim=alive&&combat&&(p.TalentStimUntil.Value>now||p.TalentTempHP.Value>0);
            MaintainMotes(ref a.energy,energy,p,Steel);MaintainMotes(ref a.stim,stim,p,Mint);
            if(alive&&combat&&p.Role.Value==3&&p.TalentSwarmEnd.Value>now&&p.TalentSwarmMask.Value!=0)
            {if(a.swarm==null)a.swarm=Take(Repair,p.transform.position,Vector3.zero,3600,1,Steel,true,2);if(a.swarm!=null){a.swarm.a=p.transform.position;for(int i=0;i<4;i++)if((p.TalentSwarmMask.Value&(1<<i))!=0){Vector3 v=i==0?p.TalentSwarm0.Value:i==1?p.TalentSwarm1.Value:i==2?p.TalentSwarm2.Value:p.TalentSwarm3.Value;Motes(a.swarm,v,2,.19f,Steel,.55f);}}}
            else{Retire(a.swarm);a.swarm=null;}
            // Arrival uses actual replicated transform after the 0.12 s accepted shift.
            if(alive&&combat&&p.Role.Value==4&&p.TalentDecoyEnd.Value>now&&p.TalentDecoyEnd.Value!=a.lastDecoy)
            {a.lastDecoy=p.TalentDecoyEnd.Value;a.arrivalAt=Time.time+.25f;}
            if(a.arrivalAt>0&&Time.time>=a.arrivalAt)
            {a.arrivalAt=0;if(alive&&combat)Show(GhostShiftEnd,p.transform.position,Vector3.zero,0,.62f,.65f);}

        }
        void MaintainMotes(ref Event e,bool active,CrestPlayer p,Color color)
        {
            if(!active){Retire(e);e=null;return;}
            if(e==null)e=Take(Repair,p.transform.position,Vector3.zero,3600,.4f,color,true,2);
            if(e!=null){e.a=p.transform.position;Motes(e,p.transform.position,p.IsOwner?1:3,.39f,color,.45f);}
        }
        public static void Show(int kind,Vector3 a,Vector3 b,int color,float seconds,float radius)
        {
            if(!Handles(kind)||!Client||!float.IsFinite(a.x+a.y+a.z+b.x+b.y+b.z+seconds+radius))return;
            var fx=Get();if(fx)fx.Present(kind,a,b,Mathf.Clamp(seconds,.06f,15f),Mathf.Clamp(radius,.05f,12),color);
        }
        void Present(int kind,Vector3 at,Vector3 b,float seconds,float radius,int actorKey)
        {
            // Periodic server mine marker refreshes same entry rather than stacking.
            if((kind==Mark||kind==Poison)&&actorKey>=0)foreach(var old in events)if(old.kind==kind&&old.actorKey==actorKey){old.end=Mathf.Max(old.end,Time.time+seconds);old.a=at;return;}
            if(kind==MineMarker)foreach(var old in events)if(old.kind==kind&&(old.a-at).sqrMagnitude<.025f){old.end=Time.time+seconds;return;}
            Color c=kind==Heal||kind==Revive||kind==ReviveStart||kind==Donation?Mint:kind==ToxicField||kind==Poison?Toxic:
                kind==Repair||kind==Electric||kind==Mark||kind==Teleport||kind==GhostShiftEnd||kind==DecoyBreak||kind==Reactor?Steel:Amber;
            var e=Take(kind,at,b,seconds,radius,c,false,kind==DomeImpact||kind==Revive||kind==ReviveStart||kind==StrikeWarning?3:1);if(e==null)return;e.actorKey=actorKey;
            switch(kind)
            {
                case Suppression: Arc(e,at,b,Amber,false);break;
                case Electric: Arc(e,at,b,Steel,true);break;
                case Donation: Arc(e,at,b,Mint,false);Motes(e,b,8,.35f,Mint);break;
                case DomeImpact: Fracture(e);break;
                case Repair: Arc(e,at,b,Steel,true);Motes(e,b,12,.25f,Mint);break;
                case Mark: Motes(e,at,10,.23f,Steel,Mathf.Min(seconds,1.3f));break;
                case Teleport:case GhostShiftEnd:case DecoyBreak:Haze(e,at-Vector3.up*.35f,5,.45f,Steel,.11f,.65f);Motes(e,at,20,.36f,Steel,.7f);break;
                case Revive:case ReviveStart:Haze(e,at,7,.6f,Mint,.16f,1.15f);Motes(e,at+Vector3.up*.25f,22,.55f,Mint,1.05f);break;
                case Undying:Motes(e,at,24,.38f,Amber,.9f);break;
                case MineMarker:Boundary(e,at,.38f,Amber,4);break;
                case StrikeWarning:Boundary(e,at,radius,Amber,16);break;
                case StrikeImpact:case DeviceBreak:
                    Heat(e,at,6,Mathf.Min(radius,1.6f));Motes(e,at,22,Mathf.Min(radius,1.4f),Amber,.75f);
                    Haze(e,at,4,Mathf.Min(radius,1.8f),Ash,.17f,1.15f);break;
                case Ram:case Reactor:Haze(e,at,12,Mathf.Min(radius,3),Ash,.21f,.85f);Motes(e,at,24,Mathf.Min(radius,3),c,.65f);break;
                case FireField:Boundary(e,at,radius,Amber,10);break;
                case ToxicField:Boundary(e,at,radius,Toxic,10);break;
                case Heal:Haze(e,at,10,Mathf.Min(radius,2),Mint,.18f,1.1f);Motes(e,at+Vector3.up*.24f,18,.5f,Mint);break;
                case Poison:Haze(e,at,3,.25f,Toxic,.18f,.7f);break;
            }
        }
        // Original grenade Effect(3/6) colors are reserved by CrestClassGrenades.
        // Route only these six presentation cues, leaving the server schedule and all other callers untouched.
        const int ThrowableImpact=300,ThrowableFieldVisual=301;
        static readonly int[] throwablePalette={0xffa64f,0x82e8ff,0xff682f,0xad83ff,0xf5d760,0x74ffce};
        public static bool TryThrowable(int cue,Vector3 at,int rgb,float seconds,float radius)
        {
            if(cue!=3&&cue!=6)return false;
            int type=System.Array.IndexOf(throwablePalette,rgb);if(type<0)return false;
            if(!Client||!float.IsFinite(at.x+at.y+at.z+seconds+radius))return true;
            var fx=Get();if(!fx)return true;
            var tint=CrestData.Color(rgb);
            var e=fx.Take(cue==3?ThrowableImpact:ThrowableFieldVisual,at,Vector3.zero,
                Mathf.Clamp(seconds,.06f,12),Mathf.Clamp(radius,.05f,18f),tint,false,2);
            if(e==null)return true;e.actorKey=type;
            if(cue==3)
            {
                if(type==0)CrestBurst.PlayBlastAudio(at);
                Motes(e,at+Vector3.up*.18f,24,Mathf.Min(e.outer*.4f,1.8f),tint,.48f);
                if(type==0||type==2)Heat(e,at,5,Mathf.Min(e.outer*.27f,1.4f));
                else Haze(e,at,3,Mathf.Min(e.outer*.20f,1.6f),tint,.11f,.55f);
            }
            else fx.Boundary(e,at,e.outer,tint,16);
            return true;
        }
        readonly Vector3[] throwRingPoints=new Vector3[5];
        void ThrowableRing(Event e,float progress)
        {
            float radius=Mathf.Max(.12f,e.outer*Mathf.SmoothStep(0,1,progress));
            Color c=Alpha(e.color,.75f*(1-progress));
            const int segments=12;
            for(int i=0;i<segments;i++)
            {
                float a=i*2*Mathf.PI/segments;
                for(int j=0;j<5;j++)
                {
                    float d=a+j*.12f;
                    throwRingPoints[j]=e.a+new Vector3(Mathf.Cos(d)*radius,.08f,Mathf.Sin(d)*radius);
                }
                Stroke(e,i,.026f,c,throwRingPoints);
            }
        }
        void Update()
        {
            if(!Client||!CrestSession.Instance||!CrestSession.Instance.Ready){Destroy(gameObject);return;}
            float now=Time.time;
#if UNITY_EDITOR
            if(previewActor!=null&&previewActor.dome&&now>=previewDomeUntil)previewActor.dome.SetActive(false);
#endif
            for(int i=events.Count-1;i>=0;i--)
            {
                var e=events[i];if(!e.persistent&&(now>=e.end||((CrestSession.Instance.Phase.Value!=1&&CrestSession.Instance.Phase.Value!=2)&&!CrestClassLab.Active&&(e.kind==FireField||e.kind==ToxicField||e.kind==MineMarker||e.kind==StrikeWarning||e.kind==ThrowableFieldVisual)))){events.RemoveAt(i);Recycle(e);continue;}
                if((e.kind==FireField||e.kind==ToxicField||e.kind==StrikeWarning)&&e.actorKey>=0)
                {CrestPlayer owner=null;foreach(var p in CrestPlayer.All)if(p&&p.IsSpawned&&unchecked((int)p.NetworkObjectId)==e.actorKey){owner=p;break;}if(!owner||!owner.Alive){events.RemoveAt(i);Recycle(e);continue;}}
                if(e.kind==DomeImpact&&e.actorKey>=0)
                {
                    CrestPlayer p=null;foreach(var candidate in CrestPlayer.All)if(candidate&&candidate.IsSpawned&&unchecked((int)candidate.NetworkObjectId)==e.actorKey){p=candidate;break;}
                    if(p&&p.Alive){Vector3 center=p.transform.position-Vector3.up*.99f;Vector3 delta=center-e.a;e.a=center;if(delta.sqrMagnitude>.000001f)foreach(var l in e.strokes)if(l&&l.enabled)for(int j=0;j<l.positionCount;j++)l.SetPosition(j,l.GetPosition(j)+delta);}
                    else{events.RemoveAt(i);Recycle(e);continue;}
                }
                if(e.kind==ThrowableImpact)ThrowableRing(e,Mathf.Clamp01((now-e.start)/Mathf.Max(.06f,e.end-e.start)));
                bool active=CrestPlayer.Local==null||(CrestPlayer.Local.transform.position-e.a).sqrMagnitude<1600;
                if(!active||now<e.emitAt)continue;e.emitAt=now+.25f;
                if(e.kind==ThrowableFieldVisual)
                {
                    if(e.actorKey==2)Heat(e,e.a,3,e.outer*.80f);
                    else if(e.actorKey==3)Motes(e,e.a+Vector3.up*.3f,4,Mathf.Min(e.outer*.70f,4),e.color,.75f);
                    else if(e.actorKey==4)Motes(e,e.a+Vector3.up*.35f,3,Mathf.Min(e.outer*.24f,1.6f),e.color,.55f);
                }
                if(e.kind==FireField){Heat(e,e.a,3,e.outer*.88f);Motes(e,e.a+Vector3.up*.1f,4,e.outer*.80f,Amber,.8f);}
                if(e.kind==ToxicField)Haze(e,e.a,4,e.outer*.83f,Toxic,.18f,1.3f);
                if(e.kind==Heal&&e.persistent){Haze(e,e.a,7,e.outer*.80f,Mint,.16f,1.4f);Motes(e,e.a+Vector3.up*.24f,4,e.outer*.8f,Mint,1f);}
                if(e.kind==Mark||e.kind==Poison)
                {
                    if(e.actorKey>=0){CrestEnemy marked=null;foreach(var enemy in CrestEnemy.All)if(enemy&&enemy.Alive&&unchecked((int)enemy.NetworkObjectId)==e.actorKey){marked=enemy;break;}
                    if(!marked){events.RemoveAt(i);Recycle(e);continue;}e.a=marked.transform.position+Vector3.up*.24f;if(!marked.Revealed.Value)continue;}
                    if(e.kind==Poison)Haze(e,e.a,2,.23f,Toxic,.14f,.6f);else Motes(e,e.a,3,.25f,e.color,.45f);
                }
                if(e.kind==ReviveStart||e.kind==Undying&&!e.persistent)Motes(e,e.a,3,.26f,e.color,.45f);
                if(e.kind==Ram||e.kind==Reactor)
                {float f=Mathf.Clamp01((now-e.start)/Mathf.Max(.1f,e.end-e.start));for(int j=0;j<10;j++){Vector3 v=Disk(1).normalized;Emit(e.fog,e.a+v*e.outer*f+Vector3.up*.06f,v*.5f,.5f,.5f,Alpha(Ash,.19f));}}
                if(e.kind==StrikeWarning&&e.strokes.Count>0){float alpha=.25f+.10f*Mathf.Sin(now*5);foreach(var l in e.strokes)if(l&&l.enabled){l.startColor=Alpha(Amber,alpha);l.endColor=Alpha(Amber,alpha*.5f);}}
            }
            if(now<nextActorCleanup)return;nextActorCleanup=now+.5f;dead.Clear();
            foreach(var pair in actors)if(!pair.Value.owner||!pair.Value.owner.IsSpawned||!pair.Value.owner.Survival)dead.Add(pair.Key);
            foreach(var key in dead){var a=actors[key];if(a.dome)Destroy(a.dome);Retire(a.buff);Retire(a.heal);Retire(a.energy);Retire(a.stim);Retire(a.swarm);actors.Remove(key);}
        }
#if UNITY_EDITOR
        bool previewOpen;float previewDomeUntil;ActorFx previewActor;
        int previewThrowable;
        static readonly string[] previewThrowableNames={"Rupture","Absolute","Prometheus","Singularity","Decoy","Pulse"};
        static readonly float[] previewThrowableRadii={6,7,5,10,12,6};
        System.Collections.IEnumerator PreviewThrowable(int type,Vector3 from,Vector3 floor)
        {
            CrestItemArt.TryShow(CrestItemArt.FlightCue,from,floor+Vector3.up*.13f,type,.28f,0);
            yield return new WaitForSeconds(.28f);
            if(!Client||!CrestSession.Instance||!CrestSession.Instance.Ready)yield break;
            TryThrowable(3,floor,throwablePalette[type],.45f,previewThrowableRadii[type]);
            if(type>=2&&type<=4)
            {
                float duration=type==2?10:type==3?4:8;
                CrestItemArt.TryShow(CrestItemArt.GroundCue,floor,Vector3.zero,type,duration,0);
                TryThrowable(6,floor,throwablePalette[type],duration,previewThrowableRadii[type]);
            }
        }
        void OnGUI()
        {
            if(!CrestClassLab.Active||!Application.isPlaying||!CrestPlayer.Local)return;
            if(GUI.Button(new Rect(Screen.width-164,8,156,24),previewOpen?"FX Lab • hide":"FX Lab • preview"))previewOpen=!previewOpen;
            if(!previewOpen)return;
            var p=CrestPlayer.Local;var at=p.transform.position;var floor=at-Vector3.up*.99f;
            var front=at+p.transform.forward*2;var back=floor+p.transform.forward*4;
            GUILayout.BeginArea(new Rect(Screen.width-228,36,220,440),GUI.skin.box);
            GUILayout.Label("Class FX • local only");
            if(GUILayout.Button("Assault / sparks"))Show(Undying,at,Vector3.zero,0,1.3f,.6f);
            if(GUILayout.Button("Bastion / membrane impact"))
            {if(previewActor==null)previewActor=new ActorFx();if(!previewActor.dome)previewActor.dome=Dome(previewActor);if(previewActor.dome){previewActor.dome.SetActive(true);previewActor.dome.transform.position=floor;previewDomeUntil=Time.time+4;}Show(DomeImpact,floor,p.transform.forward,-1,1,6);}
            if(GUILayout.Button("Bastion / pressure wave"))Show(Ram,floor,Vector3.zero,0,.8f,4);
            if(GUILayout.Button("Medic / revival pulse"))Show(Revive,back,Vector3.zero,0,1.5f,2);
            if(GUILayout.Button("Medic / toxic mist"))Show(ToxicField,back,Vector3.zero,-1,5,3);
            if(GUILayout.Button("Engineer / arc"))Show(Electric,at,front,0,.35f,.2f);
            if(GUILayout.Button("Ghost / phase pair")){Show(Teleport,at,Vector3.zero,0,.8f,.5f);Show(GhostShiftEnd,front,Vector3.zero,0,.8f,.5f);}
            if(GUILayout.Button("Demolisher / warning"))Show(StrikeWarning,back,Vector3.zero,-1,3,4);
            if(GUILayout.Button("Demolisher / flame field"))Show(FireField,back,Vector3.zero,-1,5,3);
            GUILayout.Label("Throwable preview • local only");
            previewThrowable=GUILayout.SelectionGrid(previewThrowable,previewThrowableNames,2);
            if(GUILayout.Button("Preview throw + impact"))
                StartCoroutine(PreviewThrowable(previewThrowable,at+Vector3.up*.45f,Ground(back)));
            GUILayout.EndArea();
        }
#endif
        void OnDestroy()
        {
            if(instance==this)instance=null;
            // static shared resources are released on match exit and reconstructed on demand.
            if(lineMat)Destroy(lineMat);if(fogMat)Destroy(fogMat);if(fireMat)Destroy(fireMat);if(domeMat)Destroy(domeMat);if(ghostMat)Destroy(ghostMat);if(emberMat)Destroy(emberMat);
            if(halfSphere)Destroy(halfSphere);
        }
    }
}

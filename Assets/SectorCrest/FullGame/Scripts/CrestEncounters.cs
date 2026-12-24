using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SectorCrest.FullGame {
    public partial class CrestEnemy {
        bool Encounter=>Boss && CrestRoster.Slot(Id)>0;
        public NetworkVariable<int> Modules=new NetworkVariable<int>();
        public NetworkVariable<Vector3> ModuleA=new NetworkVariable<Vector3>(),ModuleB=new NetworkVariable<Vector3>(),ModuleC=new NetworkVariable<Vector3>();
        public NetworkVariable<bool> Exposed=new NetworkVariable<bool>();
        readonly float[] durability=new float[3];
        readonly Vector3[] bases=new Vector3[3];
        readonly GameObject[] markers=new GameObject[4];
        readonly Dictionary<ulong,Queue<Vector3>> paths=new Dictionary<ulong,Queue<Vector3>>();
        float nextCast,release,recordAt,updateAt,openedUntil;
        int casts;
        NetworkVariable<Vector3> Module(int i)=>i==0?ModuleA:i==1?ModuleB:ModuleC;
        bool LateStage=>Phase.Value==2;
        Vector3 WeakPoint=>transform.position+transform.forward*Height*.21f+Vector3.up*Height*(Id=="phantom"?-.18f:.12f);
        void ClearEncounter(){
            for(int i=0;i<markers.Length;i++)if(markers[i])Destroy(markers[i]);
            paths.Clear();
        }
        static GameObject Orb(Vector3 at,float diameter,Color color,Transform root){
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name="Encounter FX";go.layer=2;
            go.GetComponent<Collider>().enabled=false;
            go.transform.SetParent(root,false);go.transform.position=at;go.transform.localScale=Vector3.one*diameter;
            var renderer=go.GetComponent<Renderer>();
            renderer.sharedMaterial=CrestMap.Material(ColorToInt(color));
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
        static int ColorToInt(Color c){Color32 v=c;return v.r<<16|v.g<<8|v.b;}
        void EncounterView(){
            for(int i=0;i<4;i++){
                bool on=i==3?Exposed.Value:(Modules.Value&(1<<i))!=0;
                if(!on){if(markers[i])Destroy(markers[i]);continue;}
                Vector3 pos=i==3?WeakPoint:Module(i).Value;
                if(!markers[i])markers[i]=Orb(pos,i==3?.65f:1, i==3?Color.red:Id=="phantom"?new Color(1,.55f,.08f):Color.cyan,null);
                markers[i].transform.position=pos;
                if(i<3 && Id=="crusher"){
                    var link=markers[i].GetComponent<LineRenderer>();
                    if(!link){
                        link=markers[i].AddComponent<LineRenderer>();link.positionCount=2;link.useWorldSpace=true;
                        link.sharedMaterial=CrestMap.Material(0x20ecff);
                    }
                    link.widthMultiplier=.045f+.018f*Mathf.Sin(7*Time.time);
                    link.SetPosition(0,pos);link.SetPosition(1,WeakPoint);
                }
            }
        }
        void BreakModule(int i){
            Modules.Value&=~(1<<i);
            CrestSession.Instance.Effect(5,Module(i).Value,Vector3.up,Id=="crusher"?0x37edff:0xffab22,.35f,.85f);
            if(Modules.Value==0 && Id=="crusher"){
                nextCast=Time.time+(LateStage?6:8);
                Exposed.Value=LateStage;
            }
        }
        internal static bool ShootModule(Vector3 from,Vector3 axis,float max,float power,out Vector3 end){
            end=from+axis*max;CrestEnemy found=null;int slot=-1;
            foreach(var e in All)if(e && e.Alive && e.Modules.Value!=0){
                for(int i=0;i<3;i++)if((e.Modules.Value&(1<<i))!=0){
                    Vector3 delta=e.Module(i).Value-from;
                    float t=Vector3.Dot(delta,axis),q=.25f-delta.sqrMagnitude+t*t;
                    if(q<0 || t<0)continue;
                    float hit=Mathf.Max(0,t-Mathf.Sqrt(q));
                    if(hit<max){max=hit;found=e;slot=i;}
                }
            }
            if(!found)return false;
            end=from+axis*max;
            found.durability[slot]-=power;
            if(found.durability[slot]<=0)found.BreakModule(slot);
            return true;
        }
        internal void BurnModules(Vector3 from,Vector3 aim,float range,float cone,float power){
            for(int i=0;i<3;i++)if((Modules.Value&(1<<i))!=0){
                Vector3 delta=Module(i).Value-from;
                if(delta.magnitude<=range && Vector3.Dot(delta.normalized,aim)>cone && CrestCombat.Visible(from,Module(i).Value) && (durability[i]-=power)<=0)BreakModule(i);
            }
        }
        internal void SplashModules(Vector3 at,float range,float power){
            for(int i=0;i<3;i++)if((Modules.Value&(1<<i))!=0){
                var pos=Module(i).Value;float dist=Vector3.Distance(at,pos);
                if(dist<range && CrestCombat.Visible(at,pos) && (durability[i]-=power*(1-dist/range))<=0)BreakModule(i);
            }
        }
        float EncounterDamage(float power,bool precise,Vector3 point){
            if(Id=="phantom"){
                bool belly=precise && point.y<transform.position.y && point.y>transform.position.y-Height*.35f;
                if(belly)return power*(LateStage?2f:.28f);
            }
            if(Exposed.Value && precise && (point-WeakPoint).sqrMagnitude<.55f)return power*2.6f;
            return power;
        }
        void Deploy(bool relay){
            int count=relay || LateStage?3:2;
            for(int i=0;i<count;i++){
                for(int attempt=0;attempt<8;attempt++){
                    Vector3 dir=Quaternion.Euler(0,360f*i/count+attempt*19,0)*transform.forward;
                    var origin=transform.position-Vector3.up*Height*.5f;
                    if(!NavMesh.SamplePosition(origin+dir*(relay?4:3),out var spot,1.4f,NavMesh.AllAreas))continue;
                    var pos=spot.position+Vector3.up*(relay?1.65f:.53f);
                    if(!CrestCombat.Visible(transform.position,pos) || Physics.CheckSphere(pos,.45f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    bases[i]=pos;Module(i).Value=pos;durability[i]=relay?85:55;Modules.Value|=1<<i;break;
                }
            }
            release=Time.time+(LateStage?2.8f:5);
            Exposed.Value=LateStage && !relay;
        }
        void EncounterTick(){
            float now=Time.time;
            if(nextCast==0)nextCast=now+(Id=="titan"?5:2);
            if(Id=="titan" && now>=recordAt){
                recordAt=now+.15f;
                foreach(var p in CrestPlayer.All)if(p.Alive){
                    if(!paths.TryGetValue(p.OwnerClientId,out var path))paths[p.OwnerClientId]=path=new Queue<Vector3>();
                    if(path.Count>0 && (path.ToArray()[path.Count-1]-p.transform.position).sqrMagnitude>100)path.Clear();
                    path.Enqueue(p.transform.position);if(path.Count>28)path.Dequeue();
                }
            }
            if(Id=="crusher"){
                Exposed.Value=LateStage && Modules.Value==0;
                if(Modules.Value!=0){
                    // Keep the link visible even if the boss walks into a different room.
                    if(LateStage && now>=updateAt){
                        updateAt=now+.08f;
                        for(int i=0;i<3;i++)if((Modules.Value&(1<<i))!=0){
                            var pos=bases[i]+new Vector3(Mathf.Cos(now+i),Mathf.Sin(now*2+i)*.45f,Mathf.Sin(now+i));
                            if(CrestCombat.Visible(bases[i],pos) && !Physics.CheckSphere(pos,.48f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))Module(i).Value=pos;
                        }
                    }
                    return;
                }
            }
            if(Id=="phantom"){
                Exposed.Value=LateStage;
                if(Modules.Value!=0 && now>=release){
                    CrestSession.Instance.Effect(183,transform.position,Vector3.zero,0,0,0);
                    for(int i=0;i<3;i++)if((Modules.Value&(1<<i))!=0)CrestSession.Instance.Hatch(Module(i).Value);
                    Modules.Value=0;
                }
            }
            if(Id=="titan")Exposed.Value=LateStage && now<openedUntil;
            if(now<nextCast || busy || now<pauseUntil || !FindTarget())return;
            casts++;nextCast=now+(LateStage?6:9);
            bool pushField=Id=="oracle" && !LateStage && casts%2==0;
            SetAction(pushField?22:20,.95f);pauseUntil=now+.95f;
            switch(Id){
                case "crusher":Deploy(true);break;
                case "phantom":Deploy(false);break;
                case "oracle":{
                    Vector3 center=FindTarget().transform.position;
                    Vector3 right=Vector3.Cross(Vector3.up,center-transform.position).normalized;
                    if(LateStage){Field(center-right*5,false);Field(center+right*5,true);}
                    else Field(center+right*2,pushField);
                    break;
                }
                case "titan":
                    openedUntil=now+3;
                    foreach(var p in CrestPlayer.All)if(p.Alive && paths.TryGetValue(p.OwnerClientId,out var samples) && samples.Count>=4)
                        EchoRpc(samples.ToArray(),LateStage?3:1,NetworkManager.ServerTime.Time+.5);
                    break;
            }
        }
        void Field(Vector3 at,bool repel){
            if(NavMesh.SamplePosition(at,out var ground,2.5f,NavMesh.AllAreas))at=ground.position+Vector3.up*.12f;
            FieldRpc(at,repel,NetworkManager.ServerTime.Time+1.5);
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void FieldRpc(Vector3 at,bool repel,double time){StartCoroutine(PulseField(at,repel,time));}
        IEnumerator PulseField(Vector3 at,bool repel,double time){
            var ring=new GameObject("Polarity");ring.transform.SetParent(transform,true);
            var line=ring.AddComponent<LineRenderer>();line.loop=true;line.useWorldSpace=true;line.positionCount=64;
            line.sharedMaterial=CrestMap.Material(repel?0xff3636:0x24bbff);
            Vector3 center=at+Vector3.up*.85f;
            while(Alive && NetworkManager.ServerTime.Time<time){
                float phase=1-Mathf.Clamp01((float)(time-NetworkManager.ServerTime.Time)/1.5f);
                line.widthMultiplier=.08f+.16f*phase;
                for(int i=0;i<64;i++)line.SetPosition(i,at+Quaternion.Euler(0,i*5.625f,0)*Vector3.forward*7);
                yield return null;
            }
            if(ring)Destroy(ring);
            if(!Alive || !IsServer)yield break;
            CrestSession.Instance.Effect(6,at,Vector3.up,repel?0xff3636:0x24bbff,.38f,7);
            foreach(var p in CrestPlayer.All)if(p.Alive){
                var delta=p.transform.position-at; if(Mathf.Abs(delta.y)>2.6f)continue;delta.y=0;
                if(delta.magnitude>7 || !CrestCombat.Visible(center,p.transform.position+Vector3.up*.5f))continue;
                p.ImpulseRpc(delta.normalized*(repel?9:-9),0);
            }
        }
        [Rpc(SendTo.ClientsAndHost,InvokePermission=RpcInvokePermission.Server)]
        void EchoRpc(Vector3[] route,int count,double start){
            for(int i=0;i<count;i++)StartCoroutine(ReplayEcho(route,start+i*.86));
        }
        IEnumerator ReplayEcho(Vector3[] route,double start){
            while(Alive && NetworkManager.ServerTime.Time<start)yield return null;
            if(!Alive)yield break;
            var ghost=new GameObject("Echo");
            ghost.transform.SetParent(transform,false);
            ghost.transform.position=route[0];
            Color violet=new Color(.64f,.21f,1);
            var torso=Orb(route[0]+Vector3.up*.13f,1,violet,ghost.transform);
            torso.transform.localScale=new Vector3(.55f,.81f,.36f);
            Orb(route[0]+Vector3.up*.66f,.4f,new Color(.94f,.57f,1),ghost.transform);
            var limbs=new Transform[4];
            for(int i=0;i<4;i++){
                var limb=Orb(route[0],1,violet,ghost.transform).transform;
                limb.localScale=new Vector3(.17f,.71f,.17f);
                limbs[i]=limb;
            }
            var trail=ghost.AddComponent<TrailRenderer>();
            trail.sharedMaterial=CrestMap.Material(0x933aff);trail.time=.32f;trail.startWidth=.24f;trail.endWidth=0;
            var touched=new HashSet<ulong>();
            while(Alive){
                float f=(float)(NetworkManager.ServerTime.Time-start)/.15f;
                int index=Mathf.Max(0,Mathf.FloorToInt(f));if(index>=route.Length-1)break;
                var pos=Vector3.Lerp(route[index],route[index+1],f-index);
                ghost.transform.position=pos;
                Vector3 forward=Vector3.ProjectOnPlane(route[index+1]-route[index],Vector3.up);
                if(forward.sqrMagnitude>.001f)ghost.transform.rotation=Quaternion.LookRotation(forward);
                for(int i=0;i<4;i++){
                    float side=(i%2==0?1:-1),swing=Mathf.Sin(f*1.6f)*side*(i<2?1:-1)*Mathf.Clamp01(forward.magnitude*3);
                    limbs[i].localPosition=new Vector3(side*(i<2?.33f:.15f),i<2?.09f:-.53f,swing*.17f);
                    limbs[i].localRotation=Quaternion.Euler(-swing*36,0,side*6);
                }
                if(IsServer)foreach(var p in CrestPlayer.All)if(p.Alive && (p.transform.position-pos).sqrMagnitude<1.3f && touched.Add(p.OwnerClientId))p.Hurt(17);
                yield return null;
            }
            if(ghost)Destroy(ghost);
        }
    }
}

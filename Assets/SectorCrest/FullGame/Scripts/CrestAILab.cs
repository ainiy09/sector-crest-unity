using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
namespace SectorCrest.FullGame
{
    [DefaultExecutionOrder(-120)]
    public class CrestAILab:MonoBehaviour
    {
        public static CrestAILab Current;
        public bool God=true;
        public bool Inspecting=>panel || observer;
        bool panel=true,paths=true,radii,started;
        Camera observer;
        int kind,selected;
        float nextSpawn;
        readonly Queue<(int role,int skin)> queue=new Queue<(int,int)>();
        void Awake(){Current=this;}
        void OnDestroy(){if(Current==this)Current=null;}
        void CursorMode(){
            Cursor.lockState=Inspecting?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=Inspecting;
        }
        void ToggleCamera(CrestPlayer p)
        {
            if(observer){
                observer.enabled=false;Destroy(observer.gameObject);observer=null;p.view.enabled=true;
            }else{
                observer=new GameObject("Lab observer").AddComponent<Camera>();
                observer.CopyFrom(p.view);
                observer.transform.SetPositionAndRotation(new Vector3(0,Mathf.Max(110,150/Mathf.Max(.5f,p.view.aspect)),0),Quaternion.Euler(90,0,0));
                observer.fieldOfView=65;observer.farClipPlane=360;
                p.view.enabled=false;observer.enabled=true;
            }
            CursorMode();
        }
        void Update()
        {
            var p=CrestPlayer.Local;var session=CrestSession.Instance;
            if(!p || !session || !session.Ready || !session.IsServer)return;
            if(!started){started=true;CursorMode();}
            if(queue.Count>0 && Time.time>=nextSpawn && CrestEnemy.All.Count<60){
                int previous=CrestReinforcements.choice;
                var spawn=queue.Peek();CrestReinforcements.choice=spawn.skin;
                try{if(session.LabSpawn(spawn.role))queue.Dequeue();}finally{CrestReinforcements.choice=previous;}nextSpawn=Time.time+.12f;
            }
            var k=Keyboard.current;if(k==null)return;
            if(k.f1Key.wasPressedThisFrame){panel=!panel;CursorMode();}
            if(k.f2Key.wasPressedThisFrame)ToggleCamera(p);
            if(!observer)return;
            var t=observer.transform;var m=Mouse.current;
            if(m!=null && m.rightButton.isPressed){
                var delta=m.delta.ReadValue()*.14f;
                t.rotation=Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0,t.eulerAngles.x)-delta.y,-89,90),t.eulerAngles.y+delta.x,0);
            }
            var forward=Quaternion.Euler(0,t.eulerAngles.y,0);
            Vector3 axis=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),
                (k.eKey.isPressed?1:0)-(k.qKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            t.position+=forward*axis.normalized*Time.deltaTime*(k.leftShiftKey.isPressed?42:15);
        }
        void Add(int count,bool mix=false)
        {
            for(int i=0;i<count && queue.Count+CrestEnemy.All.Count<60;i++)
                queue.Enqueue((mix?(i%3==0?Random.Range(0,CrestData.MobCount):0):kind,mix?0:CrestReinforcements.choice));
        }
        void Clear()
        {
            queue.Clear();
            foreach(var e in new List<CrestEnemy>(CrestEnemy.All))if(e && e.IsSpawned)e.NetworkObject.Despawn(true);
            CrestCorpsePhysics.ClearAll();CrestAnatomy.ClearPieces();selected=0;
        }
        void OnGUI()
        {
            var p=CrestPlayer.Local;if(!p || !started)return;
            var cam=observer?observer:p.view;
            var all=CrestEnemy.All;
            if(selected>=all.Count || selected<0)selected=0;
            var e=all.Count>0?all[selected]:null;
            if(Event.current.type==EventType.Repaint){
                if(observer)Label(cam,p.transform.position,"▼ Игрок");
                if(e && paths){
                    var at=e.transform.position;
                    Label(cam,at+Vector3.up*e.Height*.6f,e.Id+" · "+e.Tactic);
                    Line(cam,at,e.Goal,e.Contact?Color.red:Color.yellow);
                    var agent=e.GetComponent<NavMeshAgent>();
                    if(agent && agent.enabled && agent.isOnNavMesh && agent.hasPath){
                        var pts=agent.path.corners;
                        for(int i=1;i<pts.Length;i++)Line(cam,pts[i-1],pts[i],Color.cyan);
                    }
                    if(radii){
                        Circle(cam,at,CrestEnemy.Sight,Color.yellow);
                        Circle(cam,at,e.Ability["meleeRange"].F(1.65f),Color.red);
                        Circle(cam,p.transform.position,20,Color.green);
                    }
                }
            }
            if(!panel){if(!observer)GUI.Box(new Rect(Screen.width*.5f-2,Screen.height*.5f-2,4,4),"");GUI.Label(new Rect(8,5,460,24),"F1 · AI Lab    F2 · Камера    HP "+Mathf.CeilToInt(p.HP.Value));return;}
            var scale=Mathf.Min(1,Screen.height/492f,Screen.width/345f);
            var old=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            GUILayout.BeginArea(new Rect(7,6,330,484),GUI.skin.box);
            GUILayout.Label("AI LAB    F1 · Играть    F2 · Камера");
            GUILayout.Label("На карте "+all.Count+" / 60     В очереди "+queue.Count);
            GUILayout.BeginHorizontal();
            int oldKind=kind;
            int n=CrestData.MobIds.Length;
            if(GUILayout.Button("<"))kind=(kind+n-1)%n;
            GUILayout.Label(CrestData.MobIds[kind],GUILayout.Width(185));
            if(GUILayout.Button(">"))kind=(kind+1)%n;
            GUILayout.EndHorizontal();
            if(kind!=oldKind)CrestReinforcements.choice=0;
            CrestReinforcements.Picker(ref kind);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("+1"))Add(1);
            if(GUILayout.Button("+5"))Add(5);
            if(GUILayout.Button("+20"))Add(20);
            if(GUILayout.Button("Орда 36"))Add(36,true);
            GUILayout.EndHorizontal();
            if(GUILayout.Button("Очистить мобов"))Clear();
            God=GUILayout.Toggle(God,"Бессмертие");
            paths=GUILayout.Toggle(paths,"Путь и направление к цели");
            radii=GUILayout.Toggle(radii,"Радиусы обзора, удара и выстрела");
            if(GUILayout.Button(observer?"Вернуться к игроку":"Вид сверху / свободная камера"))ToggleCamera(p);
            if(e && all.Count>0){
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("←"))selected=(selected+all.Count-1)%all.Count;
                GUILayout.Label("#"+e.NetworkObjectId+" "+e.Id,GUILayout.Width(185));
                if(GUILayout.Button("→"))selected=(selected+1)%all.Count;
                GUILayout.EndHorizontal();
                GUILayout.Label(e.Tactic+" · "+(e.Contact?"Видит":"Нет контакта")+" · "+(e.Focus?"P"+e.Focus.OwnerClientId:"—"));
                if(e.TryGetComponent<CrestEnemyAppearance>(out var response))GUILayout.Label(response.HitInfo);
                GUILayout.Label("Действие "+e.Action.Value+"    Обходов "+e.Recoveries+"    HP "+Mathf.CeilToInt(e.HP.Value));
            }
            GUILayout.Label("Камера · WASD / Q E / ПКМ / Shift");
            GUILayout.EndArea();GUI.matrix=old;
        }
        static void Label(Camera cam,Vector3 world,string text)
        {
            var a=cam.WorldToScreenPoint(world);
            if(a.z>0)GUI.Box(new Rect(a.x-85,Screen.height-a.y,170,23),text);
        }
        static void Circle(Camera cam,Vector3 at,float r,Color color){
            Vector3 prev=at+Vector3.forward*r;
            for(int i=1;i<=48;i++){
                var next=at+Quaternion.Euler(0,7.5f*i,0)*Vector3.forward*r;
                Line(cam,prev,next,color);prev=next;
            }
        }
        static void Line(Camera cam,Vector3 a,Vector3 b,Color color){
            var x=cam.WorldToScreenPoint(a);var y=cam.WorldToScreenPoint(b);
            if(x.z<.1f || y.z<.1f)return;
            Vector2 start=new Vector2(x.x,Screen.height-x.y),v=new Vector2(y.x-x.x,x.y-y.y);
            var m=GUI.matrix;var c=GUI.color;GUI.color=color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg,start);
            GUI.DrawTexture(new Rect(start.x,start.y,v.magnitude,2),Texture2D.whiteTexture);
            GUI.matrix=m;GUI.color=c;
        }
    }
}

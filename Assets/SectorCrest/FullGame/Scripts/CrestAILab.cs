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
        Vector2 panelScroll;
        int kind,selected;
        float nextSpawn;
        string controlledStatus="";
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
                float field=65f;
                float wholeMap=Mathf.Max(CrestMap.MapDepth,CrestMap.MapWidth/Mathf.Max(.5f,p.view.aspect));
                float above=Mathf.Max(110f,wholeMap*.55f/Mathf.Tan(field*.5f*Mathf.Deg2Rad)+20);
                observer.transform.SetPositionAndRotation(new Vector3(CrestMap.UniqueCenterX,above,CrestMap.OutdoorCenterZ),Quaternion.Euler(90,0,0));
                observer.fieldOfView=field;observer.farClipPlane=Mathf.Max(360,above+60);
                p.view.enabled=false;observer.enabled=true;
            }
            CursorMode();
        }
        void Update()
        {
            var p=CrestPlayer.Local;var session=CrestSession.Instance;
            if(!p || !session || !session.Ready || !session.IsServer)return;
            if(!started){if(!CrestRoster.Has(CrestData.MobIds[kind]))kind=CrestRoster.Next(kind,1);started=true;CursorMode();}
            if(queue.Count>0 && Time.time>=nextSpawn && CrestEnemy.All.Count<60){
                int previous=CrestReinforcements.choice;
                var spawn=queue.Peek();CrestReinforcements.choice=spawn.skin;
                try{if(!CrestRoster.Has(CrestData.MobIds[spawn.role]) || session.LabSpawn(spawn.role))queue.Dequeue();}finally{CrestReinforcements.choice=previous;}nextSpawn=Time.time+.12f;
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
        // A real host-controlled spawn in the existing arena. Finds a nearby open direction,
        // never teleports the player and never bypasses the production enemy prefab or AI.
        void ControlledSpawn(string role,float distance)
        {
            var player=CrestPlayer.Local;var session=CrestSession.Instance;
            if(!player || !player.Alive || !session || !session.IsServer || !session.Ready || CrestEnemy.All.Count>=60)
            {controlledStatus="Нужен живой игрок на локальном хосте";return;}
            int k=System.Array.IndexOf(CrestData.MobIds,role);
            if(k<0 || !CrestRoster.Has(role)){controlledStatus="Модель "+role+" не импортирована";return;}
            Vector3 forward=Vector3.ProjectOnPlane(player.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            float height=CrestData.Enemy(k)["height"].F(1.9f);
            Vector3 from=player.transform.position, aim=player.view?player.view.transform.position:from+Vector3.up*.8f;
            Vector3 at=default;bool found=false;
            for(int i=0;i<24;i++)
            {
                float angle=i==0?0:((i+1)/2)*15*(i%2==1?1:-1);
                Vector3 sample=from+Quaternion.Euler(0,angle,0)*forward*distance;
                if(!NavMesh.SamplePosition(sample,out var nav,1.3f,NavMesh.AllAreas))continue;
                Vector3 center=nav.position+Vector3.up*(height*.5f+.05f);
                float actual=Vector3.Distance(center,from);
                if(Mathf.Abs(actual-distance)>.65f || (role=="hook" && actual>25f) ||
                   Mathf.Abs(nav.position.y-from.y)>1.65f ||
                   CrestEnemy.Nearest(center,1.9f) || !CrestCombat.Visible(aim,center,player.transform))continue;
                at=center;found=true;break;
            }
            if(!found){controlledStatus="Не нашёл открытый участок около "+distance.ToString("0.#")+" м; встань в большом зале";return;}
            Vector3 face=Vector3.ProjectOnPlane(from-at,Vector3.up);int previous=CrestReinforcements.choice;
            CrestReinforcements.choice=role=="hook"?5:0;
            try
            {
                var go=Instantiate(session.enemyPrefab,at,Quaternion.LookRotation(face));
                var enemy=go.GetComponent<CrestEnemy>();
                if(!enemy){Destroy(go);controlledStatus="Нет CrestEnemy в префабе";return;}
                enemy.Configure(k,1,false,session.Campaign);
                enemy.NetworkObject.Spawn();
                selected=Mathf.Max(0,CrestEnemy.All.IndexOf(enemy));kind=k;
                controlledStatus=CrestData.Enemy(k)["name"].S()+" • "+Vector3.Distance(at,from).ToString("F1")+" м • F1 для игры";
                Debug.Log("[SC] AI Lab: "+controlledStatus);
            }
            finally{CrestReinforcements.choice=previous;}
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
            if(!panel){if(!observer)GUI.Box(new Rect(Screen.width*.5f-2,Screen.height*.5f-2,4,4),"");GUI.Label(new Rect(8,5,640,24),"F1 · AI Lab    F2 · Камера    HP "+Mathf.CeilToInt(p.HP.Value)+(p.IsHookCaptured?"    ЗАХВАТ — стреляй в Крюкаря или цепь":""));return;}
            GUILayout.BeginArea(CrestLabFrame.Panel(365),GUI.skin.box);
            panelScroll=GUILayout.BeginScrollView(panelScroll);
            GUILayout.Label("AI LAB    F1 · Играть    F2 · Камера");
            GUILayout.Label("На карте "+all.Count+" / 60     В очереди "+queue.Count);
            GUILayout.Label(p.IsHookCaptured?"Игрок захвачен":"Игрок свободен");
            GUILayout.BeginHorizontal();
            int oldKind=kind;
            int n=CrestData.MobIds.Length;
            if(GUILayout.Button("<"))kind=CrestRoster.Next(kind,-1);
            GUILayout.Label(CrestData.Enemy(kind)["name"].S(),GUILayout.Width(185));
            if(GUILayout.Button(">"))kind=CrestRoster.Next(kind,1);
            GUILayout.EndHorizontal();
            if(kind!=oldKind)CrestReinforcements.choice=0;
            CrestReinforcements.Picker(ref kind);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("+1"))Add(1);
            if(GUILayout.Button("+5"))Add(5);
            if(GUILayout.Button("+20"))Add(20);
            if(GUILayout.Button("Орда 36"))Add(36,true);
            GUILayout.EndHorizontal();
            GUILayout.Label("Контрольные дистанции (прямая видимость)");
            if(GUILayout.Button("Крюкарь • 24,5 м"))ControlledSpawn("hook",24.5f);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Щит • 6 м"))ControlledSpawn("shield",6f);
            if(GUILayout.Button("Панцирь • 6 м"))ControlledSpawn("shield-heavy",6f);
            GUILayout.EndHorizontal();
            if(controlledStatus.Length>0)GUILayout.Label(controlledStatus);
            GUILayout.BeginHorizontal();
            for(int j=0;j<4;j++){
                int k=CrestData.MobCount+2+j;
                if(!CrestRoster.Has(CrestData.MobIds[k]))continue;
                if(GUILayout.Button("Босс "+(9+j*3))){Clear();kind=k;CrestReinforcements.choice=0;Add(1);}
            }
            GUI.enabled=true;GUILayout.EndHorizontal();
            if(GUILayout.Button("Боссы → вторая фаза"))foreach(var boss in CrestEnemy.All)
                if(boss.Alive && boss.Boss && boss.Phase.Value==1)boss.HP.Value=boss.MaxHP.Value*.3f;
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
                GUILayout.Label("Дистанция "+Vector3.Distance(e.transform.position,p.transform.position).ToString("F1")+" м"
                    +(e.Id=="shield"?"    Щит HP "+Mathf.CeilToInt(e.Shield.Value):"")
                    +(e.Id=="shield" || e.Id=="shield-heavy"?"    "+(e.Guarding.Value?"Защита":"Открыт"):""));
                if(e.Id=="hook")GUILayout.Label("Крюк: "+new[]{"Готов","Замах","Полёт","Захват","Разрыв"}[Mathf.Clamp(e.HookPhase.Value,0,4)]);
            }
            GUILayout.Label("Камера · WASD / Q E / ПКМ / Shift");
            GUILayout.EndScrollView();GUILayout.EndArea();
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

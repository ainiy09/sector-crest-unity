#if UNITY_EDITOR
using UnityEditor;
using System.Linq;
using SectorCrest.EchoKit;
using SectorCrest.PoleKit;
using SectorCrest.IncubatorKit;
#endif
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
namespace SectorCrest.FullGame
{
    [DefaultExecutionOrder(500)]
    public sealed class CrestPhysicsLab:MonoBehaviour
    {
        public static CrestPhysicsLab Current;
        public float impulse=1;
        public NetworkManager manager;public Camera cam;public GameObject sessionPrefab;public Material fx;
        CrestSession session;CrestEnemy target;int kind,weapon,mode;bool overlay=true,slow,paused,phaseTwo,bench,step;
        float oldScale,oldFixed,angle,distance=4,started,fireAt,elevation=7;int lastAction=-1;
        string status="ЛКМ по модели • ПКМ вращение • колесо зум";
        Vector2 scroll;const float Width=310;
        public bool wires;
        bool scanning,scanRequested;
        string scanInfo="";
        System.Collections.IEnumerator ScanAll(){
            scanning=true;
            int original=kind,skin=CrestReinforcements.choice,oldMode=mode,checks=0,warnings=0;
            bool oldPhase=phaseTwo,wasPaused=paused;
            paused=false;Rate();
            var log=new System.Text.StringBuilder();
            log.AppendLine(CrestPoseCoordinates.ContractReport);
            if(!CrestPoseCoordinates.ContractOK)warnings++;
            try{
                for(int k=0;k<CrestData.MobIds.Length && scanning;k++){
                    string id=CrestData.MobIds[k];
                    if(!CrestRoster.Has(id)){log.AppendLine("SKIP "+id+" GLB");continue;}
                    for(int v=0;v<CrestReinforcements.Roles.Length && scanning;v++){
                        if(v==0 && (id=="hook" || id=="drummer" || id=="crusher"))continue;
                        if(v>0 && (CrestReinforcements.Roles[v]!=id || CrestRoster.Entry(v)==null))continue;
                        for(int phase=0;phase<(k>=CrestData.MobCount?2:1) && scanning;phase++){
                            kind=k;phaseTwo=phase==1;CrestReinforcements.choice=v;
                            mode=0;ResetTarget();
                            foreach(int sample in new[]{0,1,2,3,4,5,6}){
                                mode=sample;started=Time.time;lane=4;
                                yield return new WaitForSecondsRealtime(.32f);
                                yield return new WaitForEndOfFrame();
                                if(!scanning)yield break;
                                string key=id+" skin="+v+" phase="+(phase+1)+" action="+sample;
                                string report=target && target.Anatomy?target.Anatomy.Probe():"CHECK missing surface";
                                if(!report.StartsWith("OK"))warnings++;
                                checks++;log.AppendLine(key+" "+report);scanInfo=checks+" • "+key;
                            }
                        }
                    }
                }
            }finally{
                scanning=false;
                if(this && session && session.IsSpawned){
                    kind=original;CrestReinforcements.choice=skin;mode=oldMode;phaseTwo=oldPhase;paused=wasPaused;Rate();ResetTarget();
                    scanInfo="Проверено "+checks+" • CHECK "+warnings;
                    Debug.Log("[SC] "+scanInfo+"\n"+log);
                }
            }
        }
        static readonly string[] modes={"Стойка","Штатный шаг","Бег","Атака","Прыжок","Лестница","Способность"};
        void Awake(){Current=this;oldScale=Time.timeScale;oldFixed=Time.fixedDeltaTime;}
        void Start()
        {
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            CrestEffects.Template=fx;CrestMap.Root=new GameObject("Lab floor");CrestMap.Root.AddComponent<CrestArenaGravity>();
            Block(new Vector3(0,-.1f,0),new Vector3(24,.2f,24),0x293541);
            for(int i=-10;i<=10;i++)
            {
                Mark(new Vector3(i,.002f,0),new Vector3(.009f,.002f,20));
                Mark(new Vector3(0,.002f,i),new Vector3(20,.002f,.009f));
            }
            Block(new Vector3(0,1.5f,6),new Vector3(12,3,.25f),0x344656);
            Block(new Vector3(-2,.35f,1.8f),new Vector3(1.6f,.7f,1),0x725542);
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",17891,"127.0.0.1");
            if(!manager.StartHost()){status="Не удалось запустить локальный хост, порт 17891";return;}
            session=Instantiate(sessionPrefab).GetComponent<CrestSession>();session.NetworkObject.Spawn();if(!CrestRoster.Has(CrestData.MobIds[kind]))kind=CrestRoster.Next(kind,1);ResetTarget();
        }
        GameObject Block(Vector3 at,Vector3 size,int rgb)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.transform.SetParent(CrestMap.Root.transform,false);
            o.transform.position=at;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(rgb);return o;
        }
        void Mark(Vector3 at,Vector3 size){Block(at,size,0x516474).GetComponent<Collider>().enabled=false;}
        float lane=4,blastDistance=1;
        void ResetTarget()
        {
            if(!session)return;
            if(!CrestRoster.Has(CrestData.MobIds[kind])){status="Нет импортированной GLB";return;}
            lane=4;
            if(target && target.IsSpawned)target.NetworkObject.Despawn(true);
            CrestCorpsePhysics.ClearAll();CrestAnatomy.ClearPieces();
            float h=CrestData.Enemy(kind)["height"].F(1.9f);
            target=Instantiate(session.enemyPrefab,new Vector3(0,h*.5f,0),Quaternion.Euler(0,180,0)).GetComponent<CrestEnemy>();
            target.Configure(kind,bench?20:1,false,false);target.Revealed.Value=true;
            if((target.Boss) && phaseTwo)target.Phase.Value=2;
            target.transform.position=new Vector3(0,target.Height*.5f,0);
            target.NetworkObject.Spawn();lastAction=-1;started=Time.time;fireAt=-1;
            status="Готов • "+target.Profile;distance=Mathf.Clamp(target.Height*2.15f,2.4f,10);
        }
        public void Drive(CrestEnemy enemy)
        {
            if(enemy!=target)return;
            float age=Time.time-started;float t=age%2;
            if(mode==1 || mode==2){
                float velocity=enemy.Id=="biohead"?enemy.BaseMetres*CrestPace.Factor(enemy):enemy.GaitSpeed;
                // Preview the Hooker's actual run stride instead of playing a fast cycle at walking pace.
                if(enemy.Id=="hook" && mode==2)velocity=Mathf.Max(velocity,2.7f);
                lane=(lane+Time.deltaTime*velocity*(enemy.Crawling?.44f:1))%16;
            }else lane=4;
            float x=mode==1 || mode==2?Mathf.PingPong(lane,8)-4:0;
            float y=mode==4?Mathf.Sin(Mathf.PI*Mathf.Min(1,t))*1.15f:mode==5?t*.6f:enemy.Id=="biohead"?.85f:0;
            enemy.transform.position=new Vector3(x,enemy.Height*.5f+y,0);
            enemy.transform.rotation=Quaternion.Euler(0,mode==1 || mode==2?(lane<8?90:270):180,0);
            int action=mode==1?1:mode==2?21:mode==3?(t<.85f?2:0):mode==4?(t<1?6:0):mode==5?7:mode==6?(t<1.3f?(enemy.Id=="armor"?22:20):0):0;
            if(enemy.Id=="hook" && mode==4)
            {
                // Three actual clips: prepare on the ground, tuck during the simulated arc,
                // absorb landing on the ground. This is the same split used by TraverseAuthored.
                const float prep=.18f,air=.42f,land=.22f;
                action=t<prep?CrestAuthoredMotion.JumpStart:t<prep+air?CrestAuthoredMotion.JumpAir:
                    t<prep+air+land?CrestAuthoredMotion.JumpLand:0;
                float yy=t>=prep && t<prep+air?Mathf.Sin(Mathf.PI*(t-prep)/air)*1.15f:0;
                enemy.transform.position=new Vector3(x,enemy.Height*.5f+yy,0);
            }
            if(action!=lastAction){lastAction=action;enemy.Action.Value=action;enemy.Sequence.Value++;}
        }
        void Update()
        {
#if UNITY_EDITOR
            if(request!=-2) SwitchStand();
            if(stand)return;
#endif
            if(scanRequested){scanRequested=false;StartCoroutine(ScanAll());}
            if(scanning)return;
            if(step){step=false;Time.timeScale=0;}
            var kb=Keyboard.current;var mouse=Mouse.current;if(kb==null || mouse==null || !session)return;
            if(kb.rKey.wasPressedThisFrame)ResetTarget();
            if(kb.hKey.wasPressedThisFrame)overlay=!overlay;
            if(kb.spaceKey.wasPressedThisFrame){paused=!paused;Rate();}
            if(kb.periodKey.wasPressedThisFrame && paused)Step();
            var pos=mouse.position.ReadValue();if(pos.x<CrestLabFrame.Edge(Width))return;
            if(mouse.rightButton.isPressed){var delta=mouse.delta.ReadValue();angle+=delta.x*.32f;elevation=Mathf.Clamp(elevation-delta.y*.25f,-8,80);}
            distance=Mathf.Clamp(distance-mouse.scroll.ReadValue().y*.003f,1,14);
        }
        void LateUpdate()
        {
#if UNITY_EDITOR
            if(stand)return;
#endif
            if(!cam)return;float h=target?target.Height:CrestData.Enemy(kind)["height"].F(1.9f);
            Vector3 pivot=Vector3.up*(h*.48f+(CrestData.MobIds[kind]=="biohead"?.85f:0));
            if(target && (mode==1 || mode==2) && target.Alive)pivot.x=target.transform.position.x;
            cam.transform.rotation=Quaternion.Euler(elevation,angle,0);
            cam.transform.position=pivot-cam.transform.forward*distance-cam.transform.right*(distance*.39f*CrestLabFrame.Edge(Width)/Mathf.Max(1,Screen.height));
            var mouse=Mouse.current;
            if(mouse==null)return;
            var pos=mouse.position.ReadValue();if(!scanning && pos.x>CrestLabFrame.Edge(Width))
            {
            if((mouse.leftButton.wasPressedThisFrame || (mouse.leftButton.isPressed && !paused)) && target && target.Alive && target.Anatomy && (paused || Time.time>=fireAt))
            {
                var gun=CrestData.Weapon(weapon);var ray=cam.ScreenPointToRay(pos);
                fireAt=Time.time+gun["shotInterval"].F(.2f);status="Промах";
                int pellets=gun["pellets"].I(1);int strikes=0;float hp=target.HP.Value;int mask=target.LostParts.Value;
                for(int i=0;i<pellets && target.Alive;i++)
                {
                    float a=i*2.399963f;float spread=pellets==1?0:Mathf.Sqrt(i/(float)pellets)*gun["scatter"].F();
                    Vector3 d=(ray.direction+spread*(cam.transform.right*Mathf.Cos(a)+cam.transform.up*Mathf.Sin(a))).normalized;
                    var hits=CrestAnatomy.Cast(ray.origin,d,gun["range"].F(90),null);
                    if(hits.Count==0 || !hits[0].enemy)continue;
                    var hit=hits[0];target.Strike(hit.zone,gun["damage"].F(39),d,hit.point,null,pellets,Vector3.Distance(ray.origin,hit.point),false,hit.reservoir);strikes++;
                    status=(hit.reservoir?"Заряд":CrestAnatomy.Names[hit.zone])+"  /  "+strikes+"  /  −"+(hp-target.HP.Value).ToString("0.#")+" HP";
                    if(mask!=target.LostParts.Value)status+=" • отрыв";
                }
            }
            }
            if(overlay && target && target.Alive && target.Anatomy)target.Anatomy.DrawZones(cam);
        }
        void Rate(){Time.timeScale=paused?0:slow?.2f:1;Time.fixedDeltaTime=oldFixed*(slow?.2f:1);}
        void Step(){Time.timeScale=1;Time.fixedDeltaTime=oldFixed;step=true;}
        int previewStream=-100000;
        float nextFxPreview;
        void PreviewEffects(int kind)
        {
            if(!session || !session.IsSpawned || !session.IsServer || Time.unscaledTime<nextFxPreview)return;
            nextFxPreview=Time.unscaledTime+.30f;
            if(paused){paused=false;Rate();}
            Vector3 floor=target?target.transform.position-Vector3.up*target.Height*.5f:Vector3.zero;
            floor.y=Mathf.Max(.02f,floor.y+.02f);
            Vector3 center=floor+Vector3.up*(target?target.Height*.66f:1.2f);
            Vector3 side=cam?Vector3.ProjectOnPlane(cam.transform.right,Vector3.up).normalized:Vector3.right;
            distance=Mathf.Max(distance,10f);elevation=Mathf.Max(elevation,24f);
            if(kind==170)session.Effect(170,floor,Vector3.zero,0xffa65e,1.05f,5f);
            else if(kind==171)session.Effect(171,floor,Vector3.zero,0xff4477,.7f,5f);
            else if(kind==172)session.Effect(172,center,side,300,.6f,5f);
            else if(kind==174)session.Effect(174,center,Vector3.zero,0xff7944,.45f,5.005f);
            else if(kind==65)StartCoroutine(PreviewAcid(center,floor+side*3.4f));
            status="VFX без урона • "+(kind==170?"Сейсмика":kind==171?"Бафф":kind==172?"Конус":kind==174?"Взрыв":"Кислота");
        }
        System.Collections.IEnumerator PreviewAcid(Vector3 from,Vector3 hit)
        {
            const float flight=.56f;
            Vector3 velocity=(hit-from)/flight+Vector3.up*(4.905f*flight);
            int stream=previewStream--;
            session.Effect(65,from,velocity,stream,flight+.08f,1.3f);
            yield return new WaitForSeconds(flight);
            if(!session || !session.IsSpawned)yield break;
            session.Effect(66,hit,velocity+Vector3.down*(9.81f*flight),stream,.34f,1.3f);
            session.Effect(4,hit,Vector3.zero,0x9dff21,3f,1.3f);
        }
        void VfxControls()
        {
            if(!session || !session.IsSpawned)return;
            GUILayout.Label("VFX • только визуальные эффекты");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Взрыв"))PreviewEffects(174);
            if(GUILayout.Button("Сейсмика"))PreviewEffects(170);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Бафф"))PreviewEffects(171);
            if(GUILayout.Button("Конус"))PreviewEffects(172);
            if(GUILayout.Button("Кислота"))PreviewEffects(65);
            GUILayout.EndHorizontal();
            if(session.IsServer && target && target.Alive && GUILayout.Button("Горение • 4 секунды"))
            {
                if(paused){paused=false;Rate();}
                target.Burn(4f,0f,.5f);
                status="VFX без урона • Горение";
            }
            if(target && target.Alive && target.Id=="bomber" && GUILayout.Button("Реальный подрыв моба"))
            {
                if(paused){paused=false;Rate();}
                distance=Mathf.Max(distance,10f);elevation=Mathf.Max(elevation,24f);
                target.LabDetonate();
            }
        }
        void OnGUI()
        {
#if UNITY_EDITOR
            if(stand){
                GUILayout.BeginArea(new Rect(CrestLabFrame.X,CrestLabFrame.Y+Mathf.Max(0,CrestLabFrame.Height-64),Mathf.Min(310,CrestLabFrame.Space),64));
                BossButtons();
                if(GUILayout.Button("Вернуться к мобам"))request=-1;
                GUILayout.EndArea();
                return;
            }
#endif
            GUILayout.BeginArea(CrestLabFrame.Panel(Width),GUI.skin.box);
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("SECTOR CREST   /   ПОЛИГОН");
#if UNITY_EDITOR
            if(scanning){
                GUILayout.Label(scanInfo);
                if(GUILayout.Button("Остановить проверку"))scanning=false;
                GUILayout.EndScrollView();GUILayout.EndArea();return;
            }
            if(session && GUILayout.Button("Проверить все GLB"))scanRequested=true;
            if(scanInfo!="")GUILayout.Label(scanInfo);
            if(session)BossButtons();
            if(!string.IsNullOrEmpty(problem))GUILayout.Label(problem);
#endif
            if(CrestReinforcements.Picker(ref kind)){phaseTwo=false;ResetTarget();}
            wires=GUILayout.Toggle(wires,"Каркасы профилей");
            int next=Choose(kind,CrestData.MobIds.Length,CrestData.Enemy(kind)["name"].S(),true);
            if(next!=kind){CrestReinforcements.choice=0;kind=next;phaseTwo=false;ResetTarget();}
            if(kind>=CrestData.MobCount){bool phase=GUILayout.Toggle(phaseTwo,"Вторая фаза");if(phase!=phaseTwo){phaseTwo=phase;ResetTarget();}}
#if UNITY_EDITOR
            if(target)CrestPace.Controls(target,bench);
            if(GUILayout.Button("Все клипы"))EditorApplication.delayCall+=()=>EditorApplication.ExecuteMenuItem("Tools/Sector Crest/Animation Overhaul - Preview clips");
#endif
            GUILayout.Label("Профиль попадания");
            weapon=Choose(weapon,CrestData.WeaponIds.Length,CrestData.Weapon(weapon)["name"].S());
            GUILayout.Label("Прямой урон  "+CrestData.Weapon(weapon)["damage"].F().ToString("0.#")+" × "+CrestData.Weapon(weapon)["pellets"].I(1));
            GUILayout.Label("Тестовый импульс ×"+impulse.ToString("0.0"));
            impulse=GUILayout.HorizontalSlider(impulse,0,3);
            int m=GUILayout.SelectionGrid(mode,modes,2);if(m!=mode){mode=m;ResetTarget();}
            bool x=GUILayout.Toggle(bench,"Живучая мишень ×20 HP");if(x!=bench){bench=x;ResetTarget();}
            overlay=GUILayout.Toggle(overlay,"H   Цвета зон попадания");
            if(overlay){
                GUILayout.Label("Красный — голова, голубой — корпус\nЖёлтый / зелёный — руки, крылья\nОранжевый / розовый — ноги");
                if(target && target.Variant.Value>0)
                    GUILayout.Label("Контуры — привязанные к костям объёмы.\nСеребристый — механизм / модуль.\nФиолетовый у Крюкаря — внешняя рука.\nРазноцветные отдельные зоны — лапы.");
            }
            if(target)GUILayout.Label("HP "+target.HP.Value.ToString("0")+"   |   Щит "+target.Shield.Value.ToString("0"));
            if(GUILayout.Button("R    Новая мишень"))ResetTarget();
            bool v=GUILayout.Toggle(slow,"Замедлить до 20%");if(v!=slow){slow=v;Rate();}
            if(GUILayout.Button(paused?"Пробел    Продолжить":"Пробел    Пауза")){paused=!paused;Rate();}
            if(paused && GUILayout.Button(".    На один кадр"))Step();
            GUILayout.Label(status);
            VfxControls();
            if(target && target.Alive){
                GUILayout.Label($"Взрыв • дистанция {blastDistance:F1} м");
                blastDistance=GUILayout.HorizontalSlider(blastDistance,.25f,8);
                if(GUILayout.Button("Взорвать • радиус 5,32 м")){
                    var dir=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;
                    CrestCombat.Explosion(target.transform.position-dir*blastDistance,4,50,false);
                }
                if(GUILayout.Button("Импульс взрыва · 20 HP"))target.Hurt(20,cam.transform.forward,true,false);
                if(GUILayout.Button("Смерть от взрыва"))target.Hurt(target.HP.Value*2+10,cam.transform.forward,true,false);
            }
            if(target && target.TryGetComponent<CrestEnemyAppearance>(out var reaction))GUILayout.Label(reaction.HitInfo);
            if(target && !target.Alive && target.TryGetComponent<CrestEnemyAppearance>(out var view))
                GUILayout.Label(view.DeathStatus);
            GUILayout.Label("ЛКМ — выстрел\nПКМ — вращение камеры\nКолесо — расстояние");
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
        int Choose(int value,int count,string title,bool enemy=false)
        {
            GUILayout.BeginHorizontal();if(GUILayout.Button("‹",GUILayout.Width(30)))value=enemy?CrestRoster.Next(value,-1):(value+count-1)%count;
            GUILayout.Label(title,GUILayout.ExpandWidth(true));if(GUILayout.Button("›",GUILayout.Width(30)))value=enemy?CrestRoster.Next(value,1):(value+1)%count;
            GUILayout.EndHorizontal();return value;
        }
#if UNITY_EDITOR
        GameObject stand;
        int request=-2;
        string problem;
        readonly string[] files={"Pole","Echo","Incubator"};
        readonly string[] actions={"Pull Push DualField","Cast MultiCast","LayCocoon Hatch MultiSpawn"};
        void BossButtons(){
            GUILayout.BeginHorizontal();
            if(CrestRoster.Has("oracle") && GUILayout.Button("Полюс"))request=0;
            if(CrestRoster.Has("titan") && GUILayout.Button("Отголосок"))request=1;
            if(CrestRoster.Has("phantom") && GUILayout.Button("Инкубатор"))request=2;
            GUILayout.EndHorizontal();
        }
        void ClearStand(){
            if(!stand)return;
            stand.SetActive(false);
            foreach(var m in stand.GetComponentsInChildren<MeshCollider>(true).Select(c=>c.sharedMesh).Where(m=>m&&!EditorUtility.IsPersistent(m)).Distinct())
                Destroy(m);
            Destroy(stand);
            stand=null;
        }
        void SwitchStand(){
            int i=request;
            request=-2;
            problem=null;
            ClearStand();
            if(i>=0)try{
                string path="Assets/models/"+files[i]+"_Animated.glb";
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!asset)throw new System.Exception("Проверь импорт "+path);
                var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .Concat(AnimationUtility.GetAnimationClips(asset)).Where(c=>c).Distinct().ToArray();
                var required=("Idle Move PhaseTransition IdlePhase2 MovePhase2 Hit Death "+actions[i]).Split(' ');
                var selected=required.Select(n=>clips.FirstOrDefault(c=>c.name==n)??clips.FirstOrDefault(c=>c.name.StartsWith(n+"_",System.StringComparison.OrdinalIgnoreCase))).ToArray();
                var missing=required.Where((n,j)=>!selected[j]).ToArray();
                if(missing.Length>0)throw new System.Exception(path+" — включи импорт клипов glTFast и нажми Apply. Нет "+string.Join(", ",missing));
                stand=Instantiate(asset,Vector3.zero,Quaternion.identity);
                var paths=selected.SelectMany(c=>AnimationUtility.GetCurveBindings(c)).Select(b=>b.path).Where(x=>!string.IsNullOrEmpty(x)).Distinct().ToArray();
                var root=stand.GetComponentsInChildren<Transform>(true).OrderByDescending(t=>paths.Count(x=>t.Find(x)!=null)).First().gameObject;
                if(paths.Length==0||paths.Any(x=>!root.transform.Find(x)))throw new System.Exception("Проверь пути костей "+path+" и импорт Generic/Legacy");
                foreach(var a in stand.GetComponentsInChildren<Animator>(true))a.enabled=false;
                foreach(var a in stand.GetComponentsInChildren<Animation>(true))a.enabled=false;
                switch(i){
                    case 0:{
                        var hb=PoleHitboxes.Build(stand);
                        if(!hb||hb.Zones.Count!=43)throw new System.Exception("Проверь скелет и зоны "+path);
                        var lab=stand.AddComponent<PoleLab>();
                        lab.model=stand;lab.animationRoot=root;lab.clips=selected;lab.labCamera=cam;
                        break;
                    }
                    case 1:{
                        var hb=EchoHitboxes.Build(stand);
                        if(!hb||hb.Zones.Count!=34)throw new System.Exception("Проверь скелет и зоны "+path);
                        var lab=stand.AddComponent<EchoLab>();
                        lab.model=stand;lab.animationRoot=root;lab.clips=selected;lab.labCamera=cam;
                        break;
                    }
                    case 2:{
                        var hb=IncubatorHitboxes.Build(stand);
                        if(!hb||hb.Zones.Count!=52)throw new System.Exception("Проверь скелет и зоны "+path);
                        var lab=stand.AddComponent<IncubatorLab>();
                        lab.model=stand;lab.animationRoot=root;lab.clips=selected;lab.labCamera=cam;
                        break;
                    }
                }
                if(target&&target.IsSpawned)target.NetworkObject.Despawn(true);
                CrestCorpsePhysics.ClearAll();CrestAnatomy.ClearPieces();
                step=false;Time.timeScale=1;Time.fixedDeltaTime=oldFixed;
            }catch(System.Exception ex){
                problem=ex.Message;Debug.LogException(ex);ClearStand();
            }
            foreach(Transform child in CrestMap.Root.transform)
                if(child.position.y>.1f && child.GetComponent<BoxCollider>())child.gameObject.SetActive(!stand);
            if(!stand){Rate();ResetTarget();}
        }
#endif
        void OnDestroy(){
#if UNITY_EDITOR
            ClearStand();
#endif
            CleanupLab();
        }
        void CleanupLab(){if(Current==this){Current=null;Time.timeScale=oldScale;Time.fixedDeltaTime=oldFixed;CrestAnatomy.ClearPieces();CrestCorpsePhysics.ClearAll();}}
    }
}

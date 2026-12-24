using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.RelayKit {
    // Standalone inspection stand, no dependency on gameplay or Netcode.
    public sealed class RelayLab : MonoBehaviour {
        public GameObject model, animationRoot;
        public Camera labCamera;
        public AnimationClip[] clips = Array.Empty<AnimationClip>();
        public RelayFx fx;
        public Transform[] targets = Array.Empty<Transform>();
        public RelayHitboxes hitboxes;
        private AnimationClip clip;
        private string current, message="Click on the model to inspect a hitbox.";
        private bool looping, paused, phase2, showHitboxes;
        private float time,speed=1f,orbit=25f,zoom=8f;
        readonly List<GameObject> wires=new List<GameObject>();
        readonly List<Material> mats=new List<Material>();
        readonly List<Mesh> wireMeshes=new List<Mesh>();
        Vector2 scroll;
        void Start() {
            if(!model){enabled=false;return;}
            if(!animationRoot)animationRoot=model;
            foreach(var a in model.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in model.GetComponentsInChildren<Animation>(true))a.enabled=false;
            if(!hitboxes)hitboxes=model.GetComponent<RelayHitboxes>();
            if(!hitboxes)hitboxes=RelayHitboxes.Build(model);
            if(!fx)fx=model.GetComponent<RelayFx>();
            if(!fx)fx=model.AddComponent<RelayFx>();
            if(fx.Initialize(model))fx.SetTargets(targets);
            else Debug.LogWarning("Relay FX unavailable (check shader and skeleton).",this);
            BuildContours();
            SetClip("SC_RelayIdle",true);
            CameraPose();
        }
        public void SetClip(string name,bool loop=false) {
            AnimationClip chosen=null;
            foreach(var c in clips) {
                if(c&&(c.name==name||c.name.StartsWith(name+"_",StringComparison.Ordinal))) {chosen=c;break;}
            }
            if(!chosen){message="Missing clip: "+name;return;}
            clip=chosen;current=name;time=0f;looping=loop;paused=false;
            Sample();
        }
        void Sample() {
            if(clip)clip.SampleAnimation(animationRoot,Mathf.Clamp(time,0f,clip.length));
            if(fx)fx.Sample(current,Mathf.Clamp(time,0f,clip?clip.length:0f));
            // AnimationClip.SampleAnimation can move transforms between physics steps.
            // Keep on-demand ray inspection synchronized.
            Physics.SyncTransforms();
        }
        void Update() {
            if(!clip||paused)return;
            time+=Time.deltaTime*speed;
            if(time>=clip.length) {
                if(looping)time%=Mathf.Max(.001f,clip.length);
                else {
                    time=clip.length;Sample();
                    if(current=="SC_RelayDeath"){paused=true;return;}
                    if(current=="SC_RelayTransition")phase2=true;
                    if(current=="SC_RelayCharge"){SetClip("SC_RelayCast");return;}
                    SetClip(phase2?"SC_RelayIdlePhase2":"SC_RelayIdle",true);return;
                }
            }
            Sample();
        }
        void CameraPose() {
            if(!labCamera||!model)return;
            Vector3 center=model.transform.position+Vector3.up*1.35f;
            float a=orbit*Mathf.Deg2Rad;
            labCamera.transform.position=center+new Vector3(Mathf.Sin(a)*zoom,2.1f,Mathf.Cos(a)*zoom);
            labCamera.transform.LookAt(center);labCamera.orthographicSize=zoom*.52f;
        }
        static Color ZoneColor(RelayHitKind kind) {
            switch(kind) {
                case RelayHitKind.Head:return new Color(.95f,.15f,.25f,.9f);
                case RelayHitKind.Core:return new Color(.95f,.15f,.85f,.9f);
                case RelayHitKind.Module:return new Color(.15f,.45f,1f,.9f);
                case RelayHitKind.Arm:case RelayHitKind.Hand:return new Color(1f,.62f,.1f,.9f);
                case RelayHitKind.Leg:return new Color(.3f,1f,.15f,.9f);
                default:return new Color(.15f,.9f,.9f,.9f);
            }
        }
        void BuildContours() {
            var shader=Resources.Load<Shader>("RelayEnergy");if(!shader)shader=Shader.Find("SectorCrest/RelayEnergy");
            if(!shader||!hitboxes)return;
            var materialByKind=new Dictionary<RelayHitKind,Material>();
            foreach(var zone in hitboxes.Zones) {
                if(!zone||!(zone.Collider is MeshCollider c)||!c.sharedMesh)continue;
                if(!materialByKind.TryGetValue(zone.Kind,out var mat)) {
                    mat=new Material(shader){name="Relay lab contour"};mat.SetColor("_Color",ZoneColor(zone.Kind));mats.Add(mat);materialByKind.Add(zone.Kind,mat);
                }
                var m=c.sharedMesh;int[] tris=m.triangles;var edges=new HashSet<ulong>();var indices=new List<int>();
                for(int i=0;i<tris.Length;i+=3)for(int e=0;e<3;e++) {
                    int a=tris[i+e],b=tris[i+(e+1)%3];uint lo=(uint)Mathf.Min(a,b),hi=(uint)Mathf.Max(a,b);
                    ulong key=((ulong)lo<<32)|hi;if(edges.Add(key)){indices.Add(a);indices.Add(b);}
                }
                var mesh=new Mesh{name="Relay contour "+zone.Label};mesh.vertices=m.vertices;mesh.SetIndices(indices,MeshTopology.Lines,0);mesh.RecalculateBounds();wireMeshes.Add(mesh);
                var go=new GameObject("WIRE_"+zone.Label);go.transform.SetParent(zone.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
                go.SetActive(false);wires.Add(go);
            }
        }
        void Inspect(Vector2 mouse) {
            if(!labCamera||!labCamera.pixelRect.Contains(new Vector2(mouse.x,Screen.height-mouse.y)))return;
            Ray ray=labCamera.ScreenPointToRay(new Vector3(mouse.x,Screen.height-mouse.y,0));
            RaycastHit[] hits=Physics.RaycastAll(ray,100f,~0,QueryTriggerInteraction.Collide);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var h in hits) {
                var zone=h.collider.GetComponent<RelayHitZone>();
                if(zone){message=zone.Label+" | "+zone.Kind;return;}
            }
            message="No hitbox under cursor.";
        }
        void OnGUI() {
            if(!model)return;
            // IMGUI events work with both old and new input setups.
            if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&Event.current.mousePosition.x>SectorCrest.FullGame.CrestLabFrame.Edge(310))Inspect(Event.current.mousePosition);
            GUILayout.BeginArea(SectorCrest.FullGame.CrestLabFrame.Panel(310),GUI.skin.box);
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("SECTOR CREST / RELAY LAB");
            GUILayout.Label("Phase "+(phase2?"2":"1")+" | "+current);
            GUILayout.Label(clip?$"{time:F2} / {clip.length:F2}s":"No clip");
            GUILayout.Label(message);
            if(GUILayout.Button("Idle"))SetClip(phase2?"SC_RelayIdlePhase2":"SC_RelayIdle",true);
            if(GUILayout.Button("Walk"))SetClip(phase2?"SC_RelayMovePhase2":"SC_RelayMove",true);
            if(GUILayout.Button("Run"))SetClip("SC_RelayRun",true);
            if(GUILayout.Button("Charge -> link"))SetClip("SC_RelayCharge");
            if(GUILayout.Button("Link cast"))SetClip("SC_RelayCast");
            if(GUILayout.Button("Shield field"))SetClip("SC_RelayShield",true);
            if(GUILayout.Button("Pulse"))SetClip("SC_RelayPulse");
            if(GUILayout.Button("Melee"))SetClip("SC_RelayMelee");
            if(GUILayout.Button("Backstep"))SetClip("SC_RelayBackStep");
            if(GUILayout.Button("Hit"))SetClip("SC_RelayHit");
            if(GUILayout.Button("Stagger"))SetClip("SC_RelayStagger");
            if(GUILayout.Button("Phase transition"))SetClip("SC_RelayTransition");
            if(GUILayout.Button("Dual pulse")){phase2=true;SetClip("SC_RelayDualPulse");}
            if(GUILayout.Button("Death"))SetClip("SC_RelayDeath");
            if(GUILayout.Button("Reset")){phase2=false;speed=1f;SetClip("SC_RelayIdle",true);}
            bool show=GUILayout.Toggle(showHitboxes,"Show hitbox contours");
            if(show!=showHitboxes){showHitboxes=show;foreach(var w in wires)if(w)w.SetActive(show);}
            if(GUILayout.Button(paused?"Resume":"Pause"))paused=!paused;
            GUILayout.Label("Playback speed "+speed.ToString("F2"));speed=GUILayout.HorizontalSlider(speed,.1f,2f);
            float st=GUILayout.HorizontalSlider(time,0f,clip?clip.length:1f);
            if(Mathf.Abs(st-time)>.0001f){paused=true;time=st;Sample();}
            GUILayout.Label("Camera orbit");float a=GUILayout.HorizontalSlider(orbit,-180,180);
            GUILayout.Label("Zoom");float z=GUILayout.HorizontalSlider(zoom,3f,12f);
            if(a!=orbit||z!=zoom){orbit=a;zoom=z;CameraPose();}
            GUILayout.Label("Cyan body | red head | magenta core | blue module | amber arm/hand | green leg.");
            GUILayout.Label("FX only; no damage or gameplay simulation.");
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
        void OnDestroy() {
            foreach(var w in wires)if(w)Destroy(w);
            foreach(var m in mats)if(m)Destroy(m);
            foreach(var m in wireMeshes)if(m)Destroy(m);
        }
    }
}

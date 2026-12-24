using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace SectorCrest.DrummerKit
{
    public sealed class DrummerLab : MonoBehaviour
    {
        [Serializable] public sealed class Subject
        {
            public GameObject model,animationRoot;
            public AnimationClip[] clips;
            public DrummerHitboxes hitboxes;
        }
        public Subject[] subjects;
        public DrummerPulseFx fx;
        public Camera labCamera;
        int selected,clipIndex;
        double elapsed;
        bool playing=true,loop,showHitboxes;
        AnimationClip clip;
        PlayableGraph graph;
        AnimationClipPlayable player;
        float speed=1,angle=28;
        Vector2 scroll;
        readonly List<MeshRenderer> wireRenderers=new();
        readonly List<Mesh> wireMeshes=new();
        readonly Dictionary<DrummerHitKind,Material> wireMaterials=new();
        bool wireBuilt;
        void Start(){SelectSubject(0);}
        public void SelectSubject(int id)
        {
            if(subjects==null||id<0||id>=subjects.Length||subjects[id]==null||!subjects[id].model)return;
            if(graph.IsValid())graph.Destroy();
            selected=id;for(int i=0;i<subjects.Length;i++)if(subjects[i].model)subjects[i].model.SetActive(i==id);
            string n=id==0?"SC_DrumSlam":"SC_PistonMove";int index=Array.FindIndex(subjects[id].clips,x=>x&&x.name.StartsWith(n,StringComparison.Ordinal));
            SelectClip(Mathf.Max(0,index));
        }
        public void SelectClip(int index)
        {
            var s=subjects[selected];if(index<0||s.clips==null||index>=s.clips.Length||!s.clips[index])return;
            if(graph.IsValid())graph.Destroy();if(fx)fx.Clear();clipIndex=index;clip=s.clips[index];elapsed=0;loop=DrummerMotionEvents.IsLoop(clip.name);
            var root=s.animationRoot?s.animationRoot:s.model;var animator=root.GetComponent<Animator>();if(!animator)animator=root.AddComponent<Animator>();
            animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create("Drummer Lab Motion");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            player=AnimationClipPlayable.Create(graph,clip);player.SetApplyFootIK(false);player.SetSpeed(0);player.SetDuration(clip.length);
            var output=AnimationPlayableOutput.Create(graph,"Motion",animator);output.SetSourcePlayable(player);graph.Play();Sample(0);
        }
        void Sample(double seconds){if(graph.IsValid()){player.SetTime(Math.Max(0,Math.Min(clip.length,seconds)));graph.Evaluate(0);}}
        void Emit(float radius)
        {
            if(!fx)return;var s=subjects[selected];Vector3 p=s.hitboxes?s.hitboxes.ContactPoint(s.model.transform.position):s.model.transform.position;
            p.y=0;fx.Emit(p,radius,selected+1,selected==0?.36f:.30f);
        }
        void Update()
        {
            if(!clip||!graph.IsValid())return;double last=elapsed;double len=Math.Max(.001,clip.length);
            if(playing)
            {
                elapsed+=Time.unscaledDeltaTime*speed;
                if(!loop)elapsed=Math.Min(elapsed,len);
                if(DrummerMotionEvents.TryPulse(clip.name,selected+1,out var contact,out var radius))
                {
                    // Each cycle has one marker only. Seek/scrub doesn't cause one; only playback crossing can emit.
                    long a=(long)Math.Floor((last-contact)/len),b=(long)Math.Floor((elapsed-contact)/len);
                    if(b>a){Sample(contact);Emit(radius);}
                }
                Sample(loop?elapsed%len:elapsed);
            }
            if(labCamera){var aim=new Vector3(0,.82f,0);var dir=Quaternion.Euler(0,angle,0)*new Vector3(0,3.8f,6f);labCamera.transform.position=aim+dir;labCamera.transform.LookAt(aim);}
        }
        void OnGUI()
        {
            if(subjects==null||subjects.Length<2||!clip)return;
            GUILayout.BeginArea(new Rect(12,12,Mathf.Min(310,Screen.width*.39f),Screen.height-24),GUI.skin.box);
            GUILayout.Label("БАРАБАНЩИК | стенд моделей");GUILayout.BeginHorizontal();if(GUILayout.Button("I — таран"))SelectSubject(0);if(GUILayout.Button("II — поршень"))SelectSubject(1);GUILayout.EndHorizontal();
            GUILayout.Label(clip.name);GUILayout.BeginHorizontal();if(GUILayout.Button(playing?"Пауза":"Пуск"))playing=!playing;if(GUILayout.Button("С начала")){elapsed=0;Sample(0);if(fx)fx.Clear();}GUILayout.EndHorizontal();
            GUILayout.Label($"Скорость {speed:F2}×");speed=GUILayout.HorizontalSlider(speed,.2f,1.5f);
            float len=Mathf.Max(.001f,clip.length);float pos=(float)(loop?elapsed%len:elapsed);GUILayout.Label($"{pos:F2} / {len:F2} c");float seek=GUILayout.HorizontalSlider(pos,0,len);
            if(Mathf.Abs(seek-pos)>.001f){elapsed=seek;playing=false;Sample(seek);if(fx)fx.Clear();}
            if(DrummerMotionEvents.TryPulse(clip.name,selected+1,out var t,out var radius))GUILayout.Label($"Контакт: {t:F3} с | R={radius:F1} м");
            if(GUILayout.Button("Показать импульс вручную"))Emit(selected==0?DrummerMotionEvents.SlamRadius:DrummerMotionEvents.PistonRadius);
            bool next=GUILayout.Toggle(showHitboxes,"Показать зоны попаданий");if(next!=showHitboxes)SetWire(next);GUILayout.Label($"Угол обзора {angle:F0}°");angle=GUILayout.HorizontalSlider(angle,-180,180);
            GUILayout.Label("Анимации");scroll=GUILayout.BeginScrollView(scroll);
            for(int i=0;i<subjects[selected].clips.Length;i++){var c=subjects[selected].clips[i];if(c&&GUILayout.Button((i==clipIndex?"▶ ":"")+c.name))SelectClip(i);}
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
        void SetWire(bool visible)
        {
            showHitboxes=visible;
            if(visible && !wireBuilt)
            {
                var shader=Shader.Find("SectorCrest/DrummerHitWire");if(!shader){Debug.LogError("Drummer hitbox wire shader missing");return;}
                foreach(var s in subjects)if(s.hitboxes)foreach(var zone in s.hitboxes.Zones)
                {
                    if(!zone||!zone.HitCollider||!zone.HitCollider.sharedMesh)continue;var src=zone.HitCollider.sharedMesh;
                    if(!wireMaterials.TryGetValue(zone.Kind,out var mat))
                    {
                        mat=new Material(shader){name="Drummer wire "+zone.Kind};mat.SetColor("_Tint",zone.Kind==DrummerHitKind.Head?new Color(1,.25f,.2f,.65f):zone.Kind==DrummerHitKind.Limb?new Color(.2f,.9f,.3f,.55f):zone.Kind==DrummerHitKind.Piston?new Color(1,.64f,.12f,.75f):new Color(.2f,.65f,1,.6f));wireMaterials.Add(zone.Kind,mat);
                    }
                    var vertices=src.vertices;var t=src.triangles;var indices=new int[t.Length*2];
                    for(int i=0;i<t.Length;i+=3){int j=i*2;indices[j]=t[i];indices[j+1]=t[i+1];indices[j+2]=t[i+1];indices[j+3]=t[i+2];indices[j+4]=t[i+2];indices[j+5]=t[i];}
                    var mesh=new Mesh{name="Wire "+zone.Label};mesh.vertices=vertices;mesh.SetIndices(indices,MeshTopology.Lines,0);mesh.RecalculateBounds();wireMeshes.Add(mesh);
                    var child=new GameObject("Lab wire");child.transform.SetParent(zone.transform,false);child.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var rr=child.AddComponent<MeshRenderer>();rr.sharedMaterial=mat;rr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;rr.receiveShadows=false;wireRenderers.Add(rr);
                }
                wireBuilt=true;
            }
            foreach(var r in wireRenderers)if(r)r.enabled=visible;
        }
        void OnDestroy(){if(graph.IsValid())graph.Destroy();foreach(var m in wireMeshes)if(m)Destroy(m);foreach(var m in wireMaterials.Values)if(m)Destroy(m);}
    }
}

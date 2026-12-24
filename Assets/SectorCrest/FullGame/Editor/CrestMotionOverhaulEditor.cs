using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace SectorCrest.FullGame.Editor
{
    // Additive and reversible: current weapon, pickup, animation-bank and visual library assets are untouched.
    public static class CrestMotionOverhaulEditor
    {
        const string Models="Assets/SectorCrest/Art/Overhaul/";
        const string Resource="Assets/SectorCrest/FullGame/Resources/SectorCrest/FullGame/";
        const string Asset=Resource+"MotionOverhaul.asset";
        const string Disabled=Models+"MotionOverhaul.disabled.asset";
        const string Clips=Models+"Clips/";
        static readonly string[][] map={
            new[]{"grunt","mobs/grunt.glb"},new[]{"runner","mobs/runner.glb"},new[]{"bomber","mobs/bomber.glb"},
            new[]{"spitter","mobs/spitter.glb"},new[]{"brute","mobs/brute.glb"},new[]{"biohead","mobs/biohead.glb"},
            new[]{"shield","mobs/staven-1.glb"},new[]{"shield-heavy","mobs/staven-2.glb"},new[]{"stalker","mobs/stalker.glb"},
            new[]{"screecher","mobs/screecher.glb"},new[]{"screecher-support","mobs/screecher-support.glb"},
            new[]{"healer","mobs/shovnik-1.glb"},new[]{"healer-bug","mobs/shovnik-2.glb"},new[]{"healer-beam","mobs/shovnik-3.glb"},
            new[]{"mimic","mobs/mimic-med.glb"},new[]{"mimic-armor","mobs/mimic-armor.glb"},
            new[]{"armor","bosses/armor.glb"},new[]{"venom","bosses/venom-phase-1.glb"},new[]{"venom-phase-2","bosses/venom-phase-2.glb"}
        };
        static void Editable()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Останови Play и дождись завершения компиляции.");
        }
        [MenuItem("Tools/Sector Crest/Animation Overhaul - Enable or refresh")]
        public static void Build()
        {
            Editable();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var prior=AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(Resource+"VisualLibrary.asset");
            if(!prior)throw new InvalidOperationException("Сначала нужна текущая VisualLibrary, не переимпортируй оружие.");
            var list=new List<CrestVisualLibrary.Entry>();var errors=new List<string>();
            foreach(var pair in map)
            {
                string key="enemy/"+pair[0],path=Models+pair[1];
                var all=AssetDatabase.LoadAllAssetsAtPath(path);
                GameObject prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path)??all.OfType<GameObject>().FirstOrDefault();
                var authored=all.OfType<AnimationClip>().Where(c=>c && c.name.StartsWith("SC_",StringComparison.Ordinal) && c.length>.001f).ToArray();
                if(!prefab || !prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) || authored.Length==0)
                {errors.Add(path+" — нет импортированных SC_ клипов или меша");continue;}
                if(!authored.Any(c=>c.name=="SC_Idle") || !authored.Any(c=>c.name=="SC_Run") || !authored.Any(c=>c.name=="SC_Death"))
                {errors.Add(path+" — нет базовых SC_Idle/SC_Run/SC_Death");continue;}
                var old=prior.Find(key);if(old==null){errors.Add(key+" — нет старой записи");continue;}
                var entries=new List<AnimationClip>(authored);
                // Old clips from the original Unity library were already converted in-place.
                if(old.clips!=null)entries.AddRange(old.clips.Where(c=>c && !entries.Any(n=>n.name==c.name)));
                list.Add(new CrestVisualLibrary.Entry{key=key,source=path,prefab=prefab,clips=entries.ToArray()});
            }
            if(errors.Count!=0 || list.Count!=map.Length)
                throw new InvalidOperationException("Набор не включён, оригиналы остались активны.\n"+string.Join("\n",errors));
            // No generated armature or prefab mutation. Use importer-native clips bound to this exact GLB.
            var lib=AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(Asset);
            if(!lib){lib=ScriptableObject.CreateInstance<CrestVisualLibrary>();AssetDatabase.CreateAsset(lib,Asset);}
            Undo.RecordObject(lib,"Activate authored mob motion");
            lib.entries=list.ToArray();EditorUtility.SetDirty(lib);AssetDatabase.SaveAssets();
            int clips=list.Sum(e=>e.clips.Count(c=>c && c.name.StartsWith("SC_",StringComparison.Ordinal)));
            Debug.Log($"Animation Overhaul: {list.Count} моделей / {clips} SC_ клипов. Исходная VisualLibrary не изменена.");
            Selection.activeObject=lib;
        }
        [MenuItem("Tools/Sector Crest/Animation Overhaul - Disable (restore old mobs)")]
        static void Disable()
        {
            Editable();
            if(!AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(Asset))return;
            if(AssetDatabase.LoadMainAssetAtPath(Disabled))
                throw new IOException("Сначала перемести прежний файл MotionOverhaul.disabled.asset из Overhaul (не удаляю его автоматически).");
            string error=AssetDatabase.MoveAsset(Asset,Disabled);if(!string.IsNullOrEmpty(error))throw new IOException(error);
            AssetDatabase.SaveAssets();
            Debug.Log("Animation Overhaul disabled: old visual bank remains active.");
        }
        public static string[] Paths()=>map.Select(p=>Models+p[1]).Concat(new[]{
            "Assets/models/Pole_Animated.glb","Assets/models/Echo_Animated.glb","Assets/models/Incubator_Animated.glb"}).Concat(CrestReinforcements.Paths.Select(part=>"Assets/SectorCrest/"+part+".glb")).ToArray();
    }
    public sealed class CrestMotionPreview : EditorWindow
    {
        GameObject model;AnimationClip clip;AnimationClip[] clips=Array.Empty<AnimationClip>();PreviewRenderUtility preview;GameObject instance;
        int selectedPath,selectedClip;float t,speed=1,orbit=25,elevation=12,zoom=1;bool playing;double last;Bounds bounds;
        string[] paths;
        [MenuItem("Tools/Sector Crest/Animation Overhaul - Preview clips")]
        static void Open()=>GetWindow<CrestMotionPreview>("Motion Preview");
        void OnEnable(){paths=CrestMotionOverhaulEditor.Paths();last=EditorApplication.timeSinceStartup;EditorApplication.update+=Tick;Load();}
        void OnDisable(){EditorApplication.update-=Tick;Cleanup();}
        void Cleanup(){if(preview!=null){preview.Cleanup();preview=null;}instance=null;}
        void Load()
        {
            Cleanup();if(paths==null || paths.Length==0)return;
            model=AssetDatabase.LoadAssetAtPath<GameObject>(paths[Mathf.Clamp(selectedPath,0,paths.Length-1)]);
            clips=AssetDatabase.LoadAllAssetsAtPath(paths[selectedPath]).OfType<AnimationClip>().Where(c=>c && c.length>.001f).OrderByDescending(c=>c.name.StartsWith("SC_",StringComparison.Ordinal)).ThenBy(c=>c.name).ToArray();
            selectedClip=0;clip=clips.FirstOrDefault();t=0;playing=false;
            if(!model)return;
            preview=new PreviewRenderUtility();
            instance=preview.InstantiatePrefabInScene(model);
            foreach(var a in instance.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in instance.GetComponentsInChildren<Animation>(true))a.enabled=false;
            if(clip)clip.SampleAnimation(instance,0);
            var all=instance.GetComponentsInChildren<Renderer>(true);
            bounds=new Bounds(instance.transform.position,Vector3.one);
            if(all.Length>0){bounds=all[0].bounds;foreach(var r in all)bounds.Encapsulate(r.bounds);}
            zoom=1;
        }
        void Tick()
        {
            var now=EditorApplication.timeSinceStartup;float dt=(float)Math.Min(.1,now-last);last=now;
            if(playing && clip){t=Mathf.Repeat(t+dt*speed,clip.length);Repaint();}
        }
        void OnGUI()
        {
            if(paths==null || paths.Length==0)return;
            EditorGUILayout.HelpBox("Непосредственный просмотр импортированных GLB и клипов. Не меняет сцену и не имитирует коллизии в игре.",MessageType.Info);
            int next=EditorGUILayout.Popup("Модель",selectedPath,paths.Select(x=>Path.GetFileNameWithoutExtension(x)).ToArray());
            if(next!=selectedPath){selectedPath=next;Load();}
            if(!model || clips.Length==0){EditorGUILayout.LabelField("GLB/клипы не импортированы.");return;}
            int ci=EditorGUILayout.Popup("Клип",selectedClip,clips.Select(c=>c.name).ToArray());
            if(ci!=selectedClip){selectedClip=ci;clip=clips[ci];t=0;}
            using(new EditorGUILayout.HorizontalScope()){
                playing=GUILayout.Toggle(playing,"Play",EditorStyles.miniButton);
                if(GUILayout.Button("0",EditorStyles.miniButton)){t=0;playing=false;}
                if(GUILayout.Button("½",EditorStyles.miniButton)){t=clip.length*.5f;playing=false;}
                if(GUILayout.Button("100%",EditorStyles.miniButton)){t=clip.length;playing=false;}
                if(GUILayout.Button("Asset",EditorStyles.miniButton))Selection.activeObject=model;
            }
            EditorGUI.BeginChangeCheck();float ts=EditorGUILayout.Slider("Время",t,0,clip.length);
            if(EditorGUI.EndChangeCheck()){t=ts;playing=false;}
            speed=EditorGUILayout.Slider("Скорость",speed,.1f,2);
            orbit=EditorGUILayout.Slider("Поворот",orbit,-180,180);elevation=EditorGUILayout.Slider("Наклон",elevation,-35,75);zoom=EditorGUILayout.Slider("Масштаб",zoom,.65f,3);
            Rect r=GUILayoutUtility.GetRect(200,10000,220,10000);
            if(Event.current.type==EventType.Repaint && preview!=null && instance)
            {
                clip.SampleAnimation(instance,t);
                foreach(var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
                var cam=preview.camera;cam.clearFlags=CameraClearFlags.Color;cam.backgroundColor=new Color(.095f,.12f,.15f);
                cam.fieldOfView=35;float size=Mathf.Max(.08f,bounds.size.magnitude);
                Quaternion rotation=Quaternion.Euler(elevation,orbit,0);
                cam.transform.rotation=rotation;cam.transform.position=bounds.center-rotation*Vector3.forward*size*1.6f/zoom;
                cam.nearClipPlane=.001f;cam.farClipPlane=size*20+5;
                preview.lights[0].intensity=1.3f;preview.lights[0].transform.rotation=Quaternion.Euler(35,40,0);
                preview.lights[1].intensity=.8f;preview.ambientColor=new Color(.52f,.52f,.56f);
                preview.BeginPreview(r,GUIStyle.none);preview.Render(true);GUI.DrawTexture(r,preview.EndPreview(),ScaleMode.StretchToFill,false);
            }
        }
    }
}

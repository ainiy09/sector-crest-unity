using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Tune=SectorCrest.FullGame.CrestWeaponAppearance.Tuning;

namespace SectorCrest.FullGame.Editor
{
    public sealed class CrestWeaponLabWindow:EditorWindow
    {
        const string scenePath="Assets/SectorCrest/FullGame/Generated/WeaponLab.unity";
        const string resources="Assets/SectorCrest/FullGame/Resources/";
        Vector2 scroll;
        string notice;
        bool fingers,pose,fx;
        string[] names;
        [MenuItem("Tools/Sector Crest/Weapon Lab - Open")]
        static void Open()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                if(File.Exists(scenePath))EditorSceneManager.OpenScene(scenePath);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(scenePath));
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var go=new GameObject("Weapon Lab");
                    var cam=go.AddComponent<Camera>();go.tag="MainCamera";
                    cam.nearClipPlane=.015f;cam.fieldOfView=60;
                    cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.18f,.22f,.28f);
                    go.transform.position=new Vector3(0,1.6f,0);
                    go.AddComponent<CrestWeaponLab>().cam=cam;
                    var light=new GameObject("Key").AddComponent<Light>();
                    light.type=LightType.Directional;light.intensity=1.5f;
                    light.transform.rotation=Quaternion.Euler(38,32,0);
                    var fill=new GameObject("Fill").AddComponent<Light>();
                    fill.type=LightType.Directional;fill.intensity=.7f;
                    fill.transform.rotation=Quaternion.Euler(15,-110,0);
                    if(!EditorSceneManager.SaveScene(scene,scenePath))Debug.LogError("Weapon Lab scene save failed");
                }
            }
            var window=GetWindow<CrestWeaponLabWindow>("Weapon Lab");
            window.minSize=new Vector2(335,420);window.Show();
        }
        void OnInspectorUpdate(){Repaint();}
        void Save(CrestWeaponLab lab)
        {
            var path=resources+Tune.Key(lab.index)+".json";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var json=JsonUtility.ToJson(lab.Draft,true);
                File.WriteAllText(path,json);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var asset=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                if(!asset || asset.text.Replace("\r","")!=json.Replace("\r",""))throw new IOException("JSON import failed");
                lab.MarkSaved();notice="Сохранено • "+CrestData.WeaponIds[lab.index];
            }
            catch(System.Exception e){notice="Ошибка записи • "+e.Message;Debug.LogException(e);}
        }
        static float Slider(string title,float v,float max=2)=>EditorGUILayout.Slider(title,v,0,max);
        static void Fingers(string title,float[] values)
        {
            EditorGUILayout.LabelField(title,EditorStyles.boldLabel);
            string[] labels={"Указательный","Средний","Безымянный","Мизинец","Большой"};
            for(int i=0;i<5;i++)values[i]=Slider(labels[i],values[i],1.6f);
        }
        void OnGUI()
        {
            var lab=CrestWeaponLab.Current;
            if(!lab || !Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Открой WeaponLab и нажми Play. Оставь вкладку Game видимой рядом с этим окном.",MessageType.Info);
                return;
            }
            if(!CrestVisualLibrary.Current){EditorGUILayout.HelpBox("Не найдена VisualLibrary.",MessageType.Error);return;}
            if(names==null)
            {
                names=new string[CrestData.WeaponIds.Length];
                for(int i=0;i<names.Length;i++)names[i]=CrestData.Weapon(i)["name"].S(CrestData.WeaponIds[i]);
            }
            int next=EditorGUILayout.Popup(lab.index,names);
            if(next!=lab.index){lab.SelectGun(next);notice="";}
            var t=lab.Draft;
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Выстрел"))lab.Shoot();
            if(GUILayout.Button("Зарядить"))lab.Reload(false);
            if(GUILayout.Button("Из пустого"))lab.Reload(true);
            EditorGUILayout.EndHorizontal();
            if(GUILayout.Button(lab.Dirty?"Сохранить изменения *":"Сохранить профиль",GUILayout.Height(30)))Save(lab);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Отменить правки")){lab.Restore(false);notice="";}
            if(GUILayout.Button("Автохват")){lab.Restore(true);notice="";}
            EditorGUILayout.EndHorizontal();
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            if(!lab.rig.HasHands)EditorGUILayout.HelpBox("Проверь hands_model1.glb и Console.",MessageType.Warning);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Просмотр • без сохранения",EditorStyles.boldLabel);
            lab.speed=Slider("Движение",lab.speed,7);
            lab.cam.fieldOfView=EditorGUILayout.Slider("Угол обзора",lab.cam.fieldOfView,40,90);
            lab.cam.backgroundColor=EditorGUILayout.ColorField("Фон",lab.cam.backgroundColor);
            pose=EditorGUILayout.Foldout(pose,"Оружие и кисти",true);
            if(pose)
            {
                t.scale=EditorGUILayout.Slider("Масштаб",t.scale,.25f,1.8f);
                t.offset=EditorGUILayout.Vector3Field("Положение",t.offset);
                t.offset.z=Mathf.Max(.12f,t.offset.z);
                t.angles=EditorGUILayout.Vector3Field("Поворот",t.angles);
                t.gripRight=EditorGUILayout.Vector3Field("Правая кисть",t.gripRight);
                t.rotateRight=EditorGUILayout.Vector3Field("Поворот правой",t.rotateRight);
                t.gripLeft=EditorGUILayout.Vector3Field("Левая кисть",t.gripLeft);
                t.rotateLeft=EditorGUILayout.Vector3Field("Поворот левой",t.rotateLeft);
            }
            fingers=EditorGUILayout.Foldout(fingers,"Сгибание пальцев",true);
            if(fingers){Fingers("Правая",t.fingersRight);Fingers("Левая",t.fingersLeft);}
            fx=EditorGUILayout.Foldout(fx,"Движение и перезарядка",true);
            if(fx)
            {
                t.recoil=Slider("Откат",t.recoil,3);t.rise=Slider("Подброс",t.rise,3);
                t.reloadDrop=Slider("Опускание",t.reloadDrop,3);t.reloadRoll=Slider("Наклон",t.reloadRoll,3);
                t.releaseGrip=Slider("Разжатие",t.releaseGrip);t.sway=Slider("Качание",t.sway);
            }
            EditorGUILayout.HelpBox("Черновики живут до остановки Play. Сохрани каждый нужный профиль отдельно.",MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
    }
}

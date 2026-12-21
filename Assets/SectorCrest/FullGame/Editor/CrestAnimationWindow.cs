using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Entry=SectorCrest.FullGame.CrestVisualLibrary.Entry;
using Slot=SectorCrest.FullGame.CrestAnimationBank.Slot;
using Obj=UnityEngine.Object;

namespace SectorCrest.FullGame.Editor
{
    public sealed class CrestAnimationWindow:EditorWindow
    {
        const string Base="Assets/SectorCrest/FullGame/";
        const string BankPath=Base+"Resources/"+CrestAnimationBank.Resource+".asset";
        const string Root=Base+"AnimationLibrary";
        CrestAnimationBank bank;
        int selected,donor;
        bool humanoid;
        GameObject replacement;
        Vector2 scroll;
        string report="";
        [MenuItem("Tools/Sector Crest/Animation Library")]
        static void Open(){GetWindow<CrestAnimationWindow>("Animation Library");}
        void OnEnable(){bank=AssetDatabase.LoadAssetAtPath<CrestAnimationBank>(BankPath);}
        static string Hash(GameObject go)=>go?AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(go)).ToString():"";
        static string Folder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return path;
            int k=path.LastIndexOf('/');
            if(k<0 || string.IsNullOrEmpty(AssetDatabase.CreateFolder(Folder(path.Substring(0,k)),path.Substring(k+1))))
                throw new IOException("Не удалось создать "+path);
            return path;
        }
        static void Record(CrestAnimationBank b)
        {
            EditorUtility.SetDirty(b);AssetDatabase.SaveAssets();
        }
        static AnimationClip[] Store(string path,AnimationClip[] clips)
        {
            var saved=new List<AnimationClip>();
            for(int i=0;i<clips.Length;i++){
                var c=clips[i];
                if(!c)throw new Exception("Пропущен исходный клип "+i);
                if(c.empty)throw new Exception("Пустой клип "+c.name);
                // Object names are used by CrestModelAnimation.Match. Use names as filenames too.
                string safe=new string(c.name.Select(ch=>"\\/:*?\"<>|".IndexOf(ch)>=0?'_':ch).ToArray());
                if(safe.Length==0 || safe!=c.name || safe.EndsWith(".") || safe.EndsWith(" "))
                    throw new Exception("Недопустимое имя для .anim — "+c.name);
                var clone=Obj.Instantiate(c);clone.name=c.name;clone.hideFlags=HideFlags.None;
                string file=Folder(path+"/"+i.ToString("D3"))+"/"+safe+".anim";
                if(AssetDatabase.LoadMainAssetAtPath(file))throw new IOException(file);
                AssetDatabase.CreateAsset(clone,file);
                if(!AssetDatabase.Contains(clone))throw new IOException(file);
                saved.Add(clone);
            }
            return saved.ToArray();
        }
        void Verify()
        {
            if(!bank)throw new Exception("Сначала создай архив.");
            AssetDatabase.SaveAssets();
            int count=0;
            var files=new HashSet<string>();
            foreach(var slot in bank.slots){
                var original=slot.original;
                if(original==null || !original.prefab || Hash(original.prefab)!=slot.sourceHash)
                    throw new Exception("Изменён или потерян исходник "+original?.key);
                foreach(var clip in original.clips){
                    if(!clip)throw new Exception("Утрачена ссылка "+original.key);
                    string file=AssetDatabase.GetAssetPath(clip);
                    if(!file.StartsWith(Root+"/Originals/",StringComparison.Ordinal) || !files.Add(file) ||
                       !File.Exists(file) || !File.Exists(file+".meta") || AssetDatabase.LoadAssetAtPath<AnimationClip>(file)!=clip ||
                       clip.empty || clip.length<0)
                        throw new Exception("Проблема записи "+original.key+" / "+file);
                    count++;
                }
            }
            if(!File.Exists(BankPath) || !File.Exists(BankPath+".meta"))throw new IOException(BankPath);
            report="Проверено "+count+" отдельных .anim и "+bank.slots.Length+" ссылок на модели.";
        }
        void Archive()
        {
            var source=AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(Base+"Resources/SectorCrest/FullGame/VisualLibrary.asset");
            if(!source)throw new Exception("Нет VisualLibrary.asset. Сначала импортируй рабочие старые модели.");
            if(!bank && (File.Exists(BankPath) || AssetDatabase.LoadMainAssetAtPath(BankPath)))throw new Exception("Проверь "+BankPath);
            var all=bank?bank.slots.ToList():new List<Slot>();
            var added=0;
            foreach(var e in source.entries){
                if(!e.key.StartsWith("enemy/") || all.Any(s=>s.original.key==e.key))continue;
                if(!e.prefab || e.clips==null || e.clips.Any(c=>!c))throw new Exception("Неполная запись "+e.key);
                string folder=AssetDatabase.GenerateUniqueAssetPath(Folder(Root+"/Originals")+"/"+e.key.Substring(6));
                var copy=new Entry{key=e.key,source=e.source,prefab=e.prefab,clips=Store(folder,e.clips)};
                all.Add(new Slot{original=copy,sourceHash=Hash(e.prefab)});added++;
            }
            if(all.Count==0)throw new Exception("В библиотеке нет мобов.");
            if(!bank){
                bank=CreateInstance<CrestAnimationBank>();AssetDatabase.CreateAsset(bank,BankPath);
                if(!AssetDatabase.Contains(bank)){bank=null;throw new IOException(BankPath);}
            }
            bank.slots=all.ToArray();Record(bank);Verify();
            report="Добавлено моделей — "+added+". Всего клипов — "+all.Sum(x=>x.original.clips.Length)+
                ". Без клипов — "+string.Join(", ",all.Where(x=>x.original.clips.Length==0).Select(x=>x.original.key));
        }
        void Prepare(Slot slot,Slot from)
        {
            if(!replacement || !AssetDatabase.Contains(replacement) || replacement.transform.parent!=null)
                throw new Exception("Нужен корневой GLB, FBX или prefab из Project.");
            if(!AssetDatabase.GetAssetPath(replacement).StartsWith("Assets/"))throw new Exception("Используй модель из Assets.");
            if(bank.slots.Any(s=>s.original.prefab==replacement))throw new Exception("Импортируй кандидата отдельным файлом.");
            if(!slot.original.prefab || !from.original.prefab || Hash(from.original.prefab)!=from.sourceHash ||
                Hash(slot.original.prefab)!=slot.sourceHash)throw new Exception("Исходник изменился. Восстанови его из Git перед переносом.");
            if(slot.useCandidate)throw new Exception("Сначала верни оригинал.");
            if(!replacement.GetComponentInChildren<SkinnedMeshRenderer>(true))
                throw new Exception("Не найден SkinnedMeshRenderer.");
            if(slot.original.clips.Any(c=>!c) || from.original.clips.Any(c=>!c))throw new Exception("Не хватает клипов.");
            if(humanoid && slot.original.clips.Any(c=>!from.original.clips.Any(d=>d.name==c.name)))
                throw new Exception("У донора отсутствует часть действий выбранного моба. Выбери его собственный набор.");
            var clips=from.original.clips;
            string folder=null;
            if(humanoid){
                if(clips.Length==0)throw new Exception("Нет клипов для переноса.");
                CrestRigBaker.CheckGameplayRig(slot.original.prefab,replacement);
                var baked=CrestRigBaker.Bake(from.original.prefab,replacement,clips);
                try{
                    folder=AssetDatabase.GenerateUniqueAssetPath(Folder(Root+"/Baked")+"/"+slot.original.key.Substring(6));
                    clips=Store(folder,baked);
                }finally{foreach(var c in baked)Obj.DestroyImmediate(c);}
            }else CrestRigBaker.CheckExact(slot.original.prefab,replacement,clips);
            var candidate=new Entry{key=slot.original.key,source=AssetDatabase.GetAssetPath(replacement),prefab=replacement,clips=clips};
            Undo.RecordObject(bank,"Prepare Crest candidate");
            slot.candidate=candidate;slot.candidateHash=Hash(replacement);slot.donor=from.original.key;Record(bank);
            report="Подготовлено клипов — "+clips.Length+". Оригинал пока активен. После включения проверь позу, хитбоксы и атаки в Physics Lab.";
        }
        void Run(Action operation)
        {
            try{operation();}catch(Exception e){report=e.Message;Debug.LogException(e);}
            finally{EditorUtility.ClearProgressBar();}
        }
        void OnGUI()
        {
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)){
                scroll=EditorGUILayout.BeginScrollView(scroll);
                EditorGUILayout.HelpBox("Сначала сохрани старые клипы. Оставь исходные модели на месте. Новый файл положи отдельно, например в Assets/SectorCrest/FullGame/ReplacementModels.",MessageType.Info);
                if(GUILayout.Button("1. Сохранить клипы всех мобов / добавить недостающих"))Run(Archive);
                if(bank && bank.slots.Length>0){
                    var names=bank.slots.Select(s=>s.original.key+"   ("+s.original.clips.Length+")").ToArray();
                    int pick=EditorGUILayout.Popup("Моб",Mathf.Clamp(selected,0,names.Length-1),names);
                    if(pick!=selected){selected=donor=pick;replacement=null;report="";}
                    var slot=bank.slots[selected];
                    EditorGUILayout.LabelField("В игре",slot.useCandidate?"Кандидат":"Оригинал");
                    if(!slot.original.prefab || slot.sourceHash!=Hash(slot.original.prefab))
                        EditorGUILayout.HelpBox("Оригинал или его зависимости изменены. Проверь Git.",MessageType.Warning);
                    if(GUILayout.Button("Проверить файлы архива"))Run(Verify);
                    if(GUILayout.Button("Показать архив"))Selection.activeObject=bank;
                    EditorGUILayout.LabelField("Исходные действия",EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(string.Join(", ",slot.original.clips.Select(c=>c?c.name:"MISSING")),EditorStyles.wordWrappedLabel);
                    replacement=(GameObject)EditorGUILayout.ObjectField("Новая модель",replacement,typeof(GameObject),false);
                    humanoid=EditorGUILayout.Toggle("Humanoid · перенос",humanoid);
                    if(humanoid){
                        donor=EditorGUILayout.Popup("Набор движений",Mathf.Clamp(donor,0,names.Length-1),names);
                        EditorGUILayout.HelpBox("Только двуногие Humanoid в T-позе или с валидным Avatar. Запись движений 60 Гц. Лицо, пальцы без маппинга и дополнительные кости требуют отдельной проверки.",MessageType.Warning);
                    }
                    if(GUILayout.Button("2. Проверить и подготовить"))Run(()=>Prepare(slot,humanoid?bank.slots[donor]:slot));
                    if(slot.candidate!=null && slot.candidate.prefab){
                        EditorGUILayout.LabelField("Готовый кандидат",slot.candidate.source,EditorStyles.wordWrappedLabel);
                        EditorGUILayout.LabelField("Набор",slot.donor);
                        if(!slot.useCandidate && GUILayout.Button("3. Включить готового кандидата"))Run(()=>{
                            if(replacement && replacement!=slot.candidate.prefab)throw new Exception("В поле выбрана другая модель. Сначала выполни шаг 2.");
                            if(slot.candidateHash!=Hash(slot.candidate.prefab) || slot.candidate.clips.Any(c=>!c))throw new Exception("Кандидат изменился. Повтори проверку.");
                            Undo.RecordObject(bank,"Enable Crest candidate");slot.useCandidate=true;Record(bank);report="Включён "+slot.candidate.source;
                        });
                    }
                    if(slot.useCandidate && GUILayout.Button("Вернуть оригинал"))Run(()=>{
                        Undo.RecordObject(bank,"Restore Crest original");slot.useCandidate=false;Record(bank);report="Оригинал включён.";
                    });
                    if(GUILayout.Button("Открыть Physics Lab"))EditorApplication.ExecuteMenuItem("Tools/Sector Crest/Physics Lab - Open");
                }
                if(report!="")EditorGUILayout.HelpBox(report,MessageType.Info);
                EditorGUILayout.EndScrollView();
            }
        }
    }
}

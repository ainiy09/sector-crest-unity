using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
using System.Linq;
#endif
namespace SectorCrest.FullGame {
    public sealed class CrestReinforcements:ScriptableObject {
        public CrestVisualLibrary.Entry[] entries;
        public GameObject hook;
        public static readonly string[] Names={"Оригинал","Зомби II","Зомби III","Зомби IV","Зомби V","Крюкарь","Барабанщик I","Барабанщик II","Ретранслятор","Жук Инкубатора"};
        public static readonly string[] Roles={"","grunt","grunt","grunt","grunt","hook","drummer","drummer","crusher","healer-bug"};
        public static readonly string[] Paths={
            "Art/Overhaul/mobs/grunt-var2","Art/Overhaul/mobs/grunt-var3","Art/Overhaul/mobs/grunt-var4","Art/Overhaul/mobs/grunt-var5",
            "HookerKit/Models/Hooker_Animated","DrummerKit/Art/drummer_var1_Animated","DrummerKit/Art/drummer_var2_Animated",
            "RelayKit/Art/Relay_Animated","BroodBeetleKit/Models/Incubator_Brood_Animated"};
        static CrestReinforcements bank;
        public static int choice;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBank(){choice=0;bank=null;}
        public static CrestReinforcements Bank=>bank?bank:(bank=Resources.Load<CrestReinforcements>("CrestReinforcements"));
        public static int Pick(string id){
            if(!Bank)return 0;
            if(CrestPhysicsLab.Current||CrestAILab.Current){
                if(choice>0 && Roles[choice]==id && CrestRoster.Entry(choice)!=null)return choice;
                return id=="hook"?5:id=="drummer"?(CrestRoster.Entry(6)!=null?6:7):id=="crusher"?8:0;
            }
            if(id=="crusher")return 8;
            if(id=="grunt"){int skin=Random.Range(0,5);return CrestRoster.Entry(skin)!=null?skin:0;}
            if(id=="hook")return 5;
            if(id=="drummer"){int skin=Random.Range(6,8);return CrestRoster.Entry(skin)!=null?skin:13-skin;}
            return 0;
        }
        static int Cycle(int dir){
            for(int i=1;i<=Names.Length;i++){
                int k=(choice+dir*i+Names.Length)%Names.Length;
                if(k==0 || (CrestRoster.Entry(k)!=null && CrestRoster.Has(Roles[k])))return k;
            }
            return choice;
        }
        public static bool Picker(ref int kind){
            if(!Bank){GUILayout.Label("Нужен импорт 0.7.0");return false;}
            int next=choice;
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("‹",GUILayout.Width(28)))next=Cycle(-1);
            GUILayout.Label(Names[choice]);
            if(GUILayout.Button("›",GUILayout.Width(28)))next=Cycle(1);
            GUILayout.EndHorizontal();
            if(next==choice)return false;
            if(next!=0){
                int k=System.Array.IndexOf(CrestData.MobIds,Roles[next]);
                if(k<0){Debug.LogError("Нет профиля "+Roles[next]);return false;}
                kind=k;
            }
            choice=next;return true;
        }
#if UNITY_EDITOR
        static readonly string[] HookClips={"SC_Idle","SC_Walk","SC_Run","SC_HurtWalk","SC_Melee","SC_MeleeB","SC_Hit","SC_HitSide","SC_HitBack","SC_Death","SC_FallToCrawl","SC_CrawlLeft","SC_CrawlRight","SC_CrawlBoth","SC_CrawlAttack","SC_CrawlHit","SC_JumpStart","SC_JumpAir","SC_JumpLand","SC_VaultLow","SC_ClimbUp","SC_ClimbDown","SC_LadderEnter","SC_LadderLoop","SC_LadderExit","SC_LadderDown","SC_HookSequence","SC_Cast","SC_HookWindup","SC_HookRelease","SC_HookPull","SC_HookRecover"};
        static bool ReadEnemy(string path,bool hooker,out GameObject prefab,out AnimationClip[] clips){
            prefab=null;
            clips=null;
            if(!System.IO.File.Exists(path)){
                Debug.LogError("[SC] Файл отсутствует. Распакуй комплект Зёмы с сохранением пути "+path);
                return false;
            }
            using(var reader=new System.IO.BinaryReader(System.IO.File.OpenRead(path))){
                long size=reader.BaseStream.Length;
                if(size<12 || reader.ReadUInt32()!=0x46546C67 || reader.ReadUInt32()!=2 || reader.ReadUInt32()!=size){
                    Debug.LogError("[SC] Некорректный GLB 2.0 ("+size+" байт). Проверь Git LFS или распакуй оригинал из архива. "+path);
                    return false;
                }
                if(hooker && size!=14993704 && size!=14993796) Debug.LogWarning("[SC] Размер Крюкаря отличается от комплекта 24.12 ("+size+" байт). "+path);
            }
            for(int attempt=0;attempt<2;attempt++){
                if(attempt==1) AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var found=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToList();
                if(prefab){
                    foreach(var animator in prefab.GetComponentsInChildren<Animator>(true))
                        if(animator.runtimeAnimatorController) found.AddRange(animator.runtimeAnimatorController.animationClips);
                    foreach(var legacy in prefab.GetComponentsInChildren<Animation>(true))
                        foreach(AnimationState state in legacy) found.Add(state.clip);
                    found.AddRange(AnimationUtility.GetAnimationClips(prefab));
                }
                var valid=found.Where(c=>c && c.length>0 && c.name.StartsWith("SC_") && EditorUtility.IsPersistent(c)).Distinct().ToArray();
                clips=valid;
                var missing=hooker?HookClips.Where(n=>!valid.Any(c=>c.name==n || c.name.StartsWith(n+"_"))).ToArray():new string[0];
                bool mesh=prefab && prefab.GetComponentInChildren<Renderer>(true);
                bool socket=!hooker || (prefab && prefab.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="HookerSocket"));
                if(mesh && socket && valid.Length>0 && missing.Length==0){
                    if(hooker) Debug.Log("[SC] Крюкарь готов. Клипов "+valid.Length+", HookerSocket найден.",prefab);
                    return true;
                }
                if(attempt==0) continue;
                var importer=AssetImporter.GetAtPath(path);
                string reason=!prefab?"Unity не создала GameObject":!mesh?"Нет Renderer":!socket?"Нет HookerSocket. Проверь версию модели":
                    valid.Length==0?"Нет сохранённых SC_ клипов с длительностью > 0. Проверь импорт анимаций в Inspector и нажми Apply":
                    "Отсутствуют клипы "+string.Join(", ",missing);
                Debug.LogError("[SC] "+reason+" | "+path+" | importer="+(importer?importer.GetType().FullName:"null")+
                    " | SC="+valid.Length+" | примеры "+string.Join(", ",found.Where(c=>c).Distinct().Take(5).Select(c=>c.name+" ("+c.length+" s)")),importer);
            }
            return false;
        }
        [MenuItem("Tools/Sector Crest/0.7.0 - Import enemies")]
        public static void Build(){
            const string root="Assets/SectorCrest/";
            const string dir=root+"FullGame/Resources";
            const string file=dir+"/CrestReinforcements.asset";
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var list=new List<CrestVisualLibrary.Entry>();
            foreach(var part in Paths){
                string path=root+part+".glb";
                if(!System.IO.File.Exists(path)){
                    Debug.LogWarning("[SC] Нет GLB, слот пропущен "+path);
                    list.Add(new CrestVisualLibrary.Entry{key=part,source=path});continue;
                }
                if(!ReadEnemy(path,part==Paths[4],out var prefab,out var clips))return;
                list.Add(new CrestVisualLibrary.Entry{prefab=prefab,key=part,source=path,clips=clips});
            }
            foreach(string tag in new[]{"Incubator","Pole","Echo"}){
                string path="Assets/models/"+tag+"_Animated.glb";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>c && c.length>0).ToArray();
                if(!prefab || !prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) || clips.Length==0){
                    Debug.LogWarning("[SC] Пропуск босса без модели или анимации "+path);prefab=null;
                }
                list.Add(new CrestVisualLibrary.Entry{prefab=prefab,key=tag,source=path,clips=clips});
            }
            var h=AssetDatabase.LoadAssetAtPath<GameObject>(root+"HookerKit/Models/HookExact.glb");
            if(!h){Debug.LogWarning("Нет HookExact.glb, Крюкарь отключён");list[4].prefab=null;}
            System.IO.Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            var data=AssetDatabase.LoadAssetAtPath<CrestReinforcements>(file);
            if(!data){data=CreateInstance<CrestReinforcements>();AssetDatabase.CreateAsset(data,file);}
            data.entries=list.ToArray();data.hook=h;bank=data;
            var songs=Resources.Load<CrestSoundtrack>("CrestSoundtrack");
            if(songs && songs.battle.RemoveAll(CrestRoster.Voice)>0)EditorUtility.SetDirty(songs);EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
            Debug.Log("Sector Crest • моделей "+list.Count(e=>e.prefab)+" + крюк • "+list.Sum(e=>e.clips.Length)+" клипов");
        }
#endif
    }
}

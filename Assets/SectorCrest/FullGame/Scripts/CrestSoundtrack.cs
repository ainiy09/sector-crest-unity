using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using System.Linq;
#endif
namespace SectorCrest.FullGame {
    public sealed class CrestSoundtrack:ScriptableObject {
        public AudioClip menu;
        public List<AudioClip> battle=new List<AudioClip>();
#if UNITY_EDITOR
        [MenuItem("Tools/Sector Crest/0.6.9 - Import soundtrack")]
        static void Build(){
            if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogError("Сначала останови Play");return;}
            const string dst="Assets/SectorCrest/Art/ExtraMusic";
            const string resource="Assets/SectorCrest/FullGame/Resources";
            const string asset=resource+"/CrestSoundtrack.asset";
            var paths=new HashSet<string>();
            foreach(string root in new[]{"Assets/models/sounds","models/sounds","../models/sounds"}){
                if(!Directory.Exists(root))continue;
                foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories)){
                    string ext=Path.GetExtension(file).ToLowerInvariant();
                    if(!new[]{".mp3",".ogg",".wav",".aif",".aiff"}.Contains(ext))continue;
                    string path=file.Replace('\\','/');
                    if(!root.StartsWith("Assets/")){
                        path=dst+"/"+path.Substring(root.Length+1);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        if(!File.Exists(path))File.Copy(file,path);
                        else if(new FileInfo(file).Length!=new FileInfo(path).Length)
                            Debug.LogWarning("Сохранена локальная копия с другим размером: "+path);
                    }
                    paths.Add(path);
                }
                if(paths.Count>0)break;
            }
            if(paths.Count==0 && Directory.Exists(dst))
                foreach(var id in AssetDatabase.FindAssets("t:AudioClip",new[]{dst}))paths.Add(AssetDatabase.GUIDToAssetPath(id));
            if(paths.Count==0){Debug.LogError("Нет музыки. Скопируй models/sounds в Assets/models/sounds");return;}
            Directory.CreateDirectory(resource);AssetDatabase.Refresh();
            var bank=AssetDatabase.LoadAssetAtPath<CrestSoundtrack>(asset);
            if(!bank){bank=CreateInstance<CrestSoundtrack>();AssetDatabase.CreateAsset(bank,asset);}
            var found=new List<AudioClip>();
            var themes=new List<AudioClip>();
            foreach(string path in paths.OrderBy(t=>t,System.StringComparer.Ordinal)){
                var c=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(!c){Debug.LogWarning("Аудио не импортировано: "+path);continue;}
                if(CrestRoster.Voice(c))continue;
                string key=new string(c.name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
                if(key.Contains("главнаятема")||key.Contains("главноеменю")||key.Contains("заглавнаятема")||key.Contains("maintheme")||key.Contains("mainmenu")||key.Contains("темаменю")||key.Contains("менютема")||key.Contains("menutheme")||key=="меню"||key=="menu")themes.Add(c);
                else found.Add(c);
            }
            if(themes.Count>0)bank.menu=themes[0];
            if(!bank.menu){bank.battle=found;EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();Selection.activeObject=bank;Debug.LogError("Назначь Menu в CrestSoundtrack и повтори импорт");return;}
            bank.battle=found.Where(c=>c!=bank.menu).ToList();
            EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();Selection.activeObject=bank;
            Debug.Log("Меню — "+bank.menu.name+" | боевые треки из sounds — "+bank.battle.Count);
        }
#endif
    }
}

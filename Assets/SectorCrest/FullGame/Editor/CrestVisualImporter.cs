using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using Unity.Netcode;
namespace SectorCrest.FullGame.Editor
{
    public static class CrestVisualImporter
    {
        const string Art="Assets/SectorCrest/Art/Web/";
        const string Output="Assets/SectorCrest/FullGame/Resources/SectorCrest/FullGame/";
        const string Generated="Assets/SectorCrest/FullGame/Generated/";
        static AddRequest installing;
        static void Editable(){if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode before editing assets.");}
        [MenuItem("Tools/Sector Crest/11 - Install GLB importer")]
        public static void Install()
        {
            Editable();if(installing!=null)return;
            installing=Client.Add("com.unity.cloud.gltfast@6.14.1");EditorApplication.update+=Poll;
            Debug.Log("Installing Unity glTFast 6.14.1. Wait until Package Manager and compilation finish, then use 12.");
        }
        static void Poll()
        {if(installing==null || !installing.IsCompleted)return;EditorApplication.update-=Poll;if(installing.Status==StatusCode.Success)Debug.Log("GLB importer installed: "+installing.Result.packageId);else Debug.LogError(installing.Error.message);installing=null;}
        [MenuItem("Tools/Sector Crest/12a - Copy assets from browser project")]
        public static void Copy()
        {
            Editable();string source=EditorUtility.OpenFolderPanel("Select browser project, assets, or models folder","","");if(source=="")return;
            string models=ResolveModelsFolder(source);
            if(models==null)
            {
                EditorUtility.DisplayDialog("Browser models not found","Selected folder:\n"+source+"\n\nSelect the browser repository root, its assets folder, or assets/models. Expected subfolders: mobs, bosses, weapons, pickups.\n\nExample: D:/GameDev/SectorCrestWeb/assets/models\n\nThe Unity project and an unopened ZIP archive are not the browser source folder.","OK");return;
            }
            // Validate before writing: Git LFS pointer stubs are not models.
            var files=Directory.GetFiles(models,"*.glb",SearchOption.AllDirectories);
            if(files.Length==0){EditorUtility.DisplayDialog("No GLB files","No .glb models found in:\n"+models+"\n\nExtract the browser project or fetch its model files with git lfs pull.","OK");return;}
            foreach(var file in files){using(var stream=File.OpenRead(file))using(var reader=new BinaryReader(stream)){if(stream.Length<12 || reader.ReadUInt32()!=0x46546c67)throw new InvalidDataException("Invalid GLB / Git LFS pointer: "+file+". Run git lfs pull in the browser repository.");}}
            foreach(var file in files){string relative=file.Substring(models.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);string target=Art+relative.Replace('\\','/');Directory.CreateDirectory(Path.GetDirectoryName(target));if(!File.Exists(target) || !Same(file,target))File.Copy(file,target,true);}
            string portraits=Path.Combine(Directory.GetParent(models).FullName,"textures/portraits");
            if(Directory.Exists(portraits))foreach(var file in Directory.GetFiles(portraits,"*.jpg")){string target=Art+"portraits/"+Path.GetFileName(file);Directory.CreateDirectory(Path.GetDirectoryName(target));if(!File.Exists(target) || !Same(file,target))File.Copy(file,target,true);}
            AssetDatabase.Refresh();Debug.Log("Copied "+files.Length+" existing GLBs to "+Art+". Wait for import, then run 12b. No FBX conversion is used.");
        }
        static string ResolveModelsFolder(string selected)
        {
            string folder=Path.GetFullPath(selected);
            foreach(string candidate in new[]{Path.Combine(folder,"assets","models"),Path.Combine(folder,"models"),folder})
                if(IsModelsFolder(candidate))return candidate;
            // Accommodate the wrapper directory created when a GitHub ZIP is extracted.
            string found=null;
            foreach(string child in Directory.GetDirectories(folder))
            {
                string candidate=Path.Combine(child,"assets","models");if(!IsModelsFolder(candidate))continue;
                if(found!=null)return null;found=candidate;
            }
            return found;
        }
        static bool IsModelsFolder(string path)
        {
            return Directory.Exists(path) &&
                (Directory.Exists(Path.Combine(path,"mobs")) || Directory.Exists(Path.Combine(path,"weapons")) ||
                 Directory.Exists(Path.Combine(path,"bosses")) || Directory.Exists(Path.Combine(path,"pickups")));
        }
        static bool Same(string a,string b)
        {
            if(new FileInfo(a).Length!=new FileInfo(b).Length)return false;
            using(var sha=System.Security.Cryptography.SHA256.Create())using(var left=File.OpenRead(a))using(var right=File.OpenRead(b))return sha.ComputeHash(left).SequenceEqual(sha.ComputeHash(right));
        }
        static readonly string[] ProceduralEnemies={"drummer","hook","crusher","phantom","oracle","titan"};
        [MenuItem("Tools/Sector Crest/12b - Build visual library")]
        public static void Build()
        {
            Editable();if(!Directory.Exists(Art))throw new DirectoryNotFoundException("Copy browser assets first with 12a. Expected "+Art);
            Directory.CreateDirectory(Output+"VisualClips");AssetDatabase.Refresh();
            var entries=new List<CrestVisualLibrary.Entry>();var missing=new List<string>();var notes=new List<string>();
            foreach(string id in CrestData.MobIds)
            {
                int index=Array.IndexOf(CrestData.MobIds,id);string path=CrestData.Enemy(index)["model"].S();
                if(path!="")Add(entries,missing,notes,"enemy/"+id,path,true);
                else if(!ProceduralEnemies.Contains(id))missing.Add("No model or procedural visual: "+id);
                else notes.Add("enemy/"+id+": generated geometry (browser source)");
            }
            Add(entries,missing,notes,"enemy/venom-phase-2","assets/models/bosses/venom-phase-2.glb",true);
            Add(entries,missing,notes,"equipment/staven-shield","assets/models/mobs/staven-shield.glb",false);
            foreach(string id in CrestData.WeaponIds){string path=CrestData.Weapon(Array.IndexOf(CrestData.WeaponIds,id))["model"].S();if(path!="")Add(entries,missing,notes,"weapon/"+id,path,false);else notes.Add("weapon/"+id+": generated geometry (browser source)");}
            Add(entries,missing,notes,"pickup/med","assets/models/pickups/med.glb",false);Add(entries,missing,notes,"pickup/armor","assets/models/pickups/armor.glb",false);
            var runner=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"portraits/face-runner.jpg");var bomber=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"portraits/face-bomber.jpg");var spitter=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"portraits/face-spitter.jpg");
            if(!runner || !bomber || !spitter)missing.Add("Three portrait JPGs missing in "+Art+"portraits (use menu 12a)");
            File.WriteAllText("SectorCrest-Visual-Import.txt",string.Join("\n",notes.Concat(missing.Select(s=>"ERROR: "+s))));
            if(missing.Count>0)throw new InvalidOperationException("Visual library was not replaced. Fix these missing imports:\n"+string.Join("\n",missing)+"\nCheck SectorCrest-Visual-Import.txt in project root.");
            string assetPath=Output+"VisualLibrary.asset";var library=AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(assetPath);
            if(!library){library=ScriptableObject.CreateInstance<CrestVisualLibrary>();AssetDatabase.CreateAsset(library,assetPath);}
            library.entries=entries.ToArray();library.runnerFace=runner;library.bomberFace=bomber;library.spitterFace=spitter;EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();
            Debug.Log("Visual library ready: "+entries.Count+" GLB entries plus 6 procedural enemies, 5 procedural weapons, ammo and upgrades. Next: menu 13.");Selection.activeObject=library;
        }
        static void Add(List<CrestVisualLibrary.Entry> entries,List<string> missing,List<string> notes,string key,string browserPath,bool locomotion)
        {
            string path=Art+browserPath.Replace("assets/models/","");
            var all=AssetDatabase.LoadAllAssetsAtPath(path);var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path)??all.OfType<GameObject>().FirstOrDefault();
            if(!prefab){missing.Add(key+": "+path+" (GLB not imported; install glTFast and wait)");return;}
            var original=all.OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();var clips=new List<AnimationClip>();
            foreach(var clip in original)
            {
                string target=Output+"VisualClips/"+key.Replace('/','_')+"_"+Safe(clip.name)+".anim";
                var copy=UnityEngine.Object.Instantiate(clip);copy.name=clip.name;
                if(locomotion)MakeInPlace(copy);
                var saved=AssetDatabase.LoadAssetAtPath<AnimationClip>(target);if(saved){EditorUtility.CopySerialized(copy,saved);UnityEngine.Object.DestroyImmediate(copy);EditorUtility.SetDirty(saved);}else{AssetDatabase.CreateAsset(copy,target);saved=copy;}
                clips.Add(saved);
            }
            // Reject unresolved textures/materials instead of silently publishing pink or empty models.
            var renderers=prefab.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0)missing.Add(key+": no renderer in GLB prefab");
            foreach(var renderer in renderers)foreach(var mat in renderer.sharedMaterials)if(!mat || !mat.shader || mat.shader.name.Contains("InternalError"))missing.Add(key+": missing shader/material on "+renderer.name);
            entries.Add(new CrestVisualLibrary.Entry{key=key,source=browserPath,prefab=prefab,clips=clips.ToArray()});
            notes.Add(key+" <- "+path+"; renderers="+renderers.Length+"; clips="+string.Join(", ",clips.Select(c=>c.name)));
        }
        static string Safe(string name){foreach(char ch in Path.GetInvalidFileNameChars())name=name.Replace(ch,'_');return name.Replace('/','_').Replace('\\','_');}
        static void MakeInPlace(AnimationClip clip)
        {
            string name=clip.name.ToLowerInvariant();bool death=name.Contains("dead") || name.Contains("death") || name.Contains("dying") || name.Contains("knock_down") || name.Contains("blown") || name.Contains("fall_back");
            foreach(var binding in AnimationUtility.GetCurveBindings(clip))
            {
                // Only pelvis translation is constrained. All joint rotations and death vertical motion survive.
                if(!binding.path.EndsWith("Hips") || !binding.propertyName.StartsWith("m_LocalPosition."))continue;
                var curve=AnimationUtility.GetEditorCurve(clip,binding);if(curve==null || curve.length==0)continue;var keys=curve.keys;float start=keys[0].value,end=keys[keys.Length-1].value;
                bool planar=binding.propertyName.EndsWith(".x") || binding.propertyName.EndsWith(".z");bool ladder=name.Contains("ladder") || name.Contains("stair");
                if(!planar && !ladder)continue;
                for(int i=0;i<keys.Length;i++)
                {
                    var key=keys[i];float t=clip.length>0?key.time/clip.length:0;
                    if(planar)key.value=start+(death?Mathf.Clamp(key.value-start,-.12f,.12f):0);
                    else key.value-=Mathf.Lerp(start,end,t)-start;
                    key.inTangent=0;key.outTangent=0;keys[i]=key;
                }
                curve.keys=keys;AnimationUtility.SetEditorCurve(clip,binding,curve);
            }
        }
        [MenuItem("Tools/Sector Crest/13 - Apply visuals to full game")]
        public static void Apply()
        {
            Editable();if(!AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(Output+"VisualLibrary.asset"))throw new InvalidOperationException("Build visual library with 12b first.");
            ApplyPrefab<CrestWeaponAppearance>(Generated+"Player.prefab");ApplyPrefab<CrestEnemyAppearance>(Generated+"Enemy.prefab");AssetDatabase.SaveAssets();
            Debug.Log("Visual components attached to the existing full-game prefabs. Open FullGame/Generated/SectorCrest.unity, press Play. Build with menu 9 on both PCs.");
        }
        static void ApplyPrefab<T>(string path) where T:Component
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new FileNotFoundException("Run menu 8 to create full-game prefabs first: "+path);
            var contents=PrefabUtility.LoadPrefabContents(path);
            try{if(!contents.GetComponent<T>())contents.AddComponent<T>();PrefabUtility.SaveAsPrefabAsset(contents,path);}finally{PrefabUtility.UnloadPrefabContents(contents);}
            // Recompute on the persistent asset, not the temporary prefab-stage object.
            prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var network=prefab.GetComponent<NetworkObject>();
            var validate=typeof(NetworkObject).GetMethod("OnValidate",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null);validate?.Invoke(network,null);EditorUtility.SetDirty(network);EditorUtility.SetDirty(prefab);
            var hash=new SerializedObject(network).FindProperty("GlobalObjectIdHash");if(hash==null || hash.longValue==0)throw new InvalidOperationException("Invalid network prefab hash: "+path);
        }
    }
}

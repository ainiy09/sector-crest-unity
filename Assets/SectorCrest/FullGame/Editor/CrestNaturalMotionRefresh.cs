using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace SectorCrest.FullGame.Editor
{
    // Refresh only the already-installed enemy animation entries, without regenerating
    // prefabs, touching balance/visual-library entries for other assets, or editing soundtrack.
    internal static class CrestNaturalMotionRefresh
    {
        const string Resource="Assets/SectorCrest/FullGame/Resources/";
        [MenuItem("Tools/Sector Crest/Natural Motion - Refresh enemy clips")]
        static void Refresh()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {Debug.LogWarning("Natural Motion: stop Play and wait for compilation.");return;}
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var classic=AssetDatabase.LoadAssetAtPath<CrestVisualLibrary>(Resource+"SectorCrest/FullGame/MotionOverhaul.asset");
            var newer=AssetDatabase.LoadAssetAtPath<CrestReinforcements>(Resource+"CrestReinforcements.asset");
            if(!classic||!newer){Debug.LogError("Natural Motion: missing existing enemy animation banks; install the base game first.");return;}
            try
            {
                var oldEntries=Rebuild(classic.entries,false);
                var newEntries=Rebuild(newer.entries,true);
                // Commit only after every entry passed; no partial bank update.
                Undo.RecordObjects(new UnityEngine.Object[]{classic,newer},"Refresh Natural Motion enemy assets");
                classic.entries=oldEntries;newer.entries=newEntries;
                EditorUtility.SetDirty(classic);EditorUtility.SetDirty(newer);AssetDatabase.SaveAssets();
                Debug.Log($"Natural Motion: {oldEntries.Length+newEntries.Length} enemy models; {oldEntries.Sum(e=>e.clips.Length)+newEntries.Sum(e=>e.clips.Length)} clip references. Other banks unchanged.");
            }
            catch(Exception e){Debug.LogError("Natural Motion: no bank changes made. "+e.Message);}
        }
        static CrestVisualLibrary.Entry[] Rebuild(CrestVisualLibrary.Entry[] entries,bool reinforcements)
        {
            if(entries==null||entries.Length==0)throw new InvalidOperationException("Empty enemy animation bank.");
            var result=new List<CrestVisualLibrary.Entry>(entries.Length);
            foreach(var e in entries)
            {
                if(e==null||string.IsNullOrEmpty(e.source)||!e.source.StartsWith("Assets/",StringComparison.Ordinal)||
                    !e.source.EndsWith(".glb",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Invalid enemy source entry.");
                var p=e.source;var native=AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c=>c&&c.length>.001f).ToArray();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if(!prefab||!prefab.GetComponentInChildren<SkinnedMeshRenderer>(true)||native.Length==0)
                    throw new InvalidOperationException("Cannot read GLB or animation clips: "+p);
                bool genericBoss=reinforcements&&p.StartsWith("Assets/models/",StringComparison.Ordinal);
                var selected=native.Where(c=>genericBoss||c.name.StartsWith("SC_",StringComparison.Ordinal)).ToArray();
                if(selected.Length==0)throw new InvalidOperationException("No authored clips found: "+p);
                var list=new List<AnimationClip>();
                // Preserve clip order for exact/fuzzy matching; replace references by matching imported name.
                foreach(var prior in e.clips??Array.Empty<AnimationClip>())
                {
                    if(!prior)continue;
                    var match=selected.FirstOrDefault(c=>c.name==prior.name);
                    if(match&&!list.Any(c=>c.name==match.name))list.Add(match);
                    else if(AssetDatabase.GetAssetPath(prior)!=p&&!list.Any(c=>c.name==prior.name))list.Add(prior);
                }
                foreach(var clip in selected)if(!list.Any(c=>c.name==clip.name))list.Add(clip);
                result.Add(new CrestVisualLibrary.Entry{key=e.key,source=p,prefab=prefab,clips=list.ToArray()});
            }
            return result.ToArray();
        }
    }
}

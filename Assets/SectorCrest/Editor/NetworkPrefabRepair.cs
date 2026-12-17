using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using Unity.Netcode;
namespace SectorCrest.Editor
{
    public static class NetworkPrefabRepair
    {
        // Revalidate persistent prefab assets, never the temporary LoadPrefabContents scene.
        public static void Repair()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var hashes=new HashSet<long>();
            foreach(string name in new[]{"Player","Grunt"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SectorCrest/Generated/"+name+".prefab");
                if(!prefab)throw new InvalidOperationException("Missing prefab: "+name);
                var component=prefab.GetComponent<NetworkObject>();
                var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
                var validate=typeof(NetworkObject).GetMethod("OnValidate",flags,null,Type.EmptyTypes,null);
                if(validate!=null)validate.Invoke(component,null);
                var serialized=new SerializedObject(component);serialized.Update();
                var hash=serialized.FindProperty("GlobalObjectIdHash");
                if(hash==null)throw new InvalidOperationException("Netcode 2.7 GlobalObjectIdHash field not found.");
                if(hash.longValue==0 || !hashes.Add(hash.longValue))
                    throw new InvalidOperationException("Prefab hash could not be regenerated: "+name+". Send this Console error and the prefab.");
                EditorUtility.SetDirty(component);EditorUtility.SetDirty(prefab);
                Debug.Log("Sector Crest validated prefab "+name+" hash="+hash.longValue);
            }
            // Keep this project's existing list; remove repeated references and earlier in-Assets backups.
            var asset=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if(asset)
            {
                var serialized=new SerializedObject(asset);var list=serialized.FindProperty("List");
                if(list!=null)
                {
                    var seen=new HashSet<UnityEngine.Object>();var remove=new List<int>();
                    for(int i=0;i<list.arraySize;i++)
                    {
                        var element=list.GetArrayElementAtIndex(i);
                        var mode=element.FindPropertyRelative("Override");
                        if(mode!=null && mode.intValue!=0)continue;
                        var field=element.FindPropertyRelative("Prefab");var prefab=field?.objectReferenceValue;
                        string path=prefab?AssetDatabase.GetAssetPath(prefab):"";
                        if(!prefab || path.StartsWith("Assets/SectorCrest/Backup-0.1/") || !seen.Add(prefab))remove.Add(i);
                    }
                    for(int n=remove.Count-1;n>=0;n--)list.DeleteArrayElementAtIndex(remove[n]);
                    serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(asset);
                }
            }
            AssetDatabase.SaveAssets();
        }
    }
}

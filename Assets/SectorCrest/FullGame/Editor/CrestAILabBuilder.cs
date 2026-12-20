using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace SectorCrest.FullGame.Editor
{
    static class CrestAILabBuilder
    {
        [MenuItem("Tools/Sector Crest/AI Lab - Open")]
        static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            const string dir="Assets/SectorCrest/FullGame/Generated/";
            const string lab=dir+"AILab.unity";
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(lab) && !AssetDatabase.CopyAsset(dir+"SectorCrest.unity",lab)){
                Debug.LogError("AI Lab — проверьте наличие "+dir+"SectorCrest.unity");return;
            }
            var scene=EditorSceneManager.OpenScene(lab);
            if(!Object.FindFirstObjectByType<CrestAILab>()){
                new GameObject("AI Lab").AddComponent<CrestAILab>();
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}

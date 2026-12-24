using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit.Editor
{
    internal static class PlayerKitBuilder
    {
        const string Root="Assets/SectorCrest/PlayerKit", Model=Root+"/Art/Player_Animated.glb", Profile=Root+"/Resources/PlayerMotionHitboxes.json", Generated=Root+"/Generated", Asset=Root+"/Resources/SectorCrest/PlayerKit/PlayerMotionAssets.asset", ScenePath=Generated+"/PlayerLab.unity", Prefab="Assets/SectorCrest/FullGame/Generated/Player.prefab";
        static readonly string[] Required={"Idle","WalkForward","WalkBackward","StrafeLeft","StrafeRight","RunForward","RunBackward","RunLeft","RunRight","Sprint","CrouchIdle","CrouchForward","CrouchBackward","CrouchLeft","CrouchRight","JumpStart","JumpAir","JumpLand","Switch","Reload","Fire","HitFront","DeathFront","DeathBack"};
        static PlayerMotionAssets Build()
        {
            AssetDatabase.ImportAsset(Model,ImportAssetOptions.ForceSynchronousImport);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);var profile=AssetDatabase.LoadAssetAtPath<TextAsset>(Profile);
            if(!model||!profile)throw new InvalidOperationException("Import Player_Animated.glb and PlayerMotionHitboxes.json before building.");
            var clips=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c=>c.name.StartsWith("SC_Player_",StringComparison.Ordinal)).ToArray();
            foreach(string name in Required)if(!clips.Any(c=>c.name=="SC_Player_"+name))throw new InvalidOperationException("Missing imported animation SC_Player_"+name+". Check glTFast animation import settings.");
            var curvePaths=AnimationUtility.GetCurveBindings(clips.First(c=>c.name=="SC_Player_Idle")).Select(b=>b.path).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
            if(curvePaths.Length==0)throw new InvalidOperationException("Imported animation has no transform paths.");
            var root=model.GetComponentsInChildren<Transform>(true).OrderByDescending(t=>curvePaths.Count(p=>t.Find(p))).First();
            int found=curvePaths.Count(p=>root.Find(p));if(found<curvePaths.Length*.8f)throw new InvalidOperationException("Animation bindings did not resolve: "+found+"/"+curvePaths.Length);
            string rootPath=AnimationUtility.CalculateTransformPath(root,model.transform);
            Directory.CreateDirectory(Path.GetDirectoryName(Asset));AssetDatabase.Refresh();
            var data=AssetDatabase.LoadAssetAtPath<PlayerMotionAssets>(Asset);if(!data){data=ScriptableObject.CreateInstance<PlayerMotionAssets>();AssetDatabase.CreateAsset(data,Asset);}
            data.model=model;data.clips=clips;data.hitboxes=profile;data.animationRootPath=rootPath;EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
            Debug.Log("PlayerKit: "+clips.Length+" clips, "+found+"/"+curvePaths.Length+" animation paths. Root: "+rootPath);return data;
        }
        [MenuItem("Tools/Sector Crest/Player Kit/1 - Build and open Player Lab")]
        static void OpenLab()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            try
            {
                var data=Build();if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                Directory.CreateDirectory(Generated);AssetDatabase.Refresh();
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Floor";floor.transform.position=new Vector3(0,-.12f,0);floor.transform.localScale=new Vector3(12,.24f,12);
                var light=new GameObject("Key light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=2.2f;light.transform.rotation=Quaternion.Euler(38,-35,0);
                var fill=new GameObject("Fill light").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.7f;fill.transform.rotation=Quaternion.Euler(23,155,0);
                RenderSettings.ambientLight=new Color(.37f,.4f,.44f);
                var cam=new GameObject("Lab Camera").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.055f,.08f,.1f);cam.fieldOfView=42;
                cam.transform.position=new Vector3(1.6f,1.48f,3.0f);cam.transform.LookAt(new Vector3(0,.92f,0));cam.tag="MainCamera";
                var lab=new GameObject("Player Lab").AddComponent<PlayerAvatarLab>();lab.assets=data;lab.view=cam;
                EditorSceneManager.SaveScene(scene,ScenePath);Selection.activeGameObject=lab.gameObject;Debug.Log("PlayerKit lab ready. Press Play.");
            }catch(Exception e){Debug.LogError("PlayerKit: "+e);}
        }
        [MenuItem("Tools/Sector Crest/Player Kit/2 - Install remote avatar on Player prefab")]
        static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorUtility.DisplayDialog("Install remote avatar","Adds a visual-only network component to Player.prefab. Back up or commit first. All co-op PCs must use the same build. Existing first-person, collision and damage are not modified.","Install","Cancel"))return;
            try
            {
                var data=Build(); GameObject go=PrefabUtility.LoadPrefabContents(Prefab);try
                {
                    if(!go.GetComponent<CrestPlayer>()||!go.GetComponent<CharacterController>())throw new InvalidOperationException("Unexpected generated Player prefab.");
                    var adapter=go.GetComponent<PlayerRemoteAvatar>();if(!adapter)adapter=go.AddComponent<PlayerRemoteAvatar>();adapter.assets=data;
                    if(!PrefabUtility.SaveAsPrefabAsset(go,Prefab))throw new InvalidOperationException("Unable to save player prefab.");
                }finally{PrefabUtility.UnloadPrefabContents(go);}
                AssetDatabase.SaveAssets();Debug.Log("PlayerKit installed. All clients must rebuild from same prefab. Use menu 3 to remove."); 
            }catch(Exception e){Debug.LogError("PlayerKit: "+e);}
        }
        [MenuItem("Tools/Sector Crest/Player Kit/3 - Remove remote avatar")]
        static void Remove()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorUtility.DisplayDialog("Remove remote avatar","Only removes PlayerRemoteAvatar; keep all existing game components.","Remove","Cancel"))return;
            var go=PrefabUtility.LoadPrefabContents(Prefab);try
            {var a=go.GetComponent<PlayerRemoteAvatar>();if(a)UnityEngine.Object.DestroyImmediate(a);PrefabUtility.SaveAsPrefabAsset(go,Prefab);}
            finally{PrefabUtility.UnloadPrefabContents(go);}
            AssetDatabase.SaveAssets();
        }
    }
}

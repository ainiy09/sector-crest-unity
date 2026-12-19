using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
namespace SectorCrest.FullGame.Editor
{
    public static class CrestGameBuilder
    {
        const string Output="Assets/SectorCrest/FullGame/Generated/";
        [MenuItem("Tools/Sector Crest/8 - Create full gameplay scene")]
        public static void Create()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            CrestDataValidation.Validate();
            if(File.Exists(Output+"SectorCrest.unity")){EditorSceneManager.OpenScene(Output+"SectorCrest.unity");Debug.Log("Full gameplay scene already exists. Opened without overwriting.");return;}
            var playerSource=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SectorCrest/Generated/Player.prefab");
            var enemySource=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SectorCrest/Generated/Grunt.prefab");
            if(!playerSource || !enemySource)throw new InvalidOperationException("Install starter 0.1 and models 0.2 first.");
            Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var player=MakePlayer(playerSource);var enemy=MakeEnemy(enemySource);
            var worldRoot=new GameObject("CrestSession");worldRoot.AddComponent<NetworkObject>();var world=worldRoot.AddComponent<CrestSession>();world.enemyPrefab=enemy;
            var session=PrefabUtility.SaveAsPrefabAsset(worldRoot,Output+"Session.prefab");UnityEngine.Object.DestroyImmediate(worldRoot);
            AssetDatabase.SaveAssets();ValidateHashes(new[]{player,enemy,session});
            var list=ScriptableObject.CreateInstance<NetworkPrefabsList>();list.Add(new NetworkPrefab{Prefab=player});list.Add(new NetworkPrefab{Prefab=enemy});list.Add(new NetworkPrefab{Prefab=session});AssetDatabase.CreateAsset(list,Output+"GameNetworkPrefabs.asset");
            var root=new GameObject("CrestNetwork");var manager=root.AddComponent<NetworkManager>();var transport=root.AddComponent<UnityTransport>();
            manager.NetworkConfig.NetworkTransport=transport;manager.NetworkConfig.PlayerPrefab=player;manager.NetworkConfig.TickRate=30;manager.NetworkConfig.EnableSceneManagement=false;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            var camera=new GameObject("MenuCamera").AddComponent<Camera>();camera.transform.position=new Vector3(0,14,-20);camera.transform.rotation=Quaternion.Euler(25,0,0);camera.backgroundColor=new Color(0.13f,0.18f,0.22f);camera.clearFlags=CameraClearFlags.SolidColor;camera.gameObject.AddComponent<AudioListener>();
            var launcher=root.AddComponent<CrestLauncher>();launcher.manager=manager;launcher.sessionPrefab=session;launcher.menuCamera=camera;launcher.menuListener=camera.GetComponent<AudioListener>();
            var fxShader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default");var fx=new Material(fxShader);AssetDatabase.CreateAsset(fx,Output+"Effects.mat");launcher.fxTemplate=fx;
            var light=new GameObject("Sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(50,-30,0);RenderSettings.ambientLight=new Color(0.45f,0.48f,0.5f);
            UnityEditor.PlayerSettings.runInBackground=true;
            EditorSceneManager.SaveScene(scene,Output+"SectorCrest.unity");
            var scenes=new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);scenes.Insert(0,new EditorBuildSettingsScene(Output+"SectorCrest.unity",true));EditorBuildSettings.scenes=scenes.ToArray();AssetDatabase.SaveAssets();
            Debug.Log("Full gameplay scene ready. Press Play; choose Survival or Campaign. Build this version with menu 9.");
        }
        static GameObject MakePlayer(GameObject source)
        {
            var root=UnityEngine.Object.Instantiate(source);root.name="CrestPlayer";
            var old=root.GetComponent<SectorCrest.PlayerActor>();var player=root.AddComponent<CrestPlayer>();player.view=old.view;player.listener=old.listener;player.body=old.body;player.weapon=old.weapon;
            player.iskraClips=root.GetComponentInChildren<SectorCrest.ClipPlayer>(true);
            foreach(var presentation in root.GetComponentsInChildren<SectorCrest.IskraView>(true)){player.muzzle=presentation.muzzle;UnityEngine.Object.DestroyImmediate(presentation);}
            UnityEngine.Object.DestroyImmediate(old);
            root.AddComponent<CrestWeaponAppearance>();
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Output+"Player.prefab");UnityEngine.Object.DestroyImmediate(root);return prefab;
        }
        static GameObject MakeEnemy(GameObject source)
        {
            var root=UnityEngine.Object.Instantiate(source);root.name="CrestEnemy";var old=root.GetComponent<SectorCrest.ZombieActor>();UnityEngine.Object.DestroyImmediate(old);
            foreach(var presentation in root.GetComponentsInChildren<SectorCrest.ZombieVisual>(true))UnityEngine.Object.DestroyImmediate(presentation);
            var enemy=root.AddComponent<CrestEnemy>();enemy.detailed=root.transform.Find("GruntVisual");enemy.clips=root.GetComponentInChildren<SectorCrest.ClipPlayer>(true);
            var capsule=GameObject.CreatePrimitive(PrimitiveType.Capsule);capsule.name="FallbackBody";capsule.transform.SetParent(root.transform,false);UnityEngine.Object.DestroyImmediate(capsule.GetComponent<Collider>());enemy.fallbackBody=capsule.transform;
            var original=root.GetComponent<Renderer>();if(original)original.enabled=false;
            root.AddComponent<CrestEnemyAppearance>();
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Output+"Enemy.prefab");UnityEngine.Object.DestroyImmediate(root);return prefab;
        }
        static void ValidateHashes(GameObject[] prefabs)
        {
            var hashes=new HashSet<long>();var method=typeof(NetworkObject).GetMethod("OnValidate",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,Type.EmptyTypes,null);
            foreach(var prefab in prefabs)
            {
                var obj=prefab.GetComponent<NetworkObject>();if(method!=null)method.Invoke(obj,null);var serialized=new SerializedObject(obj);var hash=serialized.FindProperty("GlobalObjectIdHash");
                if(hash==null || hash.longValue==0 || !hashes.Add(hash.longValue))throw new InvalidOperationException("Invalid or duplicated prefab hash: "+prefab.name);
                EditorUtility.SetDirty(obj);EditorUtility.SetDirty(prefab);
            }AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Sector Crest/9 - Build full game Windows")]
        public static void Build()
        {
            string scene=Output+"SectorCrest.unity";if(!File.Exists(scene))throw new InvalidOperationException("Run menu 8 first.");
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scene},locationPathName="Builds/FullGame/SectorCrest.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
            if(result.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Unity build failed: "+result.summary.result);
            Debug.Log("Build ready: Builds/FullGame/SectorCrest.exe");
        }
    }
}

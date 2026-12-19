using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
namespace SectorCrest.FullGame.Editor
{
    public static class CrestLabBuilder
    {
        const string Dir="Assets/SectorCrest/FullGame/Generated/";
        [MenuItem("Tools/Sector Crest/Physics Lab - Open")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            string path=Dir+"PhysicsLab.unity";
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(System.IO.File.Exists(path)){EditorSceneManager.OpenScene(path);return;}
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"Session.prefab");
            var list=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(Dir+"GameNetworkPrefabs.asset");
            if(!prefab || !list || !CrestVisualLibrary.Current){Debug.LogError("Physics Lab requires FullGame 0.4.1, Session.prefab and VisualLibrary.asset");return;}
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var net=new GameObject("Local simulation");
            var manager=net.AddComponent<NetworkManager>();var transport=net.AddComponent<UnityTransport>();
            manager.NetworkConfig.NetworkTransport=transport;manager.NetworkConfig.EnableSceneManagement=false;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            var lab=new GameObject("Sector Crest • Physics Lab").AddComponent<CrestPhysicsLab>();
            lab.manager=manager;lab.sessionPrefab=prefab;lab.fx=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Effects.mat");
            var camera=new GameObject("Inspection camera").AddComponent<Camera>();camera.tag="MainCamera";camera.gameObject.AddComponent<AudioListener>();
            camera.transform.position=new Vector3(0,1.3f,-4);camera.fieldOfView=43;camera.nearClipPlane=.035f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.055f,.08f);lab.cam=camera;
            var sun=new GameObject("Key light").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.6f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(43,-32,0);
            RenderSettings.ambientLight=new Color(.65f,.68f,.73f);
            if(!EditorSceneManager.SaveScene(scene,path))Debug.LogError("Failed to save "+path);
        }
    }
}

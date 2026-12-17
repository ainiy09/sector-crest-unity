using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
namespace SectorCrest.Editor
{
    public static class ArenaBuilder
    {
        const string Base="Assets/SectorCrest/Generated";
        [MenuItem("Tools/Sector Crest/3 - Create test arena")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scenePath=Base+"/Arena.unity";
            if (File.Exists(scenePath))
            { EditorSceneManager.OpenScene(scenePath); Debug.Log("Arena already exists; opened without overwriting."); return; }
            Directory.CreateDirectory(Base); Directory.CreateDirectory("Assets/SectorCrest/Resources/SectorCrest"); AssetDatabase.Refresh();
            UnityEditor.PlayerSettings.runInBackground=true;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var floor=Material("Floor",new Color(0.13f,0.16f,0.19f));
            var wall=Material("Walls",new Color(0.25f,0.31f,0.34f));
            var blue=Material("Player",new Color(0.1f,0.6f,0.9f));
            var green=Material("Zombie",new Color(0.33f,0.5f,0.15f));
            var gun=Material("Gun",new Color(0.5f,0.5f,0.55f));
            if (!File.Exists("Assets/SectorCrest/Resources/SectorCrest/Tracer.mat"))
            {
                var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default");
                var tracer=new Material(shader); tracer.color=new Color(1,0.75f,0.15f);
                AssetDatabase.CreateAsset(tracer,"Assets/SectorCrest/Resources/SectorCrest/Tracer.mat");
            }
            var geo=new GameObject("ArenaGeometry");
            Box("Floor",new Vector3(0,-0.5f,0),new Vector3(48,1,48),floor,geo.transform);
            Box("North",new Vector3(0,2,24),new Vector3(49,4,1),wall,geo.transform);
            Box("South",new Vector3(0,2,-24),new Vector3(49,4,1),wall,geo.transform);
            Box("East",new Vector3(24,2,0),new Vector3(1,4,49),wall,geo.transform);
            Box("West",new Vector3(-24,2,0),new Vector3(1,4,49),wall,geo.transform);
            for(int i=0;i<4;i++)
            { float a=i*Mathf.PI/2; Box("Cover",new Vector3(Mathf.Cos(a)*8,0.6f,Mathf.Sin(a)*8),new Vector3(3,1.2f,3),wall,geo.transform); }
            var surface=geo.AddComponent<NavMeshSurface>(); surface.collectObjects=CollectObjects.Children; surface.BuildNavMesh();
            if (surface.navMeshData) AssetDatabase.CreateAsset(surface.navMeshData,Base+"/ArenaNavMesh.asset");
            var light=new GameObject("Sun").AddComponent<Light>(); light.type=LightType.Directional;light.intensity=2; light.transform.rotation=Quaternion.Euler(55,-25,0);
            RenderSettings.ambientLight=new Color(0.4f,0.45f,0.5f);
            var preview=new GameObject("MenuCamera").AddComponent<Camera>(); preview.transform.position=new Vector3(0,24,-24);preview.transform.LookAt(Vector3.zero);
            preview.gameObject.AddComponent<AudioListener>(); preview.tag="MainCamera";
            GameObject player=MakePlayer(blue,gun), zombie=MakeZombie(green);
            var network=new GameObject("Network"); var nm=network.AddComponent<NetworkManager>(); var utp=network.AddComponent<UnityTransport>();
            nm.NetworkConfig.NetworkTransport=utp; nm.NetworkConfig.PlayerPrefab=player; nm.NetworkConfig.TickRate=30;
            var app=network.AddComponent<ArenaSession>();app.manager=nm;app.zombiePrefab=zombie;app.menuCamera=preview;app.menuListener=preview.GetComponent<AudioListener>();
            EditorSceneManager.SaveScene(scene,scenePath);
            var list=EditorBuildSettings.scenes.Where(s=>s.path!=scenePath).ToList();list.Insert(0,new EditorBuildSettingsScene(scenePath,true));EditorBuildSettings.scenes=list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Sector Crest arena ready. Press Play > HOST. For a second instance use Tools > Sector Crest > 4 - Build Windows client.");
        }
        static Material Material(string name,Color color)
        {
            string path=Base+"/"+name+".mat"; var old=AssetDatabase.LoadAssetAtPath<Material>(path);if(old)return old;
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=color;AssetDatabase.CreateAsset(m,path);return m;
        }
        static GameObject Box(string name,Vector3 pos,Vector3 scale,Material material,Transform parent)
        { var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent);go.transform.position=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;return go; }
        static GameObject MakePlayer(Material material,Material gun)
        {
            var go=new GameObject("Player");var cc=go.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=0.35f;cc.stepOffset=0.35f;
            go.AddComponent<NetworkObject>();go.AddComponent<OwnerNetworkTransform>();var actor=go.AddComponent<PlayerActor>();
            var mesh=GameObject.CreatePrimitive(PrimitiveType.Capsule);mesh.name="Body";mesh.transform.SetParent(go.transform,false);mesh.transform.localScale=new Vector3(0.65f,0.9f,0.65f);
            mesh.GetComponent<Renderer>().sharedMaterial=material;actor.body=mesh.GetComponent<Renderer>();
            var cam=new GameObject("FirstPersonCamera").AddComponent<Camera>();cam.transform.SetParent(go.transform,false);cam.transform.localPosition=Vector3.up*0.65f;cam.nearClipPlane=0.03f;cam.fieldOfView=80;
            actor.view=cam;actor.listener=cam.gameObject.AddComponent<AudioListener>();
            var weapon=Box("Iskra placeholder",Vector3.zero,new Vector3(0.13f,0.16f,0.4f),gun,cam.transform);
            weapon.transform.localPosition=new Vector3(0.26f,-0.22f,0.45f);Object.DestroyImmediate(weapon.GetComponent<Collider>());actor.weapon=weapon.transform;
            cam.gameObject.SetActive(false);
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,Base+"/Player.prefab");Object.DestroyImmediate(go);return prefab;
        }
        static GameObject MakeZombie(Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Capsule);go.name="Grunt";go.GetComponent<Renderer>().sharedMaterial=material;
            go.AddComponent<NetworkObject>();go.AddComponent<NetworkTransform>();go.AddComponent<ZombieActor>();
            var agent=go.AddComponent<NavMeshAgent>();agent.height=2;agent.radius=0.45f;agent.baseOffset=1;agent.enabled=false;
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,Base+"/Grunt.prefab");Object.DestroyImmediate(go);return prefab;
        }
        [MenuItem("Tools/Sector Crest/4 - Build Windows client")]
        public static void BuildWindows()
        {
            if (!File.Exists(Base+"/Arena.unity")) { Debug.LogError("Create arena first (step 3)."); return; }
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=new[]{Base+"/Arena.unity"}, locationPathName="Builds/Windows/SectorCrest.exe", target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development });
            Debug.Log("Sector Crest build: "+report.summary.result);
        }
    }
}

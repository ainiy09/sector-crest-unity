using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace SectorCrest.BroodBeetleKit
{
    public static class BroodBeetleLabBuilder
    {
        const string Base="Assets/SectorCrest/BroodBeetleKit";
        [MenuItem("Tools/Sector Crest/Brood Beetle Lab - Build")]
        static void Build()
        {
            const string assetPath=Base+"/Models/Incubator_Brood_Animated.glb";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            var profile=AssetDatabase.LoadAssetAtPath<TextAsset>(Base+"/Resources/BroodBeetle-Hitboxes.json");
            var clips=AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>().Where(c=>c.name.StartsWith("SC_Brood_",StringComparison.Ordinal)).ToArray();
            if(asset) clips=clips.Concat(AnimationUtility.GetAnimationClips(asset).Where(c=>c && c.name.StartsWith("SC_Brood_",StringComparison.Ordinal))).Distinct().ToArray();
            string[] required={"Idle","Walk","Run","TurnLeft","TurnRight","Hatch","Bite","Lunge","Hit","DamagedLeft","DamagedRight","Death"};
            clips=required.Select(n=>clips.FirstOrDefault(c=>c.name=="SC_Brood_"+n) ?? clips.FirstOrDefault(c=>c.name.StartsWith("SC_Brood_"+n+"_",StringComparison.Ordinal))).Where(c=>c!=null).ToArray();
            if(!asset||!profile||clips.Length!=12)
            {EditorUtility.DisplayDialog("Brood Beetle Lab","Import animated GLB and enable glTFast animations. Expected 12 SC_Brood_* clips and the profile. No changes made.","OK");return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var folder=NewFolder();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Incubator Brood");
            var model=PrefabUtility.InstantiatePrefab(asset,scene) as GameObject;
            if(!model){model=UnityEngine.Object.Instantiate(asset);SceneManager.MoveGameObjectToScene(model,scene);}
            if(PrefabUtility.IsPartOfPrefabInstance(model)) PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            model.name="BroodVisual";model.transform.SetParent(root.transform,false);model.transform.localScale=Vector3.one*BroodBeetleHitboxes.RecommendedScale;
            var idle=clips.First(c=>c.name=="SC_Brood_Idle"||c.name.StartsWith("SC_Brood_Idle_",StringComparison.Ordinal));
            var paths=AnimationUtility.GetCurveBindings(idle).Select(b=>b.path).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
            var animroot=model.GetComponentsInChildren<Transform>(true).OrderByDescending(t=>paths.Count(p=>t.Find(p)!=null)).First();
            if(paths.Length==0||paths.Any(p=>animroot.Find(p)==null)) Debug.LogWarning("Brood Lab: inspect imported animation bindings before using model.",model);
            var hitboxes=BroodBeetleHitboxes.Build(root,model,profile,true,true);
            int i=0;
            foreach(var h in hitboxes.zones)
            {
                var mesh=h.colliderRef.sharedMesh;
                AssetDatabase.CreateAsset(mesh,folder+"/HB_"+(++i).ToString("00")+".asset");
            }
            // Prefab records references to persistent hit meshes; builder never overwrites existing build.
            PrefabUtility.SaveAsPrefabAsset(root,folder+"/IncubatorBrood.prefab");
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.name="Preview floor";floor.transform.localScale=Vector3.one*.5f;
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if(shader){var mat=new Material(shader){name="BroodFloor",color=new Color(.14f,.15f,.17f)};AssetDatabase.CreateAsset(mat,folder+"/Floor.mat");floor.GetComponent<Renderer>().sharedMaterial=mat;}
            RenderSettings.ambientLight=new Color(.6f,.63f,.68f);
            var light=new GameObject("Preview light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=2.1f;light.transform.rotation=Quaternion.Euler(38,-35,0);
            var rim=new GameObject("Rim").AddComponent<Light>();rim.type=LightType.Directional;rim.intensity=.8f;rim.transform.rotation=Quaternion.Euler(45,150,0);
            var camera=new GameObject("Preview Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.nearClipPlane=.005f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.06f,.07f,.09f);camera.rect=new Rect(.27f,0,.73f,1);
            var lab=new GameObject("Brood Lab").AddComponent<BroodBeetleLab>();lab.model=model;lab.animationRoot=animroot.gameObject;lab.clips=clips.OrderBy(c=>c.name).ToArray();lab.cameraRef=camera;lab.hitboxes=hitboxes;
            EditorSceneManager.SaveScene(scene,folder+"/BroodBeetleLab.unity");AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Selection.activeGameObject=root;
            Debug.Log("Brood Beetle Lab: "+clips.Length+" clips, "+hitboxes.zones.Count+" hit zones. Play." );
        }
        static string NewFolder(){const string g=Base+"/Generated";if(!AssetDatabase.IsValidFolder(g))AssetDatabase.CreateFolder(Base,"Generated");int i=1;while(AssetDatabase.IsValidFolder(g+"/Build-"+i.ToString("000")))i++;string n="Build-"+i.ToString("000");AssetDatabase.CreateFolder(g,n);return g+"/"+n;}
    }
}

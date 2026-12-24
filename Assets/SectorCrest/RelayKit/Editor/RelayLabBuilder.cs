using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace SectorCrest.RelayKit {
    internal static class RelayLabBuilder {
        private const string Generated="Assets/SectorCrest/RelayKit/Generated";
        const string DefaultAsset="Assets/SectorCrest/RelayKit/Art/Relay_Animated.glb";
        static readonly string[] Required={
            "SC_RelayIdle","SC_RelayIdlePhase2","SC_RelayCharge","SC_RelayCast","SC_RelayShield","SC_RelayPulse",
            "SC_RelayMelee","SC_RelayHit","SC_RelayStagger","SC_RelayTransition","SC_RelayDualPulse","SC_RelayDeath",
            "SC_RelayMove","SC_RelayMovePhase2","SC_RelayRun","SC_RelayBackStep"
        };
        [MenuItem("Tools/Sector Crest/Relay Lab - Build")]
        private static void Build() {
            string path=AssetDatabase.GetAssetPath(Selection.activeObject);
            if(string.IsNullOrEmpty(path)||!path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase))path=DefaultAsset;
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!source){
                EditorUtility.DisplayDialog("Relay Lab","Import Relay_Animated.glb first or select its imported asset.","OK");return;
            }
            if(!RelayHitboxes.FindBone(source.transform,"mixamorig:Hips")||!RelayHitboxes.FindBone(source.transform,"mixamorig:Head")) {
                EditorUtility.DisplayDialog("Relay Lab","The selected model is not the expected Mixamo Relay skeleton.","OK");return;
            }
            var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Concat(AnimationUtility.GetAnimationClips(source)).Where(c=>c!=null).Distinct().ToArray();
            var missing=Required.Where(n=>!clips.Any(c=>c.name==n||c.name.StartsWith(n+"_",StringComparison.Ordinal))).ToArray();
            if(missing.Length>0){EditorUtility.DisplayDialog("Relay Lab","Missing clips:\n"+string.Join("\n",missing)+"\nSelect Relay_Animated.glb; enable animations in glTFast importer.","OK");return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string folder=NewFolder();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var boss=PrefabUtility.InstantiatePrefab(source,scene) as GameObject;
            if(!boss){boss=UnityEngine.Object.Instantiate(source);SceneManager.MoveGameObjectToScene(boss,scene);}
            boss.name="Relay";boss.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            if(PrefabUtility.IsPartOfPrefabInstance(boss))PrefabUtility.UnpackPrefabInstance(boss,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            RelayHitboxes hb;
            try{hb=RelayHitboxes.Build(boss);}
            catch(Exception ex){Debug.LogError("Relay build failed: "+ex.Message);UnityEngine.Object.DestroyImmediate(boss);return;}
            // Save actual convex meshes to asset files so prefab survives restart.
            int zoneIndex=0;
            foreach(var z in hb.Zones) {
                if(!(z.Collider is MeshCollider mc)||!mc.sharedMesh)continue;
                if(AssetDatabase.Contains(mc.sharedMesh))continue;
                Mesh mesh=UnityEngine.Object.Instantiate(mc.sharedMesh);mesh.name=mc.sharedMesh.name;mesh.hideFlags=HideFlags.None;
                AssetDatabase.CreateAsset(mesh,folder+"/HB_"+(++zoneIndex).ToString("00")+".asset");mc.sharedMesh=mesh;
            }
            var fx=boss.AddComponent<RelayFx>();
            int count=hb.Zones.Count;
            var prefab=PrefabUtility.SaveAsPrefabAsset(boss,folder+"/Relay.prefab");
            if(prefab) {
                UnityEngine.Object.DestroyImmediate(boss);boss=PrefabUtility.InstantiatePrefab(prefab,scene) as GameObject;
                hb=boss.GetComponent<RelayHitboxes>();fx=boss.GetComponent<RelayFx>();
            }
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.name="Relay lab floor";floor.transform.localScale=new Vector3(3,1,3);
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            if(shader) {
                var m=new Material(shader){name="Lab floor"};m.color=new Color(.085f,.095f,.11f);AssetDatabase.CreateAsset(m,folder+"/Floor.mat");floor.GetComponent<Renderer>().sharedMaterial=m;
            }
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.53f,.55f,.58f);
            var key=new GameObject("Key light").AddComponent<Light>();key.type=LightType.Directional;key.intensity=2.2f;key.shadows=LightShadows.Soft;key.transform.rotation=Quaternion.Euler(40,-35,0);
            var rim=new GameObject("Rim light").AddComponent<Light>();rim.type=LightType.Directional;rim.intensity=1.1f;rim.color=new Color(.48f,.64f,1f);rim.transform.rotation=Quaternion.Euler(25,145,0);
            var cam=new GameObject("Relay lab camera").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.06f,.075f,.09f);cam.rect=new Rect(.25f,0,.75f,1f);cam.orthographic=true;cam.orthographicSize=4.2f;cam.transform.position=new Vector3(4,4,8);cam.transform.LookAt(new Vector3(0,1.35f,0));
            var targets=new List<Transform>();
            foreach(float side in new[]{-1f,1f}) {
                var dummy=GameObject.CreatePrimitive(PrimitiveType.Capsule);
                dummy.name=side<0?"Ally Relay Target L":"Ally Relay Target R";
                dummy.transform.position=new Vector3(side*3.4f,1f,1.7f);
                dummy.transform.localScale=new Vector3(.65f,1f,.65f);
                // Link expects the target's feet anchor.
                var anchor=new GameObject(dummy.name+" anchor");anchor.transform.position=dummy.transform.position-Vector3.up;
                targets.Add(anchor.transform);
            }
            var lab=new GameObject("Relay Lab").AddComponent<RelayLab>();
            lab.model=boss;lab.clips=clips;lab.fx=fx;lab.labCamera=cam;lab.hitboxes=hb;lab.targets=targets.ToArray();
            var idle=clips.First(c=>c.name=="SC_RelayIdle"||c.name.StartsWith("SC_RelayIdle_",StringComparison.Ordinal));
            lab.animationRoot=FindRoot(boss,idle);
            EditorSceneManager.SaveScene(scene,folder+"/RelayLab.unity");AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Selection.activeObject=boss;
            Debug.Log("Relay Lab built: "+folder+" | "+count+" convex triggers. Press Play.");
        }
        static GameObject FindRoot(GameObject root,AnimationClip clip) {
            var paths=AnimationUtility.GetCurveBindings(clip).Select(b=>b.path).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
            if(paths.Length==0)return root;
            var best=root.transform;int max=-1;
            foreach(var t in root.GetComponentsInChildren<Transform>(true)) {
                int count=paths.Count(p=>t.Find(p)!=null);
                if(count>max){best=t;max=count;}if(count==paths.Length)break;
            }
            if(max<paths.Length)Debug.LogWarning($"Relay clip binding resolved {max}/{paths.Length} paths on {best.name}; check importer.");
            return best.gameObject;
        }
        static string NewFolder() {
            if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder("Assets/SectorCrest/RelayKit","Generated");
            int i=1;while(AssetDatabase.IsValidFolder(Generated+"/Build-"+i.ToString("000")))i++;
            string name="Build-"+i.ToString("000");AssetDatabase.CreateFolder(Generated,name);return Generated+"/"+name;
        }
    }
}

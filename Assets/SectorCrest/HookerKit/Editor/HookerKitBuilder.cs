using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace SectorCrest.HookerKit
{
    internal static class HookerKitBuilder
    {
        const string Base="Assets/SectorCrest/HookerKit";
        const string ModelPath=Base+"/Models/Hooker_Animated.glb",HookPath=Base+"/Models/HookExact.glb";
        static readonly string[] Required={"SC_Idle","SC_Walk","SC_Run","SC_HurtWalk","SC_Melee","SC_Hit","SC_Death",
          "SC_FallToCrawl","SC_CrawlLeft","SC_CrawlRight","SC_CrawlBoth","SC_CrawlAttack","SC_CrawlHit","SC_JumpStart",
          "SC_JumpAir","SC_JumpLand","SC_VaultLow","SC_ClimbUp","SC_ClimbDown","SC_LadderEnter","SC_LadderLoop","SC_LadderExit",
          "SC_LadderDown","SC_HookSequence","SC_Cast","SC_HookWindup","SC_HookRelease","SC_HookPull","SC_HookRecover"};

        [MenuItem("Tools/Sector Crest/Hooker Lab - Build")]
        static void Build()
        {
            AssetDatabase.ImportAsset(ModelPath,ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(HookPath,ImportAssetOptions.ForceSynchronousImport);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);var hook=AssetDatabase.LoadAssetAtPath<GameObject>(HookPath);
            if(!asset||!hook){Alert("GLB could not be imported. Install Unity glTFast via Tools → Sector Crest → 11, wait, then retry.");return;}
            var ts=asset.GetComponentsInChildren<Transform>(true);
            var names=new HashSet<string>(ts.Select(t=>t.name));
            if(!names.Contains("HookerSocket")||Enumerable.Range(0,68).Any(n=>!names.Contains("Bone_"+n.ToString("000"))))
            {Alert("Wrong model: expected repaired 68-bone Hooker GLB and HookerSocket. No project assets changed.");return;}
            if(!hook.GetComponentsInChildren<Renderer>(true).Any())
            {Alert("Exact hook model contains no imported renderer.");return;}
            var clips=AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().Concat(AnimationUtility.GetAnimationClips(asset)).Where(c=>c).Distinct().ToArray();
            var missing=Required.Where(n=>!clips.Any(c=>c.name==n||c.name.StartsWith(n+"_",StringComparison.OrdinalIgnoreCase))).ToArray();
            if(missing.Length!=0){Alert("Missing clips: "+string.Join(", ",missing)+"\nEnable animation import on Hooker_Animated.glb in glTFast Inspector and Apply.");return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);string folder=NewFolder();
            var root=new GameObject("Hooker");
            var capsule=root.AddComponent<CapsuleCollider>();capsule.height=1.76f;capsule.radius=.34f;capsule.center=Vector3.up*.88f;capsule.isTrigger=false;
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
            if(!obj){obj=UnityEngine.Object.Instantiate(asset);SceneManager.MoveGameObjectToScene(obj,scene);}
            if(PrefabUtility.IsPartOfPrefabInstance(obj))PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            obj.name="HookerVisualModel";obj.transform.SetParent(root.transform,false);obj.transform.localPosition=Vector3.zero;obj.transform.localRotation=Quaternion.identity;obj.transform.localScale=Vector3.one*.8f;
            // Keep game prefab independent of lab and existing network assets.
            var hb=HookerHitboxes.Build(obj);if(!hb||hb.Zones.Count!=44){Alert("44 damage triggers required; no existing project assets overwritten.");return;}
            int i=0;
            foreach(var zone in hb.Zones)
            {
                var mc=zone.DamageTrigger;if(!mc||!mc.sharedMesh)continue;
                // Persist the skin-fit mesh before serializing prefab, so collider references survive restart.
                var old=mc.sharedMesh;var saved=UnityEngine.Object.Instantiate(old);saved.name=old.name;saved.hideFlags=HideFlags.None;
                AssetDatabase.CreateAsset(saved,folder+"/HB_"+(++i).ToString("00")+".asset");mc.sharedMesh=saved;
                UnityEngine.Object.DestroyImmediate(old);
            }
            var visual=obj.AddComponent<HookerVisual>();visual.exactHookPrefab=hook;visual.socket=obj.GetComponentsInChildren<Transform>(true).First(t=>t.name=="HookerSocket");
            // Determine correct clip target from imported binding paths; don't assume an extra root node.
            GameObject animRoot=FindAnimationRoot(obj,clips.First(c=>c.name=="SC_Idle"||c.name.StartsWith("SC_Idle_",StringComparison.OrdinalIgnoreCase)));
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,folder+"/Hooker.prefab");
            if(!prefab)Debug.LogWarning("Hooker standalone prefab not saved. Lab still contains the original prepared instance.");
            var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);ground.name="Lab floor";ground.transform.localScale=new Vector3(3,1,3);
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if(shader){var mat=new Material(shader){name="Hooker floor",color=new Color(.09f,.10f,.12f)};AssetDatabase.CreateAsset(mat,folder+"/Floor.mat");ground.GetComponent<Renderer>().sharedMaterial=mat;}
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.6f,.63f,.66f);
            var key=new GameObject("Key light").AddComponent<Light>();key.type=LightType.Directional;key.intensity=2.3f;key.transform.rotation=Quaternion.Euler(38,-30,0);key.shadows=LightShadows.Soft;
            var rim=new GameObject("Rim light").AddComponent<Light>();rim.type=LightType.Directional;rim.intensity=1.1f;rim.color=new Color(.6f,.73f,1f);rim.transform.rotation=Quaternion.Euler(26,148,0);
            var target=new GameObject("Preview target only");
            var dummy=GameObject.CreatePrimitive(PrimitiveType.Capsule);dummy.transform.SetParent(target.transform,false);dummy.transform.localPosition=Vector3.up*.88f;dummy.transform.localScale=new Vector3(.56f,.88f,.56f);dummy.name="Dummy body";
            if(shader){var mat=new Material(shader){name="Target material",color=new Color(.7f,.28f,.11f)};AssetDatabase.CreateAsset(mat,folder+"/Target.mat");dummy.GetComponent<Renderer>().sharedMaterial=mat;}
            dummy.GetComponent<Collider>().enabled=false;target.transform.position=obj.transform.forward*5;
            var cam=new GameObject("Hooker camera").AddComponent<Camera>();cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=3;cam.rect=new Rect(.30f,0,.70f,1f);cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.055f,.065f,.08f);cam.transform.position=new Vector3(3,3.5f,-7f);cam.transform.LookAt(Vector3.up*.9f);
            var lab=new GameObject("Hooker Lab").AddComponent<HookerLab>();lab.model=obj;lab.animationRoot=animRoot;lab.clips=clips;lab.labCamera=cam;lab.visual=visual;
            lab.previewTarget=target.transform;lab.hitboxes=hb;lab.movementRoot=root.transform;lab.locomotionCapsule=capsule;
            EditorSceneManager.SaveScene(scene,folder+"/HookerLab.unity");AssetDatabase.SaveAssets();AssetDatabase.Refresh();Selection.activeObject=root;
            Debug.Log("Hooker Lab built at "+folder+"; 44 damage zones; 1 separate movement capsule. Press Play.");
        }
        static void Alert(string msg)=>EditorUtility.DisplayDialog("Hooker Lab",msg,"OK");
        static GameObject FindAnimationRoot(GameObject obj,AnimationClip clip)
        {
            var paths=AnimationUtility.GetCurveBindings(clip).Select(b=>b.path).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
            Transform best=obj.transform;int count=-1;
            foreach(var t in obj.GetComponentsInChildren<Transform>(true))
            {
                int n=paths.Count(p=>t.Find(p)!=null);
                if(n>count){count=n;best=t;}if(n==paths.Length)break;
            }
            if(count<paths.Length)Debug.LogWarning($"Hooker Lab: clip bindings {count}/{paths.Length}; inspect import settings.",obj);
            return best.gameObject;
        }
        static string NewFolder()
        {
            string generated=Base+"/Generated";
            if(!AssetDatabase.IsValidFolder(generated))AssetDatabase.CreateFolder(Base,"Generated");
            int i=1;while(AssetDatabase.IsValidFolder(generated+"/Build-"+i.ToString("000")))i++;
            string name="Build-"+i.ToString("000");AssetDatabase.CreateFolder(generated,name);return generated+"/"+name;
        }
    }
}

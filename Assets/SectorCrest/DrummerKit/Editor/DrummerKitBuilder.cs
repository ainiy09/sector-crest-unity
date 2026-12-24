using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
namespace SectorCrest.DrummerKit
{
    internal static class DrummerKitBuilder
    {
        const string Base="Assets/SectorCrest/DrummerKit";
        [MenuItem("Tools/Sector Crest/Drummer Lab - Build both variants")]
        static void Build()
        {
            var paths=new[]{Base+"/Art/drummer_var1_Animated.glb",Base+"/Art/drummer_var2_Animated.glb"};
            var assets=new GameObject[2];var clips=new AnimationClip[2][];
            for(int i=0;i<2;i++)
            {
                int variant=i+1;assets[i]=AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if(!assets[i]){EditorUtility.DisplayDialog("Drummer Lab","Missing imported GLB: "+paths[i]+"\nCheck glTFast importer.","OK");return;}
                clips[i]=AssetDatabase.LoadAllAssetsAtPath(paths[i]).OfType<AnimationClip>().Concat(AnimationUtility.GetAnimationClips(assets[i])).Where(c=>c&&c.name.StartsWith("SC_",StringComparison.Ordinal)).Distinct().OrderBy(c=>c.name).ToArray();
                string[] required=i==0?new[]{"SC_Idle","SC_Walk","SC_DrumSlam","SC_Death"}:new[]{"SC_Idle","SC_Walk","SC_PistonMove","SC_Death"};
                var missing=required.Where(n=>!clips[i].Any(c=>c.name==n||c.name.StartsWith(n+"_",StringComparison.Ordinal))).ToArray();
                if(missing.Length>0){EditorUtility.DisplayDialog("Drummer Lab",$"Variant {variant}: missing clips: {string.Join(", ",missing)}. Enable import animations in GLB inspector and Apply.","OK");return;}
            }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string folder=NewFolder();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var subjects=new DrummerLab.Subject[2];
            try
            {
                for(int i=0;i<2;i++)
                {
                    var model=(GameObject)PrefabUtility.InstantiatePrefab(assets[i],scene);
                    if(!model){model=UnityEngine.Object.Instantiate(assets[i]);SceneManager.MoveGameObjectToScene(model,scene);}
                    model.name="Drummer_V"+(i+1);if(PrefabUtility.IsPartOfPrefabInstance(model))PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                    var anchor=new GameObject("Subject_V"+(i+1));model.transform.SetParent(anchor.transform,false);
                    Fit(model,1.76f);
                    var hb=DrummerHitboxes.Build(model,i+1);
                    foreach(var z in hb.Zones)
                    {
                        if(!z||!z.HitCollider||!z.HitCollider.sharedMesh)continue;
                        var m=z.HitCollider.sharedMesh;if(AssetDatabase.Contains(m))continue;AssetDatabase.CreateAsset(m,folder+"/V"+(i+1)+"_"+z.Label+".asset");
                    }
                    var prefab=PrefabUtility.SaveAsPrefabAsset(anchor,folder+"/Drummer_V"+(i+1)+".prefab");if(!prefab)Debug.LogWarning("Drummer prefab was not saved; scene instance still available.");
                    // Builder does not save over or connect to live game prefabs; lab only.
                    subjects[i]=new DrummerLab.Subject{model=anchor,animationRoot=FindAnimationRoot(model,clips[i][0]),clips=clips[i],hitboxes=hb};
                    Debug.Log($"Drummer V{i+1}: imported {clips[i].Length} authored clips, created {hb.Zones.Count} trigger zones.");
                }
            }
            catch(Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("Drummer Lab","Build stopped: "+e.Message+"\nOnly new generated folder was affected.","OK");return;}
            var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);ground.name="Laboratory floor";ground.transform.localScale=new Vector3(2,1,2);
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");if(shader){var mat=new Material(shader){name="DrummerFloor",color=new Color(.073f,.085f,.105f)};AssetDatabase.CreateAsset(mat,folder+"/Floor.mat");ground.GetComponent<Renderer>().sharedMaterial=mat;}
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.60f,.62f,.65f);
            var light=new GameObject("Key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=2.3f;light.transform.rotation=Quaternion.Euler(42,-30,0);light.shadows=LightShadows.Soft;
            var rim=new GameObject("Rim").AddComponent<Light>();rim.type=LightType.Directional;rim.intensity=1.6f;rim.color=new Color(.55f,.75f,1f);rim.transform.rotation=Quaternion.Euler(30,148,0);
            var cam=new GameObject("Drummer Lab Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.045f,.055f,.08f);cam.rect=new Rect(.28f,0,.72f,1);cam.orthographic=true;cam.orthographicSize=3.6f;cam.nearClipPlane=.05f;cam.farClipPlane=100;cam.transform.position=new Vector3(2,4.2f,6);cam.transform.LookAt(new Vector3(0,.85f,0));
            var fx=new GameObject("Localized acoustic wave FX").AddComponent<DrummerPulseFx>();var lab=new GameObject("Drummer Lab").AddComponent<DrummerLab>();lab.subjects=subjects;lab.fx=fx;lab.labCamera=cam;subjects[1].model.SetActive(false);
            EditorSceneManager.SaveScene(scene,folder+"/DrummerLab.unity");AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("Drummer Lab saved to "+folder+". Press Play to inspect animation and pulse.");
        }
        static void Fit(GameObject model,float height)
        {
            var rs=model.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)throw new InvalidOperationException("Model has no renders");Bounds b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);if(b.size.y<.001f)throw new InvalidOperationException("Bad model bounds");model.transform.localScale*=height/b.size.y;
            b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);model.transform.position-=new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))r.updateWhenOffscreen=true;
        }
        static GameObject FindAnimationRoot(GameObject model,AnimationClip clip)
        {
            var paths=AnimationUtility.GetCurveBindings(clip).Select(b=>b.path).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();var best=model.transform;int count=-1;
            foreach(var t in model.GetComponentsInChildren<Transform>(true)){int n=paths.Count(p=>t.Find(p)!=null);if(n>count){count=n;best=t;}if(n==paths.Length)break;}
            if(count<paths.Length)Debug.LogWarning($"Drummer clip path match: {count}/{paths.Length} ({clip.name})");return best.gameObject;
        }
        static string NewFolder()
        {
            const string generated=Base+"/Generated";if(!AssetDatabase.IsValidFolder(generated))AssetDatabase.CreateFolder(Base,"Generated");int index=1;
            while(AssetDatabase.IsValidFolder(generated+"/Build-"+index.ToString("000")))index++;string name="Build-"+index.ToString("000");AssetDatabase.CreateFolder(generated,name);return generated+"/"+name;
        }
    }
}

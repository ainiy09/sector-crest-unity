using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Netcode;
namespace SectorCrest.Editor
{
    public static class ModelsUpgrade
    {
        const string Art="Assets/SectorCrest/Art/";
        const string Generated="Assets/SectorCrest/Generated/";
        [MenuItem("Tools/Sector Crest/5 - Apply zombie and Iskra models")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            // Configure settings explicitly outside import callbacks.
            ModelImportRules.ConfigureTextures();
            foreach(string kind in new[]{"grunt","iskra"})
            {
                string path=Art+kind+"/"+kind+".fbx";
                if(!File.Exists(path))throw new FileNotFoundException("Missing model",path);
                ModelImportRules.ConfigureModel(path);
                var expected=JsonUtility.FromJson<ClipRanges>(File.ReadAllText(Art+kind+"/clips.json")).clips;
                var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
                foreach(var clip in expected)if(!clips.Any(c=>c.name==clip.name))throw new InvalidOperationException("Missing clip "+clip.name+" in "+path);
            }
            UpgradeGrunt();UpgradePlayer();AssetDatabase.SaveAssets();
            NetworkPrefabRepair.Repair();
            Debug.Log("Sector Crest 0.2: model prefabs updated. Open Arena and press Play > HOST. Rebuild clients (step 4).");
        }
        static GameObject Load(string name)
        {
            string path=Generated+name+".prefab";
            if(!File.Exists(path))throw new FileNotFoundException("Create the 0.1 arena first.",path);
            string backup="SectorCrestBackups/0.1/"+name+".prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if(!File.Exists(backup)) {File.Copy(path,backup);File.Copy(path+".meta",backup+".meta");}
            return PrefabUtility.LoadPrefabContents(path);
        }
        static void UpgradeGrunt()
        {
            var root=Load("Grunt");
            try
            {
                var old=root.transform.Find("GruntVisual");if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var capsule=root.GetComponent<Renderer>();if(capsule)capsule.enabled=false;
                var model=MakeModel("grunt",root.transform);model.name="GruntVisual";
                var bones=model.GetComponentsInChildren<Transform>();
                var head=bones.FirstOrDefault(t=>t.name.EndsWith("Head"));
                var front=bones.FirstOrDefault(t=>t.name=="headfront");
                if(head && front && Vector3.Dot(front.position-head.position,root.transform.forward)<0)model.transform.localRotation=Quaternion.Euler(0,180,0);
                // FBX remains at authored metre scale. Place feet on capsule's ground plane.
                Bounds b=BoundsOf(model);model.transform.position+=new Vector3(root.transform.position.x-b.center.x,root.transform.position.y-1-b.min.y,root.transform.position.z-b.center.z);
                var visual=model.AddComponent<ZombieVisual>();visual.clips=model.GetComponent<ClipPlayer>();
                visual.audioSource=model.AddComponent<AudioSource>();visual.audioSource.playOnAwake=false;
                visual.audioSource.spatialBlend=1;visual.audioSource.minDistance=2;visual.audioSource.maxDistance=28;
                visual.attacks=Sounds("grunt","attack-");visual.hits=Sounds("grunt","hit-");visual.deaths=Sounds("grunt","dead-");visual.ambients=Sounds("grunt","ambient-");
                PrefabUtility.SaveAsPrefabAsset(root,Generated+"Grunt.prefab");
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        static void UpgradePlayer()
        {
            var root=Load("Player");
            try
            {
                var actor=root.GetComponent<PlayerActor>();
                if(actor.weapon)UnityEngine.Object.DestroyImmediate(actor.weapon.gameObject);
                var mount=new GameObject("IskraView");mount.transform.SetParent(actor.view.transform,false);
                mount.transform.localPosition=new Vector3(0.17f,-0.175f,0.43f);mount.transform.localScale=Vector3.one*1.9f;
                var model=MakeModel("iskra",mount.transform);
                var muzzle=model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="IskraMuzzle");
                // Source GLB points down -Z; FBX's handedness conversion may reverse the model.
                if(muzzle && Vector3.Dot(muzzle.position-model.transform.position,actor.view.transform.forward)<0)mount.transform.localRotation=Quaternion.Euler(0,180,0);
                // Correct the direction observed in the first Unity integration.
                mount.transform.Rotate(0,180,0,Space.Self);
                var view=mount.AddComponent<IskraView>();view.clips=model.GetComponent<ClipPlayer>();view.muzzle=muzzle;
                view.audioSource=mount.AddComponent<AudioSource>();view.audioSource.playOnAwake=false;view.audioSource.spatialBlend=0;
                view.shot=Sound("iskra/v611-shot");view.magOut=Sound("iskra/v611-mag-out");view.magIn=Sound("iskra/v611-mag-in");view.boltBack=Sound("iskra/v611-bolt-back");view.boltRelease=Sound("iskra/v611-bolt-release");
                var flash=new GameObject("MuzzleLight").AddComponent<Light>();flash.transform.SetParent(muzzle?muzzle:mount.transform,false);flash.type=LightType.Point;flash.color=new Color(1,0.55f,0.15f);flash.intensity=2;flash.range=2;flash.enabled=false;view.flash=flash;
                actor.weapon=mount.transform;
                PrefabUtility.SaveAsPrefabAsset(root,Generated+"Player.prefab");
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        static GameObject MakeModel(string kind,Transform parent)
        {
            string path=Art+kind+"/"+kind+".fbx";
            var model=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path),parent,false);
            model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.identity;model.transform.localScale=Vector3.one;
            foreach(var collider in model.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(collider);
            foreach(var animator in model.GetComponentsInChildren<Animator>())UnityEngine.Object.DestroyImmediate(animator);
            var animation=model.GetComponent<Animation>();if(!animation)animation=model.AddComponent<Animation>();animation.playAutomatically=false;animation.cullingType=AnimationCullingType.AlwaysAnimate;
            var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
            foreach(var clip in clips) {animation.AddClip(clip,clip.name);animation[clip.name].wrapMode=WrapMode.ClampForever;}
            var player=model.AddComponent<ClipPlayer>();player.animationPlayer=animation;player.clips=clips;
            var textured=TexturedMaterial(kind);
            foreach(var renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material assigned=textured;
                if(kind=="iskra" && renderer.name.Contains("Hand"))
                    assigned=SolidMaterial(kind,renderer.name.Contains("knuckles") || renderer.name.Contains("wrist")?"GloveReinforcement":"Glove",renderer.name.Contains("knuckles") || renderer.name.Contains("wrist")?new Color(0.12f,0.06f,0.15f):new Color(0.035f,0.032f,0.045f));
                else if(kind=="iskra" && renderer.name.Contains("InnerBarrel"))
                    assigned=SolidMaterial(kind,"InternalSteel",new Color(0.022f,0.026f,0.032f));
                int slots=Mathf.Max(1,renderer.sharedMaterials.Length);
                renderer.sharedMaterials=Enumerable.Repeat(assigned,slots).ToArray();
                if(renderer is SkinnedMeshRenderer skinned)skinned.updateWhenOffscreen=true;
            }
            return model;
        }
        static Material TexturedMaterial(string kind)
        {
            string path=Art+kind+"/"+kind+"_URP.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created=!m;
            if(created)m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            else {ModelImportRules.ClearInvalidTextures(m);m.shader=Shader.Find("Universal Render Pipeline/Lit");}m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+kind+"/basecolor.png"));m.color=Color.white;
            m.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+kind+"/normal.png"));m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+kind+"/metallic.png"));m.SetFloat("_Metallic",1);m.SetFloat("_Smoothness",0.65f);m.EnableKeyword("_METALLICSPECGLOSSMAP");
            if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+kind+"/basecolor.png"));
            if(created)AssetDatabase.CreateAsset(m,path);else EditorUtility.SetDirty(m);
            return m;
        }
        static Material SolidMaterial(string kind,string name,Color color)
        {
            string path=Art+kind+"/"+name+"_URP.mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);bool created=!m;
            if(created)m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            else ModelImportRules.ClearInvalidTextures(m);
            m.shader=Shader.Find("Universal Render Pipeline/Lit");m.color=color;m.SetFloat("_Smoothness",0.35f);
            if(created)AssetDatabase.CreateAsset(m,path);else EditorUtility.SetDirty(m);
            return m;
        }
        static Bounds BoundsOf(GameObject model)
        {var rs=model.GetComponentsInChildren<Renderer>();var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);return bounds;}
        static AudioClip Sound(string name)=>Resources.Load<AudioClip>("SectorCrest/Audio/"+name);
        static AudioClip[] Sounds(string bank,string prefix)=>Resources.LoadAll<AudioClip>("SectorCrest/Audio/"+bank).Where(c=>c.name.StartsWith(prefix)).ToArray();
    }
}

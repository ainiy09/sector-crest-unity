using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace SectorCrest.FullGame.Editor
{
    public static class CrestIskraV4Import
    {
        const string Dir="Assets/SectorCrest/FullGame/Resources/SectorCrest/IskraV4/";
        static Texture2D Texture(string name,bool normal=false,bool linear=false,bool alpha=false)
        {
            string path=Dir+name;var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer)
            {
                importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.sRGBTexture=!linear&&!normal;importer.alphaIsTransparency=alpha;
                importer.mipmapEnabled=!alpha;importer.maxTextureSize=2048;importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Material Make(string name,Texture albedo,Texture normal,Texture metal,Color color,float metallic,float smoothness)
        {
            var path=Dir+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh=Shader.Find("Universal Render Pipeline/Lit");if(!sh)sh=Shader.Find("Standard");if(!sh)throw new Exception("Missing material shader");
            if(!m){m=new Material(sh);AssetDatabase.CreateAsset(m,path);}else m.shader=sh;
            m.name=name;m.color=color;m.SetTexture("_BaseMap",albedo);
            if(normal){m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");}
            if(metal){m.SetTexture("_MetallicGlossMap",metal);m.EnableKeyword("_METALLICSPECGLOSSMAP");}
            m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smoothness);EditorUtility.SetDirty(m);return m;
        }
        [MenuItem("Tools/Sector Crest/Iskra V4 - Open Weapon Lab")]
        public static void OpenTest()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var scene="Assets/SectorCrest/FullGame/Generated/WeaponLab.unity";
            if(!File.Exists(scene))throw new Exception("Weapon Lab scene missing");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(scene);
            EditorApplication.delayCall+=()=>{if(!EditorApplication.isPlaying)EditorApplication.EnterPlaymode();};
        }
        [MenuItem("Tools/Sector Crest/Iskra V4 - Import and validate")]
        public static void Prepare()
        {
            var path=Dir+"IskraView.fbx";
            var mi=AssetImporter.GetAtPath(path) as ModelImporter;if(!mi)throw new Exception("Iskra FBX missing");
            mi.animationType=ModelImporterAnimationType.Generic;mi.importAnimation=true;mi.optimizeGameObjects=false;mi.animationCompression=ModelImporterAnimationCompression.Off;mi.materialImportMode=ModelImporterMaterialImportMode.None;mi.SaveAndReimport();
            var gun=Texture("Material.001_texture_0.png");var normal=Texture("Material.001_texture_0_normal.png",true);
            var metal=Texture("Material.001_texture_0_metallic.png",false,true);var glove=Texture("Material_0_Image_0.jpg");var gloveNormal=Texture("Material_0_Image_2.png",true);
            Texture("IskraFlameTexture.png",false,false,true);
            Make("Gun",gun,normal,metal,Color.white,.25f,.37f);Make("Glove",glove,gloveNormal,null,new Color(.32f,.38f,.42f),0,.19f);Make("Magazine",null,null,null,new Color(.10f,.12f,.15f),.62f,.35f);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).OrderByDescending(c=>c.length).FirstOrDefault();
            if(!prefab||!clip||clip.length<5)throw new Exception("Iskra clip missing or too short");
            var go=UnityEngine.Object.Instantiate(prefab);try
            {
                var marker=go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="IskraVisualMuzzle");
                if(!marker)throw new Exception("Iskra visual marker missing");
                foreach(var f in new[]{1,93,235,336})
                {
                    clip.SampleAnimation(go,(f-1)/335f*clip.length);
                    Debug.Log("ISKRA_IMPORT frame="+f+" marker="+go.transform.InverseTransformPoint(marker.position)+" renderers="+go.GetComponentsInChildren<Renderer>(true).Length);
                }
                if(go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=2)throw new Exception("Expected exactly two hand meshes");
                Debug.Log("ISKRA_IMPORT_OK "+clip.name+" length="+clip.length+" frameRate="+clip.frameRate);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}


using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace SectorCrest.Editor
{
    [Serializable] public class ClipRange { public string name;public float firstFrame,lastFrame,seconds; }
    [Serializable] public class ClipRanges { public int fps;public ClipRange[] clips; }
    // Deliberately no import callbacks: all configuration happens from the menu,
    // before imports, so reimport cannot recursively schedule itself.
    public static class ModelImportRules
    {
        public static void ConfigureTextures(bool force=false)
        {
            if(!Directory.Exists("Assets/SectorCrest/Art"))return;
            foreach(string name in Directory.GetFiles("Assets/SectorCrest/Art","*.png",SearchOption.AllDirectories))
            {
                string path=name.Replace('\\','/');
                var t=AssetImporter.GetAtPath(path) as TextureImporter;if(!t)continue;
                var type=path.EndsWith("normal.png")?TextureImporterType.NormalMap:TextureImporterType.Default;
                bool srgb=type!=TextureImporterType.NormalMap && !path.EndsWith("metallic.png") && !path.EndsWith("metalrough.png");
                bool changed=t.textureShape!=TextureImporterShape.Texture2D || t.textureType!=type || t.sRGBTexture!=srgb || t.maxTextureSize!=2048;
                if(changed)
                {
                    t.textureType=type;t.textureShape=TextureImporterShape.Texture2D;
                    t.sRGBTexture=srgb;t.maxTextureSize=2048;
                    AssetDatabase.WriteImportSettingsIfDirty(path);
                }
                if(changed || force)AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            }
        }
        public static void ConfigureModel(string path)
        {
            var m=AssetImporter.GetAtPath(path) as ModelImporter;
            if(!m)throw new InvalidOperationException("Not an imported FBX: "+path);
            string ranges=Path.Combine(Path.GetDirectoryName(path),"clips.json");
            var clips=JsonUtility.FromJson<ClipRanges>(File.ReadAllText(ranges)).clips.Select(c=>new ModelImporterClipAnimation
            {
                name=c.name,firstFrame=c.firstFrame,lastFrame=c.lastFrame,
                loopTime=c.name=="Walking" || c.name=="Running" || c.name=="Sector_Idle" || c.name=="Sector_Crawl" || c.name=="Sector_Ladder" || c.name=="Idle",
                wrapMode=c.name=="Walking" || c.name=="Running" || c.name.Contains("Idle")?WrapMode.Loop:WrapMode.ClampForever,
                lockRootHeightY=true,lockRootPositionXZ=true,lockRootRotation=true
            }).ToArray();
            var previous=m.clipAnimations;
            bool same=previous.Length==clips.Length;
            if(same)for(int i=0;i<clips.Length;i++)
            {
                var a=previous[i];var b=clips[i];
                if(a.name!=b.name || a.firstFrame!=b.firstFrame || a.lastFrame!=b.lastFrame || a.loopTime!=b.loopTime || a.wrapMode!=b.wrapMode || !a.lockRootHeightY || !a.lockRootPositionXZ || !a.lockRootRotation){same=false;break;}
            }
            bool changed=!same || m.animationType!=ModelImporterAnimationType.Legacy || !m.importAnimation || m.globalScale!=1 || !m.useFileScale || m.importCameras || m.importLights || m.materialImportMode!=ModelImporterMaterialImportMode.None;
            if(changed)
            {
                m.animationType=ModelImporterAnimationType.Legacy;m.importAnimation=true;m.globalScale=1;m.useFileScale=true;
                m.importCameras=false;m.importLights=false;
                // URP materials are assigned explicitly by ModelsUpgrade; do not generate FBX materials.
                m.materialImportMode=ModelImporterMaterialImportMode.None;
                if(!same)m.clipAnimations=clips;
                AssetDatabase.WriteImportSettingsIfDirty(path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            }
        }
        [MenuItem("Tools/Sector Crest/6 - Repair model import and materials")]
        public static void Repair()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            ConfigureTextures(true);
            foreach(var id in AssetDatabase.FindAssets("t:Material",new[]{"Assets/SectorCrest/Art"}))
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));if(!material)continue;
                ClearInvalidTextures(material);
            }
            ModelsUpgrade.Apply();
            Debug.Log("Sector Crest: 2D textures repaired, FBX material generation disabled, model prefabs rebuilt. Clear old Console messages and test Play.");
        }
        public static void ClearInvalidTextures(Material material)
        {
            foreach(string slot in new[]{"_MainTex","_BaseMap","_BumpMap","_MetallicGlossMap","_EmissionMap","_OcclusionMap","_SpecGlossMap"})
            {
                if(!material.HasProperty(slot))continue;
                var texture=material.GetTexture(slot);
                if(texture && texture.dimension!=UnityEngine.Rendering.TextureDimension.Tex2D)
                {material.SetTexture(slot,null);EditorUtility.SetDirty(material);}
            }
        }
    }
}

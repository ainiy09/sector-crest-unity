using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame.Editor
{
    public static class CrestArsenalImporter
    {
        const string Art="Assets/SectorCrest/FullGame/ArsenalArt/";
        const string Output="Assets/SectorCrest/FullGame/Resources/SectorCrest/FullGame/Arsenal/";
        const string Remote="https://media.githubusercontent.com/media/ainiy09/sector-crest-unity/";
        const string Commit="a5749378a79c1fc9a466db97a389f3f5d58d2bb3";
        const string Menu="Tools/Sector Crest/Arsenal - Import 12 weapons";
        static bool busy;
        sealed class Entry
        {
            public string id,dir,stem,shape;
            public float length;
            public string[] hashes;
            public Entry(string key,string folder,string file,float size,string bits,params string[] sums)
            {id=key;dir=folder;stem=file;length=size;shape=bits;hashes=sums;}
        }
        static readonly Entry[] entries={
            new Entry("vihr","вихрь","Meshy_AI_fps_heavy_minigun_20261214_texture",0.7900f,"00000011110000000000001110000000000000011000000000000111110000000000011111000000000000111100000000000011110000000000011111100000000001111110000000000111110000000000001111000000000000011110000000000111111000000000011111100000000001111100000000000111110000000000001111000000000000111100000000000001100000000000000110000000","5bf9f96f40e1f0463c3d78702eb5e6d7e5e5550955cad82352c08236ad6762d5","065d5b0d2c0f1f0d5849b74f9821f5d66e80ff6e65e8186bdc00195fc4a52ab0","cbdc398c26e9bf0e86b4880e25a912315e58e72a2c7d4d4bbf41e59bad2e4e30","78040004959a105af5bab38407f735f084043a32f2ee7aaaccc95f0de1a10cd7","a5cd85145d856d4db3dad6cb8789a2e28815d386485fbd359a420590b4993952"),
            new Entry("granit","гранит","Meshy_AI_fps_drum_launcher_20261214_texture",0.6900f,"00000011110000000000001111000000000000000000000000000000110000000000000011000000000001101100000000000111110000000000001111000000000000011100000000000011111000000000001111100000000001111110000000000000011000000000011111100000000001111100000000000011110000000000001111000000000000111100000000000011110000000000001111000000","9a436dbb344826edf2a7356495b3fca374b8815738bf66d9b55a1ee9784f8dcc","55f8029a6d6d19e4f4559974b8beac50981578b2e952d3c89c85cd104f291ce8","4a8930a904e8d6d2f64dea02682403b42850723d4bb13288b360ada6c0b2b1eb","a648395a88145aba4e2cb0b0ac817f311867a60e22192a1fc536f013b0c449aa","3a64368ca8ab48c3467d54808a8b8acd99f0c90b6433529e0f5fed966f9b28c8"),
            new Entry("grozovoy-kontur","грозовой контур","Meshy_AI_fps_energy_claw_gun_20261214_texture",0.7300f,"00000011110000000000001111000000000000001100000000000010110000000000011111000000000000111110000000000001111000000000000111100000000000111110000000000011111000000000001111000000000000111100000000000001110000000000000111000000000000011100000000000011111000000000001111100000000000000000000000000001110000000000000111000000","dacc83c337093037a4623e8ddb43ce7143332b795dd913e0e53150786b1ae772","f741690cf93baabc4d4b1f4690e75d0d2284dae7c1e5af5ae1759bec7b3230bd","f598e38b459d21fadcde818f71e13a78151de14cb2d3847f7f80ed96d199cb5c","8811228a67cec8ae2a784f5e92a408cc8f8a4b8e3481b852e6f0f5bab0a6cbcb","66c87968ba60272c51344f6dfb0b5be63084019589c792c0a7919de0af6f4e5e"),
            new Entry("grom","гром","Meshy_AI_fps_double_shotgun_20261214_texture",0.7600f,"00000010010000000000001111000000000000111100000000000000100000000000011111000000000001111100000000000111110000000000000111100000000000011110000000000001111000000000000111100000000000011110000000000001111000000000000111100000000000011100000000000001111000000000000111100000000000011110000000000001111000000000000111100000","b22445b65afb812f0aca700c68d7fe4a78b7eaf8af414d8e43b0f5c7a4044924","dc355d3809c994d51506b07a83ade11c0eb971e1f060eb25cb64c94cbace832f","3c00fb9dd3a469147f5a82febc96f56c730da8e114ae2516157c5567f54f8aa4","976a274f352984ad2255247e6c6d2052b13d83a5c3bd7c62b7e6a4dd5d3d31c8","87163898559ea03da9ee4aa2e6d98bd4b967f47d3a763ed0873fc0cbfc0a4807"),
            new Entry("impuls","импульс","Meshy_AI_fps_assault_rifle_20261214_texture",0.7500f,"00000011110000000000001111000000000000111000000000000000110000000000000011000000000000111100000000000111110000000000001111100000000000011110000000000101111000000000010101000000000001111100000000000000110000000000000111000000000000011100000000000001110000000000000111000000000000001100000000000000110000000000000011000000","3df25acc3946ef5a8a994d83e32c746ade98dcd857f6f31d6e0c5e3d585c6753","71e107b7bd1acf4bd6974e5ae19635762fc52eb4e70a38a9a241499f5e030404","147d9010f31dfe9acb5c508637d2367bf2a479a78a44e189c28b515917035235","4d10627df19fd3bf58cf69febb14af74d8c19313604d4450aeeef460769c64e6","c1ca810fb6f41cfc86bcaf03989659aa4f67b342be31105552ae91aa20594edf"),
            new Entry("iskra","искра","Meshy_AI_fps_scifi_pistol_20261214_texture",0.3240f,"00011100001110000011111001111100000111110111010000101111111111000011101111101100001110010111110000111111111111000000011111111000000000111111000000000011111110000000000111110000000000101000000000000011111000000000000111111000000000000111100000000001111000000000000111101000000000011011110000000001111111000000000011111000","998207a7e361d731f0ff85637e9d8063e16364c25913b8e3fda4a7959f55e0ee","abb2838bcf75b0bd29bccf68700263dd4afa707dfb98059407dec5df27edc55d","6429f88ca069df9fb029b2df698be3819f339e9633228c16e8af2aa5aa288311","d4c5dfe2b51bdbe1f6e6157aed1cffc664cb5f91b88eb72bc8276fa2061d0671","c9c1013635ab186377977e373b6595edad122352b2b03e1808a9fbf30f467c2c"),
            new Entry("kriostaz","криостаз","Meshy_AI_fps_cryo_rifle_20261214_texture",0.7200f,"00000011110000000000001111000000000000001100000000000000110000000000011011000000000001111100000000000011111000000000001111100000000000111110000000000011100000000000001111000000000000111100000000000001111000000000001111100000000000111110000000000011110000000000001111000000000000011100000000000001110000000000000111000000","0142f5660084f2a58e32f27de494e375c1728296da5aeda807f41dea79036e58","0c4b9003681915092e109dbeec8caa989129019b4f9641dd8dfccc5f0f417de0","9e4ab94b643ca1ccbd6048caf5997a6410c7c4128c48a506a6ad6e365bf7b79a","49baaf1843665412eb19765b4c74ee44134fa1f4ad8e81869c3056d136fc996d","d946d3f98a558371a9668715e53f05fd25584f61a424c2b58617fc5572da80c2"),
            new Entry("peklo","пекло","Meshy_AI_fps_burner_rifle_20261214_texture",0.7550f,"00000011110000000000001111000000000000001100000000000011100000000000001111000000000000111100000000000001110000000000011111100000000000111110000000000111110000000000011111000000000000111110000000000011111000000000000111100000000000011100000000000001110000000000000111000000000000011100000000000001110000000000000111000000","819afd15542742f8f41b884b4344a4c5454b68c47a200f9cad90c1ef6448002c","5967725433806224061e447f3e3022f8574b4204894faba11396a771035434c8","a19a3d1d70c3f4b1a2fa637ad14554cfd141e684d6994cb4b49a5316eadec543","f5dd3426887c1eae7a9a0c31434d5f8dfcd6b0ad18a582c4bdbfc270389cd0bd","57c3a2185064bc7fd2812a728d95813e6f78ee8b3d5c917566c428f72917f020"),
            new Entry("plazmator","плазматор","Meshy_AI_fps_plasma_cannon_20261214_texture",0.7250f,"00000011110000000000001111000000000000001100000000000110110000000000011111000000000000111100000000000001111000000000001111100000000001111110000000000111111000000000001111100000000000111110000000000011110000000000001111000000000000000100000000000000110000000000001111000000000000111100000000000001110000000000000111000000","085d832e0d71a8f53218ab9fa2d3320c33e4013b3f3af95f6026c6b5d0696413","a7f5ad4d8a56d73f2032828539ccc01783db247092d7bcec0f462d8176c9bdf8","ac97e08371141afe32b7782698baac1d2d724573dd596cf708264010f6cca78c","dc4a5bd2934273f48949f309ad28ca04dcc17dc813138bad3468e2c19c4b22ab","16405bb9e52329f68c9dbc70b1bb08364d0c12988554802d526586dac783546c"),
            new Entry("razlom","разлом","Meshy_AI_fps_heavy_coilgun_20261214_texture",0.7950f,"00000011111000000000001111100000000000010110000000000011011000000000011001100000000001101110000000000110110000000000011111000000000001111110000000000011111000000000001111100000000000111110000000000001111000000000001111000000000000011100000000000001110000000000000111000000000000011100000000000001110000000000000111000000","8dbc3a9bcac9d48a485b68c717ce608bfbc627b86a07c0ae07bc43d72e1f63d9","4921ff826f9dc2b183489a03f6d4e314686294a7adcb37f4637881dab620c421","828612f92ed41cf23b720cc3e009d653eaf6b9b125c304a3dbf686b704cec53a","55abad10b0c734f7b2facbb65fb9c7b75d4ee53332233d91f93c09b313aad9e3","609f751a8fa9a094a92b49936ddca84c3cdcba5b2eab658590a7641c859f07df"),
            new Entry("relsa","рельса","Meshy_AI_fps_railgun_sniper_20261214_texture",0.8650f,"00000001110000000000000111000000000000111100000000000011110000000000001011000000000000111100000000000011110000000000001111000000000000011100000000000001110000000000000111000000000000011100000000000001100000000000000111000000000000000100000000000000100000000000000001000000000000011100000000000001110000000000000111000000","b5f1f5ad7e40c46ee14392a1f4e30117ca89679a79366bd0f317409374b06180","3bd98fa7064180f6c90dc3c76f4a24ec3b9deac45977b130f93a1cdfd7e073ab","53ccc15537bdfb96b8436fa645963643b0262c0bdf2b7e99ab5320fb0e4bcda4","9e47665cd8680579271d50397eb1c7b90939814b459ba512323e51d20d5ec84e","97477a4d5f555c3cbb4b38337c35b8d69375a36b06cd913c44369c111f0982ff"),
            new Entry("shmel","шмель","Meshy_AI_fps_compact_smg_20261214_texture",0.5700f,"00000011110000000000001111000000000000111000000000000000110000000000000011000000000001111110000000000111111000000000001111000000000000011110000000000011111000000000111111110000000011011111000000000101111000000000011111100000000001111110000000000001111000000000000111100000000000011110000000000000110000000000000011000000","1296d0738cbf5fcbd4a4ad5797f66209523393c7096115c53644609b8a44c4b3","40ccf34964f58d8def79ac04228dc4e215d6445625d98f3d69c0ba5249cf2a63","4407a947e649de503b12a8ebdf5734714cf53c0ce8a36c7d1b9faa0cdd9c5ffb","818942f97b59ae0f9ed8ac74f4146679ec839014035c6ee0b991790fb4116c1e","89bc114b60e1649375c626499c7eb2a93f724c1de25901207d34c8dc399b6439"),
        };
        static readonly string[] suffixes={".fbx",".png","_normal.png","_metallic.png","_roughness.png"};
        static bool Valid(string path,string hash)
        {
            if(!File.Exists(path) || new FileInfo(path).Length<256)return false;
            using(var file=File.OpenRead(path))
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant()==hash;
        }
        static async Task<string> Source(HttpClient client,Entry e,int i)
        {
            string name=e.stem+suffixes[i],sum=e.hashes[i];
            string local=Path.Combine("weapons",e.dir,name);
            if(Valid(local,sum))return local;
            string cache="Library/SectorCrestArsenal/"+sum+suffixes[i];
            if(Valid(cache,sum))return cache;
            string relative="/weapons/"+Uri.EscapeDataString(e.dir)+"/"+Uri.EscapeDataString(name);
            foreach(string revision in new[]{Commit,"main"})
            {
                try
                {
                    byte[] data=await client.GetByteArrayAsync(Remote+revision+relative);
                    File.WriteAllBytes(cache,data);
                    if(Valid(cache,sum))return cache;
                }
                catch(Exception)when(revision==Commit){continue;}
            }
            throw new IOException("Invalid LFS asset "+local);
        }
        [MenuItem(Menu,true)]
        static bool Enabled()=>!busy && !EditorApplication.isPlayingOrWillChangePlaymode;
        [MenuItem(Menu)]
        static async void Install()
        {
            if(!Enabled())return;
            busy=true;
            int done=0;
            try
            {
                var shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader)throw new Exception("URP Lit missing");
                Directory.CreateDirectory("Library/SectorCrestArsenal");
                Directory.CreateDirectory(Output);
                Directory.CreateDirectory(Art);
                AssetDatabase.Refresh();
                using(var client=new HttpClient{Timeout=TimeSpan.FromMinutes(3)})
                {
                    foreach(var e in entries)
                    {
                        if(EditorUtility.DisplayCancelableProgressBar("Sector Crest",e.dir,done/12f))return;
                        var files=await Task.WhenAll(Enumerable.Range(0,5).Select(i=>Source(client,e,i)));
                        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play before importing.");
                        Build(e,files,shader);done++;
                    }
                }
                AssetDatabase.SaveAssets();
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Sector Crest","Готово • 12 моделей. Открой Weapon Lab или SectorCrest.","OK");
            }
            catch(Exception ex)
            {
                Debug.LogException(ex);EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Sector Crest","Импортировано "+done+"/12. "+ex.Message+"\nПроверь Git LFS и доступ к GitHub. После исправления повтори импорт.","OK");
            }
            finally{EditorUtility.ClearProgressBar();busy=false;}
        }
        static Texture2D Decode(string path)
        {
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            if(!t.LoadImage(File.ReadAllBytes(path)))throw new IOException(path);
            return t;
        }
        static void Pack(string metal,string rough,string path)
        {
            var m=Decode(metal);var r=Decode(rough);
            try
            {
                if(m.width!=r.width || m.height!=r.height)throw new Exception("Mask dimensions");
                var pixels=m.GetPixels32();var roughness=r.GetPixels32();
                for(int i=0;i<pixels.Length;i++)
                    pixels[i]=new Color32(pixels[i].r,0,0,(byte)(255-roughness[i].r));
                var mask=new Texture2D(m.width,m.height,TextureFormat.RGBA32,false,true);
                try{mask.SetPixels32(pixels);mask.Apply();File.WriteAllBytes(path,mask.EncodeToPNG());}
                finally{Object.DestroyImmediate(mask);}
            }
            finally{Object.DestroyImmediate(m);Object.DestroyImmediate(r);}
        }
        static Texture2D Map(string path,bool normal,bool color)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=color;importer.maxTextureSize=1024;
            importer.alphaIsTransparency=false;importer.mipmapEnabled=true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void Build(Entry e,string[] files,Shader shader)
        {
            string prefix=Art+e.id;
            string modelPath=prefix+".fbx";
            File.Copy(files[0],modelPath,true);
            File.Copy(files[1],prefix+".png",true);
            File.Copy(files[2],prefix+"_normal.png",true);
            Pack(files[3],files[4],prefix+"_mask.png");
            AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(modelPath);
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;
            importer.isReadable=true;importer.SaveAndReimport();
            var color=Map(prefix+".png",false,true);
            var normal=Map(prefix+"_normal.png",true,false);
            var mask=Map(prefix+"_mask.png",false,false);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(prefix+".mat");
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,prefix+".mat");}
            mat.shader=shader;mat.SetTexture("_BaseMap",color);mat.SetTexture("_BumpMap",normal);
            mat.SetTexture("_MetallicGlossMap",mask);mat.SetFloat("_Smoothness",1);
            mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(mat);
            var root=new GameObject(e.id);
            try
            {
                var frame=new GameObject("WeaponMesh").transform;frame.SetParent(root.transform,false);
                var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath),frame,false);
                var filter=model.GetComponentInChildren<MeshFilter>(true);
                if(!filter || !filter.sharedMesh)throw new Exception(e.id+" mesh missing");
                var render=filter.GetComponent<MeshRenderer>();
                render.sharedMaterials=Enumerable.Repeat(mat,filter.sharedMesh.subMeshCount).ToArray();
                var points=filter.sharedMesh.vertices;
                for(int i=0;i<points.Length;i++)points[i]=filter.transform.TransformPoint(points[i]);
                var bounds=new Bounds(points[0],Vector3.zero);
                foreach(var v in points)bounds.Encapsulate(v);
                float size=bounds.size.x;
                if(size<=0 || size<bounds.size.z || size<bounds.size.y)throw new Exception(e.id+" unexpected FBX axes");
                int[] scores=new int[2];
                for(int side=0;side<2;side++)
                {
                    bool[] covered=new bool[320];
                    foreach(var pt in points)
                    {
                        var v=(pt-bounds.center)/size;
                        int x=Mathf.Clamp((int)((.5f+(side==0?v.x:-v.x))*20),0,19);
                        int y=Mathf.Clamp((int)((.5f+v.y)*16),0,15);
                        covered[x*16+y]=true;
                    }
                    for(int i=0;i<320;i++)if(covered[i]!=(e.shape[i]=='1'))scores[side]++;
                }
                if(Math.Min(scores[0],scores[1])>25 || scores[0]==scores[1])throw new Exception(e.id+" silhouette mismatch");
                float sign=scores[0]<scores[1]?1:-1;
                frame.localRotation=Quaternion.Euler(0,-90*sign,0);
                frame.localScale=Vector3.one*(e.length/size);
                frame.localPosition=frame.localRotation*(-bounds.center*(e.length/size));
                Vector3 tip=Vector3.zero;int count=0;
                foreach(var pt in points)if((pt.x-bounds.center.x)*sign>.48f*size){tip+=pt;count++;}
                var muzzle=new GameObject("Muzzle").transform;muzzle.SetParent(frame,false);
                muzzle.localPosition=tip/Math.Max(1,count);
                PrefabUtility.SaveAsPrefabAsset(root,Output+e.id+".prefab",out bool success);
                if(!success)throw new IOException(e.id+" prefab");
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}

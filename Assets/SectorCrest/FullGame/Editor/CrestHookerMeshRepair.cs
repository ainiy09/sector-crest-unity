using UnityEngine;
using UnityEditor;
using System.IO;
using System.Text;
using System.Security.Cryptography;

namespace SectorCrest.FullGame.Editor {
    public static class CrestHookerMeshRepair {
        const string Model = "Assets/SectorCrest/HookerKit/Models/Hooker_Animated.glb";
        const string Original = "7d7426fa5447e54c9e22a4ec41e4c8e8ef64e621b22baf9fe1505e1b6738c5f1";
        const string Fixed = "a29646c63282fb5b18bb3381750cb6474cb1bedcc8cdc870f98d647b3dd61fac";
        static string Hash(byte[] bytes) {
            using(var h=SHA256.Create())
                return System.BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        static byte[] Split(byte[] input) {
            int length=System.BitConverter.ToInt32(input,12);
            string json=Encoding.UTF8.GetString(input,20,length);
            json = json.Replace("\"meshes\":[{\"name\":\"Mesh_0\",\"primitives\":[{\"attributes\":{\"POSITION\":0,\"NORMAL\":1,\"TEXCOORD_0\":2,\"JOINTS_0\":11,\"WEIGHTS_0\":12},\"indices\":10,\"material\":0},{\"attributes\":{\"POSITION\":13,\"NORMAL\":14,\"TEXCOORD_0\":15,\"JOINTS_0\":16,\"WEIGHTS_0\":17},\"indices\":18,\"material\":1}]}]", "\"meshes\":[{\"name\":\"Mesh_0\",\"primitives\":[{\"attributes\":{\"POSITION\":0,\"NORMAL\":1,\"TEXCOORD_0\":2,\"JOINTS_0\":11,\"WEIGHTS_0\":12},\"indices\":10,\"material\":0}]},{\"name\":\"HookSocketMetal\",\"primitives\":[{\"attributes\":{\"POSITION\":13,\"NORMAL\":14,\"TEXCOORD_0\":15,\"JOINTS_0\":16,\"WEIGHTS_0\":17},\"indices\":18,\"material\":1}]}]");
            json = json.Replace("\"children\":[68,67]", "\"children\":[68,67,71]");
            json = json.Replace("\"name\":\"HookerSocket\",\"translation\":[0.05402202824234581,0.3432122918691797,-0.10277973437221477],\"rotation\":[0.7252028039849971,0.4447097927837067,0.34160726746219844,-0.39952292563954395]}", "\"name\":\"HookerSocket\",\"translation\":[0.05402202824234581,0.3432122918691797,-0.10277973437221477],\"rotation\":[0.7252028039849971,0.4447097927837067,0.34160726746219844,-0.39952292563954395]},{\"mesh\":1,\"name\":\"HookSocketMetal\",\"skin\":0}");

            while((Encoding.UTF8.GetByteCount(json)&3)!=0) json+=" ";
            var chunk=Encoding.UTF8.GetBytes(json);
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)){
                w.Write(input,0,8);
                w.Write(input.Length-length+chunk.Length);
                w.Write(chunk.Length);
                w.Write(input,16,4);
                w.Write(chunk);
                w.Write(input,20+length,input.Length-20-length);
                return stream.ToArray();
            }
        }
        [MenuItem("Tools/Sector Crest/0.6.9 - Repair Hooker GLB")]
        static void Repair(){
            if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogError("[SC] Stop Play Mode first.");return;}
            if(!File.Exists(Model)){Debug.LogError("[SC] Missing "+Model);return;}
            var bytes=File.ReadAllBytes(Model);
            string hash=Hash(bytes);
            if(hash==Original){
                var output=Split(bytes);
                if(Hash(output)!=Fixed){Debug.LogError("[SC] Output check failed. Original unchanged.");return;}
                string dir=Directory.CreateDirectory("SectorCrestBackups").FullName;
                string backup=Path.Combine(dir,"Hooker_"+System.Guid.NewGuid().ToString("N")+".glb.bak");
                string temp=Path.GetFullPath(Model)+".tmp";
                using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)) fs.Write(output,0,output.Length);
                File.Replace(temp,Path.GetFullPath(Model),backup);
                Debug.Log("[SC] Hooker backup "+backup);
            } else if(hash!=Fixed){
                Debug.LogError("[SC] Unknown Hooker version, unchanged. SHA256="+hash);
                return;
            }
            AssetDatabase.ImportAsset(Model,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if(!prefab || prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length<2){
                Debug.LogError("[SC] Hooker mesh import incomplete. Check first Console error.");
                return;
            }
            Debug.Log("[SC] Hooker meshes OK. Run 0.6.9 - Import enemies.");
        }
    }
}

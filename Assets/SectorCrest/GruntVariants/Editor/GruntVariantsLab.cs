using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;
namespace SectorCrest.GruntVariants.Editor
{
    internal static class GruntVariantAssets
    {
        public const string Root="Assets/SectorCrest/GruntVariants/";
        public const string Art="Assets/SectorCrest/Art/Overhaul/mobs/";
        public static readonly string[] Names={"grunt-var2","grunt-var3","grunt-var4","grunt-var5"};
        public static readonly Color[] Colors={new Color(.2f,.85f,.95f),new Color(.95f,.25f,.2f),new Color(1f,.70f,.16f),new Color(.2f,1f,.4f),new Color(.95f,.44f,.13f),new Color(.95f,.28f,.8f)};
        [Serializable] public sealed class Profile { public string model;public float height;public Hull[] hulls;public float assignedCoverage;public string sourceSha256,outputSha256; }
        [Serializable] public sealed class Hull { public string bone;public int zone;public int assignedVertices;public bool containsAll;public Vector3[] vertices;public int[] triangles; }
        public static GameObject Model(string key)=>AssetDatabase.LoadAssetAtPath<GameObject>(Art+key+".glb")??AssetDatabase.LoadAllAssetsAtPath(Art+key+".glb").OfType<GameObject>().FirstOrDefault();
        public static AnimationClip[] Clips(string key)=>AssetDatabase.LoadAllAssetsAtPath(Art+key+".glb").OfType<AnimationClip>().Where(c=>c && c.name.StartsWith("SC_",StringComparison.Ordinal) && c.length>.001f).OrderBy(c=>c.name).ToArray();
        public static Profile Read(string key)
        {
            var asset=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"Profiles/"+key+".json");
            if(!asset)throw new FileNotFoundException("Profile missing: "+key);
            var p=JsonUtility.FromJson<Profile>(asset.text);if(p==null || p.hulls==null || p.hulls.Length!=22)throw new InvalidDataException("Invalid profile "+key);
            // Fail closed on a different GLB version, especially after further edits.
            using(var sha=System.Security.Cryptography.SHA256.Create())using(var stream=File.OpenRead(Art+key+".glb")){
                string hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();if(hash!=p.outputSha256)throw new InvalidDataException("Profile source changed: "+key+". Rebuild hulls for this model.");}
            return p;
        }
        static string Normal(string x)=>x.Replace(":","").Replace(" ","").Replace("_","");
        public static Transform Bone(GameObject root,string key)
        {
            var name=Normal(key);var candidates=root.GetComponentsInChildren<Transform>(true).Where(t=>Normal(t.name)==name).ToArray();
            if(candidates.Length!=1)throw new InvalidDataException("Expected exactly one bone "+key+", found "+candidates.Length);
            return candidates[0];
        }
        // glTFast mirrors X from right-handed glTF data; reversing winding preserves normals.
        public static Mesh BuildMesh(Hull h,bool wire)
        {
            var vs=h.vertices.Select(v=>new Vector3(-v.x,v.y,v.z)).ToArray();int[] indices=(int[])h.triangles.Clone();
            for(int i=0;i<indices.Length;i+=3){int j=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=j;}
            var m=new Mesh{name="Grunt_"+h.bone.Replace(':','_')};m.vertices=vs;
            if(wire){var edges=new HashSet<(int,int)>();int[] a=new int[3];for(int i=0;i<indices.Length;i+=3){a[0]=indices[i];a[1]=indices[i+1];a[2]=indices[i+2];for(int j=0;j<3;j++){int x=a[j],y=a[(j+1)%3];edges.Add(x<y?(x,y):(y,x));}}
                m.SetIndices(edges.SelectMany(e=>new[]{e.Item1,e.Item2}).ToArray(),MeshTopology.Lines,0);
            }else{m.triangles=indices;m.RecalculateNormals();}m.RecalculateBounds();return m;
        }
        static void Editable(){if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)throw new InvalidOperationException("Останови Play и дождись импорта.");}
        public static void Validate(string key)
        {
            var g=Model(key);if(!g || g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length==0)throw new InvalidOperationException("GLB не импортирован: "+key);
            var clips=Clips(key);if(clips.Length!=22)throw new InvalidDataException(key+": expected 22 SC_ clips, found "+clips.Length);
            var p=Read(key);foreach(var h in p.hulls){Bone(g,h.bone);if(h.triangles.Length/3>255)throw new InvalidDataException("PhysX convex hull over 255 triangles: "+h.bone);}
        }
        [MenuItem("Tools/Sector Crest/Grunt Variants - Build collider lab prefabs")]
        static void BuildPrefabs()
        {
            Editable();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);foreach(var key in Names)Validate(key);
            string dir=Root+"Generated/";Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            foreach(var key in Names)
            {
                var root=new GameObject(key+"-Lab");
                try{
                    var inst=(GameObject)PrefabUtility.InstantiatePrefab(Model(key));inst.transform.SetParent(root.transform,false);inst.name="Model";
                    foreach(var a in inst.GetComponentsInChildren<Animator>(true)){a.enabled=false;a.applyRootMotion=false;}
                    foreach(var a in inst.GetComponentsInChildren<Animation>(true))a.enabled=false;
                    var profile=Read(key);inst.transform.localScale=Vector3.one*(1.75f/profile.height); // separate lab capsule, base game already fits actor.Height
                    var capsule=root.AddComponent<CapsuleCollider>();capsule.height=1.75f;capsule.radius=.35f;capsule.center=Vector3.up*.875f;
                    var rigid=root.AddComponent<Rigidbody>();rigid.isKinematic=true;rigid.useGravity=false;
                    foreach(var h in profile.hulls)
                    {
                        var tr=Bone(inst,h.bone);var child=new GameObject("Zone_"+h.zone+"_"+h.bone.Replace(':','_'));child.layer=2;child.transform.SetParent(tr,false);
                        var built=BuildMesh(h,false);string path=dir+key+"_"+h.bone.Replace(':','_')+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if(mesh){EditorUtility.CopySerialized(built,mesh);Object.DestroyImmediate(built);EditorUtility.SetDirty(mesh);}else{AssetDatabase.CreateAsset(built,path);mesh=built;}
                        var hit=child.AddComponent<MeshCollider>();hit.sharedMesh=mesh;hit.convex=true;hit.isTrigger=true;
                        var zone=child.AddComponent<GruntVariantHitZone>();zone.zone=h.zone;zone.sourceBone=h.bone;zone.sourceVertexCount=h.assignedVertices;
                    }
                    string dst=dir+key+"-Lab.prefab";PrefabUtility.SaveAsPrefabAsset(root,dst);
                }finally{Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("Grunt lab: 4 prefabs / 88 true bone-local convex triggers, separate capsule per model. Not connected to FullGame.");
        }
    }
    public sealed class GruntVariantsLab : EditorWindow
    {
        [MenuItem("Tools/Sector Crest/Grunt Variants - Preview clips and hitboxes")]
        static void Open()=>GetWindow<GruntVariantsLab>("Grunt Variants");
        PreviewRenderUtility preview;GameObject inst;AnimationClip[] clips;int modelIndex,clipIndex;float t,speed=1,orbit=25,elevation=12,zoom=1;bool play,wire=true;double last;
        readonly List<GameObject> overlays=new List<GameObject>();readonly List<Mesh> meshes=new List<Mesh>();readonly List<Material> materials=new List<Material>();
        Bounds bounds;
        void OnEnable(){last=EditorApplication.timeSinceStartup;EditorApplication.update+=Tick;Load();}
        void OnDisable(){EditorApplication.update-=Tick;Clean();}
        void Clean(){if(preview!=null){preview.Cleanup();preview=null;}inst=null;overlays.Clear();foreach(var m in meshes)if(m)DestroyImmediate(m);meshes.Clear();foreach(var m in materials)if(m)DestroyImmediate(m);materials.Clear();}
        void Load()
        {
            Clean();clips=Array.Empty<AnimationClip>();clipIndex=0;t=0;play=false;string key=GruntVariantAssets.Names[modelIndex];
            try{
                GruntVariantAssets.Validate(key);clips=GruntVariantAssets.Clips(key);preview=new PreviewRenderUtility();inst=preview.InstantiatePrefabInScene(GruntVariantAssets.Model(key));
                foreach(var a in inst.GetComponentsInChildren<Animator>(true))a.enabled=false;foreach(var a in inst.GetComponentsInChildren<Animation>(true))a.enabled=false;
                var visible=inst.GetComponentsInChildren<Renderer>(true);if(visible.Length==0)throw new InvalidOperationException("No renderers");bounds=visible[0].bounds;foreach(var r in visible)bounds.Encapsulate(r.bounds);
                var p=GruntVariantAssets.Read(key);Shader shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")??Shader.Find("Hidden/Internal-Colored");if(!shader)throw new InvalidOperationException("Unlit shader not available");
                foreach(var h in p.hulls){var go=new GameObject("Wire_"+h.bone);go.transform.SetParent(GruntVariantAssets.Bone(inst,h.bone),false);var mf=go.AddComponent<MeshFilter>();var m=GruntVariantAssets.BuildMesh(h,true);mf.sharedMesh=m;meshes.Add(m);var mat=new Material(shader);Color c=GruntVariantAssets.Colors[Mathf.Clamp(h.zone,0,5)];if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",c);if(mat.HasProperty("_Color"))mat.SetColor("_Color",c);var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;materials.Add(mat);overlays.Add(go);}
            }catch(Exception e){Debug.LogError(e.Message);Clean();}
        }
        void Tick(){double now=EditorApplication.timeSinceStartup;float dt=(float)Math.Min(.1,now-last);last=now;if(play && clips!=null && clips.Length>0){t=Mathf.Repeat(t+dt*speed,clips[clipIndex].length);Repaint();}}
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Лаборатория внешности обычного grunt: точное совпадение клипов и модели. Цветные оболочки — проверочные хитбоксы, не игровая коллизия. В FullGame зоны определяются CrestAnatomy по фактической поверхности.",MessageType.Info);
            int k=EditorGUILayout.Popup("Модель",modelIndex,GruntVariantAssets.Names);if(k!=modelIndex){modelIndex=k;Load();}
            if(!inst || clips==null || clips.Length==0){if(GUILayout.Button("Повторить после импорта"))Load();return;}
            int ci=EditorGUILayout.Popup("Клип",clipIndex,clips.Select(c=>c.name).ToArray());if(ci!=clipIndex){clipIndex=ci;t=0f;}var clip=clips[clipIndex];
            using(new EditorGUILayout.HorizontalScope()){play=GUILayout.Toggle(play,"Play",EditorStyles.miniButton);if(GUILayout.Button("0")){t=0;play=false;}if(GUILayout.Button("50%")){t=clip.length*.5f;play=false;}if(GUILayout.Button("100%")){t=clip.length;play=false;}wire=GUILayout.Toggle(wire,"Хитбоксы",EditorStyles.miniButton);}
            t=EditorGUILayout.Slider("Время",t,0,clip.length);speed=EditorGUILayout.Slider("Скорость",speed,.1f,2);orbit=EditorGUILayout.Slider("Поворот",orbit,-180,180);elevation=EditorGUILayout.Slider("Наклон",elevation,-35,75);zoom=EditorGUILayout.Slider("Масштаб",zoom,.65f,3);
            Rect r=GUILayoutUtility.GetRect(200,10000,220,10000);if(Event.current.type!=EventType.Repaint || preview==null)return;
            clip.SampleAnimation(inst,t);foreach(var sk in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))sk.updateWhenOffscreen=true;foreach(var o in overlays)o.SetActive(wire);
            Quaternion rot=Quaternion.Euler(elevation,orbit,0);var cam=preview.camera;cam.clearFlags=CameraClearFlags.Color;cam.backgroundColor=new Color(.095f,.12f,.15f);cam.fieldOfView=35;float size=Mathf.Max(.08f,bounds.size.magnitude);cam.transform.rotation=rot;cam.transform.position=bounds.center-rot*Vector3.forward*size*1.6f/zoom;cam.nearClipPlane=.001f;cam.farClipPlane=size*20+5;preview.lights[0].intensity=1.3f;preview.lights[0].transform.rotation=Quaternion.Euler(35,40,0);preview.lights[1].intensity=.8f;preview.ambientColor=new Color(.52f,.52f,.56f);preview.BeginPreview(r,GUIStyle.none);preview.Render(true);GUI.DrawTexture(r,preview.EndPreview(),ScaleMode.StretchToFill,false);
        }
    }
}

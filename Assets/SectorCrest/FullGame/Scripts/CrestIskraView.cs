using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace SectorCrest.FullGame
{
    // Camera-space art exported from the approved Blender preview. No simulation or network state.
    internal sealed class CrestIskraView
    {
        internal const string Path="SectorCrest/IskraV4/";
        readonly GameObject instance;
        readonly AnimationClip clip;
        readonly Transform[] nodes;
        readonly Vector3[] fromPosition,fromScale;
        readonly Quaternion[] fromRotation;
        readonly Transform mount;
        readonly Transform oldMagazine,newMagazine,leftHand,leftIndex;
        readonly Renderer[] oldMagazineRenderers,newMagazineRenderers;
        readonly System.Collections.Generic.Dictionary<Renderer,Vector3> insertScales=new System.Collections.Generic.Dictionary<Renderer,Vector3>();
        Transform[] seatedNodes;
        Vector3[] seatedPositions,seatedScales;
        Quaternion[] seatedRotations;
        readonly Camera camera;
        int mode=-1;
        float blend=1, shotAt=-100, reloadAt, sprintAt;
        bool shotAimed;
        public GameObject Model=>instance;
        public Transform Muzzle {get;}
        public bool Ready=>instance && clip && Muzzle;
        CrestIskraView(GameObject go,AnimationClip take,Transform parent,Camera cam)
        {
            instance=go;clip=take;mount=parent;camera=cam;
            nodes=go.GetComponentsInChildren<Transform>(true);
            fromPosition=new Vector3[nodes.Length];fromScale=new Vector3[nodes.Length];fromRotation=new Quaternion[nodes.Length];
            foreach(var t in nodes)
            {
                if(t.name=="IskraVisualMuzzle")Muzzle=t;
                var name=t.name.Replace(" ","").Replace("_","").ToLowerInvariant();
                if(name=="oldmagazine")oldMagazine=t;
                if(name=="newmagazine")newMagazine=t;
                if(name=="lefthandpose")leftHand=t;
            }
            if(leftHand) foreach(var t in leftHand.GetComponentsInChildren<Transform>(true)) if(t.name.StartsWith("Bone_008",StringComparison.Ordinal)){leftIndex=t;break;}
            Debug.Log("ISKRA_GLOVE_INDEX_ART "+(leftIndex?leftIndex.name:"missing"));
            if(oldMagazine)oldMagazineRenderers=oldMagazine.GetComponentsInChildren<Renderer>(true);
            if(newMagazine)newMagazineRenderers=newMagazine.GetComponentsInChildren<Renderer>(true);
            foreach(var group in new[]{oldMagazineRenderers,newMagazineRenderers}) if(group!=null) foreach(var r in group) if(r && r.name.Replace(" ","").Replace("_","").ToLowerInvariant().Contains("visualinsert")) insertScales[r]=r.transform.localScale;
        }
        internal static CrestIskraView Create(Transform mount,Camera camera)
        {
            var prefab=Resources.Load<GameObject>(Path+"IskraView");
            AnimationClip take=null;
            foreach(var c in Resources.LoadAll<AnimationClip>(Path+"IskraView"))
                if(c && !c.name.StartsWith("__preview__",StringComparison.Ordinal) && (!take || take.length<c.length))take=c;
            if(!prefab || !take || take.length<5)return null;
            // The FBX importer converts the Blender camera axes to Unity handedness.
            // A stable wrapper, not an animated bone, faces the art towards the game camera.
            var axis=new GameObject("IskraV4 Axis");axis.transform.SetParent(mount,false);axis.transform.localRotation=Quaternion.Euler(0,180,0);
            var go=UnityEngine.Object.Instantiate(prefab,axis.transform,false);go.name="IskraV4_Visual";
            foreach(var a in go.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in go.GetComponentsInChildren<Animation>(true))a.enabled=false;
            var gun=Resources.Load<Material>(Path+"Gun");var hand=Resources.Load<Material>(Path+"Glove");var mag=Resources.Load<Material>(Path+"Magazine");
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m=r is SkinnedMeshRenderer?hand:r.name.IndexOf("visual insert",StringComparison.OrdinalIgnoreCase)>=0||r.name.IndexOf("visual_insert",StringComparison.OrdinalIgnoreCase)>=0?mag:gun;
                if(m){var materials=r.sharedMaterials;for(int n=0;n<materials.Length;n++)materials[n]=m;r.sharedMaterials=materials;}
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.gameObject.layer=mount.gameObject.layer;if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;
            }
            var v=new CrestIskraView(go,take,mount,camera);
            if(!v.Ready){UnityEngine.Object.Destroy(axis);return null;}
            v.Sample(1);
            if(v.oldMagazine && v.newMagazine)
            {
                v.seatedNodes=v.oldMagazine.GetComponentsInChildren<Transform>(true);
                v.seatedPositions=new Vector3[v.seatedNodes.Length];v.seatedScales=new Vector3[v.seatedNodes.Length];v.seatedRotations=new Quaternion[v.seatedNodes.Length];
                for(int i=0;i<v.seatedNodes.Length;i++){var n=v.seatedNodes[i];v.seatedPositions[i]=n.localPosition;v.seatedRotations[i]=n.localRotation;v.seatedScales[i]=n.localScale;}
                v.Magazines(false,1);
                Debug.Log("ISKRA_MAGAZINE_SEATED_INSERT_HIDDEN "+string.Join(",",System.Array.ConvertAll(v.oldMagazineRenderers,r=>r.name+":"+r.enabled)));
            }
            else Debug.LogWarning("Iskra V4: missing animated magazine roots.");
            if(mount.InverseTransformPoint(v.Muzzle.position).z<=0)
            {Debug.LogWarning("Iskra V4 art has an unexpected orientation; using existing visual.");UnityEngine.Object.Destroy(axis);return null;}
            Debug.Log("ISKRA_V4_RUNTIME_READY "+v.clip.name+" marker="+mount.InverseTransformPoint(v.Muzzle.position));
            return v;
        }
        internal void Sample(float frame)
        {
            clip.SampleAnimation(instance,Mathf.Clamp01((frame-1)/335f)*clip.length);
        }
        bool IsMagazine(Transform t)=>oldMagazine && (t==oldMagazine || t.IsChildOf(oldMagazine)) || newMagazine && (t==newMagazine || t.IsChildOf(newMagazine));
        static void Visible(Renderer[] renderers,bool visible)
        {
            if(renderers!=null)foreach(var r in renderers)if(r)r.enabled=visible;
        }
        static void ShowInsert(Renderer[] renderers,bool visible)
        {
            if(renderers!=null)foreach(var r in renderers)
                if(r && r.name.Replace(" ","").Replace("_","").ToLowerInvariant().Contains("visualinsert"))r.enabled=visible;
        }
        void FadeInsert(Renderer[] group,float amount)
        {
            if(group==null)return; foreach(var r in group) if(r && insertScales.TryGetValue(r,out var scale)){r.enabled=amount>.005f;r.transform.localScale=scale*Mathf.Max(.005f,amount);}
        }
        void Magazines(bool reloading,float frame)
        {
            if(!oldMagazine || !newMagazine)return;
            // Do not blend the replacement prop from a post-reload fire clip into a pre-reload idle clip.
            // Their baked tracks use separate props, but every ordinary pose has exactly one seated prop.
            // Clip is an art storyboard with two props; allow at most one visible magazine.
            // A dropped prop ends before the new prop enters. Once insertion is complete, swap to
            // the exactly seated pose. No crossfade of either prop hierarchy is allowed.
            if(!reloading || frame>=242)
            {
                for(int i=0;i<seatedNodes.Length;i++){var n=seatedNodes[i];n.localPosition=seatedPositions[i];n.localRotation=seatedRotations[i];n.localScale=seatedScales[i];}
                oldMagazine.gameObject.SetActive(true);newMagazine.gameObject.SetActive(false);
                Visible(oldMagazineRenderers,true);Visible(newMagazineRenderers,false);
                // The internal decorative insert is only required as an external reload prop.
                // Keep the original, textured grip plate but hide the protruding proxy when seated.
                ShowInsert(oldMagazineRenderers,false);
            }
            else
            {
                bool drop=frame<205,insert=frame>=211;
                oldMagazine.gameObject.SetActive(drop);newMagazine.gameObject.SetActive(insert);
                Visible(oldMagazineRenderers,drop);Visible(newMagazineRenderers,insert);
                FadeInsert(oldMagazineRenderers,drop?Mathf.SmoothStep(0,1,Mathf.InverseLerp(188,198,frame)):0);
                // Hide the decorative inner proxy before it intersects the visible grip mesh.
                FadeInsert(newMagazineRenderers,insert?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(224,233,frame)):0);
            }
        }
        void Capture()
        {
            for(int i=0;i<nodes.Length;i++){var n=nodes[i];fromPosition[i]=n.localPosition;fromRotation[i]=n.localRotation;fromScale[i]=n.localScale;}
        }
        internal void Fire(bool aim){shotAt=Time.time;shotAimed=aim;}
        internal void Tick(bool live,bool reload,float duration,bool sprint,bool aim)
        {
            if(instance.activeSelf!=live)instance.SetActive(live);
            if(!live)return;
            int state=reload?4:Time.time-shotAt<.20f?(shotAimed?3:2):sprint?1:aim?5:0;
            if(state!=mode)
            {
                Capture();blend=mode<0?1:0;mode=state;
                if(state==4)reloadAt=Time.time;
                if(state==1)sprintAt=Time.time;
            }
            float frame=1;
            switch(state)
            {
                case 1:frame=30+Mathf.Repeat((Time.time-sprintAt)*60,36);break;
                case 2:frame=283+Mathf.Clamp((Time.time-shotAt)*60,0,13);break;
                case 3:frame=126+Mathf.Clamp((Time.time-shotAt)*60,0,13);break;
                case 4:frame=Mathf.Lerp(178,262,Mathf.Clamp01((Time.time-reloadAt)/Mathf.Max(.08f,duration)));break;
                case 5:frame=93;break;
            }
            if(state==4 && oldMagazine && newMagazine){oldMagazine.gameObject.SetActive(true);newMagazine.gameObject.SetActive(true);}
            Sample(frame);
            blend=Mathf.MoveTowards(blend,1,Time.deltaTime/(state==2||state==3?.035f:.11f));
            float k=Mathf.SmoothStep(0,1,blend);
            if(k<1)
                for(int i=0;i<nodes.Length;i++){var n=nodes[i];if(IsMagazine(n))continue;n.localPosition=Vector3.Lerp(fromPosition[i],n.localPosition,k);n.localRotation=Quaternion.Slerp(fromRotation[i],n.localRotation,k);n.localScale=Vector3.Lerp(fromScale[i],n.localScale,k);}
            Magazines(state==4,frame);
            // Correct visible glove overlap in the last frames of this animation only.
            if(state==4 && leftHand) { float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(222,235,frame))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(248,260,frame))); leftHand.position+=(-camera.transform.right*.025f-camera.transform.up*.012f)*w; if(leftIndex) leftIndex.rotation=Quaternion.AngleAxis(-35f*w,camera.transform.forward)*leftIndex.rotation; }
            // Preserve the approved screen composition over the different game-camera FOVs.
            float fov=Mathf.Clamp(Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)/.35f,.7f,2.1f);
            float aspect=Mathf.Clamp(camera.aspect/(16f/9f),.68f,1.35f);
            mount.localPosition=Vector3.zero;mount.localRotation=Quaternion.identity;mount.localScale=new Vector3(fov*aspect,fov,1);
            Muzzle.rotation=camera.transform.rotation; // visual-only output marker
        }
    }
}


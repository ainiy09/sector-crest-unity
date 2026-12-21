using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Obj=UnityEngine.Object;

namespace SectorCrest.FullGame.Editor
{
    internal static class CrestRigBaker
    {
        static readonly string[] core={"Hips","Spine","Head","LeftArm","RightArm","LeftForeArm","RightForeArm","LeftHand","RightHand",
            "LeftUpLeg","RightUpLeg","LeftLeg","RightLeg","LeftFoot","RightFoot"};
        static string Short(Transform t)=>t.name.Replace("mixamorig","").Replace(":","");
        static Transform Driver(GameObject go,bool legacy)
        {
            Component driver=legacy?(Component)go.GetComponentInChildren<Animation>(true):go.GetComponentInChildren<Animator>(true);
            return driver?driver.transform:go.transform;
        }
        static Transform Locate(Transform root,string path)=>path==""?root:root.Find(path);
        static void ValidateSkin(GameObject go)
        {
            var skins=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(!skins.Any(s=>s.sharedMesh && s.bones.Length>0) || skins.Any(s=>s.bones.Any(t=>!t)))
                throw new Exception("Нет привязанного скелета или пропущены кости.");
        }
        internal static void CheckExact(GameObject src,GameObject dst,AnimationClip[] clips)
        {
            ValidateSkin(dst);
            if(clips.Any(c=>c.legacy) && clips.Any(c=>!c.legacy))throw new Exception("Смешаны Legacy и Generic.");
            bool legacy=clips.Any(c=>c.legacy);
            var a=Driver(src,legacy);var b=Driver(dst,legacy);
            var paths=new HashSet<string>();
            foreach(var skin in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach(var bone in skin.bones)if(bone)paths.Add(AnimationUtility.CalculateTransformPath(bone,src.transform));
            foreach(var clip in clips){
                if(clip.humanMotion)throw new Exception("Для Humanoid-клипа выбери перенос.");
                foreach(var binding in AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip))){
                    var old=Locate(a,binding.path);var next=Locate(b,binding.path);
                    if(!old || !next || !next.GetComponent(binding.type))throw new Exception(clip.name+" — нет привязки "+binding.path);
                    if(binding.propertyName.StartsWith("blendShape.")){
                        var skin=next.GetComponent<SkinnedMeshRenderer>();
                        if(!skin || !skin.sharedMesh || skin.sharedMesh.GetBlendShapeIndex(binding.propertyName.Substring(11))<0)
                            throw new Exception("Нет "+binding.propertyName);
                    }
                    paths.Add(AnimationUtility.CalculateTransformPath(old,src.transform));
                }
            }
            if(AnimationUtility.CalculateTransformPath(a,src.transform)!=AnimationUtility.CalculateTransformPath(b,dst.transform))
                throw new Exception("Разное расположение Animation / Animator.");
            if(paths.Count==0)throw new Exception("Не найден исходный скелет.");
            var checkedPaths=new HashSet<string>();
            foreach(string path in paths){
                var old=Locate(src.transform,path);var next=Locate(dst.transform,path);
                if(!old || !next)throw new Exception("Не совпадает путь "+path);
                while(old && next){
                    if(!checkedPaths.Add(AnimationUtility.CalculateTransformPath(old,src.transform)))break;
                    if(Quaternion.Angle(old.localRotation,next.localRotation)>1 ||
                       (old.localScale-next.localScale).magnitude>.005f ||
                       (old!=src.transform && (old.localPosition-next.localPosition).magnitude>Mathf.Max(.0001f,old.localPosition.magnitude*.005f)))
                        throw new Exception("Изменена исходная поза "+old.name+". Проверь режим Humanoid.");
                    if(old==src.transform)break;
                    old=old.parent;next=next.parent;
                }
            }
        }
        internal static void CheckGameplayRig(GameObject src,GameObject dst)
        {
            foreach(var go in new[]{src,dst}){
                ValidateSkin(go);
                var bones=go.GetComponentsInChildren<Transform>(true);
                foreach(var key in core)
                    if(bones.Count(t=>Short(t)==key)!=1)throw new Exception(go.name+" — нужна одна кость "+key+" для хитбоксов и физики.");
            }
        }
        static string HumanName(string key)
        {
            if(key=="Spine1")return "Chest";
            if(key=="Spine2")return "UpperChest";
            foreach(string side in new[]{"Left","Right"}){
                if(key==side+"Arm")return side+"UpperArm";
                if(key==side+"ForeArm")return side+"LowerArm";
                if(key==side+"UpLeg")return side+"UpperLeg";
                if(key==side+"Leg")return side+"LowerLeg";
                if(key==side+"ToeBase")return side+"Toes";
                foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Pinky"})
                    for(int i=1;i<=3;i++)
                        if(key==side+"Hand"+finger+i)return side+(finger=="Pinky"?"Little":finger)+new[]{"","Proximal","Intermediate","Distal"}[i];
            }
            return key;
        }
        static Avatar Build(GameObject go)
        {
            var bones=go.GetComponentsInChildren<Transform>(true);
            var human=new List<HumanBone>();
            var names=HumanTrait.BoneName;
            foreach(var bone in bones){
                string key=HumanName(Short(bone));
                string name=Array.Find(names,n=>n.Replace(" ","")==key);
                if(name==null || human.Any(h=>h.humanName==name))continue;
                human.Add(new HumanBone{boneName=bone.name,humanName=name,limit=new HumanLimit{useDefaultValues=true}});
            }
            var desc=new HumanDescription{
                human=human.ToArray(),skeleton=bones.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),
                armStretch=.05f,legStretch=.05f,upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,hasTranslationDoF=false
            };
            return AvatarBuilder.BuildHumanAvatar(go,desc);
        }
        sealed class Rig:IDisposable
        {
            public GameObject go;
            public Transform root;
            public HumanPoseHandler handler;
            Avatar temporary;
            public Rig(GameObject prefab,Scene scene)
            {
                go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                if(!go)throw new Exception("Нужен prefab или импортированная модель.");
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                foreach(var c in go.GetComponentsInChildren<Animation>(true))c.enabled=false;
                foreach(var c in go.GetComponentsInChildren<Animator>(true))c.enabled=false;
                var animator=go.GetComponentInChildren<Animator>(true);
                root=animator?animator.transform:go.transform;
                Avatar avatar=animator?animator.avatar:null;
                try{
                    if(!avatar || !avatar.isHuman || !avatar.isValid){
                        if(root!=go.transform)throw new Exception("Для вложенного Animator нужен валидный Humanoid Avatar.");
                        temporary=Build(go);avatar=temporary;
                    }
                    if(!avatar || !avatar.isValid || !avatar.isHuman)throw new Exception("Не удалось собрать Humanoid Avatar для "+go.name);
                    handler=new HumanPoseHandler(avatar,root);
                }catch{Dispose();throw;}
            }
            public void Dispose(){handler?.Dispose();if(temporary)Obj.DestroyImmediate(temporary);}
        }
        sealed class Track
        {
            readonly Transform bone;
            readonly string path;
            readonly AnimationCurve[] curves;
            Quaternion previous;
            public Track(Transform t,Transform root)
            {
                bone=t;path=AnimationUtility.CalculateTransformPath(t,root);
                curves=Enumerable.Range(0,Short(t)=="Hips"?7:4).Select(_=>new AnimationCurve()).ToArray();
            }
            public void Sample(float time)
            {
                Quaternion q=bone.localRotation;
                if(Quaternion.Dot(q,previous)<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                previous=q;
                for(int i=0;i<curves.Length;i++){
                    float v=i<4?q[i]:bone.localPosition[i-4];
                    if(float.IsNaN(v) || float.IsInfinity(v))throw new Exception("Некорректная поза "+path);
                    curves[i].AddKey(time,v);
                }
            }
            public void Write(AnimationClip clip){
                for(int i=0;i<curves.Length;i++){
                    var property=(i<4?"m_LocalRotation.":"m_LocalPosition.")+"xyzw"[i%4];
                    AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),property),curves[i]);
                }
            }
        }
        internal static AnimationClip[] Bake(GameObject source,GameObject target,AnimationClip[] clips)
        {
            CheckGameplayRig(source,target);
            var result=new List<AnimationClip>();
            var scene=EditorSceneManager.NewPreviewScene();
            try{
                using(var dst=new Rig(target,scene)){
                    var nodes=dst.root.GetComponentsInChildren<Transform>(true);
                    var names=new HashSet<string>(HumanTrait.BoneName.Select(n=>n.Replace(" ","")));
                    var selected=nodes.Where(t=>t!=dst.root && names.Contains(HumanName(Short(t)))).ToArray();
                    if(!selected.Any(t=>Short(t)=="Hips"))throw new Exception("Hips вне Animator.");
                    foreach(var clip in clips){
                        if(clip.humanMotion || clip.length<=0 || clip.length>120)throw new Exception("Нужен исходный Generic или Legacy клип длиной до 120 с — "+clip.name);
                        if(EditorUtility.DisplayCancelableProgressBar("Humanoid",clip.name,(float)result.Count/clips.Length))throw new OperationCanceledException();
                        using(var src=new Rig(source,scene)){
                            var driver=Driver(src.go,clip.legacy);
                            foreach(var binding in AnimationUtility.GetCurveBindings(clip))
                                if(binding.type==typeof(Transform) && !Locate(driver,binding.path))
                                    throw new Exception(clip.name+" — не найдена исходная кость "+binding.path);
                            var tracks=selected.Select(t=>new Track(t,dst.root)).ToArray();
                            var pose=new HumanPose();
                            var initial=new HumanPose();
                            var destInitial=new HumanPose();
                            src.handler.GetHumanPose(ref initial);
                            dst.handler.GetHumanPose(ref destInitial);
                            var delta=destInitial.bodyPosition-initial.bodyPosition;
                            int count=Mathf.Max(1,Mathf.CeilToInt(clip.length*60));
                            for(int i=0;i<=count;i++){
                                float time=clip.length*((float)i/count);
                                clip.SampleAnimation(driver.gameObject,time);
                                src.handler.GetHumanPose(ref pose);
                                pose.bodyPosition+=delta;
                                dst.handler.SetHumanPose(ref pose);
                                foreach(var t in tracks)t.Sample(time);
                            }
                            var anim=new AnimationClip{name=clip.name,frameRate=60};
                            result.Add(anim);
                            foreach(var t in tracks)t.Write(anim);
                            anim.EnsureQuaternionContinuity();
                            var settings=AnimationUtility.GetAnimationClipSettings(anim);
                            settings.loopTime=AnimationUtility.GetAnimationClipSettings(clip).loopTime;
                            AnimationUtility.SetAnimationClipSettings(anim,settings);
                        }
                    }
                }
                return result.ToArray();
            }catch{foreach(var c in result)Obj.DestroyImmediate(c);throw;}
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}

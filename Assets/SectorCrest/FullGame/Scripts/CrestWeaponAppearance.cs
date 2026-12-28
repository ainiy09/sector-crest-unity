using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public class CrestWeaponAppearance : MonoBehaviour
    {
        CrestPlayer actor;Transform mount;GameObject model;CrestModelAnimation animationPlayer;int selected=-1;bool wasReloading;float shotAt=-10,reloadAt,drawAt;bool emptyReload;Vector3 at;
        CrestReloadMotion motion;
        CrestIskraView importedIskra;
        // Input belongs to the owner player/lab, not to the render rig. Never infer ADS from RMB for an alternate attack.
        bool IskraAim=>WantsAim;
        bool WantsAim=>Owner && Loaded && Live && !Reload && (lab?lab.IsAiming:actor.IsAiming);
        bool IskraSprint
        {
            get
            {
                if(WantsAim)return false;
                if(lab)return lab.speed>5.7f;
                if(actor&&actor.MotionIsCrouching)return false;
                var k=UnityEngine.InputSystem.Keyboard.current;
                return k!=null && Cursor.lockState==CursorLockMode.Locked && k.leftShiftKey.isPressed && (k.wKey.isPressed||k.aKey.isPressed||k.sKey.isPressed||k.dKey.isPressed);
            }
        }
        Transform shotMuzzle,secondMuzzle,reloadPart;
        int barrelPhase;
        Vector3 partHome,partContact;
        Quaternion partRotation;
        bool calibrated, hinged;
        readonly List<Mesh> ownedMotionMeshes=new List<Mesh>();
        // Meshy rig. One instance per side, mirrored outside the skeleton.
        sealed class Arm
        {
            public Transform holder,root;
            readonly Transform[] bones=new Transform[23];
            readonly Quaternion[] bind=new Quaternion[23];
            readonly Vector3[] axes=new Vector3[23];
            readonly Quaternion orientation;
            readonly bool left;
            public bool Valid=>bones[1] && bones[10] && bones[13] && bones[19] && bones[22];
            public Arm(GameObject source,Transform parent,bool mirror)
            {
                left=mirror;
                holder=CrestVisualFactory.Group(parent,mirror?"SupportArm":"TriggerArm",Vector3.zero);
                root=Object.Instantiate(source,holder,false).transform;
                root.gameObject.SetActive(true);
                foreach(var a in root.GetComponentsInChildren<Animator>(true))a.enabled=false;
                foreach(var a in root.GetComponentsInChildren<Animation>(true))a.enabled=false;
                foreach(var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.gameObject.layer=parent.gameObject.layer;
                    if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;
                }
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                    if(t.name.StartsWith("Bone_") && int.TryParse(t.name.Substring(5),out int id) && id>=0 && id<23)bones[id]=t;
                if(!Valid)return;
                Vector3 up=(bones[10].position-bones[19].position).normalized;
                Vector3 forward=(bones[13].position-bones[1].position).normalized;
                var frame=Quaternion.LookRotation(forward,up);
                orientation=Quaternion.Inverse(frame)*root.rotation;
                for(int i=1;i<23;i++)if(bones[i])
                {
                    bind[i]=bones[i].localRotation;
                    axes[i]=bones[i].InverseTransformDirection(frame*(i>=20?Vector3.forward:Vector3.down));
                }
                holder.localScale=new Vector3(mirror?-1:1,1,1);
            }
            // Work in the unmirrored holder frame. The support arm has a negative X scale.
            Vector3 P(Transform t)=>holder.InverseTransformPoint(t.position);
            void Turn(Transform t,Quaternion q)
            {
                var h=holder.rotation;
                t.rotation=h*q*Quaternion.Inverse(h)*t.rotation;
            }
            void Touch(int id,Vector3 point,Vector3 pole,float weight)
            {
                Transform a=bones[id],b=bones[id-1],c=bones[id-2];
                if(!a || !b || !c || weight<=0)return;
                Vector3 start=P(a), delta=holder.InverseTransformPoint(holder.parent.TransformPoint(point))-start;
                float l=(P(b)-start).magnitude,r=(P(c)-P(b)).magnitude;
                if(l<.0001f || r<.0001f || delta.sqrMagnitude<1e-8f)return;
                float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(l-r)+.00001f,(l+r)*.997f);
                Vector3 dir=delta.normalized, bend=Vector3.ProjectOnPlane(pole,dir).normalized;
                if(bend.sqrMagnitude<.1f)return;
                float along=(d*d+l*l-r*r)/(2*d);
                Vector3 knuckle=dir*along+bend*Mathf.Sqrt(Mathf.Max(0,l*l-along*along));
                Turn(a,Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(P(b)-start,knuckle),weight));
                Turn(b,Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(P(c)-P(b),start+dir*d-P(b)),weight));
            }
            public void Pose(Vector3 anchor,float grip,float trigger,float roll,bool pistol,Vector3 rotation,float[] fingers,Fit fit)
            {
                holder.localPosition=anchor;
                holder.localRotation=Quaternion.Euler(rotation);
                holder.localScale=new Vector3(left?-1:1,1,1)*fit.hand;
                root.localRotation=Quaternion.Euler(left?-29:-24,left?-36:-16,0)*orientation;
                root.localPosition=Vector3.zero;
                bones[1].localRotation=bind[1];
                for(int i=8;i<=22;i++)if(bones[i])
                {
                    int segment=(i-8)%3;
                    float curl=segment==2?38:segment==1?56:33;
                    if(i>=20)curl=segment==2?27:16;
                    bones[i].localRotation=bind[i]*Quaternion.AngleAxis(curl*grip*fingers[(i-8)/3],axes[i]);
                }
                var palm=Quaternion.LookRotation(P(bones[13])-P(bones[1]),P(bones[10])-P(bones[19]));
                var desired=left?(pistol?Quaternion.Euler(12,-10,-14):Quaternion.Euler(-5,-8,-83)):Quaternion.Euler(2,-11,-13);
                Turn(bones[1],desired*Quaternion.Euler(0,0,roll)*Quaternion.Inverse(palm));
                root.localPosition-=P(bones[13]);
                if(left)return;
                Vector3 button=fit.trigger-Vector3.forward*(trigger*.008f);
                Vector3 proximal=holder.parent.InverseTransformPoint(bones[10].position);
                Vector3 pad=button+(proximal-button).normalized*(fit.hand*.015f);
                Touch(10,pad,new Vector3(1,.1f,1),Mathf.Clamp01(fingers[0]));
                for(int i=0;i<3;i++)
                {
                    int id=13+3*i;
                    if(!bones[id])continue;
                    Vector3 target=holder.parent.InverseTransformPoint(bones[id].position);
                    target.x=fit.radius*.22f;
                    target.z=fit.front+.009f-(target.y<anchor.y?(anchor.y-target.y)*.28f:0);
                    Touch(id,target,new Vector3(1,0,1),Mathf.Clamp01(fingers[i+1])*.92f);
                }
            }
        }
        Arm right,left;
        Transform supportAnchor,triggerAnchor;
        Vector3 supportRest,triggerRest;
        // Grip sections measured in mount coordinates after ModelFit. +Z points down the barrel.
        sealed class Fit
        {
            public float radius,front,hand;
            public Vector3 trigger;
            public Tuning pose;
            public Fit(float width,float z,float y,float size,Vector3 button,Vector3 support,float scale,Vector3 offset)
            {
                radius=width;front=z;hand=size;trigger=button;
                pose=new Tuning{scale=scale,offset=offset,angles=new Vector3(2,-7,-2),
                    gripRight=new Vector3(width+.014f*size,y,z-.008f*size),gripLeft=support};
            }
            public static Fit For(int id)
            {
                if(CrestVisualFactory.CustomGun(id))
                switch(CrestData.WeaponIds[id])
                {
                    case "vihr":return new Fit(0.0166f,-0.1604f,-0.0608f,1.1600f,new Vector3(0.0080f,-0.0338f,-0.1364f),new Vector3(0.0020f,-0.1284f,0.1462f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "granit":return new Fit(0.0166f,-0.0883f,-0.0614f,1.0600f,new Vector3(0.0080f,-0.0344f,-0.0643f),new Vector3(0.0020f,-0.1004f,0.1276f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "grozovoy-kontur":return new Fit(0.0175f,-0.1555f,-0.0518f,1.1600f,new Vector3(0.0080f,-0.0248f,-0.1315f),new Vector3(0.0020f,-0.0560f,0.1168f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "grom":return new Fit(0.0205f,-0.1338f,-0.0608f,1.1600f,new Vector3(0.0080f,-0.0338f,-0.1098f),new Vector3(0.0020f,-0.0488f,0.1330f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "impuls":return new Fit(0.0158f,-0.0885f,-0.0562f,1.1600f,new Vector3(0.0080f,-0.0292f,-0.0645f),new Vector3(0.0020f,-0.0144f,0.1275f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "iskra":return new Fit(0.0266f,-0.0373f,-0.0476f,1.3800f,new Vector3(0.0080f,-0.0206f,0.0017f),new Vector3(-0.0490f,-0.0520f,-0.0140f),0.8700f,new Vector3(0.2540f,-0.1940f,0.5910f));
                    case "kriostaz":return new Fit(0.0173f,-0.1202f,-0.0576f,1.1600f,new Vector3(0.0080f,-0.0306f,-0.0962f),new Vector3(0.0020f,-0.0551f,0.1008f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "peklo":return new Fit(0.0196f,-0.1510f,-0.0521f,1.1600f,new Vector3(0.0080f,-0.0251f,-0.1270f),new Vector3(0.0020f,-0.0592f,0.1419f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "plazmator":return new Fit(0.0167f,-0.1493f,-0.0558f,1.1600f,new Vector3(0.0080f,-0.0288f,-0.1253f),new Vector3(0.0020f,-0.0670f,0.1305f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "razlom":return new Fit(0.0175f,-0.0978f,-0.0644f,1.1600f,new Vector3(0.0080f,-0.0374f,-0.0738f),new Vector3(0.0020f,-0.0570f,0.1272f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                    case "relsa":return new Fit(0.0173f,-0.1038f,-0.0597f,1.1600f,new Vector3(0.0080f,-0.0327f,-0.0798f),new Vector3(0.0020f,-0.0393f,0.1600f),0.8300f,new Vector3(0.2500f,-0.1920f,0.7400f));
                    case "shmel":return new Fit(0.0142f,-0.0752f,-0.0541f,1.0600f,new Vector3(0.0080f,-0.0271f,-0.0512f),new Vector3(0.0020f,-0.0858f,0.0940f),0.8300f,new Vector3(0.2500f,-0.1920f,0.6950f));
                }
                switch(CrestData.WeaponIds[id])
                {
                    case "iskra":return new Fit(.033f,.045f,.017f,1.54f,new Vector3(.009f,.056f,.092f),new Vector3(-.052f,-.008f,.048f),.78f,new Vector3(.275f,-.236f,.63f));
                    case "shmel":return new Fit(.038f,-.109f,-.050f,1.48f,new Vector3(.009f,-.024f,-.073f),new Vector3(.006f,-.174f,.106f),.74f,new Vector3(.254f,-.219f,.643f));
                    case "grom":return new Fit(.043f,-.114f,-.055f,1.54f,new Vector3(.011f,-.026f,-.082f),new Vector3(.008f,-.198f,.15f),.70f,new Vector3(.267f,-.227f,.675f));
                    case "impuls":return new Fit(.014f,-.107f,-.031f,1.02f,new Vector3(.006f,-.016f,-.082f),new Vector3(.006f,-.049f,.089f),1.02f,new Vector3(.245f,-.176f,.687f));
                    case "razlom":return new Fit(.030f,-.032f,-.074f,1.40f,new Vector3(.009f,-.042f,.012f),new Vector3(.005f,-.014f,.157f),.81f,new Vector3(.248f,-.21f,.69f));
                    case "relsa":return new Fit(.017f,-.162f,-.045f,1.07f,new Vector3(.007f,-.02f,-.136f),new Vector3(.005f,-.038f,.077f),.97f,new Vector3(.252f,-.191f,.727f));
                    case "vihr":return new Fit(.026f,-.166f,-.05f,1.23f,new Vector3(.009f,-.023f,-.136f),new Vector3(.008f,-.10f,.106f),.83f,new Vector3(.247f,-.201f,.698f));
                    default:
                        bool heavy=id==7 || id==8;
                        return new Fit(.05f,-.07f,-.122f,1.56f,new Vector3(.024f,-.089f,-.039f),new Vector3(.008f,heavy?-.128f:-.111f,heavy?.205f:.165f),heavy?.75f:.81f,new Vector3(.255f,-.182f,.664f));
                }
            }
        }
        Fit activeFit;
        [System.Serializable]
        public class Tuning
        {
            [Range(.25f,1.8f)] public float scale=.78f;
            public Vector3 offset=new Vector3(.275f,-.236f,.63f),angles=new Vector3(3,-7,-3);
            public Vector3 gripRight=new Vector3(.054f,.011f,.023f),gripLeft=new Vector3(-.059f,-.008f,.035f);
            public Vector3 rotateRight,rotateLeft;
            public float[] fingersRight={1,1,1,1,1},fingersLeft={1,1,1,1,1};
            [Range(0,3)] public float recoil=1;
            [Range(0,3)] public float rise=1;
            [Range(0,3)] public float reloadDrop=1;
            [Range(0,3)] public float reloadRoll=1;
            [Range(0,2)] public float releaseGrip=1;
            [Range(0,2)] public float sway=1;
            public static Tuning Defaults(int id)=>Fit.For(id).pose;
            public static string Key(int id)=>"SectorCrest/FullGame/WeaponLab/"+(CrestVisualFactory.CustomGun(id)?"Arsenal/":"AutoGrip/")+CrestData.WeaponIds[id];
            public static Tuning Read(int id)
            {
                var defaults=Defaults(id);
                var json=Resources.Load<TextAsset>(Key(id));
                if(!json)return defaults;
                try
                {
                    JsonUtility.FromJsonOverwrite(json.text,defaults);
                    if(defaults.fingersLeft?.Length!=5 || defaults.fingersRight?.Length!=5 || defaults.scale<=0)throw new System.FormatException();
                    return defaults;
                }
                catch(System.Exception){Debug.LogWarning("Invalid Weapon Lab profile "+Key(id));return Defaults(id);}
            }
        }
        public Tuning profile=new Tuning();
        [System.NonSerialized] public CrestWeaponLab lab;
        Camera View=>lab?lab.cam:actor.view;
        bool Owner=>lab || (actor && actor.IsOwner);
        bool Live=>lab || actor.Alive;
        bool Loaded=>lab || (actor && actor.IsSpawned);
        bool Reload=>lab?lab.Reloading:actor.Reloading.Value;
        bool Empty=>lab?lab.empty:actor.Magazines.Count>selected && actor.Magazines[selected]==0;
        float Seconds=>lab?lab.Duration:actor.ReloadSeconds;
        int Choice=>lab?lab.index:actor.Selected.Value;
        J Gun=>CrestData.Weapon(selected);
        public bool HasHands=>right!=null||importedIskra!=null;
        Vector3 baseScale,aimAnchor;
        Camera aimCamera;
        float hipFov,aim01;
        public float AimBlend=>aim01;
        void RestoreAimView()
        {
            if(aimCamera && hipFov>0)aimCamera.fieldOfView=hipFov;
            aimCamera=null;hipFov=0;aim01=0;
        }
        void UpdateAimView()
        {
            if(!Owner || !Loaded || !View){RestoreAimView();return;}
            if(aimCamera!=View){RestoreAimView();aimCamera=View;hipFov=View.fieldOfView;}
            // Capture the current hip FOV only when no transition is active. No hardcoded FOV or camera reparenting.
            if(aim01<=.0001f && !WantsAim)hipFov=aimCamera.fieldOfView;
            aim01=Mathf.MoveTowards(aim01,WantsAim?1:0,Time.deltaTime*(WantsAim?7f:9f));
            float k=Mathf.SmoothStep(0,1,aim01);
            bool rail=Choice>=0 && Choice<CrestData.WeaponIds.Length && CrestData.WeaponIds[Choice]=="relsa";
            aimCamera.fieldOfView=Mathf.Lerp(hipFov,Mathf.Min(hipFov,Mathf.Max(22f,hipFov*(rail?.70f:.78f))),k);
        }
        // Local, decorative sight anchor measured in the exact Arsenal prefab's normalized model frame.
        // Impuls has an open collimator ring. The other solid Meshy optical housings have no clear ray
        // through their centers, so their reticle uses a small clearance above the existing sight.
        // Authored Iskra has its own real ADS clip (handled by CrestIskraView).
        Vector3 ResolveAimAnchor()
        {
            foreach(var t in model.GetComponentsInChildren<Transform>(true))
                if(t.name=="CrestSight" || t.name=="AimSight" || t.name=="ADSAnchor")return mount.InverseTransformPoint(t.position);
            if(calibrated)
            {
                switch(CrestData.WeaponIds[selected])
                {
                    case "iskra":return new Vector3(0,.116f,-.09f);
                    case "shmel":return new Vector3(0,.120f,.02f);
                    case "impuls":return new Vector3(0,.100f,-.045f);
                    case "razlom":return new Vector3(0,.128f,.01f);
                    case "vihr":return new Vector3(0,.138f,-.055f);
                    case "relsa":return new Vector3(0,.108f,-.06f);
                }
            }
            // Fallback old imported/procedural props: use a verified clear point above their visible model.
            // This does not pretend an uncalibrated mesh contains usable transparent optics.
            float top=.09f;float rear=0;
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if(!r.enabled)continue;var b=r.bounds;
                for(int i=0;i<8;i++)
                {
                    Vector3 p=mount.InverseTransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    top=Mathf.Max(top,p.y);rear=Mathf.Min(rear,p.z);
                }
            }
            return new Vector3(0,top+.018f,rear*.40f);
        }
        void FrameWeapon()
        {
            float ratio=Mathf.Clamp(View.aspect/(16f/9f),.68f,1.26f);
            // Retain the original view-model FOV compensation so zoom cannot balloon the model and hands.
            float vertical=Mathf.Clamp(Mathf.Tan(View.fieldOfView*Mathf.Deg2Rad*.5f)/.57735f,.55f,2.4f);
            Vector3 offset=profile.offset;
            offset.x*=ratio*vertical;
            offset.y*=vertical;
            at=offset;
            mount.localScale=baseScale*((profile.scale)*vertical);
        }
        Vector3 lastPos;
        float stride,move;
        bool BuildHands()
        {
            right=left=null;supportAnchor=triggerAnchor=null;
            var source=Resources.Load<GameObject>("SectorCrest/FullGame/Hands/hands_model1");
            if(!source){Debug.LogWarning("Sector Crest: hands_model1.glb missing in Resources/SectorCrest/FullGame/Hands");return false;}
            right=new Arm(source,mount,false);left=new Arm(source,mount,true);
            if(!right.Valid || !left.Valid)
            {
                Destroy(right.holder.gameObject);Destroy(left.holder.gameObject);left=right=null;
                Debug.LogWarning("Sector Crest: unexpected hand skeleton");return false;
            }
            foreach(var t in model.GetComponentsInChildren<Transform>(true))
            {
                if(t.name=="IskraRightHand wrist")triggerAnchor=t;
                if(t.name=="IskraSupportHand wrist")supportAnchor=t;
                if(t.name=="IskraHands")foreach(var r in t.GetComponentsInChildren<Renderer>(true))r.enabled=false;
            }
            supportRest=supportAnchor?mount.InverseTransformPoint(supportAnchor.position):Vector3.zero;
            triggerRest=triggerAnchor?mount.InverseTransformPoint(triggerAnchor.position):Vector3.zero;
            lastPos=transform.position;
            return true;
        }
        void FreeMotionMeshes()
        {
            foreach(var mesh in ownedMotionMeshes)if(mesh)Destroy(mesh);
            ownedMotionMeshes.Clear();
        }
        void BindMotion()
        {
            calibrated=CrestVisualFactory.CustomGun(selected)!=null;
            string id=CrestData.WeaponIds[selected];
            motion=CrestReloadMotion.For(id);
            barrelPhase=0;secondMuzzle=null;
            var namedMuzzle=CrestVisualLibrary.Bone(model.transform,"Muzzle");
            if(!namedMuzzle && CrestData.WeaponIds[selected]=="iskra")namedMuzzle=CrestVisualLibrary.Bone(model.transform,"IskraMuzzle");
            if(namedMuzzle && !calibrated)
            {
                shotMuzzle=CrestVisualFactory.Group(namedMuzzle,"CrestShotOrigin",Vector3.zero);
                shotMuzzle.rotation=mount.rotation;
            }
            else
            {
                Vector3 point=calibrated?motion.Muzzle:FallbackOrigin();
                if(calibrated && id=="grom")
                {
                    point=new Vector3(0,.0587f,.384f);
                    secondMuzzle=CrestVisualFactory.Group(mount,"CrestShotOriginLower",new Vector3(0,.0074f,.384f));
                }
                shotMuzzle=CrestVisualFactory.Group(mount,"CrestShotOrigin",point);
            }
            reloadPart=null;hinged=false;
            if(Owner && (calibrated || !animationPlayer || !animationPlayer.Available))
            {
                var split=calibrated?CrestSplitWeaponMesh.TryBind(id,model.transform):null;
                reloadPart=split?split:motion.Bind(model.transform,mount,ownedMotionMeshes,calibrated);
                hinged=split && id=="grom";
            }
            partContact=motion.Contact;
            if(reloadPart)
            {
                partHome=mount.InverseTransformPoint(reloadPart.position);
                partRotation=Quaternion.Inverse(mount.rotation)*reloadPart.rotation;
                if(!hinged && reloadPart.name!="CrestReloadModule" && Vector3.Distance(partHome,partContact)>.045f)
                    partContact=partHome+Vector3.left*.025f;
            }
        }
        Vector3 FallbackOrigin()
        {
            // Only models without an authored muzzle/Arsenal calibration use renderer bounds.
            float tip=.22f;Vector3 center=new Vector3(0,.04f,tip);
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var b=r.bounds;
                var p=mount.InverseTransformPoint(b.center);
                var extent=mount.InverseTransformVector(mount.forward).magnitude*b.extents.magnitude;
                if(p.z+extent>tip){tip=p.z+extent;center=new Vector3(p.x,p.y,tip+.005f);}
            }
            return center;
        }
        public bool TryShotMuzzle(int index,out Transform point)
        {
            if(importedIskra!=null){point=index==selected&&model&&model.activeInHierarchy?importedIskra.Muzzle:null;return point!=null;}
            point=index==selected && model && model.activeInHierarchy?(secondMuzzle && (barrelPhase&1)!=0?secondMuzzle:shotMuzzle):null;
            return point!=null;
        }
        // Dual fire uses both actual visual sockets. Querying the alternate socket has no side effects.
        public bool TryOtherShotMuzzle(int index,out Transform point)
        {
            point=null;
            if(index!=selected || importedIskra!=null || !model || !model.activeInHierarchy || !secondMuzzle || !shotMuzzle)return false;
            point=(barrelPhase&1)!=0?shotMuzzle:secondMuzzle;
            return point!=null;
        }
        void OnDisable(){RestoreAimView();}
        void OnDestroy(){RestoreAimView();FreeMotionMeshes();}
        void LateUpdate()
        {
            if(importedIskra!=null || !Loaded || !Owner || !mount)return;
            if(right!=null){right.holder.gameObject.SetActive(Live);left.holder.gameObject.SetActive(Live);}
            if(!Live)return;
            float dt=Time.deltaTime;
            float v=lab?lab.speed:Vector3.ProjectOnPlane(transform.position-lastPos,Vector3.up).magnitude/Mathf.Max(.001f,dt);
            lastPos=transform.position;
            move=Mathf.MoveTowards(move,Mathf.Clamp01(v/6),dt*6);
            stride+=dt*(6+move*7);
            float draw=1-Mathf.SmoothStep(0,1,(Time.time-drawAt)/.32f);
            float t=Reload?Mathf.Clamp01((Time.time-reloadAt)/Mathf.Max(.01f,Seconds)):0;
            bool authored=!calibrated && animationPlayer && animationPlayer.Available;
            var frame=motion.Sample(t,emptyReload,profile.gripLeft,partContact,reloadPart!=null && !hinged);
            float open=hinged && Reload?Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,.34f,t))*
                (1-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.62f,.81f,t))):0;
            Quaternion hinge=Quaternion.Euler(open*31f,0,0);
            float trigger=Mathf.Exp(-Mathf.Max(0,Time.time-shotAt)*17);
            float swayScale=Mathf.Lerp(1,.08f,Mathf.SmoothStep(0,1,aim01));
            mount.localPosition+=new Vector3(Mathf.Sin(stride)*move*.011f*profile.sway*swayScale,(Mathf.Sin(Time.time*1.9f)*.002f+Mathf.Sin(2*stride)*move*.006f)*profile.sway*swayScale-draw*.19f,-draw*.05f);
            mount.localRotation*=Quaternion.Euler(draw*32,0,-draw*14);
            if(reloadPart)
            {
                reloadPart.gameObject.SetActive(!Reload || hinged || frame.ShowPart);
                Vector3 travel=Reload && !hinged?frame.Part:Vector3.zero;
                Quaternion partMotion=hinged?hinge:Quaternion.Euler(Reload?frame.PartEuler:Vector3.zero);
                reloadPart.SetPositionAndRotation(mount.TransformPoint(partHome+travel),mount.rotation*partMotion*partRotation);
            }
            if(right==null)return;
            bool pistol=CrestData.WeaponIds[selected]=="iskra";
            Vector3 a=profile.gripRight,b=profile.gripLeft;
            if(!calibrated && pistol && triggerAnchor)a+=mount.InverseTransformPoint(triggerAnchor.position)-triggerRest;
            if(authored && pistol && supportAnchor)
                b+=mount.InverseTransformPoint(supportAnchor.position)-supportRest;
            else if(Reload)
            {
                b=frame.Hand;
                if(hinged && t<.34f)b+=open*(hinge*(partContact-partHome)-(partContact-partHome));
            }
            right.Pose(a,1,Reload?0:trigger,trigger*3,pistol,profile.rotateRight,profile.fingersRight,activeFit);
            left.Pose(b,Mathf.Clamp01(1-(1-frame.Clench)*profile.releaseGrip),0,
                Reload?frame.Roll:0,pistol,profile.rotateLeft,profile.fingersLeft,activeFit);
        }
        void Awake(){actor=GetComponent<CrestPlayer>();}
        public bool Ready=>model;
        void Update()
        {
            UpdateAimView();
            if(!Loaded || !View || !CrestVisualLibrary.Current)return;
            if(selected!=Choice)
            {
                selected=Choice;activeFit=Fit.For(selected);profile=lab?lab.Draft:Tuning.Read(selected);shotAt=-10;if(mount){mount.gameObject.SetActive(false);Destroy(mount.gameObject);}FreeMotionMeshes();if(actor && actor.weapon)actor.weapon.gameObject.SetActive(false);if(actor && actor.iskraClips)actor.iskraClips.enabled=false;
                mount=CrestVisualFactory.Group(Owner?View.transform:transform,"WeaponAppearance",Vector3.zero);
                importedIskra=null;right=left=null;
                if(Owner && CrestData.WeaponIds[selected]=="iskra")
                {
                    importedIskra=CrestIskraView.Create(mount,View);
                    if(importedIskra!=null)
                    {
                        model=importedIskra.Model;animationPlayer=null;shotMuzzle=importedIskra.Muzzle;secondMuzzle=reloadPart=null;wasReloading=false;
                    }
                }
                if(importedIskra!=null){importedIskra.Tick(Live,Reload,Seconds,IskraSprint,IskraAim);return;}
                model=CrestVisualFactory.Weapon(selected,mount,Owner);animationPlayer=model.GetComponentInChildren<CrestModelAnimation>();
                if(!CrestVisualFactory.CustomGun(selected) && selected>=2 && selected<=4 && CrestVisualLibrary.Current.Find("weapon/"+CrestData.WeaponIds[selected])?.prefab)
                    model.transform.localRotation=Quaternion.Euler(0,180,0)*model.transform.localRotation;
                BindMotion();
                if(Owner)aimAnchor=ResolveAimAnchor();
                if(Owner)
                {
                    baseScale=Vector3.one*Gun["unityViewScale"].F(1);
                    mount.localScale=baseScale;
                    if(!BuildHands() && selected!=0){var hand=CrestVisualFactory.Box(mount,new Vector3(.062f,-.105f,-.10f),new Vector3(.126f,.13f,.24f),0x536064,"Glove");hand.transform.localRotation=Quaternion.Euler(-19.5f,0,0);var sleeve=CrestVisualFactory.Box(mount,new Vector3(.065f,-.145f,-.25f),new Vector3(.14f,.12f,.19f),0x242b2c,"Sleeve");sleeve.transform.localRotation=Quaternion.Euler(-27.5f,0,0);}
                    if(animationPlayer)animationPlayer.Play(animationPlayer.Match("Draw"),false,.32f,true);drawAt=Time.time;
                }
                else{at=new Vector3(.30f,.25f,.40f);mount.localScale=Vector3.one*.85f;}
                wasReloading=false;
            }
            if(importedIskra!=null){importedIskra.Tick(Live,Reload,Seconds,IskraSprint,IskraAim);return;}
            model.SetActive(Live);
            if(!Owner){if(!actor || !actor.MotionHasAvatar)mount.localPosition=at;return;}
            if(Reload && !wasReloading)
            {reloadAt=Time.time;emptyReload=Empty;if(animationPlayer)animationPlayer.Play(animationPlayer.Match(emptyReload?"ReloadEmpty":"Reload","Reload"),false,Seconds,true);}
            if(!Reload && (wasReloading || Time.time-shotAt>.15f && Time.time-drawAt>.34f))
            {if(animationPlayer){bool empty=Empty;animationPlayer.Play(animationPlayer.Match(empty?"FireEmpty":"Idle","Idle"),false);animationPlayer.Hold(empty);}}
            wasReloading=Reload;
            float kick=Mathf.Exp(-Mathf.Max(0,Time.time-shotAt)*25)*.025f;var phase=Reload?Mathf.Clamp01((Time.time-reloadAt)/Mathf.Max(.01f,Seconds)):0;
            var frame=motion.Sample(phase,emptyReload,profile.gripLeft,partContact,reloadPart!=null);
            FrameWeapon();
            float aimed=Mathf.SmoothStep(0,1,aim01);
            // Move the entire mount; hands, optic, muzzle sockets and authored reload geometry stay together.
            // Keep the sight on the camera's center line at full ADS rather than translating individual meshes.
            float eyeDepth=selected==0?.34f:.35f;
            float desiredZ=Mathf.Max(.12f,eyeDepth-aimAnchor.z*mount.localScale.z);
            Vector3 sightAt=new Vector3(-aimAnchor.x*mount.localScale.x,-aimAnchor.y*mount.localScale.y,desiredZ);
            float recoilAmount=Mathf.Lerp(kick,kick*.65f,aimed);if(actor&&WantsAim)recoilAmount*=actor.TalentRecoilFactor;
            mount.localPosition=Vector3.Lerp(at,sightAt,aimed)+new Vector3(0,-frame.Dip*profile.reloadDrop,-recoilAmount*profile.recoil);
            mount.localRotation=Quaternion.Slerp(Quaternion.Euler(profile.angles),Quaternion.identity,aimed)*Quaternion.Euler(frame.GunEuler*profile.reloadRoll+Vector3.left*(recoilAmount*180*profile.rise));
        }
        public void Fire(bool lastRound)
        {if(importedIskra!=null){importedIskra.Fire(IskraAim);return;}shotAt=Time.time;barrelPhase++;if(animationPlayer)animationPlayer.Play(animationPlayer.Match(lastRound?"FireEmpty":"Fire","Fire"),false,.14f,true);}
    }
}

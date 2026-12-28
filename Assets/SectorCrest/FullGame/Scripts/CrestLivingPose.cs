using UnityEngine;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemyAppearance
    {
        int Seed=>(int)(actor.NetworkObjectId%997);
        float lean,lookYaw,lastYaw,forwardLean;Vector3 poseVelocity;
        Transform poseModel,spine,neckJoint,headJoint;
        Quaternion steadyNeck=Quaternion.identity,steadyHead=Quaternion.identity;
        bool steadyGait;string steadyClip;
        readonly Transform[] chain=new Transform[6];readonly Transform[] toes=new Transform[2];
        readonly Transform[] changed=new Transform[10];
        readonly Quaternion[] saved=new Quaternion[10],written=new Quaternion[10];
        int edits,strikeIndex;
        static readonly RaycastHit[] probes=new RaycastHit[12];
        float Wound=>Mathf.InverseLerp(.46f,.09f,actor.HP.Value/Mathf.Max(1,actor.MaxHP.Value));
        float GaitRate()=>actor.Crawling?1:1+(Seed%11-5)*.007f+Wound*.035f*Mathf.Sin(2*Mathf.PI*(animationPlayer?animationPlayer.NormalizedPhase:0)+Seed);
        void UndoPose()
        {
            while(edits>0){
                int i=--edits;
                if(changed[i] && Quaternion.Angle(changed[i].localRotation,written[i])<.1f)
                    changed[i].localRotation=saved[i];
            }
        }
        void PoseRotation(Transform bone,Quaternion world)
        {
            changed[edits]=bone;saved[edits]=bone.localRotation;
            bone.rotation=world;written[edits++]=bone.localRotation;
        }
        void LivingPose()
        {
            bool lab=CrestPhysicsLab.Current;
            bool gait=action==1 || (lab && action==21);
            if(!actor.Alive || actor.Crawling || actor.Guarding.Value || !actor.Revealed.Value ||
                procedural || (action!=0 && !gait) || actor.Id=="biohead")
            {
                lastYaw=transform.eulerAngles.y;poseVelocity=carry;steadyGait=false;steadyClip=null;lookYaw=0;
                return;
            }
            if(poseModel!=model){
                poseModel=model;lastYaw=transform.eulerAngles.y;poseVelocity=carry;lean=forwardLean=lookYaw=0;
                spine=Joint("Spine1")??Joint("Spine");neckJoint=Joint("Neck");headJoint=Joint("Head");
                if(neckJoint==headJoint || (neckJoint && headJoint && !headJoint.IsChildOf(neckJoint)))neckJoint=null;
                steadyGait=false;steadyClip=null;
                for(int i=0;i<6;i+=3){
                    string side=i==0?"Left":"Right";
                    chain[i]=Joint(side+"UpLeg");chain[i+1]=Joint(side+"Leg");chain[i+2]=Joint(side+"Foot");toes[i/3]=Joint(side+"ToeBase");
                }
            }
            // The lab exposes the same head stabilizer for Walk/Run, without terrain IK or steering.
            if(lab){
                StableGaitHead(gait,Time.deltaTime);
                lastYaw=transform.eulerAngles.y;poseVelocity=carry;lean=forwardLean=lookYaw=0;
                return;
            }
            bool stabilize=!actor.Boss && CrestAuthoredMotion.Humanoid(actor);
            float dt=Time.deltaTime,y=transform.eulerAngles.y,k=1-Mathf.Exp(-(stabilize?8f:11f)*dt);
            float turn=Mathf.DeltaAngle(lastYaw,y)/Mathf.Max(dt,.001f);lastYaw=y;
            float walk=action==1?Mathf.Clamp01(carry.magnitude*.55f):0;
            Vector3 acceleration=transform.InverseTransformDirection(Vector3.ClampMagnitude((carry-poseVelocity)/Mathf.Max(dt,.001f),14));poseVelocity=carry;
            float heavy=actor.Boss||actor.Id=="brute"?.65f:1f;
            lean=Mathf.Lerp(lean,Mathf.Clamp(-turn*.022f-acceleration.x*.20f,-6,6)*walk*heavy,k);
            forwardLean=Mathf.Lerp(forwardLean,Mathf.Clamp(acceleration.z*.24f,-3.5f,5f)*walk*heavy,k);
            if(spine){
                float stumble=Mathf.Clamp01(1-(Time.time-impactTime)/.38f)*Mathf.Clamp01(momentumBank.magnitude*.55f);
                float bend=forwardLean+walk*(1+Seed%3)*.65f+Wound*2.6f+stumble*(actor.Boss?1:3.5f);
                // Authored gaits carry their own phase and weight transfers. Never add a
                // wall-clock sine to the spine (it fights the stride and creates a side-to-side waddle).
                float roll=lean;
                if(actor.Variant.Value==5)
                {
                    // SmartRig Hooker has a heavy asymmetrical upper body. Locomotion now
                    // includes support-foot shift and torso counter-rotation in the clip.
                    // Keep a subtle steering lean; don't reintroduce a procedural side waddle.
                    roll=lean*.38f;bend*=.28f;
                }
                PoseRotation(spine,Quaternion.AngleAxis(roll,transform.forward)*Quaternion.AngleAxis(bend,transform.right)*spine.rotation);
            }
            StableGaitHead(gait,dt);
            if(headJoint && (!gait || !stabilize)){
                // Quiet idle gaze. Tracking a changing target on top of a running clip added a
                // second yaw oscillation of up to 48 degrees peak-to-peak.
                var p=actor.LookTarget;
                Vector3 v=p?transform.InverseTransformDirection(p.transform.position-transform.position):Vector3.zero;
                float limit=stabilize?8f:24f;
                lookYaw=Mathf.Lerp(lookYaw,v.z>0?Mathf.Clamp(Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg,-limit,limit):0,stabilize?1-Mathf.Exp(-4*dt):k);
                PoseRotation(headJoint,Quaternion.AngleAxis(lookYaw,stabilize?transform.up:Vector3.up)*headJoint.rotation);
            }
            var local=CrestPlayer.Local;
            if(local && CrestAuthoredMotion.Humanoid(actor) && (transform.position-local.transform.position).sqrMagnitude<121 && CrestMap.Root){
                Plant(0);Plant(3);
            }
        }
        // Preserve the authored torso, contact and limb animation. Stabilize only the final
        // head/neck orientation in actor space so world turning follows the actor immediately.
        // Capture BOTH raw rotations before correcting ancestors, avoiding double compensation.
        // No changes to imported curves, bone names, root motion, ragdoll or damage surfaces.
        void StableGaitHead(bool gait,float dt)
        {
            if(!gait || !headJoint || actor.Boss || !CrestAuthoredMotion.Humanoid(actor)){
                steadyGait=false;steadyClip=null;return;
            }
            lookYaw=0;
            Quaternion frame=transform.rotation,inv=Quaternion.Inverse(frame);
            Quaternion rawHead=inv*headJoint.rotation;
            Quaternion rawNeck=neckJoint?inv*neckJoint.rotation:Quaternion.identity;
            string clip=animationPlayer?animationPlayer.Playing:null;
            if(!steadyGait || steadyClip!=clip){
                steadyHead=rawHead;steadyNeck=rawNeck;steadyGait=true;steadyClip=clip;return;
            }
            float k=1-Mathf.Exp(-4.5f*Mathf.Max(0,dt));
            steadyHead=Quaternion.Slerp(steadyHead,rawHead,k);
            steadyNeck=Quaternion.Slerp(steadyNeck,rawNeck,k);
            // Bound correction against the original pose: the head keeps an organic trace
            // of each stride and extreme authored silhouettes cannot be flattened.
            Quaternion head=Quaternion.RotateTowards(rawHead,Quaternion.Slerp(rawHead,steadyHead,.90f),26f);
            if(neckJoint){
                Quaternion neck=Quaternion.RotateTowards(rawNeck,Quaternion.Slerp(rawNeck,steadyNeck,.78f),18f);
                PoseRotation(neckJoint,frame*neck);
            }
            PoseRotation(headJoint,frame*head);
        }
        void Plant(int i)
        {
            Transform a=chain[i],b=chain[i+1],c=chain[i+2];
            if(!a || !b || !c || !b.IsChildOf(a) || !c.IsChildOf(b))return;
            bool hook=actor.Variant.Value==5;
            // Hooker source ankle is 0.146 m above its 2.2 m sole. Fit scales to actor.Height.
            float h=actor.Height,sole=(hook?.0664f:.052f)*h;
            var ankle=c.position;
            int n=Physics.RaycastNonAlloc(ankle+Vector3.up*(.15f*h),Vector3.down,probes,.31f*h,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue,groundY=0;Vector3 normal=Vector3.up;
            for(int j=0;j<n;j++){
                var hit=probes[j];
                if(hit.normal.y<.64f || hit.distance>=nearest || !hit.transform.IsChildOf(CrestMap.Root.transform))continue;
                nearest=hit.distance;normal=hit.normal;groundY=hit.point.y;
            }
            if(nearest==float.MaxValue)return;
            // On a flat floor authored heel and toe contact already define the vertical motion.
            // Only adapt to a different ground height or slope. Never clamp every swing to a fixed ankle Y.
            float floor=motion.position.y;
            float shift=groundY-floor;
            float estimatedSole=ankle.y-sole;
            var toe=toes[i/3];if(toe)estimatedSole=Mathf.Min(estimatedSole,toe.position.y-.012f*h);
            float swing=Mathf.Max(0,estimatedSole-floor);
            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f*h,.105f*h,swing));
            if(weight<.02f || Mathf.Abs(shift)<.012f*h && normal.y>.985f)return;
            var goal=ankle+Vector3.up*(weight*Mathf.Clamp(shift,-.04f*h,.085f*h));
            float u=Vector3.Distance(a.position,b.position),v=Vector3.Distance(b.position,ankle);
            if(Mathf.Min(u,v)<.04f*h)return;
            var reach=goal-a.position;if(reach.sqrMagnitude<.000001f)return;var axis=reach.normalized;
            var pole=Vector3.ProjectOnPlane(b.position-a.position,axis);
            if(pole.sqrMagnitude<.0001f)pole=Vector3.ProjectOnPlane(transform.forward,axis);if(pole.sqrMagnitude<.0001f)return;
            float d=Mathf.Clamp(Vector3.Distance(a.position,goal),Mathf.Abs(u-v)+.001f,u+v-.001f);
            float x=(u*u-v*v+d*d)/(2*d);
            var knee=axis*x+pole.normalized*Mathf.Sqrt(Mathf.Max(0,u*u-x*x));
            var footRotation=c.rotation;
            PoseRotation(a,Quaternion.FromToRotation(b.position-a.position,knee)*a.rotation);
            PoseRotation(b,Quaternion.FromToRotation(c.position-b.position,a.position+axis*d-b.position)*b.rotation);
            PoseRotation(c,Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,normal),weight*.72f)*footRotation);
        }
    }
}

using UnityEngine;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemyAppearance
    {
        int Seed=>(int)(actor.NetworkObjectId%997);
        float lean,lookYaw,lastYaw;
        Transform poseModel,spine,headJoint;
        readonly Transform[] chain=new Transform[6];
        readonly Transform[] changed=new Transform[8];
        readonly Quaternion[] saved=new Quaternion[8],written=new Quaternion[8];
        int edits,strikeIndex;
        static readonly RaycastHit[] probes=new RaycastHit[12];
        float Wound=>Mathf.InverseLerp(.46f,.09f,actor.HP.Value/Mathf.Max(1,actor.MaxHP.Value));
        float GaitRate()=>actor.Crawling?1:1+(Seed%11-5)*.009f+Wound*.13f*Mathf.Sin(Time.time*7+Seed);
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
            if(!actor.Alive || actor.Crawling || actor.Guarding.Value || !actor.Revealed.Value ||
                procedural || (action!=0 && action!=1) || actor.Id=="biohead" || CrestPhysicsLab.Current)return;
            if(poseModel!=model){
                poseModel=model;lastYaw=transform.eulerAngles.y;
                spine=Joint("Spine1")??Joint("Spine");headJoint=Joint("Head");
                for(int i=0;i<6;i+=3){
                    string side=i==0?"Left":"Right";
                    chain[i]=Joint(side+"UpLeg");chain[i+1]=Joint(side+"Leg");chain[i+2]=Joint(side+"Foot");
                }
            }
            float dt=Time.deltaTime,y=transform.eulerAngles.y,k=1-Mathf.Exp(-11*dt);
            float turn=Mathf.DeltaAngle(lastYaw,y)/Mathf.Max(dt,.001f);lastYaw=y;
            float walk=action==1?Mathf.Clamp01(carry.magnitude*.55f):0;
            lean=Mathf.Lerp(lean,Mathf.Clamp(-turn*.032f,-9,9)*walk,k);
            float phaseStep=Time.time*7+Seed;
            if(spine){
                float stumble=Mathf.Clamp01(1-(Time.time-impactTime)/.38f)*Mathf.Clamp01(momentumBank.magnitude*.55f);
                float bend=walk*(2+Seed%4)+Wound*7+stumble*(actor.Boss?1:6);
                float roll=lean+walk*(1+4*Wound)*Mathf.Sin(phaseStep);
                if(actor.Variant.Value==5)
                {
                    // SmartRig Hooker has a heavy asymmetrical upper body. Locomotion now
                    // includes support-foot shift and torso counter-rotation in the clip.
                    // Keep a subtle steering lean; don't reintroduce a procedural side waddle.
                    roll=lean*.38f;bend*=.28f;
                }
                PoseRotation(spine,Quaternion.AngleAxis(roll,transform.forward)*Quaternion.AngleAxis(bend,transform.right)*spine.rotation);
            }
            if(headJoint){
                var p=actor.LookTarget;
                Vector3 v=p?transform.InverseTransformDirection(p.transform.position-transform.position):Vector3.zero;
                lookYaw=Mathf.Lerp(lookYaw,v.z>0?Mathf.Clamp(Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg,-32,32):0,k);
                PoseRotation(headJoint,Quaternion.AngleAxis(lookYaw,Vector3.up)*headJoint.rotation);
            }
            var local=CrestPlayer.Local;
            if(local && (transform.position-local.transform.position).sqrMagnitude<121 && CrestMap.Root){
                Plant(0);Plant(3);
            }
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
            float nearest=float.MaxValue;Vector3 normal=Vector3.up;
            for(int j=0;j<n;j++){
                var hit=probes[j];
                if(hit.normal.y<.64f || hit.distance>=nearest || !hit.transform.IsChildOf(CrestMap.Root.transform))continue;
                nearest=hit.distance;normal=hit.normal;
            }
            if(nearest==float.MaxValue)return;
            float shift=.15f*h+sole-nearest;
            // Authored Hooker heel/toe roll already keeps the support sole on level ground.
            // Only correct a terrain elevation error, preserving swing and the authored foot roll.
            if(hook && Mathf.Abs(shift)<.037f*h && normal.y>.96f)return;
            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f*h,.06f*h,-shift));
            if(weight<.01f)return;
            var goal=ankle+Vector3.up*(weight*Mathf.Clamp(shift,-.04f*h,.085f*h));
            float u=Vector3.Distance(a.position,b.position),v=Vector3.Distance(b.position,ankle);
            if(Mathf.Min(u,v)<.04f*h)return;
            var axis=(goal-a.position).normalized;
            var pole=Vector3.ProjectOnPlane(b.position-a.position,axis);
            if(pole.sqrMagnitude<.0001f)pole=Vector3.ProjectOnPlane(transform.forward,axis);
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

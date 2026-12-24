using UnityEngine;
using UnityEngine.Rendering;
using SectorCrest.FullGame;

namespace SectorCrest.HookerKit
{
    // One short-lived cosmetic object per release, no joint/rigidbody/trigger spam.
    // Every visible chain link and the exact hook fall with gravity, settle on floor,
    // and disappear together. No gameplay collision is created by dropped debris.
    public sealed class HookerGroundDebris:MonoBehaviour
    {
        struct Piece
        {
            public Transform t;
            public Vector3 start,drift;
            public Quaternion rotation,settled;
            public float ground,spin;
        }
        Piece[] pieces;
        Mesh mesh;
        Material material;
        float age;
        const float Duration=1.8f;
        public void Begin(Transform hook,Vector3 start,Vector3 end,Vector3 cut,Mesh source,Material sourceMaterial)
        {
            mesh=Instantiate(source);material=Instantiate(sourceMaterial);
            Vector3 axis=end-start;
            float length=axis.magnitude;
            Vector3 dir=length>.001f?axis/length:Vector3.forward;
            float split=length>.001f?Mathf.Clamp01(Vector3.Dot(cut-start,dir)/length):1;
            int count=Mathf.Clamp(Mathf.CeilToInt(length/.107f),0,256);
            pieces=new Piece[count+1];
            // Explicitly exclude the dropped objects from default gameplay raycasts.
            foreach(var t in hook.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            pieces[0]=MakePiece(hook,end,dir*.15f,.12f,85);
            for(int i=0;i<count;i++)
            {
                float f=(i+.5f)/count;
                var go=new GameObject("Fallen ring "+i);go.layer=2;
                go.transform.SetParent(transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                go.transform.SetPositionAndRotation(Vector3.Lerp(start,end,f),
                    SafeAim(dir)*Quaternion.AngleAxis((i%2)*90f,Vector3.forward));
                // Both parts slacken away from a chain cut. Deterministic variation avoids all
                // links rotating/falling as one solid bar; no network physics is needed.
                float sign=f<split?-1:1;
                Vector3 side=Vector3.Cross(dir,Vector3.up).normalized*Mathf.Sin(i*2.39f)*.10f;
                pieces[i+1]=MakePiece(go.transform,go.transform.position,dir*sign*.12f+side,.035f,(i%2==0?1:-1)*60f);
            }
            Destroy(gameObject,Duration+.1f);
        }
        static Quaternion SafeAim(Vector3 d)
        {
            if(d.sqrMagnitude<.000001f)d=Vector3.forward;
            return Quaternion.LookRotation(d,Mathf.Abs(Vector3.Dot(d.normalized,Vector3.up))>.97f?Vector3.right:Vector3.up);
        }
        // Cache floor once per piece. Only world geometry; no other player/corpse can
        // float the chain above the floor or create an invisible projectile blocker.
        static Piece MakePiece(Transform t,Vector3 start,Vector3 drift,float clearance,float spin)
        {
            Vector3 landing=start+Vector3.ProjectOnPlane(drift,Vector3.up)*.7f;
            float ground=start.y-20,best=21f;
            var rayStart=landing+Vector3.up*.15f;
            foreach(var hit in Physics.RaycastAll(rayStart,Vector3.down,20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(!hit.collider || hit.distance>=best || hit.collider.GetComponentInParent<CrestEnemy>() ||
                    hit.collider.GetComponentInParent<CrestPlayer>() || hit.collider.GetComponentInParent<CrestCorpsePhysics>())continue;
                best=hit.distance;ground=hit.point.y;
            }
            Vector3 flat=Vector3.ProjectOnPlane(t.forward,Vector3.up);
            return new Piece{t=t,start=start,drift=Vector3.ProjectOnPlane(drift,Vector3.up),ground=ground+clearance,
                rotation=t.rotation,settled=SafeAim(flat)*Quaternion.AngleAxis(0,Vector3.forward),spin=spin};
        }
        void Update()
        {
            if(pieces==null)return;
            age+=Time.deltaTime;
            for(int i=0;i<pieces.Length;i++)
            {
                var p=pieces[i];if(!p.t)continue;
                float fallTime=Mathf.Sqrt(Mathf.Max(0,2*(p.start.y-p.ground)/9.81f));
                float motion=Mathf.Min(age,fallTime);
                Vector3 pos=p.start+p.drift*motion;
                pos.y=Mathf.Max(p.ground,p.start.y-4.905f*motion*motion);
                float settle=Mathf.Clamp01((age-fallTime)/.18f);
                p.t.SetPositionAndRotation(pos,Quaternion.Slerp(p.rotation*Quaternion.AngleAxis(motion*p.spin,Vector3.right),p.settled,settle));
            }
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);}
    }
}

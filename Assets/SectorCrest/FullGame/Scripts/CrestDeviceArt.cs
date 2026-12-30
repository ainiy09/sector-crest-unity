using UnityEngine;
namespace SectorCrest.FullGame
{
    // Cosmetic game-object animation only. The existing server combat selection and damage
    // are untouched. No colliders, Rigidbody, weapon logic, visibility-based target selection,
    // or gameplay decisions are attached to either presentation model.
    [DefaultExecutionOrder(430)]
    public sealed class CrestDeviceArt : MonoBehaviour
    {
        const string Path="SectorCrest/FullGame/DeviceArt/";
        public const int TurretCue=198,DroneCue=199;
        static readonly GameObject[] prefabs=new GameObject[2];
        static readonly bool[] loaded=new bool[2];
        static readonly Material[] sharedMaterials=new Material[2];
        static Mesh jetMesh;static Material jetMaterial;
        readonly Transform[] jetPoints=new Transform[2],jetVisuals=new Transform[2];
        Transform yawPivot,forwardMarker,muzzle,follow;
        CrestMetricArt metric;
        Transform metricFitting;Renderer[] metricMeshes;float metricCap,nextMetricCheck;
        Quaternion restYaw;
        Vector3 restForward,aim;
        float cueUntil,seed,droneYawCorrection;
        bool drone,initialized;
        Vector3 velocity,lastFollow,flightPosition;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache(){for(int i=0;i<2;i++){prefabs[i]=null;loaded[i]=false;sharedMaterials[i]=null;}jetMesh=null;jetMaterial=null;}
        static string Folder(bool flight)=>Path+(flight?"Drone/":"Turret/");
        static Material GetMaterial(bool flight)
        {
            int k=flight?1:0;if(sharedMaterials[k])return sharedMaterials[k];
            string dir=Folder(flight)+(flight?"Drone_":"Textures/");var albedo=Resources.Load<Texture2D>(dir+"BaseColor");
            if(!albedo)return null;
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)shader=Shader.Find("Standard");
            if(!shader || !shader.isSupported)return null;
            var material=new Material(shader){name=flight?"SC shared drone material":"SC shared turret material"};
            if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",albedo);
            if(material.HasProperty("_MainTex"))material.SetTexture("_MainTex",albedo);
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",Color.white);
            if(material.HasProperty("_Color"))material.SetColor("_Color",Color.white);
            var normal=Resources.Load<Texture2D>(dir+"Normal");
            if(normal && material.HasProperty("_BumpMap")){material.SetTexture("_BumpMap",normal);material.EnableKeyword("_NORMALMAP");}
            var metal=Resources.Load<Texture2D>(dir+"MetallicSmoothness");
            if(metal && material.HasProperty("_MetallicGlossMap")){
                material.SetTexture("_MetallicGlossMap",metal);material.EnableKeyword("_METALLICSPECGLOSSMAP");
                if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",1);
                if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",1);
                if(material.HasProperty("_GlossMapScale"))material.SetFloat("_GlossMapScale",1);
            }
            sharedMaterials[k]=material;return material;
        }
        static Transform Named(Transform root,string n){foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name==n || t.name.EndsWith(":"+n,System.StringComparison.Ordinal))return t;return null;}
        static CrestDeviceArt Fallback(Transform parent,bool flight)
        {
            var go=new GameObject(flight?"Metric drone fallback":"Metric turret fallback");go.layer=2;go.transform.SetParent(parent,false);
            var visual=CrestMetricArt.MakeRoot(go.name);
            var fitting=new GameObject("Metre fitting");fitting.transform.SetParent(visual.transform,false);
            for(int i=0;i<3;i++)
            {
                var part=GameObject.CreatePrimitive(i==0?PrimitiveType.Cube:PrimitiveType.Capsule);
                part.transform.SetParent(fitting.transform,false);
                part.transform.localPosition=flight?new Vector3(i==0?0:i==1?-.22f:.22f,0,0):new Vector3(0,i==0?.23f:i==1?.68f:.78f,i==2?.25f:0);
                part.transform.localScale=flight?(i==0?new Vector3(.38f,.17f,.42f):new Vector3(.20f,.12f,.25f)):
                    (i==0?new Vector3(.52f,.46f,.52f):i==1?new Vector3(.28f,.42f,.28f):new Vector3(.18f,.18f,.57f));
                if(!flight&&i==2)part.transform.localRotation=Quaternion.Euler(90,0,0);
                if(CrestMap.Root)part.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(0x697980);
            }
            CrestMetricArt.Sanitize(fitting);
            if(!CrestMetricArt.Fit(go.name,visual.transform,fitting.transform,CrestMetricArt.MeshRenderers(fitting),
                flight?.76f:1.08f,flight?1f:1.70f,flight?CrestMetricArt.Origin.Center:CrestMetricArt.Origin.Ground,!flight))
            {Destroy(visual);Destroy(go);return null;}
            var art=go.AddComponent<CrestDeviceArt>();art.metric=CrestMetricArt.Bind(go.transform,visual.transform);
            art.drone=flight;art.seed=parent.GetInstanceID()*.017f;art.metricFitting=fitting.transform;art.metricMeshes=CrestMetricArt.MeshRenderers(fitting);art.metricCap=flight?1f:1.70f;
            if(flight){art.follow=parent;go.transform.position=art.DesiredFlightPosition();art.metric.Sync();}
            return art;
        }
        static CrestDeviceArt Make(Transform parent,bool flight)
        {
            int k=flight?1:0;string dir=Folder(flight);
            if(!loaded[k]){loaded[k]=true;prefabs[k]=Resources.Load<GameObject>(dir+(flight?"Drone":"Turret"));if(!prefabs[k])Debug.LogWarning("[SC] Cosmetic device model not found: "+dir);}
            if(!prefabs[k])return Fallback(parent,flight);
            var go=new GameObject(flight?"SC cosmetic hovering drone":"SC cosmetic sentry art");go.layer=2;go.transform.SetParent(parent,false);
            var visual=CrestMetricArt.MakeRoot(flight?"Drone":"Turret");
            var fitting=new GameObject("Metre fitting").transform;fitting.SetParent(visual.transform,false);
            var model=Instantiate(prefabs[k],fitting,false);model.name="Model";
            model.transform.localPosition=Vector3.zero;
            CrestMetricArt.Sanitize(model);
            var renderers=CrestMetricArt.MeshRenderers(model);
            if(!CrestMetricArt.Fit(flight?"Drone":"Turret",visual.transform,fitting,renderers,
                flight?.76f:1.08f,flight?1.00f:1.70f,
                flight?CrestMetricArt.Origin.Center:CrestMetricArt.Origin.Ground,!flight))
            {Destroy(visual);Destroy(go);return Fallback(parent,flight);}
            var mat=GetMaterial(flight);
            if(mat)foreach(var r in renderers){
                if(!r || !(r is MeshRenderer || r is SkinnedMeshRenderer))continue;
                var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++)mats[i]=mat;r.sharedMaterials=mats;
            }
            var art=go.AddComponent<CrestDeviceArt>();art.metric=CrestMetricArt.Bind(go.transform,visual.transform);art.drone=flight;art.seed=parent.GetInstanceID()*.017f;art.metricFitting=fitting;art.metricMeshes=renderers;art.metricCap=flight?1f:1.70f;
            art.yawPivot=Named(model.transform,"SC_TurretYaw");
            art.forwardMarker=Named(model.transform,"SC_TurretForward");
            art.muzzle=Named(model.transform,flight?"SC_DroneVisualPoint":"SC_TurretMuzzle");
            if(!art.muzzle)art.muzzle=art.forwardMarker;
            if(art.yawPivot){
                art.restYaw=art.yawPivot.localRotation;
                art.restForward=art.forwardMarker?art.yawPivot.parent.InverseTransformDirection(art.forwardMarker.position-art.yawPivot.position):art.restYaw*Vector3.forward;
            }
            else if(!flight)Debug.LogWarning("[SC] Turret decorative yaw node missing; base remains stationary.");
            if(flight){art.follow=parent;go.transform.position=art.DesiredFlightPosition();art.metric.Sync();art.SetupJets(model.transform);}
            return art;
        }
        void SetupJets(Transform model)
        {
            var shader=Resources.Load<Shader>(Path+"DroneJet");
            if(!shader || !shader.isSupported)return;
            if(!jetMaterial)jetMaterial=new Material(shader){name="SC shared hovering plume"};
            if(!jetMesh){
                const int sides=12,rows=5;
                var verts=new Vector3[(sides+1)*rows];var uv=new Vector2[verts.Length];var tris=new int[(rows-1)*sides*6];int t=0;
                for(int y=0;y<rows;y++)for(int x=0;x<=sides;x++){
                    float v=y/(float)(rows-1),a=x*Mathf.PI*2/sides,r=Mathf.Lerp(.038f,.003f,v);int i=y*(sides+1)+x;
                    verts[i]=new Vector3(Mathf.Cos(a)*r,-v*.22f,Mathf.Sin(a)*r);uv[i]=new Vector2(x/(float)sides,v);
                    if(y<rows-1 && x<sides){int b=i+sides+1;tris[t++]=i;tris[t++]=b;tris[t++]=i+1;tris[t++]=i+1;tris[t++]=b;tris[t++]=b+1;}
                }
                jetMesh=new Mesh{name="SC visual tapered hover plume",vertices=verts,uv=uv,triangles=tris};jetMesh.RecalculateBounds();jetMesh.UploadMeshData(true);
            }
            for(int i=0;i<2;i++){
                jetPoints[i]=Named(model,i==0?"SC_DroneJetL":"SC_DroneJetR");
                if(!jetPoints[i])continue;
                var go=new GameObject("SC blue-white hover trail");go.layer=2;go.transform.SetParent(metric.Visual,false);
                var mf=go.AddComponent<MeshFilter>();mf.sharedMesh=jetMesh;
                var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=jetMaterial;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
                jetVisuals[i]=go.transform;
            }
            // Both markers are authored at the back two downward lift vents. The direction
            // opposite their midpoint identifies the art's nose despite FBX axis conversion.
            var marker=Named(model,"SC_DroneForward");
            Vector3 localNose=marker?metric.Visual.InverseTransformPoint(marker.position):
                jetPoints[0] && jetPoints[1]?-(metric.Visual.InverseTransformPoint(jetPoints[0].position)+metric.Visual.InverseTransformPoint(jetPoints[1].position))*.5f:Vector3.forward;
            localNose.y=0;
            if(localNose.sqrMagnitude>.0001f)droneYawCorrection=Vector3.SignedAngle(localNose,Vector3.forward,Vector3.up);
        }
        void AnimateJets()
        {
            for(int i=0;i<2;i++)if(jetVisuals[i] && jetPoints[i]){
                jetVisuals[i].SetPositionAndRotation(jetPoints[i].position,transform.rotation);
                jetVisuals[i].localScale=new Vector3(1,.82f+Mathf.Abs(Mathf.Sin(Time.time*11+seed+i*.8f))*.30f,1);
            }
        }
        public static CrestDeviceArt CreateTurret(Transform parent)=>Make(parent,false);
        public static CrestDeviceArt CreateDrone(Transform parent)=>Make(parent,true);
        bool authoritative;Vector3 replicatedFlight;
        public void SetAuthoritativePosition(Vector3 position){authoritative=true;replicatedFlight=position;}
        Vector3 DesiredFlightPosition()
        {
            if(authoritative)return replicatedFlight;
            if(!follow)return transform.position;
            // Pure scenic following/hover and banking. Distance jumps reset visual lag.
            return follow.position+follow.right*1.14f-follow.forward*.65f+Vector3.up*(.95f+.075f*Mathf.Sin(Time.time*3.1f+seed));
        }
        public void Cue(Vector3 target)
        {
            if(!float.IsFinite(target.x)||!float.IsFinite(target.y)||!float.IsFinite(target.z))return;
            aim=target;cueUntil=Time.time+.45f;
        }
        public Vector3 VisualOrigin(Vector3 fallback)=>muzzle?muzzle.position:(drone?transform.position:fallback);
        void OnEnable(){if(drone)initialized=false;}
        void GuardMetric()
        {
            if(!metric||!metricFitting||metricMeshes==null||Time.time<nextMetricCheck)return;
            nextMetricCheck=Time.time+.25f;
            if(!CrestMetricArt.TryWorldSize(metric.Visual,metricMeshes,out var size,out float diameter))
            {CrestMetricArt.Reject(name,size,"invalid animated device bounds");metric.SetCameraHidden(true);return;}
            if(diameter<=metricCap+.002f)return;
            // Keep the pivot and proportions; clamp only cosmetic moving parts' aggregate.
            float scale=metricCap/diameter;
            metricFitting.localScale*=scale;metricFitting.localPosition*=scale;
            if(!CrestMetricArt.TryWorldSize(metric.Visual,metricMeshes,out size,out diameter)||diameter>metricCap+.002f)
            {CrestMetricArt.Reject(name,size,"animated device exceeds physical cap");metric.SetCameraHidden(true);}
        }
        void LateUpdate()
        {
            if(drone){
                if(!follow)return;
                float dt=Mathf.Max(.001f,Time.deltaTime);var desired=DesiredFlightPosition();
                if(!initialized){
                    flightPosition=desired-Vector3.up*.65f;transform.position=flightPosition;velocity=Vector3.zero;lastFollow=follow.position;initialized=true;
                }else if((flightPosition-desired).sqrMagnitude>36){
                    flightPosition=desired;transform.position=desired;velocity=Vector3.zero;lastFollow=follow.position;
                }
                var v=(follow.position-lastFollow)/dt;lastFollow=follow.position;
                flightPosition=Vector3.SmoothDamp(flightPosition,desired,ref velocity,.18f,9f,dt);transform.position=flightPosition;
                Vector3 flat=Vector3.ProjectOnPlane(cueUntil>Time.time?aim-transform.position:follow.forward,Vector3.up);
                if(flat.sqrMagnitude<.001f)flat=follow.forward;
                var level=Quaternion.LookRotation(flat.normalized,Vector3.up);
                Vector3 local=Quaternion.Inverse(level)*v;
                float pitch=Mathf.Clamp(local.z*1.9f,-12,12);
                float roll=Mathf.Clamp(-local.x*2.7f,-16,16)+Mathf.Sin(Time.time*2.3f+seed)*1.5f;
                transform.rotation=Quaternion.Slerp(transform.rotation,level*Quaternion.Euler(pitch,0,roll)*Quaternion.AngleAxis(droneYawCorrection,Vector3.up),1-Mathf.Exp(-11*dt));
                if(metric)metric.Sync();GuardMetric();AnimateJets();return;
            }
            if(!yawPivot || !yawPivot.parent)return;
            var axis=yawPivot.parent.InverseTransformDirection(transform.up).normalized;
            Vector3 reference=Vector3.ProjectOnPlane(restForward,axis);
            if(reference.sqrMagnitude<.0001f)return;
            float angle=Mathf.Sin(Time.time*.75f+seed)*28; // idle animation only
            if(cueUntil>Time.time){
                var dir=Vector3.ProjectOnPlane(yawPivot.parent.InverseTransformDirection(aim-yawPivot.position),axis);
                if(dir.sqrMagnitude>.0001f)angle=Vector3.SignedAngle(reference,dir,axis);
            }
            var desiredYaw=Quaternion.AngleAxis(angle,axis)*restYaw;
            yawPivot.localRotation=Quaternion.RotateTowards(yawPivot.localRotation,desiredYaw,420f*Time.deltaTime);
            if(metric)metric.Sync();GuardMetric();
        }
#if UNITY_EDITOR
        public static void ValidateMetricForLab(Transform parent)
        {
            for(int i=0;i<2;i++)
            {
                bool flight=i==1;var art=Make(parent,flight);
                if(!art||!art.metric){Debug.LogError("[SC metric art] Missing "+(flight?"Drone":"Turret"));continue;}
                var mesh=CrestMetricArt.MeshRenderers(art.metric.Visual.gameObject);
                if(CrestMetricArt.TryWorldSize(art.metric.Visual,mesh,out var size,out float diameter)&&diameter<=(flight?1.25f:1.702f))
                    Debug.Log("[SC metric art] "+(flight?"Drone (including hover FX)":"Turret")+" "+size.ToString("F3")+" m; diameter "+diameter.ToString("F3")+" m");
                else Debug.LogError("[SC metric art] Device world bounds failed: "+art.name);
            }
        }
#endif
        public static void PresentCue(int kind,Vector3 oldOrigin,Vector3 target,int actorKey,float seconds,float radius)
        {
            Vector3 origin=oldOrigin;
            foreach(var p in CrestPlayer.All)if(p && p.IsSpawned && unchecked((int)p.NetworkObjectId)==actorKey){
                origin=p.PresentDeviceCue(kind,oldOrigin,target);break;
            }
            // Existing fictional in-game line effect and endpoint; source is corrected cosmetically if available.
            CrestEffects.Show(0,origin,target,kind==TurretCue?0xffac43:0x83aaff,seconds,radius);
        }
    }
    public partial class CrestPlayer
    {
        CrestDeviceArt turretArt,droneArt;
        float pendingTurretUntil,pendingDroneUntil;
        Vector3 pendingTurretTarget,pendingDroneTarget;
        internal Vector3 PresentDeviceCue(int kind,Vector3 oldOrigin,Vector3 target)
        {
            if(kind==CrestDeviceArt.TurretCue){
                pendingTurretTarget=target;pendingTurretUntil=Time.time+.45f;
                var chosen=turretArt; if(secondTurretArt && secondTurretArt.gameObject.activeInHierarchy && (!chosen || !chosen.gameObject.activeInHierarchy || (secondTurretArt.transform.position-oldOrigin).sqrMagnitude<(chosen.transform.position-oldOrigin).sqrMagnitude))chosen=secondTurretArt;
                if(chosen && chosen.gameObject.activeInHierarchy){chosen.Cue(target);return chosen.VisualOrigin(oldOrigin);}
            }else{
                pendingDroneTarget=target;pendingDroneUntil=Time.time+.45f;
                var selectedDrone=droneArt;float distance=selectedDrone && selectedDrone.gameObject.activeInHierarchy?(selectedDrone.transform.position-oldOrigin).sqrMagnitude:float.MaxValue;
                foreach(var swarm in talentSwarmArt)if(swarm && swarm.gameObject.activeInHierarchy){float d=(swarm.transform.position-oldOrigin).sqrMagnitude;if(d<distance){distance=d;selectedDrone=swarm;}}
                if(selectedDrone && selectedDrone.gameObject.activeInHierarchy){selectedDrone.Cue(target);return selectedDrone.VisualOrigin(oldOrigin);}
            }
            return oldOrigin;
        }
        void TickDronePresentation()
        {
            if(!IsClient)return;
            bool active=Alive && CrestSession.Instance && CrestSession.Instance.Ready &&
                CrestSession.Instance.Phase.Value!=4 && CrestSession.Instance.Phase.Value!=9 && (TalentReplacesLegacyDrone?TalentDroneActive:Level(4)>0);
            if(active && !droneArt){
                droneArt=CrestDeviceArt.CreateDrone(transform);
                if(droneArt && pendingDroneUntil>Time.time)droneArt.Cue(pendingDroneTarget);
            }
            if(droneArt && active && TalentReplacesLegacyDrone)droneArt.SetAuthoritativePosition(TalentDronePosition.Value);
            if(droneArt && droneArt.gameObject.activeSelf!=active)droneArt.gameObject.SetActive(active);
        }
        bool MakeTurretPresentation(Transform root)
        {
            if(!IsClient)return false;
            turretArt=CrestDeviceArt.CreateTurret(root);
            if(turretArt && pendingTurretUntil>Time.time)turretArt.Cue(pendingTurretTarget);
            return turretArt;
        }
    }
}

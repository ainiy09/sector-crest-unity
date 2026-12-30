using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace SectorCrest.FullGame
{
    // Client cosmetic only. Position follows the existing game projectile; authoritative
    // impact cancels the matched presentation without changing collision or gameplay.
    public sealed class CrestGranitVisual : MonoBehaviour
    {
        const int Capacity=48;
        const string ResourcePath="SectorCrest/FullGame/Projectiles/Granit_EnergyCapsule";
        static readonly Dictionary<int,CrestGranitVisual> active=new Dictionary<int,CrestGranitVisual>();
        static readonly Dictionary<int,float> ended=new Dictionary<int,float>();
        static readonly List<int> expired=new List<int>();
        static Transform epoch;
        static GameObject prefab;
        static Material trailMaterial;
        static bool triedPrefab;
        Transform presentation;
        CrestMetricArt metric;
        TrailRenderer trail;
        Vector3 velocity,offset;
        float started,deadline;
        int stream;
        bool gravity,finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPool(){active.Clear();ended.Clear();expired.Clear();epoch=null;prefab=null;triedPrefab=false;if(trailMaterial)Destroy(trailMaterial);trailMaterial=null;}
        static void SyncEpoch()
        {
            Transform now=CrestSession.Instance?CrestSession.Instance.transform:null;
            if(epoch==now)return;
            active.Clear();ended.Clear();epoch=now;
        }
        static void Prune()
        {
            expired.Clear();foreach(var kv in ended)if(kv.Value<Time.time)expired.Add(kv.Key);
            foreach(int id in expired)ended.Remove(id);
            if(ended.Count>256)ended.Clear();
        }
        static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
        public static void Show(Vector3 origin,Vector3 velocity,int color,float life,bool gravity,Vector3 offset,int stream)
        {
            if(!Finite(origin)||!Finite(velocity)||!float.IsFinite(life)||life<=0)return;
            if(Application.isBatchMode && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            SyncEpoch();Prune();
            if(stream!=0 && ended.ContainsKey(stream))return;
            if(stream!=0 && active.TryGetValue(stream,out var old) && old)old.Finish(old.transform.position,false);
            if(active.Count>=Capacity){CrestGranitVisual oldest=null;foreach(var e in active.Values)if(e&&(!oldest||e.started<oldest.started))oldest=e;if(oldest)oldest.Finish(oldest.transform.position,false);}
            var go=new GameObject("SC Granit cosmetic flight");if(epoch)go.transform.SetParent(epoch,false);go.transform.position=origin;
            var fx=go.AddComponent<CrestGranitVisual>();fx.stream=stream;fx.velocity=velocity;fx.offset=Finite(offset)?offset:Vector3.zero;fx.gravity=gravity;fx.started=Time.time;fx.deadline=Time.time+Mathf.Min(life,8f);
            fx.CreateVisual(color);fx.Pose();if(stream!=0)active[stream]=fx;
        }
        public static void Impact(int stream,Vector3 at)
        {
            if(stream==0 || !Finite(at))return;
            SyncEpoch();Prune();ended[stream]=Time.time+3f;
            if(active.TryGetValue(stream,out var fx)&&fx)fx.Finish(at,true);
        }
        static bool FitCapsule(Transform anchor,int color,out CrestMetricArt metric)
        {
            metric=null;
            if(!triedPrefab){triedPrefab=true;prefab=Resources.Load<GameObject>(ResourcePath);if(!prefab)Debug.LogWarning("[SC metric art] Granit capsule resource missing; using cosmetic fallback.");}
            for(int attempt=0;attempt<2;attempt++)
            {
                if(attempt==0&&!prefab)continue;
                var visual=CrestMetricArt.MakeRoot("Granit energy capsule");
                var fitting=new GameObject("Metre fitting").transform;fitting.SetParent(visual.transform,false);
                GameObject model;
                if(attempt==0)
                {model=Instantiate(prefab,fitting,false);model.name="Granit energy capsule (decorative)";}
                else
                {
                    model=GameObject.CreatePrimitive(PrimitiveType.Capsule);model.name="Granit metric fallback";
                    model.transform.SetParent(fitting,false);model.transform.localRotation=Quaternion.Euler(90,0,0);
                    model.transform.localScale=new Vector3(.10f,.12f,.10f);
                    model.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(color);
                }
                CrestMetricArt.Sanitize(model);
                if(CrestMetricArt.Fit(attempt==0?"Granit capsule":"Granit fallback",visual.transform,fitting,
                    CrestMetricArt.MeshRenderers(model),.20f,.24f,CrestMetricArt.Origin.Center))
                {metric=CrestMetricArt.Bind(anchor,visual.transform);return true;}
                Destroy(visual);
            }
            return false;
        }
        void CreateVisual(int color)
        {
            var pivot=new GameObject("Visual anchor");presentation=pivot.transform;presentation.SetParent(transform,false);
            FitCapsule(presentation,color,out metric);
            if(!trailMaterial){var shader=Resources.Load<Shader>("SectorCrest/FullGame/Projectiles/CrestGranitTrail");if(shader&&shader.isSupported)trailMaterial=new Material(shader){name="SC Granit shared short trail"};}
            if(trailMaterial&&metric){var aft=new GameObject("Short decorative tail");aft.layer=2;aft.transform.SetParent(metric.Visual,false);aft.transform.localPosition=Vector3.back*.09f;trail=aft.AddComponent<TrailRenderer>();trail.sharedMaterial=trailMaterial;trail.shadowCastingMode=ShadowCastingMode.Off;trail.receiveShadows=false;trail.lightProbeUsage=LightProbeUsage.Off;trail.reflectionProbeUsage=ReflectionProbeUsage.Off;trail.time=.12f;trail.minVertexDistance=.055f;trail.startWidth=.05f;trail.endWidth=.004f;trail.numCornerVertices=2;trail.numCapVertices=1;trail.alignment=LineAlignment.View;trail.textureMode=LineTextureMode.Stretch;trail.startColor=new Color(1f,.50f,.24f,.85f);trail.endColor=new Color(1f,.15f,.03f,0f);trail.emitting=true;}
        }
#if UNITY_EDITOR
        public static void ValidateMetricForLab(Transform parent)
        {
            var anchor=new GameObject("Metric Granit validation");anchor.transform.SetParent(parent,false);
            if(FitCapsule(anchor.transform,0xff8844,out var metric)&&CrestMetricArt.TryWorldSize(metric.Visual,
                CrestMetricArt.MeshRenderers(metric.Visual.gameObject),out var size,out float diameter)&&diameter<=.242f)
                Debug.Log("[SC metric art] Granit capsule "+size.ToString("F3")+" m; any-angle cap "+diameter.ToString("F3")+" m");
            else Debug.LogError("[SC metric art] Granit world bounds failed.");
        }
#endif
        void Pose()
        {
            if(!presentation)return;
            float t=Time.time-started;
            presentation.localPosition=Vector3.Lerp(offset,Vector3.zero,Mathf.SmoothStep(0f,1f,t/.092f));
            if(velocity.sqrMagnitude>.00001f){var dir=velocity.normalized;presentation.rotation=Quaternion.LookRotation(dir,Mathf.Abs(Vector3.Dot(dir,Vector3.up))>.99f?Vector3.right:Vector3.up)*Quaternion.AngleAxis(t*290f,Vector3.forward);}
            if(metric)metric.Sync();
        }
        void Update()
        {
            if(finished)return;
            if(Time.time>=deadline){Finish(transform.position,false);return;}
            float dt=Time.deltaTime;Vector3 step=velocity*dt;if(gravity){Vector3 dv=Vector3.down*9.81f*dt;step+=dv*(.5f*dt);velocity+=dv;}
            transform.position+=step;Pose();
        }
        void Finish(Vector3 at,bool authoritative)
        {
            if(finished)return;finished=true;
            if(stream!=0 && active.TryGetValue(stream,out var self)&&self==this)active.Remove(stream);
            // Avoid snapping the trail across a large network correction; the impact has its own effect.
            if(authoritative && (at-transform.position).sqrMagnitude<.25f)transform.position=at;
            if(trail){trail.emitting=false;if(metric)foreach(var r in metric.Visual.GetComponentsInChildren<Renderer>(true))if(r!=trail)r.enabled=false;Destroy(gameObject,.15f);}else Destroy(gameObject);
        }
        void OnDestroy(){if(stream!=0 && active.TryGetValue(stream,out var self)&&self==this)active.Remove(stream);}
    }
}

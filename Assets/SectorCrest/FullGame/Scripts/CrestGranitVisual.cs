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
        void CreateVisual(int color)
        {
            if(!triedPrefab){triedPrefab=true;prefab=Resources.Load<GameObject>(ResourcePath);if(!prefab)Debug.LogWarning("[SC] Granit capsule resource missing; using cosmetic fallback.");}
            var pivot=new GameObject("Visual anchor");presentation=pivot.transform;presentation.SetParent(transform,false);
            if(prefab){var model=Instantiate(prefab,presentation,false);model.name="Granit energy capsule (decorative)";model.transform.localScale=Vector3.one*.202f;foreach(var col in model.GetComponentsInChildren<Collider>(true)){col.enabled=false;Destroy(col);}}
            else {var model=GameObject.CreatePrimitive(PrimitiveType.Capsule);model.name="Granit fallback (visual only)";var col=model.GetComponent<Collider>();if(col){col.enabled=false;Destroy(col);}model.transform.SetParent(presentation,false);model.transform.localRotation=Quaternion.Euler(90,0,0);model.transform.localScale=new Vector3(.10f,.12f,.10f);model.GetComponent<Renderer>().sharedMaterial=CrestMap.Material(color);}
            if(!trailMaterial){var shader=Resources.Load<Shader>("SectorCrest/FullGame/Projectiles/CrestGranitTrail");if(shader&&shader.isSupported)trailMaterial=new Material(shader){name="SC Granit shared short trail"};}
            if(trailMaterial){var aft=new GameObject("Short decorative tail");aft.transform.SetParent(presentation,false);aft.transform.localPosition=Vector3.back*.09f;trail=aft.AddComponent<TrailRenderer>();trail.sharedMaterial=trailMaterial;trail.shadowCastingMode=ShadowCastingMode.Off;trail.receiveShadows=false;trail.lightProbeUsage=LightProbeUsage.Off;trail.reflectionProbeUsage=ReflectionProbeUsage.Off;trail.time=.12f;trail.minVertexDistance=.055f;trail.startWidth=.075f;trail.endWidth=.004f;trail.numCornerVertices=2;trail.numCapVertices=1;trail.alignment=LineAlignment.View;trail.textureMode=LineTextureMode.Stretch;trail.startColor=new Color(1f,.50f,.24f,.85f);trail.endColor=new Color(1f,.15f,.03f,0f);trail.emitting=true;}
        }
        void Pose()
        {
            if(!presentation)return;
            float t=Time.time-started;
            presentation.localPosition=Vector3.Lerp(offset,Vector3.zero,Mathf.SmoothStep(0f,1f,t/.092f));
            if(velocity.sqrMagnitude>.00001f){var dir=velocity.normalized;presentation.rotation=Quaternion.LookRotation(dir,Mathf.Abs(Vector3.Dot(dir,Vector3.up))>.99f?Vector3.right:Vector3.up)*Quaternion.AngleAxis(t*290f,Vector3.forward);}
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
            if(trail){trail.emitting=false;foreach(var r in presentation.GetComponentsInChildren<Renderer>(true))if(r!=trail)r.enabled=false;Destroy(gameObject,.15f);}else Destroy(gameObject);
        }
        void OnDestroy(){if(stream!=0 && active.TryGetValue(stream,out var self)&&self==this)active.Remove(stream);}
    }
}

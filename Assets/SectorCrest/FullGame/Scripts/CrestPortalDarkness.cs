using System.Collections.Generic;
using UnityEngine;

namespace SectorCrest.FullGame
{
    public static partial class CrestMap
    {
        internal readonly struct PortalShadeArea
        {
            public readonly Vector3 origin,n,t;
            public readonly float width,height;
            public PortalShadeArea(Vector3 origin,Vector3 n,float width,float height)
            {this.origin=origin;this.n=n;t=Vector3.Cross(Vector3.up,n);this.width=width;this.height=height;}
        }
        internal static readonly List<PortalShadeArea> PortalShadeAreas=new List<PortalShadeArea>();
        static readonly Dictionary<Vector3,Vector2> portalClearance=new Dictionary<Vector3,Vector2>();
        static float IngressWidth(bool broad)=>broad?8.5f:4.8f;
        static float IngressHeight(bool broad,float y)=>broad?(y< -2f?5.12f:6.2f):4.4f;
        static void RegisterPortalShade(Vector3 origin,Vector3 n,float width,float height,Vector3 spawn,bool broad)
        {
            PortalShadeAreas.Add(new PortalShadeArea(origin,n,width,height));
            // Width argument for Hidden is a half-width. Use conservative visible clearance
            // and lower-ceiling scaled height, not just the collision-box opening.
            portalClearance[spawn]=broad?new Vector2(3.45f,height*(5.5f/6.2f)-.10f):new Vector2(1.65f,3.40f);
        }
        public static bool PortalFits(Vector3 spawn,float actorHeight,float actorHalfWidth)
            =>!portalClearance.TryGetValue(spawn,out var clear)||(actorHeight<=clear.y&&actorHalfWidth<=clear.x);
        internal static float PortalShadeAt(Vector3 position)
        {
            float tint=1f;
            foreach(var a in PortalShadeAreas)
            {
                var d=position-a.origin;
                if(d.y<-.65f||d.y>a.height+.4f)continue;
                float depth=Vector3.Dot(d,a.n),side=Vector3.Dot(d,a.t);
                if(depth<-.9f||depth>16.2f||side< -a.width*.5f||side>(depth<8?a.width*.5f:a.width*1.5f))continue;
                tint=Mathf.Min(tint,Mathf.Lerp(1f,.075f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.9f,3.8f,depth))));
            }
            return Mathf.Min(tint,FissureShadeAt(position));
        }
    }

    // Presentation only; no damage, targeting, physics, hitboxes, material asset writes or
    // network variables. Per-renderer material blocks are restored as the mob leaves the darkness.
    // MPBs owned by another effect are never replaced. Player flashlight can reveal an actor.
    [DefaultExecutionOrder(900)]
    public sealed class CrestPortalDarkness : MonoBehaviour
    {
        sealed class Slot
        {
            public Renderer renderer;public Material material;public int index,baseProperty;
            public Color baseColor,emission,lastBase,lastEmission;
            public bool hasEmission,owned,blocked;
        }
        sealed class State
        {
            public Transform appearance;public readonly List<Slot> slots=new List<Slot>();
            public float factor=1f,nextProbe;
        }
        readonly Dictionary<CrestEnemy,State> active=new Dictionary<CrestEnemy,State>();
        readonly List<CrestEnemy> remove=new List<CrestEnemy>();
        readonly List<Material> shared=new List<Material>();
        MaterialPropertyBlock block;
        int baseId,colorId,emissionId;
        float next;
        void Awake()
        {
            block=new MaterialPropertyBlock();
            baseId=Shader.PropertyToID("_BaseColor");colorId=Shader.PropertyToID("_Color");emissionId=Shader.PropertyToID("_EmissionColor");
        }
        static Color Dim(Color c,float factor)=>new Color(c.r*factor,c.g*factor,c.b*factor,c.a);
        static bool Equal(Color a,Color b)=>(new Vector4(a.r-b.r,a.g-b.g,a.b-b.b,a.a-b.a)).sqrMagnitude<.000001f;
        bool StillOurs(Slot s)
        {
            if(!s.renderer||!s.owned)return false;
            shared.Clear();s.renderer.GetSharedMaterials(shared);if(s.index>=shared.Count)return false;
            block.Clear();s.renderer.GetPropertyBlock(block,s.index);
            return !block.isEmpty&&Equal(block.GetColor(s.baseProperty),s.lastBase)&&(!s.hasEmission||Equal(block.GetColor(emissionId),s.lastEmission));
        }
        void Restore(State state)
        {
            if(block==null)return;
            foreach(var slot in state.slots)
            {
                if(StillOurs(slot))slot.renderer.SetPropertyBlock(null,slot.index);
                slot.owned=false;
            }
        }
        void Collect(State state,Transform appearance)
        {
            Restore(state);state.slots.Clear();state.appearance=appearance;state.factor=1f;
            if(!appearance)return;
            foreach(var renderer in appearance.GetComponentsInChildren<Renderer>(true))
            {
                if(!renderer||(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer))||renderer.HasPropertyBlock())continue;
                shared.Clear();renderer.GetSharedMaterials(shared);
                for(int index=0;index<shared.Count;index++)
                {
                    var mat=shared[index];if(!mat)continue;
                    int property=mat.HasProperty(baseId)?baseId:mat.HasProperty(colorId)?colorId:-1;
                    if(property<0)continue;
                    var slot=new Slot{renderer=renderer,index=index,material=mat,baseProperty=property,baseColor=mat.GetColor(property),hasEmission=mat.HasProperty(emissionId)};
                    if(slot.hasEmission)slot.emission=mat.GetColor(emissionId);
                    state.slots.Add(slot);
                }
            }
        }
        void Apply(State state,float factor)
        {
            foreach(var s in state.slots)
            {
                if(s.blocked||!s.renderer||!s.material)continue;
                shared.Clear();s.renderer.GetSharedMaterials(shared);
                if(s.index>=shared.Count||shared[s.index]!=s.material)
                {
                    if(StillOurs(s))s.renderer.SetPropertyBlock(null,s.index);
                    s.owned=false;s.blocked=true;continue;
                }
                // A renderer-level block added by a hit/other visual effect takes priority
                // over our per-slot tint. Relinquish this renderer instead of masking the effect.
                block.Clear();s.renderer.GetPropertyBlock(block);
                if(!block.isEmpty){if(StillOurs(s))s.renderer.SetPropertyBlock(null,s.index);s.owned=false;s.blocked=true;continue;}
                block.Clear();s.renderer.GetPropertyBlock(block,s.index);
                if(s.owned)
                {
                    if(block.isEmpty||!Equal(block.GetColor(s.baseProperty),s.lastBase)||(s.hasEmission&&!Equal(block.GetColor(emissionId),s.lastEmission)))
                    {s.owned=false;s.blocked=true;continue;}
                }
                else if(!block.isEmpty){s.blocked=true;continue;}
                s.lastBase=Dim(s.baseColor,factor);block.SetColor(s.baseProperty,s.lastBase);
                if(s.hasEmission){s.lastEmission=Dim(s.emission,factor);block.SetColor(emissionId,s.lastEmission);}
                s.renderer.SetPropertyBlock(block,s.index);s.owned=true;
            }
        }
        static float FlashReveal(CrestEnemy enemy,float factor)
        {
            if(factor>.95f)return factor;
            var player=CrestPlayer.Local;if(!player||!player.FlashlightOn.Value||!player.view)return factor;
            var origin=player.view.transform.position;
            var delta=enemy.transform.position-origin;float distance=delta.magnitude;
            if(distance>.1f&&distance<20f&&Vector3.Dot(player.view.transform.forward,delta/distance)>.90f)
            {
                if(!Physics.Linecast(origin,enemy.transform.position,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    (hit.collider&&hit.collider.transform.IsChildOf(enemy.transform)))
                    factor=Mathf.Max(factor,Mathf.Lerp(.96f,.55f,distance/20f));
            }
            return factor;
        }
        void LateUpdate()
        {
            if(block==null||Time.unscaledTime<next)return;next=Time.unscaledTime+.05f;
            foreach(var actor in CrestEnemy.All)
            {
                if(!actor||!actor.IsSpawned)continue;
                float value=CrestMap.PortalShadeAt(actor.transform.position);
                value=FlashReveal(actor,value);
                if(value>.999f)
                {
                    if(active.TryGetValue(actor,out var old)){Restore(old);active.Remove(actor);}
                    continue;
                }
                if(!active.TryGetValue(actor,out var state)){state=new State();active.Add(actor,state);}
                var appearance=actor.transform.Find("Appearance");
                if(state.appearance!=appearance)Collect(state,appearance);
                if(Mathf.Abs(state.factor-value)>.008f||state.factor==1f||Time.unscaledTime>=state.nextProbe){Apply(state,value);state.factor=value;state.nextProbe=Time.unscaledTime+.25f;}
            }
            remove.Clear();
            foreach(var pair in active)if(!pair.Key||!pair.Key.IsSpawned){Restore(pair.Value);remove.Add(pair.Key);}
            foreach(var key in remove)active.Remove(key);
        }
        void OnDisable(){foreach(var state in active.Values)Restore(state);active.Clear();}
    }
}

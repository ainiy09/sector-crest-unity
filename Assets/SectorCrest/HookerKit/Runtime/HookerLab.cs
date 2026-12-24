using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.HookerKit
{
    // Independent preview/test dummy, no dependencies on CrestEnemy, CrestSession or network gameplay.
    public sealed class HookerLab : MonoBehaviour
    {
        public GameObject model,animationRoot;
        public Camera labCamera;
        public HookerVisual visual;
        public HookerHitboxes hitboxes;
        public Transform previewTarget;
        public AnimationClip[] clips=Array.Empty<AnimationClip>();
        AnimationClip clip;
        string playing="SC_Idle",hit="Click model to inspect hit zones.";
        bool loop=true,paused,hookTest,hookCamera,willHit,contactResolved,showWires;
        float time,speed=1,orbit=55,zoom=8f,lift=2.8f,targetDistance=5f;
        Vector3 targetStart;
        Vector2 panelScroll;
        readonly List<GameObject> wires=new List<GameObject>();
        readonly List<Mesh> ownedMeshes=new List<Mesh>();
        readonly List<Material> ownedMats=new List<Material>();
        public Transform movementRoot;
        public CapsuleCollider locomotionCapsule;

        void Start()
        {
            if(!model || !animationRoot || !visual || !previewTarget || !hitboxes)
            {Debug.LogError("Hooker Lab incomplete. Rebuild via Tools.",this);enabled=false;return;}
            foreach(var a in model.GetComponentsInChildren<Animator>(true))a.enabled=false;
            foreach(var a in model.GetComponentsInChildren<Animation>(true))a.enabled=false;
            if(!visual.Initialize(model)){enabled=false;return;}
            ResetTarget();
            BuildWires();Play("SC_Idle",true);CameraPose();
        }
        AnimationClip Match(string name)
        {
            foreach(var c in clips)if(c&&c.name==name)return c;
            foreach(var c in clips)if(c&&c.name.StartsWith(name+"_",StringComparison.OrdinalIgnoreCase))return c;
            return null;
        }
        void ResetTarget()
        {
            if(!previewTarget||!model)return;
            previewTarget.position=model.transform.position + model.transform.forward*targetDistance;
            targetStart=previewTarget.position;
        }
        public void Play(string name,bool looping=false)
        {
            var c=Match(name);if(!c){hit="Missing clip "+name;return;}
            playing=name;clip=c;time=0;loop=looping;paused=false;hookTest=false;hookCamera=false;contactResolved=false;
            visual.ResetVisual();ResetTarget();clip.SampleAnimation(animationRoot,0);
        }
        void Throw(bool success)
        {
            Play("SC_HookSequence",false);if(playing!="SC_HookSequence")return;
            hookTest=true;hookCamera=true;willHit=success;contactResolved=false;
            visual.BeginVisual(targetStart+Vector3.up*.92f);
        }
        void Update()
        {
            if(!clip||paused)return;
            float previous=time,next=time+Time.deltaTime*speed;
            if(loop)next%=Mathf.Max(.001f,clip.length);
            else next=Mathf.Min(clip.length,next);
            time=next;
            if(hookTest && previous<HookerVisual.ReleaseAt && time>=HookerVisual.ReleaseAt)
            {clip.SampleAnimation(animationRoot,HookerVisual.ReleaseAt);visual.SetElapsed(HookerVisual.ReleaseAt);}
            if(hookTest && previous<HookerVisual.ContactAt && time>=HookerVisual.ContactAt)
            {clip.SampleAnimation(animationRoot,HookerVisual.ContactAt);ResolvePreviewAt(HookerVisual.ContactAt);MoveDummyAt(HookerVisual.ContactAt);visual.SetElapsed(HookerVisual.ContactAt);}
            if(hookTest && previous<HookerVisual.PullEnd && time>=HookerVisual.PullEnd && willHit)
            {
                float last=HookerVisual.PullEnd-.0001f;
                clip.SampleAnimation(animationRoot,last);MoveDummyAt(last);visual.SetElapsed(last);
                clip.SampleAnimation(animationRoot,HookerVisual.PullEnd);MoveDummyAt(HookerVisual.PullEnd);visual.SetElapsed(HookerVisual.PullEnd);
            }
            clip.SampleAnimation(animationRoot,time);
            if(hookTest)
            {
                ResolvePreviewAt(time);MoveDummyAt(time);visual.SetElapsed(time);
            }
            if(!loop&&time>=clip.length-.0001f)
            {
                if(playing=="SC_Death" || playing.StartsWith("SC_Crawl",StringComparison.Ordinal)||playing=="SC_FallToCrawl"){paused=true;return;}
                // Leave target at pulled final position to demonstrate actual distance.
                if(hookTest){visual.ResetVisual();hookTest=false;paused=true;return;}
                Play("SC_Idle",true);
            }
        }
        void ResolvePreviewAt(float at)
        {
            if(contactResolved||at<HookerVisual.ContactAt)return;
            if(!willHit)previewTarget.position=targetStart+model.transform.right*2.15f;
            visual.Resolve(willHit,willHit?previewTarget:null,targetStart+Vector3.up*.92f);
            contactResolved=true;
        }
        void MoveDummyAt(float at)
        {
            if(!contactResolved||!willHit)return;
            // Lab dummy only, mimic existing 6.65 m/s for 0.44s; no gameplay mutation.
            Vector3 delta=model.transform.position-targetStart;delta.y=0;
            float travel=Mathf.Min(Mathf.Max(0,delta.magnitude-1.10f),6.65f*Mathf.Clamp(at-HookerVisual.ContactAt,0,HookerVisual.PullEnd-HookerVisual.ContactAt));
            previewTarget.position=targetStart+delta.normalized*travel;
        }
        // Seek either direction by rebuilding the cosmetic state from its exact release/contact keys.
        // This avoids stale latched targets, detached hooks and world-space chain links.
        void Seek(float desired)
        {
            if(!clip)return;paused=true;time=Mathf.Clamp(desired,0,clip.length);
            if(!hookCamera){clip.SampleAnimation(animationRoot,time);return;}
            ResetTarget();contactResolved=false;hookTest=true;
            clip.SampleAnimation(animationRoot,0);visual.BeginVisual(targetStart+Vector3.up*.92f);
            void At(float at)
            {clip.SampleAnimation(animationRoot,at);ResolvePreviewAt(at);MoveDummyAt(at);visual.SetElapsed(at);}
            if(time>=HookerVisual.ReleaseAt)At(HookerVisual.ReleaseAt);
            if(time>=HookerVisual.ContactAt)At(HookerVisual.ContactAt);
            if(time>=HookerVisual.PullEnd&&willHit){At(HookerVisual.PullEnd-.0001f);At(HookerVisual.PullEnd);}
            At(time);
        }
        void CameraPose()
        {
            if(!labCamera||!model)return;
            var center=model.transform.position+model.transform.forward*(hookCamera?targetDistance*.30f:0)+Vector3.up*.9f;
            float a=orbit*Mathf.Deg2Rad;
            labCamera.transform.position=center+new Vector3(Mathf.Sin(a)*zoom,lift,Mathf.Cos(a)*zoom);
            labCamera.transform.LookAt(center);labCamera.orthographicSize=hookCamera?3.6f:Mathf.Clamp(zoom*.33f,1.15f,5.5f);
        }

        void OnGUI()
        {
            if(!model)return;
            GUILayout.BeginArea(SectorCrest.FullGame.CrestLabFrame.Panel(335),GUI.skin.box);
            panelScroll=GUILayout.BeginScrollView(panelScroll);
            GUILayout.Label("SECTOR CREST / HOOKER LAB");
            GUILayout.Label(playing+(clip?$" {time:F2}/{clip.length:F2}s":""));
            GUILayout.Label($"Hook: {(visual.IsDetached?"detached":"docked")} | links {visual.ActiveLinks}");
            GUILayout.Label(hit);
            if(clip){float seek=GUILayout.HorizontalSlider(time,0,clip.length);if(Mathf.Abs(seek-time)>.0005f)Seek(seek);}
            if(GUILayout.Button("Throw — hit / pull"))Throw(true);
            if(GUILayout.Button("Throw — miss / retract"))Throw(false);
            GUILayout.Label("Target distance");targetDistance=GUILayout.HorizontalSlider(targetDistance,3.2f,9f);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Idle"))Play("SC_Idle",true);
            if(GUILayout.Button("Walk"))Play("SC_Walk",true);
            if(GUILayout.Button("Run"))Play("SC_Run",true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Melee A"))Play("SC_Melee");
            if(GUILayout.Button("Melee B"))Play("SC_MeleeB");
            if(GUILayout.Button("Hit"))Play("SC_Hit");
            GUILayout.EndHorizontal();
            if(GUILayout.Button("Fall to crawl"))Play("SC_FallToCrawl");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Crawl L"))Play("SC_CrawlLeft",true);
            if(GUILayout.Button("Crawl R"))Play("SC_CrawlRight",true);
            if(GUILayout.Button("Crawl both"))Play("SC_CrawlBoth",true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Crawl attack"))Play("SC_CrawlAttack");
            if(GUILayout.Button("Death"))Play("SC_Death");
            GUILayout.EndHorizontal();
            if(GUILayout.Button("Vault low"))Play("SC_VaultLow");
            if(GUILayout.Button("Ladder climb"))Play("SC_LadderLoop",true);
            if(GUILayout.Button("Ladder down"))Play("SC_LadderDown",true);
            if(GUILayout.Button("Other animations"))showOther=!showOther;
            if(showOther)
                foreach(var c in clips)if(c && GUILayout.Button(c.name))
                    Play(c.name,c.name.Contains("Idle")||c.name.Contains("Walk")||c.name=="SC_Run"||c.name.Contains("Loop"));
            bool w=GUILayout.Toggle(showWires,"Show hitbox contours");
            if(w!=showWires){showWires=w;foreach(var o in wires)if(o)o.SetActive(w);}
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(paused?"Resume":"Pause"))paused=!paused;
            if(GUILayout.Button(speed>.5f?"1x":"0.25x"))speed=speed>.5f?.25f:1f;
            if(GUILayout.Button("Reset")){speed=1;Play("SC_Idle",true);}
            GUILayout.EndHorizontal();
            GUILayout.Label("Orbit / Zoom / Height");
            orbit=GUILayout.HorizontalSlider(orbit,-180,180);zoom=GUILayout.HorizontalSlider(zoom,3.2f,13);lift=GUILayout.HorizontalSlider(lift,.4f,7);
            CameraPose();
            GUILayout.Label("Red = head, green = organic arm/leg, amber = launcher, cyan = body.\nRelease .48s / contact .66s / pull .44s. Lab is visual-only.");
            GUILayout.EndScrollView();GUILayout.EndArea();
            var e=Event.current;
            if(e.type==EventType.MouseDown&&e.button==0&&e.mousePosition.x>SectorCrest.FullGame.CrestLabFrame.Edge(335)&&labCamera)
            {
                Physics.SyncTransforms();
                var ray=labCamera.ScreenPointToRay(new Vector3(e.mousePosition.x,Screen.height-e.mousePosition.y,0));
                var hits=Physics.RaycastAll(ray,500f,~0,QueryTriggerInteraction.Collide);
                Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                hit="Miss / no damage trigger";
                foreach(var h in hits)
                {
                    if(!h.collider||!h.collider.isTrigger)continue;
                    var zone=h.collider.GetComponent<HookerHitZone>();
                    if(zone&&zone.transform.IsChildOf(model.transform))
                    {hit=zone.label+" / "+zone.kind+" / game zone "+zone.ExistingDamageZone;break;}
                }
            }
        }
        bool showOther;
        void BuildWires()
        {
            var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if(!shader)return;
            Material red=Mat(shader,new Color(1,.17f,.12f)),amber=Mat(shader,new Color(1,.68f,.08f)),green=Mat(shader,new Color(.2f,1,.35f)),blue=Mat(shader,new Color(.11f,.86f,1f));
            foreach(var zone in hitboxes.Zones)
            {
                if(!zone||!zone.DamageTrigger||!zone.DamageTrigger.sharedMesh)continue;
                Mesh src=zone.DamageTrigger.sharedMesh;
                var mesh=new Mesh{name="HookerHitWire"};mesh.vertices=src.vertices;
                var t=src.triangles;var edges=new HashSet<ulong>();var indices=new List<int>();
                void Edge(int a,int b)
                {
                    uint lo=(uint)Mathf.Min(a,b),hi=(uint)Mathf.Max(a,b);ulong key=((ulong)lo<<32)|hi;
                    if(edges.Add(key)){indices.Add(a);indices.Add(b);}
                }
                for(int i=0;i<t.Length;i+=3){Edge(t[i],t[i+1]);Edge(t[i+1],t[i+2]);Edge(t[i+2],t[i]);}
                mesh.SetIndices(indices.ToArray(),MeshTopology.Lines,0);mesh.RecalculateBounds();ownedMeshes.Add(mesh);
                var g=new GameObject("Hitbox wire preview");g.transform.SetParent(zone.transform,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.sharedMaterial=zone.kind==HookerHitKind.Head?red:zone.kind==HookerHitKind.Launcher?amber:zone.kind==HookerHitKind.Body?blue:green;
                g.SetActive(false);wires.Add(g);
            }
        }
        Material Mat(Shader shader,Color color)
        {
            var m=new Material(shader){color=color,hideFlags=HideFlags.DontSave};
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);if(m.HasProperty("_Color"))m.SetColor("_Color",color);
            ownedMats.Add(m);return m;
        }
        void OnDestroy(){foreach(var m in ownedMeshes)if(m)Destroy(m);foreach(var m in ownedMats)if(m)Destroy(m);}
    }
}

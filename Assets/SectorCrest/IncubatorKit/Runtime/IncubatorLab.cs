using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.IncubatorKit
{
    // Standalone inspection stand, not game mechanics. No new input package required.
    public sealed class IncubatorLab : MonoBehaviour
    {
        public GameObject model;
        public GameObject animationRoot;
        public AnimationClip[] clips = Array.Empty<AnimationClip>();
        public Camera labCamera;
        public IncubatorSpawnFx fx;
        private AnimationClip clip;
        private float time, speed = 1f, orbit = 25f;
        private bool phase2, loop, paused;
        private string current = "", hit = "Click the model to inspect a hitbox.";
        private readonly List<GameObject> wires = new List<GameObject>();
        private readonly List<Mesh> customMeshes = new List<Mesh>();
        private readonly List<Material> mats = new List<Material>();
        private bool showWires;

        void Start()
        {
            if (!model) { enabled = false; return; }
            foreach (var legacy in model.GetComponentsInChildren<Animation>(true)) legacy.enabled = false;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            if (!fx) fx = model.GetComponentInChildren<IncubatorSpawnFx>(true);
            if (!fx) fx = model.AddComponent<IncubatorSpawnFx>();
            if(!fx.Initialize(model)) Debug.LogWarning("Cocoon FX initialization failed.", this);
            if(!animationRoot) animationRoot=model;
            BuildWirePreview();
            SetClip("Idle", true);
            CameraPose();
        }

        AnimationClip FindClip(string name)
        {
            foreach (var c in clips)
                if (c && (c.name == name || c.name.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase))) return c;
            return null;
        }
        public void SetClip(string name, bool looping = false)
        {
            var found = FindClip(name);
            if (!found)
            {
                hit = "Missing animation clip: " + name;
                Debug.LogWarning(hit, this); return;
            }
            fx.StopFx();
            clip = found; current = name; time = 0; loop = looping; paused = false;
            clip.SampleAnimation(animationRoot, 0);
            if (name == "LayCocoon") fx.PlayLay();
            else if (name == "Hatch") fx.PlayHatch();
            else if (name == "MultiSpawn") fx.PlayMulti();
            else if (name == "PhaseTransition") fx.PlayTransition();
            fx.SetPreviewTime(0f);
        }
        void Update()
        {
            // Preview clock drives both pose and cocoon effect so slow-motion remains synchronized.
            if (clip && !paused)
            {
                time += Time.deltaTime * speed;
                if (time >= clip.length)
                {
                    if (loop) time %= Mathf.Max(.001f, clip.length);
                    else
                    {
                        clip.SampleAnimation(animationRoot, clip.length);
                        if (current == "Death") { paused = true; return; }
                        if (current == "PhaseTransition") phase2 = true;
                        SetClip(phase2 ? "IdlePhase2" : "Idle", true);
                        return;
                    }
                }
                clip.SampleAnimation(animationRoot, Mathf.Clamp(time,0,clip.length));
                fx.SetPreviewTime(Mathf.Clamp(time,0,clip.length));
            }
        }

        Vector2 panelScroll; float zoom=8.5f, lift=3.2f;
        void CameraPose()
        {
            if (!labCamera || !model) return;
            var center = model.transform.position + Vector3.up * 1.55f;
            float a = orbit * Mathf.Deg2Rad;
            labCamera.transform.position = center + new Vector3(Mathf.Sin(a)*zoom, lift, Mathf.Cos(a)*zoom);
            labCamera.transform.LookAt(center);
        }

        void OnGUI()
        {
            if (!model) return;
            GUILayout.BeginArea(SectorCrest.FullGame.CrestLabFrame.Panel(310, true),GUI.skin.box);
            panelScroll=GUILayout.BeginScrollView(panelScroll);
            GUILayout.Label("SECTOR CREST / INCUBATOR LAB");
            GUILayout.Label("Phase " + (phase2 ? "2" : "1") + " | " + current +
                (clip ? $"  {time:F2}/{clip.length:F2}s" : ""));
            GUILayout.Label(hit);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Idle")) SetClip(phase2?"IdlePhase2":"Idle",true);
            if (GUILayout.Button("Move")) SetClip(phase2?"MovePhase2":"Move",true);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Lay cocoon")) SetClip("LayCocoon");
            if (GUILayout.Button("Hatch")) SetClip("Hatch");
            if (GUILayout.Button("Phase transition")) SetClip("PhaseTransition");
            if (GUILayout.Button("Multi spawn")) { phase2=true; SetClip("MultiSpawn"); }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Hit")) SetClip("Hit");
            if (GUILayout.Button("Death")) SetClip("Death");
            if (GUILayout.Button("Reset")) { phase2=false; speed=1; SetClip("Idle",true); }
            GUILayout.EndHorizontal();
            bool w = GUILayout.Toggle(showWires, "Show hitbox contours");
            if (w != showWires) { showWires=w; foreach (var o in wires) if(o) o.SetActive(w); }
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(paused?"Resume":"Pause")) paused=!paused;
            if(GUILayout.Button(speed<.5f?"1x":"0.25x")) speed=speed<.5f?1f:.25f;
            GUILayout.EndHorizontal();
            GUILayout.Label("Orbit camera");
            GUILayout.Label("Дистанция / высота");
            zoom=GUILayout.HorizontalSlider(zoom,1.5f,17);
            lift=GUILayout.HorizontalSlider(lift,-1.3f,10);
            CameraPose();
            float next=GUILayout.HorizontalSlider(orbit,-180,180);
            if (!Mathf.Approximately(next,orbit)) { orbit=next; CameraPose(); }
            GUILayout.Label("Hitbox test: click character outside panel.\nAmber = cocoon energy.\nVisual preview only; no damage logic.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            var e=Event.current;
            if (e.type==EventType.MouseDown && e.button==0 && e.mousePosition.x>SectorCrest.FullGame.CrestLabFrame.Edge(310) && labCamera)
            {
                Physics.SyncTransforms();
                var ray=labCamera.ScreenPointToRay(new Vector3(e.mousePosition.x,Screen.height-e.mousePosition.y,0));
                var hits=Physics.RaycastAll(ray,500f,~0,QueryTriggerInteraction.Collide);
                Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                hit="Miss / no damage trigger";
                foreach (var h in hits)
                    if(h.collider && h.collider.isTrigger && h.collider.transform.IsChildOf(model.transform))
                    { var zone=h.collider.GetComponent<IncubatorHitZone>(); hit=h.collider.name + (zone?" / "+zone.Kind:"") + " (" + h.distance.ToString("F2") + "m)"; break; }
            }
        }

        void BuildWirePreview()
        {
            var shader=Resources.Load<Shader>("IncubatorHitWire");
            if(!shader) shader=Shader.Find("Hidden/SectorCrest/IncubatorHitWire");
            if(!shader) { Debug.LogWarning("IncubatorHitWire shader missing.", this); return; }
            var head=MakeMaterial(shader,new Color(1f,.15f,.2f,.9f));
            var body=MakeMaterial(shader,new Color(1f,.69f,.12f,.85f));
            var limb=MakeMaterial(shader,new Color(.2f,1f,.42f,.9f));
            var ring=MakeMaterial(shader,new Color(.2f,.75f,1f,.95f));
            var hand=MakeMaterial(shader,new Color(.72f,.28f,1f,.95f));
            foreach(var c in model.GetComponentsInChildren<Collider>(true))
            {
                if(!c.isTrigger) continue;
                Mesh m=WireMesh(c); if(!m) continue;
                var wire=new GameObject("WirePreview");
                wire.transform.SetParent(c.transform,false);
                wire.AddComponent<MeshFilter>().sharedMesh=m;
                var mr=wire.AddComponent<MeshRenderer>();
                var zone=c.GetComponent<IncubatorHitZone>();
                mr.sharedMaterial=zone && zone.Kind==IncubatorHitKind.Head?head:zone && zone.Kind==IncubatorHitKind.Chamber?ring:
                    zone && zone.Kind==IncubatorHitKind.Foot?hand:zone && zone.Kind==IncubatorHitKind.Leg?limb:body;
                mr.shadowCastingMode=ShadowCastingMode.Off; mr.receiveShadows=false;
                wire.SetActive(false); wires.Add(wire); customMeshes.Add(m);
            }
            hit=wires.Count+" damage contours ready";
        }
        Material MakeMaterial(Shader s,Color c)
        {
            var m=new Material(s){hideFlags=HideFlags.DontSave};
            m.SetColor("_Color",c); mats.Add(m); return m;
        }
        static Mesh WireMesh(Collider c)
        {
            var v=new List<Vector3>(); var ix=new List<int>();
            Action<Vector3,Vector3> line=(a,b)=>{int i=v.Count;v.Add(a);v.Add(b);ix.Add(i);ix.Add(i+1);};
            if(c is BoxCollider box)
            {
                Vector3 h=box.size*.5f;
                Vector3[] p=new Vector3[8];
                for(int i=0;i<8;i++) p[i]=box.center+new Vector3((i&1)==0?-h.x:h.x,(i&2)==0?-h.y:h.y,(i&4)==0?-h.z:h.z);
                for(int i=0;i<8;i++) for(int bit=1;bit<8;bit*=2) if((i&bit)==0)line(p[i],p[i|bit]);
            }
            else if(c is CapsuleCollider cap)
            {
                Quaternion q=Quaternion.FromToRotation(Vector3.up,cap.direction==0?Vector3.right:cap.direction==2?Vector3.forward:Vector3.up);
                float r=cap.radius,h=Mathf.Max(0,cap.height*.5f-r);
                int n=24;
                Func<float,float,Vector3> p=(theta,phi)=>cap.center+q*new Vector3(
                    r*Mathf.Cos(phi)*Mathf.Cos(theta),r*Mathf.Sin(phi)+(phi<0?-h:h),
                    r*Mathf.Cos(phi)*Mathf.Sin(theta));
                // Cylindrical equators and longitudes plus hemispheres.
                for(int i=0;i<n;i++)
                {
                    float a=i*2*Mathf.PI/n,b=(i+1)*2*Mathf.PI/n;
                    Vector3 lo=cap.center+q*new Vector3(r*Mathf.Cos(a),-h,r*Mathf.Sin(a));
                    Vector3 hi=cap.center+q*new Vector3(r*Mathf.Cos(a),h,r*Mathf.Sin(a));
                    line(lo,cap.center+q*new Vector3(r*Mathf.Cos(b),-h,r*Mathf.Sin(b)));
                    line(hi,cap.center+q*new Vector3(r*Mathf.Cos(b),h,r*Mathf.Sin(b)));
                    if(i%4==0)
                    {
                        line(lo,hi);
                        for(int j=0;j<6;j++)
                        {
                            float t=(j+1)*Mathf.PI/12,prev=j*Mathf.PI/12;
                            line(j==0?lo:p(a,-prev),p(a,-t)); line(j==0?hi:p(a,prev),p(a,t));
                        }
                    }
                }
            }
            else if(c is SphereCollider s)
            {
                for(int plane=0;plane<3;plane++)
                for(int i=0;i<32;i++)
                {
                    float a=i*2*Mathf.PI/32,b=(i+1)*2*Mathf.PI/32;
                    Func<float,Vector3> p=t=>s.center+s.radius*(plane==0?new Vector3(Mathf.Cos(t),Mathf.Sin(t),0):
                        plane==1?new Vector3(Mathf.Cos(t),0,Mathf.Sin(t)):new Vector3(0,Mathf.Cos(t),Mathf.Sin(t)));
                    line(p(a),p(b));
                }
            }
            else if(c is MeshCollider mc && mc.sharedMesh && mc.sharedMesh.isReadable)
            {
                var vv=mc.sharedMesh.vertices; var tt=mc.sharedMesh.triangles;
                var normalByEdge=new Dictionary<long,Vector3>();
                var drawn=new HashSet<long>();
                for(int i=0;i+2<tt.Length;i+=3)
                {
                    Vector3 n=Vector3.Cross(vv[tt[i+1]]-vv[tt[i]],vv[tt[i+2]]-vv[tt[i]]).normalized;
                    for(int j=0;j<3;j++)
                    {
                        int a=tt[i+j],b=tt[i+(j+1)%3];
                        long key=((long)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);
                        if(normalByEdge.TryGetValue(key,out var old))
                        { if(Vector3.Dot(n,old)<.995f && drawn.Add(key))line(vv[a],vv[b]); }
                        else normalByEdge.Add(key,n);
                    }
                }
            }
            if(v.Count==0)return null;
            var m=new Mesh{name="Incubator hitbox wire",hideFlags=HideFlags.DontSave};
            if(v.Count>65535)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(v);m.SetIndices(ix,MeshTopology.Lines,0);m.RecalculateBounds();return m;
        }
        void OnDestroy()
        {
            foreach(var m in customMeshes)if(m)Destroy(m);
            foreach(var m in mats)if(m)Destroy(m);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace SectorCrest.BroodBeetleKit
{
    public sealed class BroodBeetleLab : MonoBehaviour
    {
        public GameObject model, animationRoot;
        public Camera cameraRef;
        public AnimationClip[] clips;
        public BroodBeetleHitboxes hitboxes;
        private AnimationClip clip;
        private float time, speed=1f, orbit=30, zoom=1.2f, lift=.65f;
        private bool paused, wires;
        private string hitText="Click the creature to test damage zones.", current="";
        private readonly List<GameObject> display = new List<GameObject>();
        private readonly List<Mesh> displayMeshes = new List<Mesh>();
        private readonly List<Material> displayMats = new List<Material>();
        private Vector2 scroll;
        private static bool Loop(string n) => n.Contains("Idle") || n.Contains("Walk") || n.Contains("Run") || n.Contains("Turn") || n.Contains("Damaged");
        void Start()
        {
            if (!model || !animationRoot || !hitboxes || !cameraRef || clips==null || clips.Length==0) {enabled=false;return;}
            foreach(var a in model.GetComponentsInChildren<Animator>(true)) a.enabled=false;
            foreach(var a in model.GetComponentsInChildren<Animation>(true)) a.enabled=false;
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen=true;
            BuildHitboxPreview(); Pick(clips.FirstOrDefault(c=>c.name.Contains("Idle")) ?? clips[0]);
            CameraPose();
        }
        void Pick(AnimationClip next)
        {
            if (!next) return;
            clip=next;current=next.name;time=0;paused=false; clip.SampleAnimation(animationRoot,0);
        }
        void Update()
        {
            if (!clip || paused) return;
            time+=Time.deltaTime*speed;
            if(time>=clip.length)
            {
                if(Loop(current)) time%=Mathf.Max(.001f,clip.length);
                else {time=clip.length;paused=true;}
            }
            clip.SampleAnimation(animationRoot,time);
        }
        void CameraPose()
        {
            if (!cameraRef || !model) return;
            var center=model.transform.position+Vector3.up*.14f;
            float a=orbit*Mathf.Deg2Rad;
            cameraRef.transform.position=center+new Vector3(Mathf.Sin(a)*zoom,lift,Mathf.Cos(a)*zoom);
            cameraRef.transform.LookAt(center); cameraRef.orthographicSize=.39f*zoom;
        }
        void OnGUI()
        {
            if(!clip || !cameraRef) return;
            GUILayout.BeginArea(new Rect(8,8,Mathf.Min(285,Screen.width*.28f),Screen.height-16),GUI.skin.box);
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("BROOD BEETLE / LAB");
            GUILayout.Label(current+" "+time.ToString("F2")+"/"+clip.length.ToString("F2")+" s");
            GUILayout.Label(hitText);
            foreach(var c in clips) if(c && GUILayout.Button(c.name.Replace("SC_Brood_",""))) Pick(c);
            if(GUILayout.Button(paused?"Play":"Pause")){if(paused && time>=clip.length)time=0;paused=!paused;}
            if(GUILayout.Button(speed>.5f?"0.25x slow motion":"1x normal"))speed=speed>.5f?.25f:1f;
            float next=GUILayout.HorizontalSlider(time,0,clip.length);
            if(!Mathf.Approximately(next,time)) {paused=true;time=next;clip.SampleAnimation(animationRoot,time);}
            bool show=GUILayout.Toggle(wires,"Damage hitboxes");
            if(show!=wires){wires=show;foreach(var o in display)if(o)o.SetActive(show);}
            GUILayout.Label("Orbit | Zoom | Elevation");
            orbit=GUILayout.HorizontalSlider(orbit,-180,180);zoom=GUILayout.HorizontalSlider(zoom,.6f,2.4f);
            lift=GUILayout.HorizontalSlider(lift,.02f,1.35f);
            CameraPose();
            GUILayout.Label("Click model outside panel to inspect animated hitboxes. Not combat simulation.");
            GUILayout.EndScrollView();GUILayout.EndArea();
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==0 && e.mousePosition.x>Mathf.Min(300,Screen.width*.29f))
            {
                Physics.SyncTransforms();
                var ray=cameraRef.ScreenPointToRay(new Vector3(e.mousePosition.x,Screen.height-e.mousePosition.y,0));
                var hits=Physics.RaycastAll(ray,10f,~0,QueryTriggerInteraction.Collide);
                Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                hitText="Miss";
                foreach(var h in hits)
                {
                    var z=h.collider.GetComponent<BroodHitZone>();
                    if(z && z.transform.IsChildOf(model.transform))
                    {hitText=z.shapeName+" / "+z.kind+" / "+z.boneName;break;}
                }
            }
        }
        void BuildHitboxPreview()
        {
            var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if(!shader) return;
            var colors=new[]{new Color(0.1f,0.8f,1f),new Color(1f,0.3f,0.15f),new Color(1f,.75f,.08f)};
            foreach(var color in colors){var mat=new Material(shader);if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Color"))mat.color=color;displayMats.Add(mat);}
            foreach(var z in hitboxes.zones)
            {
                if(!z || !z.colliderRef || !z.colliderRef.sharedMesh)continue;
                var source=z.colliderRef.sharedMesh; var obj=new GameObject("Wire");obj.transform.SetParent(z.transform,false);
                var m=new Mesh {name="BroodWire"};m.vertices=source.vertices;
                var tris=source.triangles;var lines=new List<int>();for(int i=0;i<tris.Length;i+=3){lines.Add(tris[i]);lines.Add(tris[i+1]);lines.Add(tris[i+1]);lines.Add(tris[i+2]);lines.Add(tris[i+2]);lines.Add(tris[i]);}
                m.SetIndices(lines.ToArray(),MeshTopology.Lines,0);m.RecalculateBounds();displayMeshes.Add(m);
                obj.AddComponent<MeshFilter>().sharedMesh=m;var mr=obj.AddComponent<MeshRenderer>();mr.sharedMaterial=displayMats[(int)z.kind];mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;obj.SetActive(false);display.Add(obj);
            }
        }
        void OnDestroy(){foreach(var m in displayMeshes)if(m)Destroy(m);foreach(var m in displayMats)if(m)Destroy(m);}
    }
}

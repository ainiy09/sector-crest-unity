using UnityEngine;

namespace SectorCrest.HookerKit
{
    // Cosmetic-only model and chain. Do not raycast, move or damage authoritative players here.
    // Live gameplay uses server HookPoint/HookPhase and drop events. BeginVisual/Resolve remain for the animation-only lab.
    [DisallowMultipleComponent]
    public sealed class HookerVisual : MonoBehaviour
    {
        public GameObject exactHookPrefab;
        public Transform socket;
        public const float ReleaseAt=.48f, ContactAt=.66f, PullEnd=1.10f, RetractEnd=1.34f, SequenceEnd=1.54f;
        const int Capacity=256; // ~27 m of links with the original 10.7 cm pitch.
        Transform hook;
        Transform chainRoot;
        Mesh linkMesh;
        Material linkMaterial;
        Transform[] links=new Transform[Capacity];
        int activeLinks;
        bool started, departed, resolved, latched, returning, networkDropped;
        float elapsed, returnStart;
        Vector3 aim, releasePosition, retractFrom, lastRing;
        Quaternion releaseRotation, retractRotation;
        Transform liveTarget;
        Vector3 latchOffset;
        float modelScale=1f;
        public Transform Hook => hook;
        public bool IsDetached => departed;
        public int ActiveLinks => activeLinks;

        public bool Initialize(GameObject model)
        {
            if (!model || !exactHookPrefab) return false;
            if (!socket) foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == "HookerSocket") { socket=t; break; }
            if (!socket) { Debug.LogError("HookerSocket is missing in repaired GLB.",this); return false; }
            modelScale = Mathf.Abs(model.transform.lossyScale.x);
            if(!EnsureHook())return false;
            if (!chainRoot)
            {
                chainRoot=new GameObject("Hook chain, visual only").transform;
                chainRoot.SetParent(transform,false);
                linkMesh=MakeLinkMesh();
                var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (!shader) return false;
                linkMaterial=new Material(shader){name="Dark chain steel",color=new Color(.18f,.155f,.13f)};
                if(linkMaterial.HasProperty("_Metallic"))linkMaterial.SetFloat("_Metallic",.82f);
                if(linkMaterial.HasProperty("_Smoothness"))linkMaterial.SetFloat("_Smoothness",.46f);
                linkMaterial.enableInstancing=true;
                // Allocate only the links actually needed, rather than 256 objects for idle mob.

            }
            ResetVisual();return true;
        }

        bool EnsureHook()
        {
            if(hook)return true;
            if(!socket || !exactHookPrefab)return false;
            hook=Instantiate(exactHookPrefab,socket,false).transform;
            hook.name="Exact hook (visual only)";
            foreach(var c in hook.GetComponentsInChildren<Collider>(true))c.enabled=false;
            foreach(var rb in hook.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.detectCollisions=false;}
            return true;
        }
        Transform Link(int i)
        {
            if(links[i])return links[i];
            var g=new GameObject("Link_"+i.ToString("000"));g.transform.SetParent(chainRoot,false);
            g.AddComponent<MeshFilter>().sharedMesh=linkMesh;
            var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterial=linkMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;g.SetActive(false);
            return links[i]=g.transform;
        }
        // Runtime functions use server-authoritative endpoints. They do not predict hits.
        public void DockWorld()
        {
            networkDropped=false;
            if(!EnsureHook())return;
            if(!hook.gameObject.activeSelf)hook.gameObject.SetActive(true);
            if(departed || hook.parent!=socket || activeLinks>0)Attach();
        }
        public void HideDocked()
        {
            ClearChain();
            if(hook && hook.gameObject.activeSelf)hook.gameObject.SetActive(false);
        }
        public void DriveWorld(Vector3 serverPoint)
        {
            // A drop RPC can precede the matching NetworkVariable update by one tick.
            if(networkDropped || !socket || !EnsureHook())return;
            if(!hook.gameObject.activeSelf)hook.gameObject.SetActive(true);
            if(!departed){hook.SetParent(null,true);departed=true;}
            Vector3 direction=serverPoint-socket.position;
            hook.SetPositionAndRotation(serverPoint,SafeAim(direction,hook.rotation));lastRing=serverPoint;
            DrawChain(0); // taut chain is the same straight capsule used by server ray tests
        }
        public void DropWorld(Vector3 start,Vector3 end,Vector3 cut)
        {
            if(networkDropped || !linkMesh || !linkMaterial || !EnsureHook())return;
            networkDropped=true;
            ClearChain();
            var root=new GameObject("Hook and severed chain — cosmetic debris");
            root.layer=2;
            hook.SetParent(root.transform,true);
            hook.SetPositionAndRotation(end,SafeAim(end-start,hook.rotation));hook.gameObject.SetActive(true);
            var fallenHook=hook;hook=null;departed=false;
            // Independent cosmetic lifetime: actor/rig can ragdoll or despawn now.
            root.AddComponent<HookerGroundDebris>().Begin(fallenHook,start,end,cut,linkMesh,linkMaterial);
        }

        public void BeginVisual(Vector3 aimedContact)
        {
            if(!socket||!EnsureHook())return;
            ResetVisual();aim=aimedContact;started=true;
        }

        // Trigger at the network-authoritative contact, NOT when the cosmetic chain overlaps.
        // On hit the visual follows the target, but movement belongs exclusively to the server-directed player capture.
        public void Resolve(bool didHit, Transform target, Vector3 contactPosition)
        {
            if (!started) return;
            resolved=true;latched=didHit && target;liveTarget=latched?target:null;
            if(latched) latchOffset=target.InverseTransformPoint(contactPosition);
        }

        // Sample animation first, then call this using the same elapsed clock (server action age or lab).
        public void SetElapsed(float seconds)
        {
            if(!started||!hook||!socket)return;
            float newTime=Mathf.Max(0,seconds);
            // Runtime should feed monotonic action age; explicit seek is replayed by HookerLab.
            // If an external clock restarts, dock rather than leave a stale world hook or chain.
            if(newTime+0.001f<elapsed){Attach();returning=false;lastRing=socket.position;}
            elapsed=newTime;
            if(elapsed<ReleaseAt) { Attach();return; }
            if(!departed)
            {
                releasePosition=socket.position;releaseRotation=socket.rotation;
                hook.SetParent(null,true);departed=true;
                lastRing=hook.position;
            }
            if(elapsed<ContactAt)
            {
                float f=Mathf.Clamp01((elapsed-ReleaseAt)/(ContactAt-ReleaseAt));
                Vector3 direction=(aim-releasePosition).normalized;
                Vector3 ring=aim-direction*(.24f*modelScale);
                Vector3 p=Vector3.Lerp(releasePosition,ring,f)+Vector3.up*(Mathf.Sin(f*Mathf.PI)*.14f);
                Quaternion q=SafeAim(direction,releaseRotation);
                hook.SetPositionAndRotation(p,Quaternion.Slerp(releaseRotation,q,Mathf.SmoothStep(0,1,f)));
                lastRing=p;DrawChain(.12f);return;
            }
            bool hold=resolved&&latched&&liveTarget&&elapsed<PullEnd;
            if(hold)
            {
                Vector3 contact=liveTarget.TransformPoint(latchOffset);Vector3 d=(contact-socket.position).normalized;
                hook.SetPositionAndRotation(contact-d*(.24f*modelScale),SafeAim(d,hook.rotation));lastRing=hook.position;
                DrawChain(.035f);return;
            }
            // Cosmetic miss or lost target: return immediately. Successful latch returns after pull window.
            if(!returning)
            {
                Vector3 d=(aim-releasePosition).normalized;
                if(elapsed<=ContactAt+.10f && !latched)
                { lastRing=aim-d*(.24f*modelScale);hook.SetPositionAndRotation(lastRing,SafeAim(d,hook.rotation)); }
                retractFrom=lastRing;retractRotation=hook.rotation;returnStart=(latched&&liveTarget)?PullEnd:Mathf.Max(ContactAt,elapsed);returning=true;
            }
            float duration=RetractEnd-PullEnd;
            float fRet=Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-returnStart)/duration));
            if(fRet>=1 || elapsed>=SequenceEnd) { ResetVisual();return; }
            hook.SetPositionAndRotation(Vector3.Lerp(retractFrom,socket.position,fRet),
                Quaternion.Slerp(retractRotation,socket.rotation,fRet));
            lastRing=hook.position;DrawChain(.15f*(1-fRet));
        }
        static Quaternion SafeAim(Vector3 d,Quaternion fallback)
        {
            if(d.sqrMagnitude<.000001f)return fallback;
            return Quaternion.LookRotation(d,Mathf.Abs(Vector3.Dot(d.normalized,Vector3.up))>.97f?Vector3.right:Vector3.up);
        }
        void Attach()
        {
            if(!hook||!socket)return;
            if(hook.parent!=socket)hook.SetParent(socket,false);
            hook.localPosition=Vector3.zero;hook.localRotation=Quaternion.identity;hook.localScale=Vector3.one;
            departed=false;ClearChain();
        }
        public void ResetVisual()
        {
            started=departed=resolved=latched=returning=networkDropped=false;elapsed=0;liveTarget=null;
            Attach();ClearChain();
        }

        void ClearChain()
        {
            for(int i=0;i<activeLinks;i++) if(links[i]) links[i].gameObject.SetActive(false);
            activeLinks=0;
        }
        // Ring pivot at both ends; a small sag disappears while pulling. Real 3D meshes, no billboard.
        void DrawChain(float sagFactor)
        {
            Vector3 a=socket.position,b=hook.position;float length=Vector3.Distance(a,b);
            if(length<.025f) {ClearChain();return;}
            float sag=Mathf.Min(.24f,length*sagFactor);
            int count=Mathf.Clamp(Mathf.CeilToInt(length/.107f),1,Capacity);
            Vector3 At(float t)=>Vector3.LerpUnclamped(a,b,t)-Vector3.up*(4f*t*(1-t)*sag);
            float pitch=Mathf.Max(.035f,length/count);
            for (int i=0;i<count;i++)
            {
                float t=(i+.5f)/count;Vector3 dir=At((i+1f)/count)-At(i/(float)count);
                var link=Link(i);
                link.gameObject.SetActive(true);
                link.SetPositionAndRotation(At(t),SafeAim(dir,Quaternion.identity)*Quaternion.AngleAxis((i%2)*90f,Vector3.forward));
                // World scale compensation for the scaled character root.
                float rootScale=Mathf.Max(.001f,Mathf.Abs(chainRoot.lossyScale.x));
                link.localScale=new Vector3(1,1,Mathf.Clamp(pitch/.107f,.50f,1.35f))/rootScale;
            }
            for(int i=count;i<activeLinks;i++) if(links[i])links[i].gameObject.SetActive(false);
            activeLinks=count;
        }

        static Mesh MakeLinkMesh()
        {
            // Elliptical torus with long axis in +Z, alternate rings rotated along chain tangent.
            const int aN=16,bN=6;
            const float wide=.035f,longAxis=.065f,wire=.008f;
            Vector3[] v=new Vector3[aN*bN];int[] tri=new int[aN*bN*6];int k=0;
            for(int a=0;a<aN;a++)
            {
                float th=2*Mathf.PI*a/aN;
                Vector3 center=new Vector3(wide*Mathf.Cos(th),0,longAxis*Mathf.Sin(th));
                Vector3 n=new Vector3(Mathf.Cos(th)/wide,0,Mathf.Sin(th)/longAxis).normalized;
                for(int b=0;b<bN;b++)
                {
                    float p=2*Mathf.PI*b/bN;
                    v[a*bN+b]=center+n*(wire*Mathf.Cos(p))+Vector3.up*(wire*Mathf.Sin(p));
                    int i=a*bN+b,j=((a+1)%aN)*bN+b,l=a*bN+(b+1)%bN,m=((a+1)%aN)*bN+(b+1)%bN;
                    tri[k++]=i;tri[k++]=l;tri[k++]=j;tri[k++]=l;tri[k++]=m;tri[k++]=j;
                }
            }
            var mesh=new Mesh{name="Hooker oval chain link"};mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        void OnDisable(){ClearChain();if(hook && hook.gameObject.activeSelf && !networkDropped)Attach();}
        void OnDestroy()
        {
            if(hook && !hook.IsChildOf(transform))Destroy(hook.gameObject);
            if(linkMesh)Destroy(linkMesh);if(linkMaterial)Destroy(linkMaterial);
        }
    }
}

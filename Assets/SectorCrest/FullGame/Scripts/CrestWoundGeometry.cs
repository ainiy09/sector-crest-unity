using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Geometry is extracted from the actual shared edge between two region masks;
    // no primitive sphere, no collider and no new damage geometry.
    public static class CrestWoundGeometry
    {
        public struct Boundary
        {
            public int a,b;
            public Boundary(int a,int b){this.a=a;this.b=b;}
        }
        public sealed class Patch
        {
            // Recipes preserve exact source vertices around the rim. Each inner vertex
            // interpolates exactly three source positions (and bone weights).
            public readonly List<(int a,int b,int c)> samples=new List<(int,int,int)>();
            public readonly List<int> triangles=new List<int>();
            public readonly List<Color> colors=new List<Color>();
            public readonly List<int> rim=new List<int>();
            public int vertexCount=>samples.Count;
            public Vector3 Center(Vector3[] points)
            {
                var p=Vector3.zero;foreach(var i in rim)p+=points[i];return p/Mathf.Max(1,rim.Count);
            }
            public Vector3 Normal(Vector3[] points)
            {
                Vector3 n=Vector3.zero;
                for(int i=0;i<triangles.Count;i+=3)
                {
                    var p=samples[triangles[i]];var q=samples[triangles[i+1]];var r=samples[triangles[i+2]];
                    n+=Vector3.Cross(Point(points,q)-Point(points,p),Point(points,r)-Point(points,p));
                }
                return n.sqrMagnitude>1e-12f?n.normalized:Vector3.up;
            }
            public float Radius(Vector3[] points)
            {
                var center=Center(points);float r=0;foreach(var i in rim)r+=(points[i]-center).sqrMagnitude;
                return Mathf.Sqrt(r/Mathf.Max(1,rim.Count));
            }
            static Vector3 Point(Vector3[] points,(int a,int b,int c) s)
            {return s.b<0?points[s.a]:(points[s.a]+points[s.b]+points[s.c])/3f;}
            public void Fill(Vector3[] points,Vector3[] target,Vector3 shift=default)
            {
                for(int i=0;i<samples.Count;i++)
                {
                    var s=samples[i];var p=Point(points,s);
                    if(s.b>=0)
                    {
                        Vector3 a=points[s.a],b=points[s.b],c=points[s.c];
                        var n=Vector3.Cross(b-a,c-a);
                        float minEdge=Mathf.Min((a-b).magnitude,Mathf.Min((b-c).magnitude,(c-a).magnitude));
                        if(n.sqrMagnitude>1e-12f)p+=n.normalized*(.045f*minEdge);
                    }
                    target[i]=p-shift;
                }
            }
            public Mesh Make(Vector3[] points,Vector3 shift=default,Mesh source=null)
            {
                var mesh=new Mesh{name="Crest • closed wound",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                var verts=new Vector3[vertexCount];Fill(points,verts,shift);
                mesh.vertices=verts;mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
                if(source && source.isReadable)
                {
                    BoneWeight[] raw=source.boneWeights;
                    if(raw.Length==points.Length && source.bindposes.Length>0)
                    {
                        var weights=new BoneWeight[vertexCount];
                        for(int i=0;i<samples.Count;i++)
                        {
                            var s=samples[i];weights[i]=s.b<0?raw[s.a]:Mix(raw[s.a],raw[s.b],raw[s.c]);
                        }
                        mesh.boneWeights=weights;mesh.bindposes=source.bindposes;
                    }
                }
                mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
            }
        }
        static BoneWeight Mix(BoneWeight a,BoneWeight b,BoneWeight c)
        {
            var weights=new Dictionary<int,float>(12);
            void Add(int bone,float w){if(w<=0)return;weights.TryGetValue(bone,out float prev);weights[bone]=prev+w;}
            void Acc(BoneWeight w){Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);}
            Acc(a);Acc(b);Acc(c);var sorted=new List<KeyValuePair<int,float>>(weights);
            sorted.Sort((x,y)=>{int r=y.Value.CompareTo(x.Value);return r==0?x.Key.CompareTo(y.Key):r;});
            float norm=0;for(int i=0;i<Mathf.Min(4,sorted.Count);i++)norm+=sorted[i].Value;
            if(norm<1e-8f)return a;BoneWeight result=default;
            for(int i=0;i<Mathf.Min(4,sorted.Count);i++)
            {
                int bone=sorted[i].Key;float w=sorted[i].Value/norm;
                if(i==0){result.boneIndex0=bone;result.weight0=w;}else if(i==1){result.boneIndex1=bone;result.weight1=w;}
                else if(i==2){result.boneIndex2=bone;result.weight2=w;}else{result.boneIndex3=bone;result.weight3=w;}
            }
            return result;
        }
        public static int[] Weld(Vector3[] points)
        {
            // UV seams can duplicate source vertices. Welding is only for finding
            // adjacency; actual render vertex samples are never averaged or moved.
            Bounds box=new Bounds(points.Length>0?points[0]:Vector3.zero,Vector3.zero);
            foreach(var p in points)box.Encapsulate(p);
            float e=Mathf.Max(.000001f,box.size.magnitude*0.000002f);
            var map=new Dictionary<(int,int,int),int>();int[] ids=new int[points.Length];int count=0;
            for(int i=0;i<points.Length;i++)
            {
                Vector3 p=(points[i]-box.min)/e;
                var k=(Mathf.RoundToInt(p.x),Mathf.RoundToInt(p.y),Mathf.RoundToInt(p.z));
                if(!map.TryGetValue(k,out int id))map.Add(k,id=count++);
                ids[i]=id;
            }
            return ids;
        }
        static ulong Key(int a,int b)=>((ulong)(uint)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);
        public static Patch Build(Vector3[] points,int[][] triangles,int[][] regions,Predicate<int> included,int[] weld=null)
        {
            if(points==null || points.Length<3 || triangles==null || regions==null)return null;
            weld=weld??Weld(points);
            // Start from excluded region edges, then retain only edges shared by
            // the surface that survives. Inverted retained winding closes both sides.
            var outside=new HashSet<ulong>();
            for(int sub=0;sub<triangles.Length;sub++)
            {
                var tr=triangles[sub];var reg=regions[sub];
                for(int k=0;k<tr.Length;k+=3)if(!included(reg[k/3]))
                {
                    outside.Add(Key(weld[tr[k]],weld[tr[k+1]]));
                    outside.Add(Key(weld[tr[k+1]],weld[tr[k+2]]));
                    outside.Add(Key(weld[tr[k+2]],weld[tr[k]]));
                }
            }
            var edges=new List<Boundary>();var encountered=new HashSet<ulong>();
            for(int sub=0;sub<triangles.Length;sub++)
            {
                var tr=triangles[sub];var reg=regions[sub];
                for(int k=0;k<tr.Length;k+=3)if(included(reg[k/3]))
                {
                    for(int e=0;e<3;e++)
                    {
                        int a=tr[k+e],b=tr[k+(e+1)%3];if(weld[a]==weld[b])continue;
                        ulong id=Key(weld[a],weld[b]);
                        if(outside.Contains(id) && encountered.Add(id))edges.Add(new Boundary(b,a));
                    }
                }
            }
            return Loops(points,weld,edges);
        }
        static Patch Loops(Vector3[] points,int[] weld,List<Boundary> edges)
        {
            if(edges.Count<3)return null;
            var incident=new Dictionary<int,List<int>>();
            void Add(int v,int i){if(!incident.TryGetValue(v,out var l)){l=new List<int>(2);incident.Add(v,l);}l.Add(i);}
            for(int i=0;i<edges.Count;i++){Add(weld[edges[i].a],i);Add(weld[edges[i].b],i);}
            var used=new bool[edges.Count];var patch=new Patch();
            // The common case is a closed degree-two loop. Handle multiple islands
            // independently (e.g. shoulder mesh has an overlapping armored layer).
            for(int i=0;i<edges.Count;i++)
            {
                if(used[i])continue;
                int a=edges[i].a,b=edges[i].b,first=weld[a],at=weld[b];
                var loop=new List<int>{a,b};used[i]=true;bool closed=false;
                while(loop.Count<=edges.Count+1)
                {
                    if(at==first){loop.RemoveAt(loop.Count-1);closed=true;break;}
                    if(!incident.TryGetValue(at,out var links))break;
                    int next=-1;
                    // Prefer original boundary orientation; branch loops at cuts are
                    // rare but deterministic, no random order or unbounded traversal.
                    foreach(var j in links)if(!used[j] && weld[edges[j].a]==at){next=j;break;}
                    if(next<0)foreach(var j in links)if(!used[j]){next=j;break;}
                    if(next<0)break;
                    used[next]=true;var edge=edges[next];int v=weld[edge.a]==at?edge.b:edge.a;
                    at=weld[v];loop.Add(v);
                }
                // Some imported armor shells already have an open border, so
                // the new boundary can end at that border. Close only this chain
                // (within its own connected region), never span disconnected parts.
                // Tiny isolated edges have zero enclosed area and need no polygon.
                if(loop.Count>=3)
                {
                    int before=patch.vertexCount;
                    Append(patch,points,loop);
                    if(!closed && patch.vertexCount==before)
                        Append(patch,points,Hull(points,loop));
                }
            }
            // For an open/jagged contour with branching vertices, fit each connected
            // boundary component by convex hull only when no exact loop could be built.
            if(patch.vertexCount==0)
            {
                var visited=new HashSet<int>();
                foreach(var e in edges)
                {
                    if(!visited.Add(weld[e.a]))continue;
                    var queue=new Queue<int>();var ring=new List<int>{e.a};queue.Enqueue(weld[e.a]);
                    while(queue.Count>0)
                    {
                        int u=queue.Dequeue();
                        foreach(int j in incident[u])
                        {
                            var q=edges[j];int v=weld[q.a]==u?q.b:q.a;int id=weld[v];
                            if(visited.Add(id)){ring.Add(v);queue.Enqueue(id);}
                        }
                    }
                    if(ring.Count>=3)Append(patch,points,Hull(points,ring));
                }
            }
            return patch.vertexCount>0?patch:null;
        }
        static Vector3 Newell(Vector3[] points,List<int> rim)
        {
            Vector3 n=Vector3.zero;
            for(int i=0;i<rim.Count;i++)
            {
                var p=points[rim[i]];var q=points[rim[(i+1)%rim.Count]];n+=Vector3.Cross(p,q);
            }
            if(n.sqrMagnitude>1e-18f)return n.normalized;
            return Vector3.zero;
        }
        static Vector3 PlaneNormal(Vector3[] points,List<int> ring)
        {
            Vector3 a=points[ring[0]],ab=Vector3.zero;
            foreach(int i in ring)if((points[i]-a).sqrMagnitude>ab.sqrMagnitude)ab=points[i]-a;
            Vector3 n=Vector3.zero;
            foreach(int i in ring){var v=Vector3.Cross(ab,points[i]-a);if(v.sqrMagnitude>n.sqrMagnitude)n=v;}
            return n.sqrMagnitude>1e-18f?n.normalized:Vector3.up;
        }
        static void Axes(Vector3 normal,out Vector3 right,out Vector3 up)
        {
            right=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up).normalized;
            up=Vector3.Cross(normal,right).normalized;
        }
        static float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
        static List<int> Hull(Vector3[] points,List<int> ring)
        {
            var n=PlaneNormal(points,ring);Axes(n,out var u,out var v);
            var a=new List<(Vector2 point,int id)>(ring.Count);
            foreach(int i in ring)a.Add((new Vector2(Vector3.Dot(points[i],u),Vector3.Dot(points[i],v)),i));
            a.Sort((x,y)=>{int c=x.point.x.CompareTo(y.point.x);return c==0?x.point.y.CompareTo(y.point.y):c;});
            var hull=new List<(Vector2 point,int id)>();
            foreach(var p in a)
            {while(hull.Count>=2 && Cross(hull[hull.Count-2].point,hull[hull.Count-1].point,p.point)<=1e-12f)hull.RemoveAt(hull.Count-1);hull.Add(p);}
            int lower=hull.Count;
            for(int i=a.Count-2;i>=0;i--)
            {var p=a[i];while(hull.Count>lower && Cross(hull[hull.Count-2].point,hull[hull.Count-1].point,p.point)<=1e-12f)hull.RemoveAt(hull.Count-1);hull.Add(p);}
            if(hull.Count>1)hull.RemoveAt(hull.Count-1);
            return hull.ConvertAll(x=>x.id);
        }
        static bool Inside(Vector2 p,Vector2 a,Vector2 b,Vector2 c,float sign,float eps)
            =>Cross(a,b,p)*sign>eps && Cross(b,c,p)*sign>eps && Cross(c,a,p)*sign>eps;
        static void Append(Patch patch,Vector3[] points,List<int> rim)
        {
            if(rim.Count<3)return;
            var n=Newell(points,rim);if(n.sqrMagnitude<.1f)n=PlaneNormal(points,rim);
            Axes(n,out var u,out var v);
            var center=Vector3.zero;foreach(int i in rim)center+=points[i];center/=rim.Count;
            var flat=new Vector2[rim.Count];float rr=0,area=0;
            for(int i=0;i<rim.Count;i++){var d=points[rim[i]]-center;flat[i]=new Vector2(Vector3.Dot(d,u),Vector3.Dot(d,v));rr=Mathf.Max(rr,flat[i].sqrMagnitude);}
            for(int i=0;i<flat.Length;i++){var p=flat[i];var q=flat[(i+1)%flat.Length];area+=p.x*q.y-p.y*q.x;}
            if(Mathf.Abs(area)<1e-12f || rr<1e-12f)return;
            float sign=Mathf.Sign(area),eps=Mathf.Max(1e-12f,rr*1e-8f);
            var todo=new List<int>(rim.Count);for(int i=0;i<rim.Count;i++)todo.Add(i);
            var faces=new List<(int a,int b,int c)>();
            // Ear clipping retains concave boundaries. A local fallback handles
            // degenerate collinear vertices instead of producing a membrane spike.
            int guard=rim.Count*rim.Count;
            while(todo.Count>3 && guard-->0)
            {
                bool found=false;
                for(int i=0;i<todo.Count;i++)
                {
                    int a=todo[(i+todo.Count-1)%todo.Count],b=todo[i],c=todo[(i+1)%todo.Count];
                    if(Cross(flat[a],flat[b],flat[c])*sign<=eps)continue;
                    bool occupied=false;
                    foreach(int j in todo){if(j==a || j==b || j==c)continue;if(Inside(flat[j],flat[a],flat[b],flat[c],sign,eps)){occupied=true;break;}}
                    if(occupied)continue;
                    faces.Add((a,b,c));todo.RemoveAt(i);found=true;break;
                }
                if(!found)
                {
                    for(int i=0;i<todo.Count;i++)
                    {
                        int a=todo[(i+todo.Count-1)%todo.Count],b=todo[i],c=todo[(i+1)%todo.Count];
                        if(Mathf.Abs(Cross(flat[a],flat[b],flat[c]))<=eps){todo.RemoveAt(i);found=true;break;}
                    }
                    if(!found)break;
                }
            }
            if(todo.Count==3)faces.Add((todo[0],todo[1],todo[2]));
            else if(todo.Count>3)
            {
                for(int i=1;i<todo.Count-1;i++)if(Cross(flat[todo[0]],flat[todo[i]],flat[todo[i+1]])*sign>eps)
                    faces.Add((todo[0],todo[i],todo[i+1]));
            }
            if(faces.Count==0)return;
            int start=patch.samples.Count;
            foreach(int i in rim)
            {
                patch.rim.Add(i);patch.samples.Add((i,-1,-1));
                float t=.5f+.5f*Mathf.Sin(i*2.39996f);
                patch.colors.Add(Color.Lerp(new Color(.115f,.018f,.024f),new Color(.38f,.085f,.078f),t));
            }
            foreach(var face in faces)
            {
                int inner=patch.samples.Count;
                patch.samples.Add((rim[face.a],rim[face.b],rim[face.c]));
                Vector2 c=(flat[face.a]+flat[face.b]+flat[face.c])/3;
                float central=1-Mathf.Clamp01(c.magnitude/Mathf.Sqrt(rr));
                float t=.5f+.5f*Mathf.Sin((rim[face.a]+rim[face.b]*.73f)*1.782f);
                var color=Color.Lerp(new Color(.25f,.025f,.034f),new Color(.69f,.12f,.105f),t);
                // Small desaturated inner fibres in the middle, not a floating bone ball.
                if(central>.64f && t>.42f)color=Color.Lerp(color,new Color(.63f,.43f,.28f),.68f);
                patch.colors.Add(color);
                patch.triangles.Add(start+face.a);patch.triangles.Add(start+face.b);patch.triangles.Add(inner);
                patch.triangles.Add(start+face.b);patch.triangles.Add(start+face.c);patch.triangles.Add(inner);
                patch.triangles.Add(start+face.c);patch.triangles.Add(start+face.a);patch.triangles.Add(inner);
            }
        }
        // Separate primitive/sectioned meshes may have no shared anatomical edge.
        // An oval fitted to the measured proximal section is the bounded fallback.
        public static Mesh FittedOval(Vector3 center,Vector3 normal,float rx,float ry)
        {
            Axes(normal.normalized,out var u,out var v);const int n=16;
            var pts=new Vector3[n];var ids=new List<int>(n);
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n;float rough=.92f+.08f*Mathf.Sin(3*a+.7f);
                pts[i]=center+(u*Mathf.Cos(a)*rx+v*Mathf.Sin(a)*ry)*rough;ids.Add(i);
            }
            var p=new Patch();Append(p,pts,ids);return p.vertexCount>0?p.Make(pts):null;
        }
    }
}

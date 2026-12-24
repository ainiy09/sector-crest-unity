using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace SectorCrest.FullGame
{
    // Local, cosmetic renderer only. Scale and lifetime come from the server effect event.
    // 170 seismic, 171 rally, 172 attack; attack code = half-angle in tenths of a degree.
    public sealed class CrestCinematicWaves : MonoBehaviour
    {
        const int Capacity = 12, GrainCount = 40, RockCount = 24;
        const int Segments = 80;
        static CrestCinematicWaves current;
        static readonly int Tint = Shader.PropertyToID("_WaveTint");
        static readonly int Alpha = Shader.PropertyToID("_WaveAlpha");
        static readonly int Phase = Shader.PropertyToID("_WavePhase");
        static readonly int Mode = Shader.PropertyToID("_WaveMode");
        static readonly int Angle = Shader.PropertyToID("_WaveAngle");
        struct Wave
        {
            public int Kind, Seed;
            public float Start, Life, Radius, HalfAngle;
            public Vector3 Origin;
            public Quaternion Rotation;
            public bool Active;
        }
        readonly Wave[] waves = new Wave[Capacity];
        readonly Matrix4x4[] grains = new Matrix4x4[GrainCount];
        readonly Matrix4x4[] rocks = new Matrix4x4[RockCount];
        MaterialPropertyBlock block;
        readonly RaycastHit[] groundHits = new RaycastHit[24];
        Mesh ring, ribbon, cone, cracks, grain, stone;
        Material material;
        int serial;
        static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        public static void Show(int kind, Vector3 at, Vector3 direction, int color, float seconds, float radius)
        {
            if (kind < 170 || kind > 172 || !Finite(at) ||
                !Finite(radius) || !Finite(seconds) || seconds <= 0f || radius <= 0f) return;
            if (!CrestMap.Root) { Legacy(kind, at, direction, seconds, radius); return; }
            if (!current || current.transform.parent != CrestMap.Root.transform)
            {
                var obj = new GameObject("Cinematic enemy waves (pooled)");
                obj.transform.SetParent(CrestMap.Root.transform, false);
                current = obj.AddComponent<CrestCinematicWaves>();
            }
            if (current.block == null || !current.material) { Legacy(kind, at, direction, seconds, radius); return; }
            current.Add(kind, at, direction, color, seconds, radius);
        }
        static void Legacy(int kind, Vector3 at, Vector3 direction, float seconds, float radius)
        {
            int color = kind == 170 ? 0xffa65e : kind == 171 ? 0xff4477 : 0xb4ddff;
            CrestEffects.Show(3, at, direction, color, seconds, radius);
        }
        static bool Ground(RaycastHit hit)
        {
            var c = hit.collider;
            return c && !c.attachedRigidbody && c.transform.IsChildOf(CrestMap.Root.transform) &&
                !c.GetComponentInParent<CrestEnemy>() && !c.GetComponentInParent<CrestPlayer>() &&
                !c.GetComponentInParent<CrestEnemyAppearance>() && !c.GetComponentInParent<CrestCorpsePhysics>();
        }
        void Add(int kind, Vector3 at, Vector3 direction, int code, float seconds, float radius)
        {
            int chosen = 0;
            float oldest = float.PositiveInfinity;
            for (int i = 0; i < waves.Length; ++i)
            {
                if (!waves[i].Active) { chosen = i; break; }
                if (waves[i].Start < oldest) { oldest = waves[i].Start; chosen = i; }
            }
            Vector3 normal = Vector3.up;
            // Project only onto the current map's nearby surface. Never target hitboxes or
            // unrelated floors; no physics checks are used to change ability behavior.
            if (kind != 172)
            {
                // Caller sends feet/ground position. A short ray avoids jumping down one storey.
                int count = Physics.RaycastNonAlloc(at + Vector3.up * .45f, Vector3.down, groundHits, .85f, ~0,
                    QueryTriggerInteraction.Ignore);
                float best = float.PositiveInfinity;
                for (int i = 0; i < count; ++i)
                {
                    var hit = groundHits[i];
                    if (hit.distance < best && hit.normal.y > .45f &&
                        Ground(hit))
                    {
                        normal = hit.normal;
                        best = hit.distance;
                        at = hit.point;
                    }
                }
                at += normal * .018f;
            }
            Vector3 f = Finite(direction) && direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            Quaternion rotation = kind == 172
                ? Quaternion.LookRotation(f, Mathf.Abs(Vector3.Dot(f, Vector3.up)) > .99f ? Vector3.forward : Vector3.up)
                : Quaternion.FromToRotation(Vector3.up, normal);
            // Accept the positive tenths wire convention and a safe default for old callers.
            float half = code >= 50 && code <= 850 ? code * .1f : 30f;
            waves[chosen] = new Wave
            {
                Active = true, Kind = kind, Origin = at, Rotation = rotation, Radius = radius, Life = seconds,
                Seed = ++serial, Start = Time.time, HalfAngle = half * Mathf.Deg2Rad
            };
        }
        void Awake()
        {
            var shader = Resources.Load<Shader>("SectorCrest/FullGame/CrestWavePressure");
            if (!shader || !shader.isSupported) { Debug.LogWarning("Sector Crest: cinematic wave shader is unavailable."); return; }
            block = new MaterialPropertyBlock();
            material = new Material(shader) { name = "Crest cinematic pressure material", enableInstancing = true };
            ring = Ring(false); ribbon = Ring(true);
            cone = Cone(); cracks = Cracks(); grain = PolySphere(false); stone = PolySphere(true);
        }
        // Curved front has thickness and a rolled crest, not a billboard. Outer radius is 1.
        static Mesh Ring(bool flat)
        {
            float[] radial = flat ? new[] { .73f, .85f, .94f, 1f } :
                                  new[] { .74f, .83f, .94f, 1f, .975f, .90f, .82f };
            float[] heights = flat ? new[] { .03f, .04f, .035f, .03f } :
                                   new[] { 0f, .08f, .29f, .57f, 1f, .86f, .58f };
            var points = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int s = 0; s <= Segments; ++s)
            {
                float a = s * Mathf.PI * 2f / Segments;
                for (int y = 0; y < radial.Length; ++y)
                {
                    points.Add(new Vector3(Mathf.Cos(a) * radial[y], heights[y], Mathf.Sin(a) * radial[y]));
                    uv.Add(new Vector2(s / (float)Segments, y / (float)(radial.Length - 1)));
                }
            }
            Grid(tris, Segments, radial.Length);
            return MeshFrom(flat ? "Ground compression ribbon" : "Rolled pressure front", points, uv, tris);
        }
        static void Grid(List<int> tris, int sides, int rows)
        {
            for (int i = 0; i < sides; ++i)
                for (int j = 0; j < rows - 1; ++j)
                {
                    int a = i * rows + j, b = a + rows;
                    tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                    tris.Add(a); tris.Add(b); tris.Add(b + 1);
                }
        }
        // Shader deforms this polar disk onto a spherical cap. Distance from source is
        // exactly progress*range on every vertex, across the configured half-angle.
        static Mesh Cone()
        {
            const int rows = 9;
            var points = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int s = 0; s <= Segments; ++s)
            {
                float a = s * Mathf.PI * 2f / Segments;
                for (int y = 0; y < rows; ++y)
                {
                    float r = .001f + .999f * y / (rows - 1f);
                    points.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 1f));
                    uv.Add(new Vector2(s / (float)Segments, y / (float)(rows - 1)));
                }
            }
            Grid(tris, Segments, rows);
            var mesh = MeshFrom("Spherical directional pressure cap", points, uv, tris);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.1f);
            return mesh;
        }
        static Mesh Cracks()
        {
            var points = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < 13; ++i)
            {
                float a = i * Mathf.PI * 2f / 13f + Hash(i, 2) * .17f;
                Vector3 forward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), right = Vector3.Cross(Vector3.up, forward);
                Vector3 p = forward * (.34f + Hash(i, 3) * .09f);
                for (int k = 1; k <= 6; ++k)
                {
                    float t = k / 6f;
                    Vector3 q = forward * Mathf.Lerp(.4f, .98f, t) + right * (.055f * (Hash(i * 7 + k, 4) - .5f) * Mathf.Sin(t * Mathf.PI));
                    AddFissure(points, uv, tris, p, q, right, .007f * (1f - .8f * t), t);
                    if (k == 3 || k == 4)
                    {
                        Vector3 branch = p + (q - p) * .62f + right * (i % 2 == 0 ? .045f : -.045f) + forward * .065f;
                        if (branch.sqrMagnitude <= .99f)
                            AddFissure(points, uv, tris, p, branch, right, .0028f, t);
                    }
                    p = q;
                }
            }
            return MeshFrom("Fragmented impact fissures", points, uv, tris);
        }
        static void AddFissure(List<Vector3> v, List<Vector2> uv, List<int> tri,
            Vector3 a, Vector3 b, Vector3 right, float width, float t)
        {
            int n = v.Count;
            a.y = b.y = .008f;
            v.Add(a - right * width); v.Add(a + right * width);
            v.Add(b - right * (width * .5f)); v.Add(b + right * (width * .5f));
            uv.Add(new Vector2(t, 0)); uv.Add(new Vector2(t, 1));
            uv.Add(new Vector2(t + .07f, 0)); uv.Add(new Vector2(t + .07f, 1));
            tri.Add(n); tri.Add(n + 2); tri.Add(n + 1); tri.Add(n + 1); tri.Add(n + 2); tri.Add(n + 3);
        }
        // Low-poly actual volumes for dust and chips, shared by every wave.
        static Mesh PolySphere(bool rough)
        {
            const int sides = 10, rows = 7;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= sides; ++i)
                for (int j = 0; j < rows; ++j)
                {
                    float a = i % sides * Mathf.PI * 2f / sides, b = Mathf.PI * j / (rows - 1);
                    float r = rough && j != 0 && j != rows - 1 ? .75f + .25f * Hash((i % sides) * rows + j, 64) : 1f;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)) * r);
                    uv.Add(new Vector2(i / (float)sides, j / (float)(rows - 1)));
                }
            Grid(tri, sides, rows);
            return MeshFrom(rough ? "Impact chips" : "Dust volumes", v, uv, tri);
        }
        static Mesh MeshFrom(string title, List<Vector3> p, List<Vector2> uv, List<int> tris)
        {
            var m = new Mesh { name = title };
            m.SetVertices(p); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }
        static float Hash(int a, int b)
        {
            unchecked
            {
                uint x = (uint)(a * 1597334677 + b * 381201580);
                x ^= x >> 16; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; x ^= x >> 16;
                return (x & 0x00ffffff) / 16777216f;
            }
        }
        static float Envelope(float p)
        {
            // Fade in/out, but preserve visible leading front until near the limit.
            return Mathf.SmoothStep(0f, 1f, p / .10f) * (1f - Mathf.SmoothStep(0f, 1f, (p - .80f) / .20f));
        }
        void Fill(Color tint, float alpha, float phase, int mode, float angle)
        {
            block.Clear(); block.SetColor(Tint, tint); block.SetFloat(Alpha, Mathf.Clamp01(alpha));
            block.SetFloat(Phase, phase); block.SetFloat(Mode, mode); block.SetFloat(Angle, angle);
        }
        void Draw(Mesh m, Matrix4x4 matrix, Color c, float alpha, float phase, int mode, float angle = 0f)
        {
            if (alpha <= .002f) return;
            Fill(c, alpha, phase, mode, angle);
            Graphics.DrawMesh(m, matrix, material, gameObject.layer, null, 0, block,
                ShadowCastingMode.Off, false, null, LightProbeUsage.Off, null);
        }
        void Batch(Mesh m, Matrix4x4[] matrices, int count, Color tint, float alpha, float phase, int mode)
        {
            if (alpha <= .002f || count <= 0) return;
            Fill(tint, alpha, phase, mode, 0f);
            if (SystemInfo.supportsInstancing)
                Graphics.DrawMeshInstanced(m, 0, material, matrices, count, block, ShadowCastingMode.Off,
                    false, gameObject.layer, null, LightProbeUsage.Off, null);
            else
                for (int i = 0; i < Mathf.Min(count, 12); ++i)
                    Graphics.DrawMesh(m, matrices[i], material, gameObject.layer, null, 0, block,
                        ShadowCastingMode.Off, false, null, LightProbeUsage.Off, null);
        }
        void LateUpdate()
        {
            if (block == null || !material || !CrestMap.Root) return;
            for (int i = 0; i < waves.Length; ++i)
            {
                Wave w = waves[i]; if (!w.Active) continue;
                float age = Mathf.Max(0f, Time.time - w.Start), p = age / w.Life;
                if (p >= 1f) { waves[i].Active = false; continue; }
                if (w.Kind == 172) RenderCone(w, p);
                else RenderRing(w, p, w.Kind == 170);
            }
        }
        void RenderRing(Wave w, float p, bool seismic)
        {
            Color main = seismic ? new Color(.67f, .54f, .40f) : new Color(.47f, .90f, 1f);
            Color crest = seismic ? new Color(.94f, .78f, .58f) : new Color(.80f, .97f, 1f);
            float maxHeight = seismic ? Mathf.Min(.85f, w.Radius * .13f) : Mathf.Min(.36f, w.Radius * .085f);
            float a = Envelope(p), phase = p * 2f + w.Seed * .13f;
            // Leading edge travels linearly to gameplay radius; echoes remain behind it.
            int fronts = seismic ? 2 : 3;
            for (int f = 0; f < fronts; ++f)
            {
                float lead = p - f * (seismic ? .15f : .115f);
                if (lead <= .001f) continue;
                float r = w.Radius * lead, h = maxHeight * (1f - f * .16f) * (.58f + .42f * Mathf.Sin(Mathf.PI * p));
                float opacity = a * (1f - f * .22f);
                Draw(ring, Matrix4x4.TRS(w.Origin, w.Rotation, new Vector3(r, h, r)), main, opacity * (seismic ? .65f : .50f), phase + f * .34f, 0);
                Draw(ribbon, Matrix4x4.TRS(w.Origin, w.Rotation, new Vector3(r, .32f, r)), crest, opacity * (seismic ? .43f : .72f), phase + f * .34f, 1);
            }
            if (seismic)
                Draw(cracks, Matrix4x4.TRS(w.Origin, w.Rotation, new Vector3(w.Radius * p, 1f, w.Radius * p)),
                    new Color(.12f, .08f, .05f), a * .74f, phase, 2);
            int n = seismic ? GrainCount : 26;
            for (int i = 0; i < n; ++i)
            {
                float t = i * Mathf.PI * 2f / n + Hash(i, w.Seed) * .12f;
                float r = w.Radius * p * (.74f + Hash(i + 77, w.Seed) * .24f);
                float s = (seismic ? .22f : .085f) * (.55f + Hash(i + 119, w.Seed)) * (.5f + maxHeight);
                s = Mathf.Min(s, Mathf.Max(0f, w.Radius * (1f - p) * .45f));
                Vector3 pos = new Vector3(Mathf.Cos(t) * r, s + Hash(i + 30, w.Seed) * maxHeight * .42f, Mathf.Sin(t) * r);
                grains[i] = Matrix4x4.TRS(w.Origin + w.Rotation * pos, w.Rotation * Quaternion.Euler(0f, t * Mathf.Rad2Deg, 0f),
                    new Vector3(s * 1.25f, s * .72f, s));
            }
            Batch(grain, grains, n, main, a * (seismic ? .35f : .19f), phase, 4);
            if (!seismic) return;
            for (int i = 0; i < RockCount; ++i)
            {
                float t = i * Mathf.PI * 2f / RockCount + Hash(i + 255, w.Seed) * .12f;
                float r = w.Radius * p * (.60f + .36f * Hash(i + 261, w.Seed));
                float s = .025f + .048f * Hash(i + 88, w.Seed);
                s = Mathf.Min(s, Mathf.Max(0f, w.Radius * (1f - p) * .3f));
                float h = Mathf.Sin(p * Mathf.PI) * maxHeight * (.32f + Hash(i + 44, w.Seed));
                Vector3 pos = new Vector3(Mathf.Cos(t) * r, h + s, Mathf.Sin(t) * r);
                rocks[i] = Matrix4x4.TRS(w.Origin + w.Rotation * pos, Quaternion.Euler(i * 41 + p * 250, i * 57, i * 11 + p * 130), new Vector3(s, s * .65f, s * 1.33f));
            }
            Batch(stone, rocks, RockCount, new Color(.46f, .35f, .27f), a * .94f, phase, 5);
        }
        void RenderCone(Wave w, float p)
        {
            Color pressure = new Color(.59f, .70f, .92f);
            Color edge = new Color(.84f, .91f, 1f);
            float a = Envelope(p), phase = p * 3f + w.Seed * .13f;
            for (int i = 0; i < 4; ++i)
            {
                float progress = p - i * .105f;
                if (progress <= .001f) continue;
                float r = w.Radius * progress;
                Draw(cone, Matrix4x4.TRS(w.Origin, w.Rotation, Vector3.one * r), i % 2 == 0 ? edge : pressure,
                    a * (1f - i * .13f) * .60f, phase + i * .24f, 3, w.HalfAngle);
            }
            int n = 30;
            for (int i = 0; i < n; ++i)
            {
                float phi = i * 2.399963f;
                float polar = w.HalfAngle * (.22f + .66f * Hash(i + 300, w.Seed));
                float r = w.Radius * p * (.48f + .47f * Hash(i + 340, w.Seed));
                Vector3 vec = new Vector3(Mathf.Cos(phi) * Mathf.Sin(polar), Mathf.Sin(phi) * Mathf.Sin(polar), Mathf.Cos(polar));
                float s = Mathf.Min(.038f + .05f * Hash(i + 440, w.Seed), w.Radius * (1f - p) * .15f);
                grains[i] = Matrix4x4.TRS(w.Origin + w.Rotation * (vec * r), w.Rotation, new Vector3(s, s, s * 2.4f));
            }
            Batch(grain, grains, n, pressure, a * .36f, phase, 4);
        }
        void OnDestroy()
        {
            if (current == this) current = null;
            if (ring) Destroy(ring); if (ribbon) Destroy(ribbon); if (cone) Destroy(cone);
            if (cracks) Destroy(cracks); if (grain) Destroy(grain); if (stone) Destroy(stone);
            if (material) Destroy(material);
        }
    }
}

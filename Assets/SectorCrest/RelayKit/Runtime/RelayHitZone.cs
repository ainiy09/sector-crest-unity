using UnityEngine;
namespace SectorCrest.RelayKit {
    public enum RelayHitKind { Body, Head, Core, Module, Arm, Hand, Leg }
    [DisallowMultipleComponent]
    public sealed class RelayHitZone : MonoBehaviour {
        [SerializeField] string label;
        [SerializeField] RelayHitKind kind;
        [SerializeField] MeshCollider hitCollider;
        [SerializeField] bool mirrorX;
        public string Label => label;
        public RelayHitKind Kind => kind;
        public Collider Collider => hitCollider;
        public bool MirrorX => mirrorX;
        public bool IsHeadshot => kind == RelayHitKind.Head;
        internal void Bind(string value, RelayHitKind hitKind, MeshCollider collider, bool mirrored) {
            label = value; kind = hitKind; hitCollider = collider; mirrorX = mirrored;
        }
    }
}

using UnityEngine;
namespace SectorCrest.PoleKit {
    public enum PoleHitKind { Head, Body, Arm, Ring, Hand }
    [DisallowMultipleComponent]
    public sealed class PoleHitZone : MonoBehaviour {
        [SerializeField] string shapeLabel;
        [SerializeField] PoleHitKind kind;
        [SerializeField] Collider hitCollider;
        [SerializeField] bool mirrorX;
        public string ShapeLabel => shapeLabel;
        public PoleHitKind Kind => kind;
        public Collider Collider => hitCollider;
        public bool MirrorX => mirrorX;
        internal void Configure(string label,PoleHitKind zone) { shapeLabel=label;kind=zone; }
        internal void Bind(Collider c,bool mirrored) {hitCollider=c;mirrorX=mirrored;}
        public bool IsHeadshot => kind==PoleHitKind.Head;
    }
}

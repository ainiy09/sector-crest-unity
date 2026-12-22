using UnityEngine;
namespace SectorCrest.IncubatorKit {
    public enum IncubatorHitKind { Head, Body, Leg, Chamber, Foot }
    [DisallowMultipleComponent]
    public sealed class IncubatorHitZone : MonoBehaviour {
        [SerializeField] string shapeLabel;
        [SerializeField] IncubatorHitKind kind;
        [SerializeField] Collider hitCollider;
        [SerializeField] bool mirrorX;
        public string ShapeLabel => shapeLabel;
        public IncubatorHitKind Kind => kind;
        public Collider Collider => hitCollider;
        public bool MirrorX => mirrorX;
        internal void Configure(string label,IncubatorHitKind zone) { shapeLabel=label;kind=zone; }
        internal void Bind(Collider c,bool mirrored) {hitCollider=c;mirrorX=mirrored;}
        public bool IsHeadshot => kind==IncubatorHitKind.Head;
    }
}

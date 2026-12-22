using UnityEngine;
namespace SectorCrest.EchoKit {
    public enum EchoHitKind { Head, Body, Tail, Collar, CorePlate }
    [DisallowMultipleComponent]
    public sealed class EchoHitZone : MonoBehaviour {
        [SerializeField] string shapeLabel;
        [SerializeField] EchoHitKind kind;
        [SerializeField] Collider hitCollider;
        [SerializeField] bool mirrorX;
        public string ShapeLabel => shapeLabel;
        public EchoHitKind Kind => kind;
        public Collider Collider => hitCollider;
        public bool MirrorX => mirrorX;
        internal void Configure(string label,EchoHitKind zone) { shapeLabel=label;kind=zone; }
        internal void Bind(Collider c,bool mirrored) {hitCollider=c;mirrorX=mirrored;}
        public bool IsHeadshot => kind==EchoHitKind.Head;
    }
}

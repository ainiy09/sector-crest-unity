using UnityEngine;
namespace SectorCrest.DrummerKit
{
    public enum DrummerHitKind { Body, Head, Limb, Piston }
    [DisallowMultipleComponent]
    public sealed class DrummerHitZone : MonoBehaviour
    {
        [SerializeField] string label;
        [SerializeField] DrummerHitKind kind;
        [SerializeField] MeshCollider hitCollider;
        public string Label => label;
        public DrummerHitKind Kind => kind;
        public MeshCollider HitCollider => hitCollider;
        internal void Bind(string value,DrummerHitKind type,MeshCollider col){label=value;kind=type;hitCollider=col;}
    }
}

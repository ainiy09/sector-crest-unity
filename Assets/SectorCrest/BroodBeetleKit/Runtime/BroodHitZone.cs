using UnityEngine;
namespace SectorCrest.BroodBeetleKit
{
    public enum BroodHitKind { Body, Head, Limb }
    // Data holder only: does not inflict damage or alter existing enemy logic.
    public sealed class BroodHitZone : MonoBehaviour
    {
        public BroodHitKind kind;
        public string boneName;
        public string shapeName;
        public MeshCollider colliderRef;
    }
}

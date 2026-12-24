using UnityEngine;
namespace SectorCrest.GruntVariants
{
    // Laboratory metadata only: FullGame uses CrestAnatomy's posed triangle query instead.
    [DisallowMultipleComponent]
    public sealed class GruntVariantHitZone : MonoBehaviour
    {
        [Range(0,5)] public int zone;
        public string sourceBone;
        public int sourceVertexCount;
    }
}

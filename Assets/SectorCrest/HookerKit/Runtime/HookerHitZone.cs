using UnityEngine;

namespace SectorCrest.HookerKit
{
    public enum HookerHitKind { Body, Head, LeftArm, RightArm, LeftOuterArm, Launcher, LeftLeg, RightLeg }
    [DisallowMultipleComponent]
    public sealed class HookerHitZone : MonoBehaviour
    {
        public string label;
        public HookerHitKind kind;
        public MeshCollider DamageTrigger => GetComponent<MeshCollider>();
        // Existing game uses a single mask per arm. Integration may map both left organic branches to
        // the same existing zone; a future three-arm mask can distinguish LeftOuterArm.
        public int ExistingDamageZone => kind == HookerHitKind.Head ? 1 :
            (kind == HookerHitKind.LeftArm || kind == HookerHitKind.LeftOuterArm) ? 2 :
            kind == HookerHitKind.RightArm ? 3 : kind == HookerHitKind.LeftLeg ? 4 :
            kind == HookerHitKind.RightLeg ? 5 : 0;
    }
}

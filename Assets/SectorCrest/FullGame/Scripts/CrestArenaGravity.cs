using UnityEngine;
namespace SectorCrest.FullGame
{
    // CharacterController and projectiles use their own integrators.
    public sealed class CrestArenaGravity:MonoBehaviour
    {
        Vector3 original;
        void OnEnable(){original=Physics.gravity;Physics.gravity=Vector3.down*18.5f;}
        void OnDisable(){Physics.gravity=original;}
    }
}

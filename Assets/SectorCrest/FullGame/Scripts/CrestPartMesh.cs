using UnityEngine;
namespace SectorCrest.FullGame
{
    public sealed class CrestPartMesh:MonoBehaviour
    {
        public Mesh owned;
        void OnDestroy(){if(owned)Destroy(owned);}
    }
}

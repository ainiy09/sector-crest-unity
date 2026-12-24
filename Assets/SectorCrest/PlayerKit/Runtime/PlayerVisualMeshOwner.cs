using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.PlayerKit
{
    // Generated fallback meshes live exactly as long as their original visual mount.
    public sealed class PlayerVisualMeshOwner : MonoBehaviour
    {
        public readonly List<Mesh> meshes=new List<Mesh>();
        void OnDestroy(){foreach(var mesh in meshes)if(mesh)Destroy(mesh);meshes.Clear();}
    }
}

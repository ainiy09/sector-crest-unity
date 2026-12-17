using Unity.Netcode.Components;
namespace SectorCrest
{
    // Responsive cooperative prototype. Movement is trusted to the owning client.
    public class OwnerNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}

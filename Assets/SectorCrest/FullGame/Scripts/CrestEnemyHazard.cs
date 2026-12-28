namespace SectorCrest.FullGame {
    // All server hazard producers share the same match phase lifetime; campaign patrol and task waves remain valid.
    internal static class CrestEnemyHazard {
        internal static bool Active {
            get {
                var s=CrestSession.Instance;
                if(!s || !s.Ready || !s.IsServer)return false;
                int phase=s.Phase.Value;
                return s.Campaign?phase==2||phase==5||phase==6||phase==7:phase==1||phase==2;
            }
        }
    }
}

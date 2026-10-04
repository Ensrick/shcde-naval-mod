namespace ByzantineNaval
{
    internal static class ShipTraffic
    {
        // Symmetric: military ships and civilian fisheries ignore one another.
        // This only filters dynamic reservations; terrain is always checked.
        internal static bool Blocks(bool movingCivilian, bool obstacleCivilian) => movingCivilian == obstacleCivilian;
    }
}

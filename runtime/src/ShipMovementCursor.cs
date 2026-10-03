using SHCDESE.API;
using SHCDESE.Interop;

namespace ByzantineNaval
{
    // Presentation only. Native cursor generation at RVA 0x8C5F0 chooses GM_FLOATS_NEW
    // 65..80 for a blocked destination. The render writer at 0x456D2 / 0x1A28D0
    // emits those frames as a type-5 cursor packet. Normal movement is GM_CURSORS 1..16.
    // The primary GameMap mouse renderer is checked by ShipSprites before entering here.
    internal static class ShipMovementCursor
    {
        internal static bool IsMovementFrame(int file, int image) =>
            (file == 172 && image >= 65 && image <= 80) ||
            (file == 107 && image >= 1 && image <= 16);

        internal static void Resolve(ShipController controller, ref int file, ref int image)
        {
            MainControls controls = MainControls.instance;
            GameMap map = GameMap.instance;
            if (controller == null || controls == null || map == null ||
                controls.CurrentAction != 0 || controls.overGUI || !IsMovementFrame(file, image)) return;
            float x = 0, y = 0;
            controls.getMouseMapTilePosition(ref x, ref y);
            GameMapTile tile = map.getMapTile((int)x, (int)y);
            if (tile == null || !controller.TryGetShipCursorTerrain(tile.gameMapX, tile.gameMapY, out bool sea)) return;
            if (sea && file == 172) { file = 107; image -= 64; }
            else if (!sea && file == 107) { file = 172; image += 64; }
        }
    }

    internal sealed unsafe partial class ShipController
    {
        internal bool TryGetShipCursorTerrain(int x, int y, out bool sea)
        {
            sea = false;
            if (GameNetworkAPI.IsMultiplayerGame()) return false;
            lock (engineLock)
            {
                int owner = GamePlayerManagerAPI.Instance.GetLocalPlayerId();
                var selected = GamePlayerManagerAPI.Instance.GetSelectedChimps();
                if (selected.Length == 0) return false;
                // A mixed selection still has native land orders; retain its native indicator.
                foreach (var entry in selected)
                {
                    GameUnit* unit = NativeUnit.Alive(entry.UnitId);
                    if (!TryGetShip(unit, out _) || NativeUnit.Owner(unit) != owner) return false;
                }
                sea = ShipFootprint.Fits(x, y, WaterMap.IsWater);
                return true;
            }
        }
    }
}

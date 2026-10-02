using SHCDESE.Interop;

namespace ByzantineNaval
{
    internal static unsafe class ShipMovementState
    {
        internal static bool InTransition(GameUnit* unit) =>
            (unit->r_PathPlanStateBitFlags == 2 || unit->r_PathPlanStateBitFlags == 4) && unit->r_MovementSubstep < 8;

        internal static void PlanningStart(GameUnit* unit, out int x, out int y)
        {
            // 0x196280 uses current coordinates only for a fully idle state (state=0, substep=8).
            // Our order service also treats other non-moving states as idle rather than trusting stale next fields.
            bool moving = InTransition(unit);
            x = moving ? unit->r_NextTilePositionX2 : unit->r_CurrentTilePositionX;
            y = moving ? unit->r_NextTilePositionY2 : unit->r_CurrentTilePositionY;
        }

        internal static void BeginPlan(GameUnit* unit, int count)
        {
            bool transitioning = InTransition(unit);
            if (!transitioning)
            {
                // 0x1855A0 increments this counter before reading a new direction at >=8.
                // Starting at 0 would interpolate the previous direction before reading our plan.
                unit->r_MovementSubstep = 8;
                unit->r_NextTilePositionX2 = unit->r_CurrentTilePositionX;
                unit->r_NextTilePositionY2 = unit->r_CurrentTilePositionY;
                unit->r_NextPositionTileId2 = unit->r_CurrentPositionTileId;
            }
            unit->r_PathPlanStateBitFlags = (ushort)(count == 0 && !transitioning ? 0 : 2);
        }

        internal static void TrimAfterCurrentTransition(GameUnit* unit)
        {
            // Keep the in-flight tile's native interpolation and registration. Only discard
            // unread directions. The normal executor finishes the tile and clears the plan.
            unit->r_PathPlanLength = unit->r_CurrentPathPlanIndex;
            unit->r_SelectedConnectionRecordId = 0;
            if (!InTransition(unit)) unit->r_PathPlanStateBitFlags = 0;
        }
    }
}

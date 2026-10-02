using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using System;

namespace ByzantineNaval
{
    /// <summary>
    /// Raw reads and writes on the native unit record for the fields the Script Extender has not
    /// named. Offsets are struct offsets on SHCDESE.Interop.GameUnit (record stride 0x490) and come
    /// from docs/NAVAL_FEASIBILITY.md sections 1.4 and 3; every one was read in the CrusaderDE.dll
    /// FBCB9319 decompile. Callers hold the engine lock on the Unity thread; the simulation thread
    /// (tick and order hooks) is already inside the engine.
    /// </summary>
    internal static unsafe class NativeUnit
    {
        /// <summary>
        /// Per-unit movement validation mode, read as 16 bits by the step executor 0x1855A0:
        /// 0 = edge-grid validated (every vanilla unit), 1 = no validators at all,
        /// 2 = edge validator 0xDCE60 passes, surface validator 0xDCD60 still runs.
        /// </summary>
        internal const int MovementModeOffset = 0x90;
        /// <summary>Non-zero keeps the unit loop from stepping the unit at all (0x182B00 gate).</summary>
        internal const int FrozenOffset = 0x29A;
        /// <summary>
        /// WORD non-zero = unavailable (0x1855A0 reads manager+0x8F8). The next WORD,
        /// +0x29E, is the native tile occupant linked list (0x1802A0 / 0x186AD0).
        /// The SE struct lumps these into a uint; NEVER clear this field with a 32-bit write.
        /// </summary>
        internal const int UnavailableOffset = 0x29C;
        /// <summary>Blocked-step wait counter written by the executor; 0x196280 clears it.</summary>
        internal const int BlockedWaitOffset = 0x3F0;
        /// <summary>"This plan uses moat tiles" flag written by 0x196280.</summary>
        internal const int MoatPlanOffset = 0x36C;
        /// <summary>Two re-plan retry counters (8 bytes) cleared by 0x196280.</summary>
        internal const int RetryOffset = 0x474;
        /// <summary>Base speed tier (0x348, 0x19B260 recomputes 0x346 from it) and live speed tier (0x346).</summary>
        internal const int BaseSpeedOffset = 0x348, LiveSpeedOffset = 0x346;

        internal static ushort ReadU16(GameUnit* unit, int offset) => *(ushort*)((byte*)unit + offset);
        internal static void WriteU16(GameUnit* unit, int offset, ushort value) => *(ushort*)((byte*)unit + offset) = value;
        internal static uint ReadU32(GameUnit* unit, int offset) => *(uint*)((byte*)unit + offset);
        internal static void WriteU32(GameUnit* unit, int offset, uint value) => *(uint*)((byte*)unit + offset) = value;

        /// <summary>The live unit for an ID, or null when the slot is empty or not alive.</summary>
        internal static GameUnit* Alive(int unitId)
        {
            if (unitId <= 0) return null;
            if (!GameUnitManagerAPI.Instance.TryGetUnitById(unitId, out GameUnit* unit) || unit == null) return null;
            return unit->r_AliveState == AliveState.IsAlive ? unit : null;
        }

        /// <summary>The live unit with exactly this global ID, or null.</summary>
        internal static GameUnit* AliveByGlobal(int globalId, out int unitId)
        {
            unitId = 0;
            if (globalId <= 0) return null;
            int id = GameUnitManagerAPI.Instance.GetByGlobalId(globalId);
            if (id <= 0) return null;
            GameUnit* unit = Alive(id);
            if (unit == null || unit->r_GlobalId != (uint)globalId) return null;
            unitId = id;
            return unit;
        }

        internal static int Global(GameUnit* unit) =>
            unit->r_GlobalId == 0 || unit->r_GlobalId > int.MaxValue ? 0 : (int)unit->r_GlobalId;

        /// <summary>The owner as the native WORD (low byte plus the byte after it), like ByzantineUnits reads it.</summary>
        internal static int Owner(GameUnit* unit) => unit->r_ControllableForPlayerId | (unit->N00000569 << 8);

        internal static bool IsCarrier(GameUnit* unit) => (int)unit->r_UnitChimp == ShipCatalog.CarrierChimp;

        /// <summary>Camera-relative facing 0-7 in the art order (right-back, right, ..., back), as ByzantineUnits derives it.</summary>
        internal static int Facing(GameUnit* unit) => (int)unit->r_Direction & 7;

        internal static int TileX(GameUnit* unit) => unit->r_CurrentTilePositionX;
        internal static int TileY(GameUnit* unit) => unit->r_CurrentTilePositionY;

        internal static int Chebyshev(int ax, int ay, int bx, int by) => Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));

        /// <summary>True while the executor has an active plan (path state 2 or 4).</summary>
        internal static bool IsMoving(GameUnit* unit)
        {
            int state = unit->r_PathPlanStateBitFlags;
            return state == 2 || state == 4;
        }
    }
}

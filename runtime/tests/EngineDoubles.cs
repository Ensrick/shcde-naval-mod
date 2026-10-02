// Deliberately small offline doubles. No native library or Unity process is loaded.
// These tests establish planner/state logic, not native ABI or in-game movement.
using System;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

namespace SHCDESE.Interop
{
    public struct UnmanagedVector2<T> { public T X, Y; }
    public struct GameUnit
    {
        public ushort r_PathPlanStateBitFlags, r_MovementSubstep, r_CurrentTilePositionX, r_CurrentTilePositionY;
        public ushort r_NextTilePositionX2, r_NextTilePositionY2, r_PathPlanLength, r_CurrentPathPlanIndex;
        public ushort r_SelectedConnectionRecordId;
        public uint r_CurrentPositionTileId, r_NextPositionTileId2;
    }
}
namespace SHCDESE.API
{
    public sealed class GameTileManagerAPI
    {
        public static GameTileManagerAPI Instance = new GameTileManagerAPI();
        public int Width, Height;
        public int[] Logic;
        public ushort[] Structures;
        public void Reset(int width, int height, TilePropertyFlag initial)
        {
            Width = width; Height = height;
            Logic = new int[width * height]; Array.Fill(Logic, (int)initial);
            Structures = new ushort[Logic.Length];
        }
        public bool IsTileInsideMapBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public int GetTileId(int x, int y) => y * Width + x;
        public bool IsValidTileId(int id) => id >= 0 && id < Logic.Length;
        public TilePropertyFlag GetTilePropertyFlag(int id) => (TilePropertyFlag)Logic[id];
        public Span<int> GetLogicLayer() => Logic;
        public Span<ushort> GetStructureLayer() => Structures;
        public UnmanagedVector2<ushort> GetTileVectorFromId(int id) => new UnmanagedVector2<ushort> { X = (ushort)(id % Width), Y = (ushort)(id / Width) };
        public bool IsTileWalkableAndUnoccupied(int id) => Logic[id] == (int)TilePropertyFlag.IsLand && Structures[id] == 0;
        public ushort GetTileUnitId(int id) => 0;
    }
}

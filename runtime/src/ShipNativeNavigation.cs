using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Backends.NativeX64;
using RedBird.Core.Memory;
using Iced.Intel;
using static Iced.Intel.AssemblerRegisters;
using RedBird.X64.Extensions;
using RedBird.X64.Hooks;
using RedBird.X64.Hooks.Transaction;
using SHCDESE.API;
using SHCDESE.Interop;

namespace ByzantineNaval
{
    // Navigation extension for the audited native build. Input, dispatch, acknowledgments,
    // destination records and execution remain native. No mouse events or cursor art are replaced.
    // The context-scoped connectivity override must NEVER run during native land pathfinding:
    // 0xE2610 normally returns a PCL ID, not a boolean. Only the input dispatcher uses it as bool.
    // 0.2.9.2: with APIShared's PclReachabilityBroker present, the override is a DispatcherBoolean
    // transform (the eight audited direct CALLs in 0x8C5F0) and 0xE2610 has no Naval detour.
    // That scope omits ten boolean E2610 calls in 0x8C5F0's direct callees that the legacy detour
    // also answered (runtime/tests/fixtures/e2610_call_scope_FBCB9319.json), among them the move
    // stager 0x195E30's acknowledgment check at return 0x195F4B.
    // 0.2.9.3: when the broker also has DispatcherCalleeBoolean (APIShared PR #202), the same
    // transform is registered there too, which restores 0.2.9.1's answer at 0x195F4B.
    internal sealed unsafe class ShipNativeNavigation : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void MouseTarget(IntPtr cursor, int x, int y);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate long Dispatch(int mouse, byte down, byte shift, byte classic, byte up, byte ctrl, byte alt);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate long Connected(IntPtr manager, int owner, int from, int to, int mode);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate long GroundRoute(IntPtr manager, int fromX, int fromY, int toX, int toY, int budget);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SeaOccupant(IntPtr manager, int unitId);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate long UnconnectedGroupMove(IntPtr manager, int tribe, short x, short y, short patrol, int newOrder);
        private readonly UnconnectedGroupMove nativeGroupMove;
        private readonly DetourHandle<MouseTarget> target = new DetourHandle<MouseTarget>();
        private readonly DetourHandle<Dispatch> dispatch = new DetourHandle<Dispatch>();
        private readonly DetourHandle<Connected> connected = new DetourHandle<Connected>();
        private readonly DetourHandle<GroundRoute> groundRoute = new DetourHandle<GroundRoute>();
        private readonly HookHandle<X64InlineHook> terrainValidity = new HookHandle<X64InlineHook>();
        private readonly MouseTarget targetCallback;
        private readonly Dispatch dispatchCallback;
        private readonly Connected connectedCallback;
        private readonly GroundRoute groundCallback;
        private readonly SeaOccupant seaOccupantCallback;
        private readonly HookTransaction transaction;
        private readonly ScanRegion region;
        private readonly ShipController controller;
        private readonly IntPtr image;
        // Null = legacy route (own 0xE2610 entry detour). Otherwise APIShared's broker owns
        // 0xE2610 and calls Decide for its audited dispatcher boolean sites (FWP-COINST-01).
        private readonly PclBrokerRoute brokerRoute;
        private readonly Func<long> inputScopeAnswer;
        internal string ReachabilityRoute { get; }
        // 0.2.11.3, movement fixture: the documented DispatcherBoolean-only fallback (another broker owner, no callee scope).
        internal bool FallbackRoute => brokerRoute != null && !brokerRoute.HasCalleeScope;
        // 0.2.11.4, movement fixture: how often the broker has invoked Naval's transform (-1 on the legacy route).
        internal long BrokerTransformCallsForTest => brokerRoute == null ? -1 : System.Threading.Interlocked.Read(ref brokerRoute.Adapter.Calls);
        [ThreadStatic] private static int inputDepth;
        [ThreadStatic] private static bool? reachable;
        internal int PressCount, ReleaseCount, ConnectivityChecks;
        internal int GroundRouteChecks;
        internal int TerrainDomainChecks;
        internal int DestinationMarkerFrames;
        internal bool ObserveTestMarkers;
        private int cachedX, cachedY, cachedTick, cachedAt, cachedSelection;
        private bool cachedResult, cacheValid, forcePreview;
        private string cachedReason;
        internal int LastCursorFile, LastCursorFrame, LastError, LastX, LastY;
        // Test-only reads of the last computed ship answer (movement fixture diagnostics, 0.2.9.5).
        internal bool LastAnswer => cachedResult;
        internal string LastAnswerReason => cachedReason ?? "";
        // Cursor state at the most recent owned-ship release (movement fixture, 0.2.9.6).
        internal int LastReleaseCursorFile, LastReleaseCursorFrame, LastReleaseError, LastReleaseX, LastReleaseY;
        // Native path component (PCL) of a tile, the table the move stager reads for 0x195F4B's second argument.
        internal int TilePclForTest(int tileId) => Marshal.ReadInt16(image, 0x50EC690 + tileId * 2);
        // Movement fixture (0.2.9.7): how often native terrain validation reached one stock unit, and how often on PCL 0.
        internal int WatchUnitId, WatchChecks, WatchPcl0;
        // 0.2.9.9: 0xDB650 calls Naval passed to native (inside owned-ship input dispatch but not the cursor
        // destination, and outside it). GroundRouteChecks counts the ones Naval answered.
        internal int GroundRoutePassInInput, GroundRoutePassOutside;
        // 0.2.9.10 positive control for the outside-scope census: a direct call of the patched 0xE2610 entry from
        // managed code (no native return site, so never a witness). first == second returns `first` at once
        // (0xE2641) without reading the manager; the manager is the native callers' own (image + 0x60AD660).
        internal long CallReachabilityEntryForTest(int component) =>
            Marshal.GetDelegateForFunctionPointer<Connected>(IntPtr.Add(image, 0xE2610))(IntPtr.Add(image, 0x60AD660), 1, component, component, 0);

        internal ShipNativeNavigation(ShipController ships, IntPtr module)
        {
            controller = ships; image = module;
            nativeGroupMove = Marshal.GetDelegateForFunctionPointer<UnconnectedGroupMove>(IntPtr.Add(module, 0x118E00));
            Verify(0x459D0, "40 53 55 48 83 EC 48 33 ED 48 8B D9 48 89 69 70");
            Verify(0x8C5F0, "44 88 4C 24 20 44 88 44 24 18 88 54 24 10 89 4C");
            // Broker first: when APIShared exposes PclReachabilityBroker (DispatcherBoolean), it
            // owns 0xE2610 and this plugin installs no entry detour there. Any refusal keeps the
            // 0.2.9.1 path below unchanged, including its prologue check.
            inputScopeAnswer = InputScopeReachable;
            // SerpsMods Pathfinding owns a broker transform for 0xE2610; it may register after this plugin.
            brokerRoute = PclBrokerRoute.TryCreate(PclBrokerContract.FindLoaded(), NavalPlugin.Guid,
                () => PclBrokerRoute.Decide(inputDepth, inputScopeAnswer), out string brokerRefusal,
                PathfindingInstalled);
            if (brokerRoute == null)
                Verify(0xE2610, "40 55 41 54 41 55 41 56 48 8D AC 24 78 F7 FF FF");
            Verify(0xDB650, "48 89 5C 24 08 48 89 6C 24 18 48 89 74 24 20 57");
            Verify(0x182EE6, "66 41 39 AC 46 90 C6 0E 05 0F 85 94 01 00 00");
            targetCallback = ResolveTarget; dispatchCallback = RunInput; connectedCallback = Reachable;
            groundCallback = ResolveGroundRoute;
            seaOccupantCallback = IsValidSeaOccupant;
            region = ScanRegion.FromModule(module, "CrusaderDE.dll (navigation domain)");
            transaction = new HookTransaction(region, null, new HookTransactionOptions {
                FailureMode = TransactionFailureMode.RollbackAndThrow,
                Backend = new NativeDetourBackend(new NativeDetourOptions { SuspendThreadsDuringPatch = false }), OwnsHooks = true });
            transaction.AddDetour(target, HookTarget.FromRva(0x459D0), targetCallback);
            transaction.AddDetour(dispatch, HookTarget.FromRva(0x8C5F0), dispatchCallback);
            if (brokerRoute == null)
                transaction.AddDetour(connected, HookTarget.FromRva(0xE2610), connectedCallback);
            transaction.AddDetour(groundRoute, HookTarget.FromRva(0xDB650), groundCallback);
            transaction.AddInline(terrainValidity, HookTarget.FromRva(0x182EE6), (asm, original, returnAddress) =>
            {
                // The bundled ContextAssemblyGenerator changes flags before saving and
                // after restoring them. Use an explicit Windows x64 call boundary here.
                // Preserve flags, volatile GPRs and XMM0-5; the ABI preserves nonvolatiles.
                var native = asm.CreateLabel();
                asm.pushfq();
                asm.push(rax); asm.push(rcx); asm.push(rdx); asm.push(r8);
                asm.push(r9); asm.push(r10); asm.push(r11);
                asm.mov(rax, rsp); asm.and(rsp, -16); asm.sub(rsp, 0xA0);
                asm.mov(__qword_ptr[rsp + 0x20], rax);
                asm.movdqu(__xmmword_ptr[rsp + 0x30], xmm0);
                asm.movdqu(__xmmword_ptr[rsp + 0x40], xmm1);
                asm.movdqu(__xmmword_ptr[rsp + 0x50], xmm2);
                asm.movdqu(__xmmword_ptr[rsp + 0x60], xmm3);
                asm.movdqu(__xmmword_ptr[rsp + 0x70], xmm4);
                asm.movdqu(__xmmword_ptr[rsp + 0x80], xmm5);
                asm.mov(rcx, rbx); // native manager; EDX already holds unit ID
                asm.mov(rax, (ulong)Marshal.GetFunctionPointerForDelegate(seaOccupantCallback).ToInt64());
                asm.call(rax); asm.test(eax, eax); asm.jz(native);
                RestoreTerrainRegisters(asm);
                asm.jmp((ulong)IntPtr.Add(image, 0x183089).ToInt64()); // existing valid-terrain branch
                asm.Label(ref native);
                RestoreTerrainRegisters(asm);
                asm.AddInstructions(original.ToArray()); // untouched CMP + JNE for every other unit
            });
            try
            {
                if (!transaction.Commit().IsCompleteSuccess) throw new InvalidOperationException("Navigation extension failed");
            }
            catch { transaction.Dispose(); region.Dispose(); brokerRoute?.Dispose(); throw; }
            brokerRoute?.Enable();
            if (brokerRoute != null && !brokerRoute.HasCalleeScope)
                NavalLog.Warn("sea reachability FALLBACK: " + brokerRoute.CalleeGap + "; another mod already holds the 0xE2610 broker hook, " +
                    "so Naval answers only the input dispatcher's own calls (DispatcherBoolean). Valid ship orders on natural sea can get " +
                    "refusal speech, because the move stager's check at 0x195F4B stays native, until APIShared ships DispatcherCalleeBoolean (#202).");
            controller.NativeGroupMove = (tribe, x, y, patrol, newOrder) =>
                nativeGroupMove(IntPtr.Add(image, 0x7CC6720), tribe, (short)x, (short)y, patrol, newOrder ? 1 : 0);
            NavalLog.Info("native navigation extension: cursor target + scoped sea reachability; original input dispatcher retained");
            ReachabilityRoute = brokerRoute != null
                ? $"sea reachability route: broker ({brokerRoute.Describe} PclReachabilityBroker, {brokerRoute.Scopes}); no 0xE2610 entry detour"
                : $"sea reachability route: legacy 0xE2610 entry detour (broker unavailable: {brokerRefusal})";
            NavalLog.Info(ReachabilityRoute);
        }
        private void Verify(int rva, string hex)
        {
            byte[] expected = hex.Split(' ').Select(s => Convert.ToByte(s, 16)).ToArray(), bytes = new byte[expected.Length];
            Marshal.Copy(IntPtr.Add(image, rva), bytes, 0, bytes.Length);
            if (!bytes.SequenceEqual(expected)) throw new InvalidOperationException($"Conflicting native hook at {rva:X}; refused");
        }
        private static void RestoreTerrainRegisters(Assembler asm)
        {
            asm.movdqu(xmm0, __xmmword_ptr[rsp + 0x30]);
            asm.movdqu(xmm1, __xmmword_ptr[rsp + 0x40]);
            asm.movdqu(xmm2, __xmmword_ptr[rsp + 0x50]);
            asm.movdqu(xmm3, __xmmword_ptr[rsp + 0x60]);
            asm.movdqu(xmm4, __xmmword_ptr[rsp + 0x70]);
            asm.movdqu(xmm5, __xmmword_ptr[rsp + 0x80]);
            asm.mov(rsp, __qword_ptr[rsp + 0x20]);
            asm.pop(r11); asm.pop(r10); asm.pop(r9); asm.pop(r8);
            asm.pop(rdx); asm.pop(rcx); asm.pop(rax); asm.popfq();
        }
        private int IsValidSeaOccupant(IntPtr manager, int id)
        {
            try
            {
                if (WatchUnitId != 0 && id == WatchUnitId) CountWatched(id);
                if (manager != IntPtr.Add(image, 0x67E8400) || controller.Registry.Count == 0 || GameNetworkAPI.IsMultiplayerGame()) return 0;
                GameUnit* u = NativeUnit.Alive(id);
                if (u == null || !NativeUnit.IsCarrier(u) || !controller.Registry.IsShip(NativeUnit.Global(u)) ||
                    !WaterMap.IsWater(NativeUnit.TileX(u), NativeUnit.TileY(u))) return 0;
                if (Marshal.ReadInt16(image, 0x50EC690 + (int)u->r_CurrentPositionTileId * 2) == 0) TerrainDomainChecks++;
                return 1;
            }
            catch (Exception ex) { NavalLog.Once("terrain-domain", "Native terrain validation retained after error: " + ex, true); return 0; }
        }
        private void CountWatched(int id)
        {
            GameUnit* w = NativeUnit.Alive(id);
            if (w == null) return;
            WatchChecks++;
            if (Marshal.ReadInt16(image, 0x50EC690 + (int)w->r_CurrentPositionTileId * 2) == 0) WatchPcl0++;
        }
        private int Read(int rva) => Marshal.ReadInt32(image, rva);
        // 0.2.11.2: this runs inside LibraryLoaded while the chainloader is still loading plugins, before a later
        // Pathfinding is in Chainloader.PluginInfos (rig run-20261204-080040 took the legacy route with
        // Pathfinding installed). So also look for Pathfinding's assembly on disk under the plugin path.
        internal static bool PathfindingInstalled()
        {
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("Pathfinding_Serp")) return true;
            try
            {
                return System.IO.Directory.EnumerateFiles(BepInEx.Paths.PluginPath, "Pathfinding.dll",
                    System.IO.SearchOption.AllDirectories).Any();
            }
            catch (Exception ex) { NavalLog.Once("pathfinding-probe", "Pathfinding install probe failed: " + ex.Message, true); return false; }
        }
        internal void ProbeHoverForTest(int x, int y)
        {
            Marshal.GetDelegateForFunctionPointer<MouseTarget>(IntPtr.Add(image, 0x459D0))(IntPtr.Add(image, 0x3A11DC0), x, y);
            Marshal.GetDelegateForFunctionPointer<Dispatch>(IntPtr.Add(image, 0x8C5F0))(0, 0, 0, 0, 0, 0, 0);
            LastCursorFile = Read(0x60AD54C); LastCursorFrame = Read(0x60AD548); LastError = Read(0x60AD560);
        }
        internal void ProbeOriginalHoverForTest(int x, int y)
        {
            target.Original(IntPtr.Add(image, 0x3A11DC0), x, y);
            dispatch.Original(0, 0, 0, 0, 0, 0, 0);
            LastCursorFile = Read(0x60AD54C); LastCursorFrame = Read(0x60AD548); LastError = Read(0x60AD560);
        }
        private void ObserveDestinationMarkers()
        {
            int count = Read(0x4034008); // cursor +0x622248, native overlay count
            if (count < 1 || count > 250) return;
            foreach (var entry in GamePlayerManagerAPI.Instance.GetSelectedChimps())
            {
                GameUnit* u = NativeUnit.Alive(entry.UnitId);
                if (u == null || !WaterMap.TryTileId(u->r_TargetTilePositionX, u->r_TargetTilePositionY, out int tile)) continue;
                for (int i = 1; i < count; i++)
                {
                    int record = 0x40324B0 + i * 0x1C; // cursor +0x6206F0
                    if (Read(record + 4) != 107 || Read(record) < 82 || Read(record) > 106 || Read(record + 16) != tile) continue;
                    DestinationMarkerFrames++;
                    if (DestinationMarkerFrames == 1) NavalLog.Info($"native destination marker observed: GM107/{Read(record)} tile={tile}");
                    return;
                }
            }
        }
        internal string TribeDestinationForTest(int tribe)
        {
            IntPtr record = IntPtr.Add(image, 0x7CC6720 + tribe * 0x688);
            return Marshal.ReadInt16(record, 0x5B8) + "," + Marshal.ReadInt16(record, 0x5BA);
        }
        private void ResolveTarget(IntPtr cursor, int x, int y)
        {
            target.Original(cursor, x, y);
            try
            {
                if (cursor != IntPtr.Add(image, 0x3A11DC0) || !controller.HasOnlyOwnedShipsSelected() ||
                    !WaterMap.TryTileId(x, y, out int tile)) return;
                // Native resolver maps PCL 0 (sea) to tile 0. Preserve the actual surface hit
                // for ships; subsequent reachability decides acceptance, including on land.
                Marshal.WriteInt32(cursor, 0x68, tile);
                Marshal.WriteInt32(cursor, 0x6C, x);
                Marshal.WriteInt32(cursor, 0x70, y);
                Marshal.WriteInt32(cursor, 0x74, 0); // ships never use a wall-top target
            }
            catch (Exception ex) { NavalLog.Once("target-domain", "Native target resolution failed: " + ex, true); }
        }
        private long RunInput(int mouse, byte down, byte shift, byte classic, byte up, byte ctrl, byte alt)
        {
            bool owned = controller.HasOnlyOwnedShipsSelected();
            bool active = owned && Read(0x67E8410) == 1;
            bool? old = reachable;
            bool oldForce = forcePreview;
            forcePreview = down != 0 || up != 0 || mouse == 1 || mouse == 3;
            if (active) { inputDepth++; reachable = null; }
            try
            {
                long result = dispatch.Original(mouse, down, shift, classic, up, ctrl, alt);
                if (owned)
                {
                    if (ObserveTestMarkers) ObserveDestinationMarkers();
                    LastX = Read(0x3A11E2C); LastY = Read(0x3A11E30);
                    LastError = Read(0x60AD560); LastCursorFile = Read(0x60AD54C); LastCursorFrame = Read(0x60AD548);
                    if (classic == 0 ? down != 0 : mouse == 1) PressCount++;
                    if (classic == 0 ? up != 0 : mouse == 3)
                    {
                        ReleaseCount++;
                        LastReleaseCursorFile = LastCursorFile; LastReleaseCursorFrame = LastCursorFrame; LastReleaseError = LastError;
                        LastReleaseX = LastX; LastReleaseY = LastY;
                        NavalLog.Info($"native input release #{ReleaseCount}: target={LastX},{LastY} cursor={LastCursorFile}/{LastCursorFrame} error={LastError} seaReachable={reachable} reason={cachedReason}; groundChecks={GroundRouteChecks}");
                    }
                }
                return result;
            }
            finally { forcePreview = oldForce; if (active) { inputDepth--; reachable = old; } }
        }
        // Legacy route only: the 0xE2610 entry detour. Broker route: APIShared calls Decide.
        private long Reachable(IntPtr manager, int owner, int from, int to, int mode)
        {
            if (inputDepth > 0) return InputScopeReachable();
            return connected.Original(manager, owner, from, to, mode);
        }
        // The ship answer inside owned-ship input dispatch (inputDepth > 0), shared by both
        // routes and by the 0xDB650 ground-route hook. Unchanged from 0.2.9.1's Reachable.
        private long InputScopeReachable()
        {
            try
            {
                if (!reachable.HasValue)
                {
                    ConnectivityChecks++;
                    int x = Read(0x3A11E2C), y = Read(0x3A11E30), selection = 17;
                    foreach (var e in GamePlayerManagerAPI.Instance.GetSelectedChimps()) selection = unchecked(selection * 31 + e.UnitId);
                    // Cursor-only cache is bounded to 100 ms / four simulation ticks.
                    // Both press and release always revalidate the current world.
                    if (!forcePreview && cacheValid && x == cachedX && y == cachedY && selection == cachedSelection &&
                        NavalLog.Tick >= cachedTick && NavalLog.Tick - cachedTick < 4 &&
                        unchecked(Environment.TickCount - cachedAt) >= 0 && unchecked(Environment.TickCount - cachedAt) < 100)
                        reachable = cachedResult;
                    else
                    {
                        reachable = controller.CanSelectedShipsReach(x, y, out cachedReason);
                        cachedResult = reachable.Value; cachedX = x; cachedY = y; cachedSelection = selection;
                        cachedTick = NavalLog.Tick; cachedAt = Environment.TickCount; cacheValid = true;
                    }
                }
                return reachable.Value ? 1 : 0;
            }
            catch (Exception ex) { NavalLog.Once("reachability-domain", "Sea reachability failed closed: " + ex, true); return 0; }
        }
        private long ResolveGroundRoute(IntPtr manager, int fromX, int fromY, int toX, int toY, int budget)
        {
            // 0x8C5F0 performs a SECOND, ground-edge BFS for a siege-only selection after
            // the PCL connectivity check. On actual sea the ground edges are absent.
            // Supply the naval domain answer only for this input-scope cursor destination;
            // execution, combat, unrelated probes and every ordinary selection stay native.
            if (inputDepth > 0 && toX == Read(0x3A11E2C) && toY == Read(0x3A11E30))
            {
                GroundRouteChecks++;
                return InputScopeReachable(); // = 0.2.9.1's Reachable(manager,0,0,0,0) in input scope
            }
            if (inputDepth > 0) GroundRoutePassInInput++; else GroundRoutePassOutside++;
            return groundRoute.Original(manager, fromX, fromY, toX, toY, budget);
        }
        public void Dispose() { controller.NativeGroupMove = null; brokerRoute?.Dispose(); transaction?.Dispose(); region?.Dispose(); }
    }

    internal sealed unsafe partial class ShipController
    {
        internal Func<int, int, int, short, bool, long> NativeGroupMove;
        internal bool HasOnlyOwnedShipsSelected()
        {
            if (registry.Count == 0 || GameNetworkAPI.IsMultiplayerGame()) return false;
            int owner = GamePlayerManagerAPI.Instance.GetLocalPlayerId();
            var selected = GamePlayerManagerAPI.Instance.GetSelectedChimps();
            if (selected.Length == 0) return false;
            foreach (var entry in selected)
            {
                GameUnit* u = NativeUnit.Alive(entry.UnitId);
                if (!TryGetShip(u, out _) || NativeUnit.Owner(u) != owner) return false;
            }
            return true;
        }
        internal bool CanSelectedShipsReach(int x, int y) => CanSelectedShipsReach(x, y, out _);
        internal bool CanSelectedShipsReach(int x, int y, out string reason)
        {
            reason = "clear sea route";
            if (!HasOnlyOwnedShipsSelected()) { reason = "selection contains non-ship or unowned units"; return false; }
            foreach (var c in ShipFootprint.Cells)
                if (!WaterMap.IsWater(x + c.x, y + c.y))
                {
                    reason = $"destination hull contains non-sea at {x + c.x},{y + c.y}";
                    return false;
                }
            // Same planner and clearance as execution; never claim success solely because the
            // clicked tile is sea. Preview reserves each proposed berth within this query.
            var proposed = new HashSet<long>();
            foreach (var entry in GamePlayerManagerAPI.Instance.GetSelectedChimps())
            {
                GameUnit* u = NativeUnit.Alive(entry.UnitId);
                var blocked = OccupiedHullCells(NativeUnit.Global(u), true);
                blocked.UnionWith(proposed);
                var clearance = new ShipClearance(blocked);
                ShipMovementState.PlanningStart(u, out int sx, out int sy);
                if (!clearance.Fits(sx, sy)) { reason = $"ship {entry.UnitId} start hull obstructed at {sx},{sy}"; return false; }
                if (!WaterMap.Nearest(x, y, 18, clearance.Fits, out int tx, out int ty))
                { reason = $"ship {entry.UnitId} has no free destination berth"; return false; }
                if (!WaterMap.TryFindPath(sx, sy, tx, ty, NavalConfig.MaxPathNodes, out _, out int expanded, clearance.Fits))
                { reason = $"ship {entry.UnitId} no hull-clear route {sx},{sy}->{tx},{ty} after {expanded} nodes"; return false; }
                ShipFootprint.Add(proposed, tx, ty);
            }
            return true;
        }
    }
}

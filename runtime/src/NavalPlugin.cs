using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using SHCDESE.API.LowLevel;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ExtenderChimps = SHCDESE.Interop.eChimps;
using ExtenderGM = SHCDESE.Interop.GM;

namespace ByzantineNaval
{
    /// <summary>Settings read once at start-up (BepInEx\config\ByzantineNaval.cfg).</summary>
    internal static class NavalConfig
    {
        internal static int MovementMode = 2;
        internal static int SpeedTier = 3;
        internal static int FacingOffset;
        internal static int BobFrames = 10;
        internal static int BoardTimeoutTicks = 1200;
        internal static int MaxPathNodes = 60000;
        internal static bool EnableExperimentalBoarding;
        internal static bool MovementDiagnostics = true;
        internal static KeyCode SailKey = KeyCode.F10, StopKey = KeyCode.F11, SnapshotKey = KeyCode.F12;
        internal static bool PassengersDieWithShip = true;
        internal static KeyCode SpawnKey = KeyCode.F9;
        internal static ShipKind DefaultSpawnKind;
        internal static int ButtonOffsetX;
        internal static int ButtonOffsetY = -50;
        internal static int ButtonHeight = 55;
        internal static bool EnableFishing = true;
    }

    /// <summary>
    /// Naval ships on a tagged Catapult carrier plus an owned coastal fishery. Editor
    /// buttons put a ship on a sea tile, ships sail on water only through the plugin's planner, troops
    /// board by walking to a ship and unload on a land target; ships persist through ModSaveDataAPI.
    /// Single player only. Mechanism: docs/NAVAL_FEASIBILITY.md; test steps: docs/TEST_PLAN_M1.md.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(ScriptExtenderGuid)]
    [BepInDependency("byzantine.sdk")]
    // APIShared 0.85.0+ is required: the versioned Fish saves read VersionedSaveLoad.MissionSessionId, which the
    // installed 0.73.4 and the rig's 0.84.0 lack (0.2.11 merge; Sol's work declared 0.54.0). Its LibraryLoaded handler
    // also runs first: the PclReachabilityBroker accepts registrations only inside APIShared's startup patch window.
    [BepInDependency("APIShared_Serp", "0.85.0")]
    // Load after these when present so the order of the chained editor and sprite hooks is fixed.
    [BepInDependency("ByzantinePreview", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ByzantineUnits", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ByzantineArmorerUI", BepInDependency.DependencyFlags.SoftDependency)]
    // 0.2.11: SerpsMods Pathfinding registers its 0xE2610 broker transform in its own LibraryLoaded handler; loading
    // after it lets the reachability route see that owner (PclBrokerRoute fallback rule).
    [BepInDependency("Pathfinding_Serp", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class NavalPlugin : BaseUnityPlugin
    {
        public const string Guid = "ByzantineNaval";
        public const string Name = "Byzantine naval and Fishing Wharf";
        public const string Version = "0.2.11";
        private const string ScriptExtenderGuid = "000shcdese";

        // The game destroys the plugin's own object during startup; everything lives in statics.
        private static string pluginDirectory;
        private static bool pluginEnabled = true, subscribed;
        private static ShipController controller;
        private static ShipPlacement placement;
        private static EditorButtons buttons;
        private static ShipInput shipInput;
        private static ShipCrewRequirement crewRequirement;
        private static ShipStepGuard stepGuard;
        private static ShipNativeNavigation navigation;
        private static FishingController fishing;
        private static FishingSaveAdapter fishingSaves;
        private static FishingPlacementAction fishPlacement;
        private static FishingBuildButton fishButton;
        private static FishingGranaryPanel fishPanel;
        private static FishingMarketPanel fishMarket;

        private void Awake()
        {
            pluginDirectory = Path.GetDirectoryName(Info.Location);
            NavalLog.Init(Logger, Path.Combine(pluginDirectory, "ByzantineNaval.log"));
            NavalLog.Info($"{Name} {Version} awake; plugin folder {pluginDirectory}");
            pluginEnabled = Config.Bind("General", "Enabled", true,
                "Master switch. false = no ship buttons, no hooks, every Catapult keeps its stock sprite. Takes effect at the next game start.").Value;
            NavalConfig.MovementMode = Mathf.Clamp(Config.Bind("Sailing", "MovementMode", 2,
                "Written into the ship carrier's per-unit movement mode (unit field +0x90): 2 = the executor skips its edge-grid check but keeps the wall check, 1 = skips every check. 0 would strand the ship.").Value, 1, 2);
            NavalConfig.SpeedTier = Mathf.Clamp(Config.Bind("Sailing", "SpeedTier", 3,
                "Speed tier written into the ship (0 = fastest, 6 = slowest; the Catapult's own tier is 6). One tile step every (tier + 1) simulation ticks.").Value, 0, 6);
            NavalConfig.MaxPathNodes = Mathf.Clamp(Config.Bind("Sailing", "MaxPathNodes", 60000,
                "Upper bound of tiles the water planner expands per order before giving up.").Value, 1000, 320000);
            if (Config.Bind("Sailing", "UseRivers", false,
                "Retired setting: ignored. Naval ships now require clear sea tiles; rivers and fords are prohibited.").Value)
                NavalLog.Warn("legacy UseRivers=true ignored: navigation is sea-only");
            NavalConfig.EnableExperimentalBoarding = Config.Bind("Boarding", "EnableExperimentalBoarding", false,
                "Development only. Keep false for movement QA: passenger spatial detach/restore is not yet verified. Existing passenger manifests are retained.").Value;
            NavalConfig.MovementDiagnostics = Config.Bind("Diagnostics", "Movement", true,
                "Log orders, native movement state and periodic progress; no per-frame logging.").Value;
            NavalConfig.SailKey = Config.Bind("Diagnostics", "SailKey", KeyCode.F10,
                "With Ctrl+Alt held: send selected owned ships to the hovered SEA tile, bypassing native mouse-command filtering. Executes on the next simulation tick.").Value;
            NavalConfig.StopKey = Config.Bind("Diagnostics", "StopKey", KeyCode.F11,
                "With Ctrl+Alt held: stop selected owned ships after their current tile transition.").Value;
            NavalConfig.SnapshotKey = Config.Bind("Diagnostics", "SnapshotKey", KeyCode.F12,
                "With Ctrl+Alt held: log native state of selected owned ships on the next simulation tick.").Value;
            NavalConfig.PassengersDieWithShip = Config.Bind("Boarding", "PassengersDieWithShip", true,
                "true = troops aboard a ship die when it is destroyed; false = they are put ashore when land is within reach, else they die.").Value;
            NavalConfig.BoardTimeoutTicks = Mathf.Clamp(Config.Bind("Boarding", "TimeoutTicks", 1200,
                "Ticks a troop may take to reach the shore next to the ship after a board order before the order is dropped.").Value, 100, 100000);
            foreach (ShipKind kind in ShipCatalog.Kinds)
                kind.Capacity = Mathf.Clamp(Config.Bind("Boarding", "Capacity" + kind.DisplayName, 10,
                    $"How many troops a {kind.DisplayName} carries.").Value, 0, 200);
            NavalConfig.FacingOffset = Mathf.Clamp(Config.Bind("Art", "FacingOffset", 0,
                "Added to the unit's facing (0-7) before picking the ship frame. Change if ships point sideways while sailing.").Value, 0, 7);
            NavalConfig.BobFrames = Mathf.Clamp(Config.Bind("Art", "BobFrames", 10,
                "Unity frames per bob phase (the four-frame loop rendered by art/render_all.ps1).").Value, 1, 600);
            NavalConfig.SpawnKey = Config.Bind("Editor", "SpawnHotkey", KeyCode.F9,
                "Spawns the armed ship kind (or the DefaultSpawnKind) on the hovered water tile for the local player: a fallback for the editor buttons and the way to get a ship into a skirmish test.").Value;
            string defaultKind = Config.Bind("Editor", "DefaultSpawnKind", "dromon",
                "Ship kind the hotkey spawns when no ship button is armed: dromon, dhow or cog.").Value;
            ShipCatalog.TryFind(defaultKind, out NavalConfig.DefaultSpawnKind);
            NavalConfig.ButtonOffsetX = Mathf.Clamp(Config.Bind("Editor", "ButtonOffsetX", 0,
                "Horizontal offset of a ship button from its culture's first troop button (pixels).").Value, -200, 480);
            NavalConfig.ButtonOffsetY = Mathf.Clamp(Config.Bind("Editor", "ButtonOffsetY", -50,
                "Vertical offset of a ship button from its culture's first troop button (pixels). -50 = directly above the row, the most the HUD clip shows; 0 = in the row (then set ButtonOffsetX past the last troop button).").Value, -50, 40);
            NavalConfig.ButtonHeight = Mathf.Clamp(Config.Bind("Editor", "ButtonHeight", 55,
                "Height of a ship button (pixels); the width follows the row's first native button.").Value, 30, 70);
            NavalConfig.EnableFishing = Config.Bind("Fishing", "Enabled", true,
                "Enable the single-player Fishing Wharf prototype, with its own Fish stock and native Hunter Hut build cost.").Value;
            if (!pluginEnabled)
            {
                NavalLog.Info("switched off in the config; no hooks installed");
                return;
            }
            if (subscribed) return;
            // Preserve the startup switch. Once enabled, persistence owns no art
            // or disposable native controller and survives their later failure.
            if (NavalConfig.EnableFishing)
            {
                fishingSaves = FishingSaveAdapter.Register(Guid, ByzantineSdk.GameSimulationAPI.SyncRoot);
                APIShared.ApiShared.ForMod(Guid).WhenReady(api =>
                {
                    if (!fishingSaves.ObserveMissions(api, out string reason)) NavalLog.Error(reason);
                });
            }
            subscribed = true;
            CrusaderLibrary.Instance.LibraryLoaded += context => Start(context.ModuleHandle);
            NavalLog.Info("waiting for the Script Extender's native library");
        }

        private static void Start(IntPtr nativeModule)
        {
            try
            {
                if (!NativeBuildGuard.Verify(nativeModule)) return;
                Shader shader = Shader.Find("Unlit/TeamColour");
                if (shader == null)
                {
                    NavalLog.Error("the game's Unlit/TeamColour shader was not found; ships stay off");
                    return;
                }
                if (!MatchesGame(out int mapper)) return;
                var loaded = new List<ShipAtlas>();
                foreach (ShipKind kind in ShipCatalog.Kinds)
                {
                    string directory = Path.Combine(Path.Combine(pluginDirectory, "art"), kind.ArtFolder);
                    if (!Directory.Exists(directory))
                    {
                        NavalLog.Warn($"{kind.DisplayName}: no art at {directory}; its button stays disabled");
                        continue;
                    }
                    try
                    {
                        ShipAtlas atlas = ShipArtLoader.Load(directory, kind, shader);
                        loaded.Add(atlas);
                        NavalLog.Info($"{kind.DisplayName}: {atlas.FrameCount} frames loaded from {directory} (SHA-256 verified)");
                    }
                    catch (Exception ex)
                    {
                        NavalLog.Error($"{kind.DisplayName}: art disabled, its button stays disabled. {ex.Message}");
                    }
                }
                if (loaded.Count == 0)
                {
                    NavalLog.Warn("no ship art loaded; no buttons, no hooks");
                    return;
                }
                controller = new ShipController();
                stepGuard = new ShipStepGuard(controller, nativeModule);
                controller.Install();
                navigation = new ShipNativeNavigation(controller, nativeModule);
                placement = new ShipPlacement(controller);
                try { placement.Install(mapper); }
                catch { placement = null; controller.Dispose(); controller = null; throw; }
                ShipSprites.Install(loaded, controller, placement);
                shipInput = new ShipInput(controller);
                crewRequirement = new ShipCrewRequirement(controller, nativeModule);
                bool fishingTest = HeadlessFishingTest.IsRequested();
                if (fishingSaves != null && (fishingTest || loaded.Exists(a => a.Kind.Key == "fishing")))
                {
                    fishing = new FishingController(controller, nativeModule, fishingSaves.State);
                    fishPlacement = new FishingPlacementAction(fishing);
                    fishButton = new FishingBuildButton(fishPlacement, Path.Combine(pluginDirectory, "assets"));
                    try{fishMarket = new FishingMarketPanel(fishing,
                        Path.Combine(Path.GetDirectoryName(pluginDirectory),"000shcdese","Override","Assets","GUI","XAMLResources","HUD_Buildings.xaml"));}
                    catch(Exception ex){NavalLog.Error("Fish Market extension disabled; fishing and ships continue: "+ex);}
                    fishPanel = new FishingGranaryPanel(fishing,fishMarket==null);
                    NavalLog.Info("Fishing Wharf runtime enabled; separate Fish ledger and native Hunter cost");
                }
                else if (NavalConfig.EnableFishing) NavalLog.Warn("Fishing Wharf disabled because the fishing boat atlas is missing");
                NavalLog.Info($"ready: {loaded.Count} ship kind(s), carrier Catapult (type {ShipCatalog.CarrierChimp}, GM {ShipCatalog.CarrierGm}), editor tool {mapper}, " +
                    $"movementMode={NavalConfig.MovementMode} speedTier={NavalConfig.SpeedTier} capacities " +
                    string.Join("/", Array.ConvertAll(ShipCatalog.Kinds, k => k.DisplayName + "=" + k.Capacity)));
            }
            catch (Exception ex)
            {
                navigation?.Dispose();
                navigation = null;
                stepGuard?.Dispose();
                stepGuard = null;
                crewRequirement?.Dispose();
                crewRequirement = null;
                fishPlacement?.Dispose(); fishPlacement = null;
                fishMarket?.Dispose();fishMarket=null;
                fishing?.Dispose(); fishing = null;
                shipInput?.Dispose();
                shipInput = null;
                placement?.Dispose();
                placement = null;
                controller?.Dispose();
                controller = null;
                NavalLog.Error("start-up failed; every Catapult keeps its stock sprite. " + ex);
                return;
            }
            try
            {
                buttons = new EditorButtons(placement, Path.Combine(pluginDirectory, "assets"));
                HeadlessMovementTest nativeTest = HeadlessMovementTest.Create(controller, navigation, crewRequirement);
                HeadlessReachabilityCensus reachabilityCensus = HeadlessReachabilityCensus.Create(navigation);
                HeadlessFishingTest fishingTest = HeadlessFishingTest.Create(controller, fishing, fishPlacement);
                HeadlessShoreAudit shoreAudit = HeadlessShoreAudit.Create(controller);
                HeadlessShipyardAudit shipyardAudit = HeadlessShipyardAudit.Create(controller);
                NavalDriver.Run(() =>
                {
                    nativeTest?.Tick();
                    reachabilityCensus?.Tick();
                    fishingTest?.Tick();
                    shoreAudit?.Tick();
                    shipyardAudit?.Tick();
                    buttons?.Update();
                    fishPlacement?.Update();
                    fishButton?.Update();
                    fishPanel?.SetMarketFallback(fishMarket==null || fishMarket.Disabled);
                    fishPanel?.Update();
                    fishMarket?.Update();
                    ShipSprites.Refresh();
                });
                NavalLog.Info($"per-frame driver running (editor ship buttons above the troop rows, offset {NavalConfig.ButtonOffsetX},{NavalConfig.ButtonOffsetY}; sprite refresh); " +
                    (ByzantineBridge.IsPresent ? "ByzantineUnits present: Dromon goes above the Byzantine tab" : "ByzantineUnits absent: no Dromon button, F9 still spawns one"));
            }
            catch (Exception ex)
            {
                NavalLog.Error("editor buttons could not start; placed ships keep their art. " + ex);
            }
        }

        /// <summary>Re-check the carrier against this install: GM, unit type and editor tool names.</summary>
        private static bool MatchesGame(out int mapper)
        {
            mapper = ShipCatalog.MapperFallback;
            try
            {
                object gm = Enum.ToObject(typeof(ExtenderGM), ShipCatalog.CarrierGm);
                if (!Enum.IsDefined(typeof(ExtenderGM), gm) || gm.ToString() != ShipCatalog.CarrierGmName)
                {
                    NavalLog.Error($"GM {ShipCatalog.CarrierGm} is not {ShipCatalog.CarrierGmName} in this Script Extender; ships stay off");
                    return false;
                }
                object chimp = Enum.ToObject(typeof(ExtenderChimps), ShipCatalog.CarrierChimp);
                if (!Enum.IsDefined(typeof(ExtenderChimps), chimp) || chimp.ToString() != ShipCatalog.CarrierChimpName)
                {
                    NavalLog.Error($"unit type {ShipCatalog.CarrierChimp} is not {ShipCatalog.CarrierChimpName} in this Script Extender; ships stay off");
                    return false;
                }
                var gameMapper = (global::Enums.eMappers)Enum.Parse(typeof(global::Enums.eMappers), ShipCatalog.MapperName);
                mapper = (int)gameMapper;
                if (mapper != ShipCatalog.MapperFallback)
                    NavalLog.Warn($"{ShipCatalog.MapperName} is {mapper} in this game, not {ShipCatalog.MapperFallback}; the game's value is used");
                return true;
            }
            catch (Exception ex)
            {
                NavalLog.Error("could not check the carrier against the game; ships stay off. " + ex.Message);
                return false;
            }
        }
    }
}

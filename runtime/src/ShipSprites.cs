using MonoMod.RuntimeDetour;
using R3;
using SHCDESE.EventAPI;
using SHCDESE.Interop;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using GameGM = Enums.GM;

namespace ByzantineNaval
{
    /// <summary>
    /// After the game's own SpriteMapping.SetBodySprite, draw a ship frame on a renderer bound to a
    /// live Catapult whose global ID is a registered ship (or on the editor cursor while a ship button
    /// is armed). The stock call runs first so colour, transparency and sort order stay native; if
    /// the sprite is then not the stock one, another mod changed it and it is left alone. The frame
    /// depends on the unit's facing and a bob phase driven by the Unity frame count, so Refresh()
    /// repaints a bound renderer whenever the wanted frame changes. Adapted from ByzantineUnits'
    /// UnitSprites; ships have no per-slot mapping, every Catapult image draws the same ship frame.
    /// </summary>
    internal static class ShipSprites
    {
        private delegate void SetBodySpriteDelegate(SpriteRenderer renderer, int file, int image, int colour,
            bool alternateFrame, int chopFeet, int transparency);

        private static readonly ShipAtlas[] atlases = new ShipAtlas[ShipCatalog.Kinds.Length];
        private static readonly Dictionary<SpriteRenderer, Binding> bindings =
            new Dictionary<SpriteRenderer, Binding>(RendererReferenceComparer.Instance);
        private static readonly List<SpriteRenderer> stale = new List<SpriteRenderer>();
        private static readonly List<RefreshRequest> pending = new List<RefreshRequest>();
        private static readonly List<IDisposable> subscriptions = new List<IDisposable>();
        private static readonly FieldInfo cursorField = typeof(GameMap).GetField("mouseCursorGO", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo secondCursorField = typeof(GameMap).GetField("mouseCursorGO2", BindingFlags.Instance | BindingFlags.NonPublic);
        private static ShipController controller;
        private static ShipPlacement placement;
        private static Hook hook;
        private static SetBodySpriteDelegate original;
        private static int cursorCacheFrame = -1;
        private static SpriteRenderer cursorRenderer, secondCursorRenderer, ghostRenderer;
        private static Sprite ghostNativeSprite;
        private static Material ghostNativeMaterial;

        internal static bool Covers(ShipKind kind) => kind != null && atlases[kind.Index] != null;

        internal static int CoveredCount
        {
            get { int n = 0; foreach (ShipAtlas a in atlases) if (a != null) n++; return n; }
        }

        internal static void Install(IEnumerable<ShipAtlas> art, ShipController ships, ShipPlacement route)
        {
            if (hook != null) throw new InvalidOperationException("The ship sprite hook is already installed.");
            controller = ships ?? throw new ArgumentNullException(nameof(ships));
            placement = route ?? throw new ArgumentNullException(nameof(route));
            try
            {
                foreach (ShipAtlas atlas in art) atlases[atlas.Kind.Index] = atlas;
                MethodInfo method = typeof(SpriteMapping).GetMethod(nameof(SpriteMapping.SetBodySprite),
                    BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(SpriteRenderer), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(int), typeof(int) }, null)
                    ?? throw new MissingMethodException(nameof(SpriteMapping), nameof(SpriteMapping.SetBodySprite));
                hook = new Hook(method, (SetBodySpriteDelegate)SetBodySpriteHook);
                original = hook.GenerateTrampoline<SetBodySpriteDelegate>();
                NavalLog.Info("hook installed: SpriteMapping.SetBodySprite (after the stock drawing code); ship art for GM " +
                    ShipCatalog.CarrierGm + " on registered ships only");
                subscriptions.Add(UnitR3EventHooks.OnUnitUnityVisualSpawn.Observable.Subscribe(args =>
                {
                    if (args != null && args.UnitId > 0 && args.SpriteRenderer != null)
                        bindings[args.SpriteRenderer] = new Binding { UnitId = args.UnitId };
                }));
                subscriptions.Add(UnitR3EventHooks.OnUnitUnityVisualInterpolate.Observable.Subscribe(args =>
                {
                    try
                    {
                        Chimp chimp = args?.Chimp;
                        if (chimp == null || chimp.objectID <= 0 || chimp.sprRenderer == null) return;
                        if (!bindings.TryGetValue(chimp.sprRenderer, out Binding binding) || binding.UnitId != chimp.objectID)
                            bindings[chimp.sprRenderer] = binding = new Binding { UnitId = chimp.objectID };
                        binding.Chimp = chimp;
                        if (!binding.HasFrame && chimp.file1 == ShipCatalog.CarrierGm)
                        {
                            // A renderer bound after its first native paint: paint it once through the hook.
                            SpriteMapping.SetBodySprite(chimp.sprRenderer, chimp.file1, chimp.image1, chimp.colour1,
                                chimp.altFrame1Set, chimp.chopFeet, chimp.transparency);
                        }
                    }
                    catch (Exception ex) { NavalLog.Once("fail:interpolate", "visual interpolation failed; stock art is kept: " + ex, true); }
                }));
                subscriptions.Add(UnitR3EventHooks.OnUnitUnityVisualRemove.Observable.Subscribe(args =>
                {
                    SpriteRenderer renderer = args?.Chimp?.sprRenderer;
                    if (ReferenceEquals(renderer, null)) return;
                    if (bindings.TryGetValue(renderer, out Binding binding) && binding.Drawn && renderer != null && original != null)
                    {
                        // The renderer may be pooled for an ordinary unit: put its native frame back first.
                        try { original(renderer, binding.File, binding.Image, binding.Colour, binding.Alternate, binding.ChopFeet, binding.Transparency); }
                        catch (Exception ex) { NavalLog.Once("fail:remove", "visual removal failed: " + ex, true); }
                    }
                    bindings.Remove(renderer);
                }));
            }
            catch
            {
                for (int i = subscriptions.Count - 1; i >= 0; i--)
                {
                    try { subscriptions[i].Dispose(); } catch (Exception) { }
                }
                subscriptions.Clear();
                bool disposed = hook == null;
                try { hook?.Dispose(); disposed = true; } catch (Exception) { }
                if (disposed) { hook = null; original = null; }
                Array.Clear(atlases, 0, atlases.Length);
                bindings.Clear();
                controller = null;
                placement = null;
                throw;
            }
        }

        /// <summary>Per frame on the Unity thread: release the editor ghost when disarmed and repaint ships whose wanted frame changed.</summary>
        internal static void Refresh()
        {
            ShipController ships = controller;
            if (ships == null) return;
            if (ghostRenderer != null && placement?.ArmedKind == null) ReleaseGhost();
            int phase = BobPhase();
            stale.Clear();
            pending.Clear();
            foreach (KeyValuePair<SpriteRenderer, Binding> pair in bindings)
            {
                try
                {
                    SpriteRenderer renderer = pair.Key;
                    Binding binding = pair.Value;
                    if (renderer == null) { stale.Add(renderer); continue; }
                    if (!binding.HasFrame || binding.File != ShipCatalog.CarrierGm) continue;
                    bool isShip = ships.TryReadShipView(binding.UnitId, out ShipKind kind, out int facing);
                    bool shouldDraw = isShip && Covers(kind);
                    if (binding.Drawn != shouldDraw) { pending.Add(new RefreshRequest(renderer, binding)); continue; }
                    if (shouldDraw && (binding.DrawnFacing != Facing(facing) || binding.DrawnPhase != phase || !ReferenceEquals(binding.DrawnKind, kind)))
                        pending.Add(new RefreshRequest(renderer, binding));
                }
                catch (Exception ex) { NavalLog.Once("fail:refresh", "ship sprite refresh failed: " + ex, true); }
            }
            foreach (SpriteRenderer s in stale) bindings.Remove(s);
            foreach (RefreshRequest request in pending)
            {
                try { SpriteMapping.SetBodySprite(request.Renderer, request.File, request.Image, request.Colour, request.Alternate, request.ChopFeet, request.Transparency); }
                catch (Exception ex) { NavalLog.Once("fail:refresh2", "ship sprite repaint failed: " + ex, true); }
            }
            stale.Clear();
            pending.Clear();
        }

        internal static void ReleaseGhost()
        {
            SpriteRenderer renderer = ghostRenderer;
            Sprite sprite = ghostNativeSprite;
            Material material = ghostNativeMaterial;
            ghostRenderer = null; ghostNativeSprite = null; ghostNativeMaterial = null;
            if (renderer != null)
            {
                try { renderer.sprite = sprite; renderer.sharedMaterial = material; }
                catch (Exception ex) { NavalLog.Once("fail:ghost", "editor ghost release failed: " + ex, true); }
            }
        }

        private static int BobPhase()
        {
            int frames = Math.Max(1, NavalConfig.BobFrames);
            return 1 + (Time.frameCount / frames) % 4;
        }

        private static int Facing(int unitFacing) => (unitFacing + NavalConfig.FacingOffset) & 7;

        private static bool IsEditorCursor(SpriteRenderer renderer)
        {
            int frame = Time.frameCount;
            if (frame != cursorCacheFrame)
            {
                cursorCacheFrame = frame;
                cursorRenderer = secondCursorRenderer = null;
                GameMap map = GameMap.instance;
                if (map != null && cursorField != null)
                {
                    if (cursorField.GetValue(map) is GameObject first && first != null)
                        cursorRenderer = first.GetComponent<SpriteRenderer>();
                    if (secondCursorField != null && secondCursorField.GetValue(map) is GameObject second && second != null)
                        secondCursorRenderer = second.GetComponent<SpriteRenderer>();
                }
            }
            return (cursorRenderer != null && cursorRenderer == renderer) ||
                   (secondCursorRenderer != null && secondCursorRenderer == renderer);
        }

        private static void SetBodySpriteHook(SpriteRenderer renderer, int file, int image, int colour,
            bool alternateFrame, int chopFeet, int transparency)
        {
            try
            {
                // Only the primary map cursor; never unit sprites, the secondary cursor layer,
                // placement ghosts, UI icons or attack cursors. Let the stock renderer draw it.
                if (renderer != null && ShipMovementCursor.IsMovementFrame(file, image) &&
                    IsEditorCursor(renderer) && renderer == cursorRenderer)
                    ShipMovementCursor.Resolve(controller, ref file, ref image);
            }
            catch (Exception ex) { NavalLog.Once("cursor-error", "ship cursor kept native: " + ex, true); }
            original(renderer, file, image, colour, alternateFrame, chopFeet, transparency);
            Binding binding = null;
            if (!ReferenceEquals(renderer, null) && bindings.TryGetValue(renderer, out binding))
            {
                binding.File = file; binding.Image = image; binding.Colour = colour;
                binding.Alternate = alternateFrame; binding.ChopFeet = chopFeet;
                binding.Transparency = transparency; binding.HasFrame = true;
                binding.Drawn = false; binding.DrawnKind = null;
            }
            if (ReferenceEquals(ghostRenderer, renderer)) { ghostRenderer = null; ghostNativeSprite = null; ghostNativeMaterial = null; }
            if (file != ShipCatalog.CarrierGm || renderer == null) return;
            ShipKind kind = null;
            try
            {
                ShipController ships = controller;
                if (ships == null) return;
                bool ghost = false;
                int facing = 3; // the rest pose faces the camera on the editor cursor
                int phase = 0;
                ShipKind armed = placement?.ArmedKind;
                if ((armed != null || binding != null) && IsEditorCursor(renderer))
                {
                    if (binding != null) { bindings.Remove(renderer); binding = null; }
                    if (armed == null) return;
                    if (ghostRenderer != null && !ReferenceEquals(ghostRenderer, renderer)) ReleaseGhost();
                    kind = armed;
                    ghost = true;
                }
                else
                {
                    if (binding == null) return;
                    if (!ships.TryReadShipView(binding.UnitId, out kind, out int unitFacing)) return;
                    facing = Facing(unitFacing);
                    phase = BobPhase();
                }
                ShipAtlas atlas = atlases[kind.Index];
                if (atlas == null) return;
                Sprite frame = atlas.Frame(phase, facing);
                if (frame == null) return;
                if (spriteLoader.instance != null)
                {
                    Sprite stock = spriteLoader.instance.GetGMSprite((GameGM)file, image - 1, alternateFrame);
                    if (!ReferenceEquals(renderer.sprite, stock))
                    {
                        NavalLog.Once("conflict:" + file, kind.DisplayName + ": another mod already changed a Catapult sprite; that result is left alone.", true);
                        return;
                    }
                }
                if (ghost)
                {
                    ghostRenderer = renderer;
                    ghostNativeSprite = renderer.sprite;
                    ghostNativeMaterial = renderer.sharedMaterial;
                }
                renderer.sprite = frame;
                renderer.sharedMaterial = atlas.ChopMaterials[chopFeet > 0 ? Math.Min(6, chopFeet / 4) : 0];
                if (binding != null)
                {
                    binding.Drawn = true; binding.DrawnKind = kind; binding.DrawnFacing = facing; binding.DrawnPhase = phase;
                }
                NavalLog.Once("applied:" + kind.Key + (ghost ? ":ghost" : ""),
                    $"{kind.DisplayName}: first frame drawn over the Catapult (native image {image}, facing {facing}{(ghost ? ", editor cursor" : "")})");
            }
            catch (Exception ex)
            {
                NavalLog.Once("error:sprite:" + ex.GetType().Name, $"{kind?.DisplayName ?? "ship"}: frame failed, stock frame kept: {ex}", true);
            }
        }

        private sealed class Binding
        {
            internal int UnitId, File, Image, Colour, ChopFeet, Transparency, DrawnFacing, DrawnPhase;
            internal bool Alternate, HasFrame, Drawn;
            internal ShipKind DrawnKind;
            internal Chimp Chimp;
        }

        private readonly struct RefreshRequest
        {
            internal readonly SpriteRenderer Renderer;
            internal readonly int File, Image, Colour, ChopFeet, Transparency;
            internal readonly bool Alternate;

            internal RefreshRequest(SpriteRenderer renderer, Binding binding)
            {
                Renderer = renderer;
                File = binding.File; Image = binding.Image; Colour = binding.Colour;
                ChopFeet = binding.ChopFeet; Transparency = binding.Transparency;
                Alternate = binding.Alternate;
            }
        }

        private sealed class RendererReferenceComparer : IEqualityComparer<SpriteRenderer>
        {
            internal static readonly RendererReferenceComparer Instance = new RendererReferenceComparer();
            public bool Equals(SpriteRenderer x, SpriteRenderer y) => ReferenceEquals(x, y);
            public int GetHashCode(SpriteRenderer value) => RuntimeHelpers.GetHashCode(value);
        }
    }
}

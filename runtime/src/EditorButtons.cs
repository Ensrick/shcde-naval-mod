using CrusaderDE;
using Noesis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace ByzantineNaval
{
    /// <summary>
    /// One ship button per culture, drawn above the troop row of that culture's existing Map Editor
    /// troop tab (author's request, 0.1.1): Cog above the European troops (RadioButtonMETroops,
    /// SubMode 26 / screen 16), Dhow above the Arabian troops (RadioButtonMEArabTroops, 29 / 12),
    /// Dromon above the Byzantine row that ByzantineUnits draws on the Bedouin screen (51 / 20,
    /// gated on its public ByzantineEditorMenuApi.IsActive, read through reflection so this plugin
    /// builds and runs without it). The Bedouin tab gets no ship. The buttons live in the native
    /// BuildMenuGrid (496 x 90, HUD_Main.xaml) whose parent clips to Rect(-147,-50,496,150), so a
    /// 55-pixel button at y = -50 sits fully inside the clip, directly above the row. Same style as
    /// the row's first native button (BTN_Building), same width, 55 high.
    /// </summary>
    internal sealed class EditorButtons
    {
        private sealed class Slot
        {
            internal ShipKind Kind;
            internal string Culture, AnchorName;
            internal int SubMode, ScreenId;
            internal bool Byzantine;
            internal Button Button;
        }

        private static readonly FieldInfo viewModelField =
            typeof(MainViewModel).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
        private readonly ShipPlacement placement;
        private readonly string assetsDirectory;
        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<UIElement> owned = new List<UIElement>();
        private HUD_Main hud;
        private Grid menu;
        private bool failed;

        internal EditorButtons(ShipPlacement shipPlacement, string assetsDir)
        {
            placement = shipPlacement ?? throw new ArgumentNullException(nameof(shipPlacement));
            assetsDirectory = assetsDir ?? throw new ArgumentNullException(nameof(assetsDir));
        }

        private static MainViewModel ViewModel() => viewModelField?.GetValue(null) as MainViewModel;

        internal void Update()
        {
            if (failed) return;
            try
            {
                if (viewModelField == null) throw new MissingFieldException(nameof(MainViewModel), "instance");
                MainViewModel vm = ViewModel();
                if (vm?.HUDmain == null)
                {
                    Detach();
                    placement.Sync(false);
                    return;
                }
                if (!ReferenceEquals(hud, vm.HUDmain)) Attach(vm.HUDmain);
                if (menu == null) return;
                bool editor = vm.IsMapEditorMode && vm.Show_HUD_Main && vm.MEMode == 1;
                bool byzantineActive = editor && ByzantineBridge.IsActive();
                ShipKind armed = placement.ArmedKind;
                bool armedTabVisible = false;
                foreach (Slot slot in slots)
                {
                    bool active = editor && vm.SubMode == slot.SubMode && vm.buildScreenID == slot.ScreenId &&
                        (!slot.Byzantine || byzantineActive);
                    bool available = ShipSprites.Covers(slot.Kind);
                    if (active && ReferenceEquals(armed, slot.Kind)) armedTabVisible = true;
                    slot.Button.Visibility = active ? Visibility.Visible : Visibility.Hidden;
                    PropEx.SetButtonVisibility(slot.Button, active ? Visibility.Visible : Visibility.Hidden);
                    slot.Button.IsEnabled = active;
                    slot.Button.IsHitTestVisible = active && available;
                    slot.Button.Opacity = available ? 1f : 0.48f;
                }
                placement.Sync(armed == null || armedTabVisible);
            }
            catch (Exception ex)
            {
                failed = true;
                NavalLog.Error("editor ship buttons failed and were removed; placed ships keep their art. " + ex);
                try { Detach(); } catch (Exception) { }
            }
        }

        private void Attach(HUD_Main target)
        {
            Detach();
            hud = target;
            menu = target.FindName("BuildMenuGrid") as Grid
                ?? throw new InvalidOperationException("HUD_Main.BuildMenuGrid is missing.");
            var wanted = new[]
            {
                new Slot { Kind = Find("cog"), Culture = "European troop tab", AnchorName = "ButtonBuildMEArcher", SubMode = 26, ScreenId = 16 },
                new Slot { Kind = Find("dhow"), Culture = "Arabian troop tab", AnchorName = "ButtonBuildMEArabBow", SubMode = 29, ScreenId = 12 },
                new Slot { Kind = Find("dromon"), Culture = "Byzantine tab (ByzantineUnits)", AnchorName = "ButtonBuildMECamelLancer", SubMode = 51, ScreenId = 20, Byzantine = true }
            };
            foreach (Slot slot in wanted)
            {
                if (slot.Kind == null) continue;
                if (slot.Byzantine && !ByzantineBridge.IsPresent)
                {
                    NavalLog.Once("dromon-off", "Dromon button unavailable: ByzantineUnits (ByzantineEditorMenuApi) is not loaded, so there is no Byzantine tab to sit above; F9 still spawns a Dromon", true);
                    continue;
                }
                Button anchor = target.FindName(slot.AnchorName) as Button
                    ?? throw new InvalidOperationException(slot.AnchorName + " is missing.");
                AddButton(slot, anchor);
                slots.Add(slot);
            }
            NavalLog.Once("buttons", "editor: " + slots.Count + " ship button(s) attached above the troop rows: " +
                string.Join("; ", slots.ConvertAll(s => $"{s.Kind.DisplayName} on the {s.Culture} at {s.Button.Margin.Left:0},{s.Button.Margin.Top:0} ({s.Button.Width:0}x{s.Button.Height:0}, anchor {s.AnchorName})")));
        }

        private static ShipKind Find(string key) => ShipCatalog.TryFind(key, out ShipKind kind) ? kind : null;

        private void AddButton(Slot slot, Button anchor)
        {
            // The Byzantine tiles sit at x = 1 + 47i (EditorPanel.AddTile); the stock rows start at their anchor's margin.
            float x = (slot.Byzantine ? 1f : anchor.Margin.Left) + NavalConfig.ButtonOffsetX;
            float y = anchor.Margin.Top + NavalConfig.ButtonOffsetY;
            float width = anchor.Width > 0 && !float.IsNaN(anchor.Width) ? anchor.Width : 44f;
            Button button = new Button
            {
                Width = width, Height = NavalConfig.ButtonHeight, Margin = new Thickness(x, y, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Style = anchor.Style, Tag = slot.Kind.DisplayName, ToolTip = slot.Kind.DisplayName + " (place on a sea tile)",
                Visibility = Visibility.Hidden, IsEnabled = false
            };
            ImageSource icon = LoadAsset(slot.Kind.MenuIcon);
            if (icon != null)
            {
                PropEx.SetSprite1(button, icon);
                PropEx.SetSprite2(button, icon);
            }
            PropEx.SetButtonVisibility(button, Visibility.Hidden);
            ShipKind kind = slot.Kind;
            button.Click += delegate { OnButton(kind); };
            menu.Children.Add(button);
            owned.Add(button);
            slot.Button = button;
        }

        private void OnButton(ShipKind kind)
        {
            if (!ShipSprites.Covers(kind)) return;
            try
            {
                if (EditorDirector.instance == null) return;
                var mapper = (global::Enums.eMappers)placement.Mapper;
                placement.Arm(kind, () => EditorDirector.instance.placeBuildingInteraction(mapper));
            }
            catch (Exception ex) { NavalLog.Once("arm:" + kind.Key, kind.DisplayName + " could not arm the editor tool: " + ex.Message, true); }
        }

        private ImageSource LoadAsset(string name)
        {
            string path = System.IO.Path.Combine(assetsDirectory, name);
            if (!File.Exists(path)) { NavalLog.Once("asset:" + name, "editor menu asset missing (native art is used): " + path); return null; }
            try { return ViewModel()?.LoadImageFile(File.ReadAllBytes(path)); }
            catch (Exception ex) { NavalLog.Once("asset:" + name, "editor menu asset failed: " + ex.Message, true); return null; }
        }

        private void Detach()
        {
            if (menu != null) foreach (UIElement element in owned) menu.Children.Remove(element);
            owned.Clear();
            slots.Clear();
            hud = null;
            menu = null;
        }
    }

    /// <summary>
    /// Soft link to ByzantineUnits' public ByzantineEditorMenuApi (EDITOR_MENU.md cross-plugin
    /// contract): IsAvailable (its tab attached to a HUD) and IsActive (its tab owns the troop
    /// strip). Read through reflection so ByzantineUnits stays an optional dependency. Its
    /// RegisterExternal cannot add a tile (the ten tiles are fixed), so the Dromon button is ours,
    /// drawn above that row while IsActive is true.
    /// </summary>
    internal static class ByzantineBridge
    {
        private static readonly PropertyInfo isActive, isAvailable;
        private static bool warned;

        static ByzantineBridge()
        {
            try
            {
                Type api = Type.GetType("ByzantineUnits.ByzantineEditorMenuApi, ByzantineUnits", false);
                if (api != null)
                {
                    isActive = api.GetProperty("IsActive", BindingFlags.Public | BindingFlags.Static);
                    isAvailable = api.GetProperty("IsAvailable", BindingFlags.Public | BindingFlags.Static);
                }
            }
            catch (Exception) { isActive = isAvailable = null; }
        }

        internal static bool IsPresent => isActive != null && isAvailable != null;

        internal static bool IsActive()
        {
            if (!IsPresent) return false;
            try { return (bool)isAvailable.GetValue(null, null) && (bool)isActive.GetValue(null, null); }
            catch (Exception ex)
            {
                if (!warned) { warned = true; NavalLog.Warn("ByzantineEditorMenuApi read failed; the Dromon button stays hidden: " + ex.Message); }
                return false;
            }
        }
    }
}

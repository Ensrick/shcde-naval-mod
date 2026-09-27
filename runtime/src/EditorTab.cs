using CrusaderDE;
using Noesis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace ByzantineNaval
{
    /// <summary>
    /// One Map Editor tab next to the native troop tabs with three ship buttons on the native
    /// 496 x 90 troop panel; stock tabs and callbacks are preserved. Adapted from ByzantineUnits'
    /// EditorPanel (same native elements, three tiles instead of ten).
    /// </summary>
    internal sealed class EditorTab
    {
        private sealed class Tile
        {
            internal ShipKind Kind;
            internal Button Button;
            internal TextBlock Caption;
        }

        private static readonly FieldInfo viewModelField =
            typeof(MainViewModel).GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly string[] nativeNames = {
            "ButtonBuildMECamelLancer", "ButtonBuildMEHealer", "ButtonBuildMEEunuch",
            "ButtonBuildMEAmbusher", "ButtonBuildMESkirmisher", "ButtonBuildMEHeavyCamel",
            "ButtonBuildMESapper", "ButtonBuildMEDemolisher"
        };
        private static readonly Color captionColour = Color.FromArgb(255, 238, 220, 175);
        private static readonly Color disabledColour = Color.FromArgb(255, 147, 143, 136);
        private readonly ShipPlacement placement;
        private readonly string assetsDirectory;
        private readonly List<Tile> tiles = new List<Tile>();
        private readonly List<UIElement> owned = new List<UIElement>();
        private readonly List<RadioButton> stockTabs = new List<RadioButton>();
        private readonly Button[] stock = new Button[8];
        private readonly Visibility[] stockButtonVisibilityBeforeCustom = new Visibility[8];
        private HUD_Main hud;
        private Grid menu;
        private SolidColorBrush captionBrush, disabledBrush;
        private StackPanel tabs;
        private RadioButton navalTab, bedouinTab;
        private bool stockHidden, failed, active;

        internal EditorTab(ShipPlacement shipPlacement, string assetsDir)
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
                if (menu == null || navalTab == null) return;
                bool editor = vm.IsMapEditorMode && vm.Show_HUD_Main && vm.MEMode == 1;
                navalTab.Visibility = editor && bedouinTab.Visibility == Visibility.Visible
                    ? Visibility.Visible : Visibility.Hidden;
                active = editor && navalTab.IsChecked == true && vm.SubMode == 51 && vm.buildScreenID == 20;
                SyncStockButtons(active);
                placement.Sync(active);
                foreach (Tile tile in tiles)
                {
                    bool available = ShipSprites.Covers(tile.Kind);
                    tile.Button.Visibility = active ? Visibility.Visible : Visibility.Hidden;
                    PropEx.SetButtonVisibility(tile.Button, active ? Visibility.Visible : Visibility.Hidden);
                    tile.Button.IsEnabled = active;
                    tile.Button.IsHitTestVisible = active && available;
                    tile.Button.Opacity = available ? 1f : 0.48f;
                    tile.Caption.Visibility = active ? Visibility.Visible : Visibility.Hidden;
                    tile.Caption.Foreground = available ? captionBrush : disabledBrush;
                }
            }
            catch (Exception ex)
            {
                failed = true;
                NavalLog.Error("editor tab failed and was removed; placed ships keep their art. " + ex);
                try { Detach(); } catch (Exception) { }
            }
        }

        private void Attach(HUD_Main target)
        {
            Detach();
            hud = target;
            menu = target.FindName("BuildMenuGrid") as Grid
                ?? throw new InvalidOperationException("HUD_Main.BuildMenuGrid is missing.");
            captionBrush = new SolidColorBrush(captionColour);
            disabledBrush = new SolidColorBrush(disabledColour);
            tabs = target.FindName("BottomTabs1") as StackPanel
                ?? throw new InvalidOperationException("HUD_Main.BottomTabs1 is missing.");
            bedouinTab = target.FindName("RadioButtonMEBedouin") as RadioButton
                ?? throw new InvalidOperationException("Native Bedouin troop tab is missing.");
            for (int i = 0; i < nativeNames.Length; i++)
            {
                stock[i] = target.FindName(nativeNames[i]) as Button
                    ?? throw new InvalidOperationException(nativeNames[i] + " is missing.");
            }
            navalTab = new RadioButton
            {
                Width = 30, Height = 35, Margin = new Thickness(6, 0, 0, 0),
                Style = bedouinTab.Style, Tag = "Place Ships",
                ToolTip = "Place Ships", Visibility = Visibility.Hidden
            };
            PropEx.SetSprite1(navalTab, LoadAsset("tab_normal.png") ?? PropEx.GetSprite1(bedouinTab));
            PropEx.SetSprite2(navalTab, LoadAsset("tab_hover.png") ?? PropEx.GetSprite2(bedouinTab));
            PropEx.SetSprite3(navalTab, LoadAsset("tab_active.png") ?? PropEx.GetSprite3(bedouinTab));
            PropEx.SetSprite4(navalTab, LoadAsset("tab_disabled.png") ?? PropEx.GetSprite4(bedouinTab));
            navalTab.Click += OnNavalClick;
            foreach (UIElement child in tabs.Children)
                if (child is RadioButton stockTab)
                {
                    stockTab.Click += OnStockTabClick;
                    stockTabs.Add(stockTab);
                }
            // After the Byzantine tab when that plugin is present, otherwise after the Bedouin tab.
            int insertAt = tabs.Children.IndexOf(bedouinTab) + 1;
            for (int i = insertAt; i < tabs.Children.Count; i++)
                if (tabs.Children[i] is RadioButton other && other.Tag is string tag && tag.StartsWith("Place ", StringComparison.Ordinal)) insertAt = i + 1;
            tabs.Children.Insert(Math.Min(insertAt, tabs.Children.Count), navalTab);
            for (int i = 0; i < ShipCatalog.Kinds.Length; i++) AddTile(ShipCatalog.Kinds[i], i);
            NavalLog.Once("tab", "editor: Place Ships tab attached with " + ShipCatalog.Kinds.Length + " ship buttons on the native troop panel");
        }

        private void AddTile(ShipKind kind, int index)
        {
            int x = 1 + 47 * index;
            Button button = new Button
            {
                Width = 44, Height = 55, Margin = new Thickness(x, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Style = stock[0].Style, Tag = kind.DisplayName, ToolTip = kind.DisplayName + " (place on a sea tile)",
                Visibility = Visibility.Hidden, IsEnabled = false
            };
            ImageSource icon = LoadAsset(kind.MenuIcon);
            if (icon != null)
            {
                PropEx.SetSprite1(button, icon);
                PropEx.SetSprite2(button, icon);
            }
            PropEx.SetButtonVisibility(button, Visibility.Hidden);
            button.Click += delegate { OnTile(kind); };
            AddOwned(button);
            TextBlock caption = new TextBlock
            {
                Text = kind.DisplayName,
                FontSize = 7, Width = 44, Height = 28,
                Margin = new Thickness(x, 60, 0, 0), TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Foreground = captionBrush,
                IsHitTestVisible = false, Visibility = Visibility.Hidden
            };
            AddOwned(caption);
            tiles.Add(new Tile { Kind = kind, Button = button, Caption = caption });
        }

        private void AddOwned(UIElement element)
        {
            menu.Children.Add(element);
            owned.Add(element);
        }

        private void OnNavalClick(object sender, RoutedEventArgs args)
        {
            MainViewModel vm = ViewModel();
            if (vm == null || !vm.IsMapEditorMode || vm.MEMode != 1) return;
            bool wasActive = active;
            foreach (RadioButton stockTab in stockTabs) stockTab.IsChecked = false;
            navalTab.IsChecked = true;
            vm.SubMode = 51; // the native eight-slot Bedouin screen; our buttons own the troop panel
            EditorDirector.instance?.reportSubModeTabChange(51);
            bool screenChanged = hud.SetupNewBuildScreen(20);
            if (screenChanged || !wasActive) hud.StartScrollSwish();
            foreach (RadioButton stockTab in stockTabs) stockTab.IsChecked = false;
            navalTab.IsChecked = true;
            Update();
        }

        private void OnStockTabClick(object sender, RoutedEventArgs args)
        {
            if (navalTab != null) navalTab.IsChecked = false;
            active = false;
            placement.Sync(false);
        }

        private void OnTile(ShipKind kind)
        {
            if (!active || !ShipSprites.Covers(kind)) return;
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

        private void SyncStockButtons(bool customActive)
        {
            if (customActive == stockHidden) return;
            for (int i = 0; i < stock.Length; i++)
            {
                if (stock[i] == null) continue;
                if (customActive) stockButtonVisibilityBeforeCustom[i] = PropEx.GetButtonVisibility(stock[i]);
                PropEx.SetButtonVisibility(stock[i], customActive ? Visibility.Hidden : stockButtonVisibilityBeforeCustom[i]);
            }
            stockHidden = customActive;
        }

        private void Hide()
        {
            active = false;
            if (stockHidden) SyncStockButtons(false);
            if (navalTab != null) navalTab.Visibility = Visibility.Hidden;
            foreach (Tile tile in tiles)
            {
                tile.Button.Visibility = Visibility.Hidden;
                PropEx.SetButtonVisibility(tile.Button, Visibility.Hidden);
                tile.Caption.Visibility = Visibility.Hidden;
            }
        }

        private void Detach()
        {
            Hide();
            foreach (RadioButton stockTab in stockTabs) stockTab.Click -= OnStockTabClick;
            stockTabs.Clear();
            if (navalTab != null)
            {
                navalTab.Click -= OnNavalClick;
                tabs?.Children.Remove(navalTab);
            }
            if (menu != null) foreach (UIElement element in owned) menu.Children.Remove(element);
            owned.Clear();
            tiles.Clear();
            for (int i = 0; i < stock.Length; i++) stock[i] = null;
            hud = null;
            menu = null;
            captionBrush = disabledBrush = null;
            tabs = null;
            navalTab = bedouinTab = null;
            stockHidden = false;
        }
    }
}

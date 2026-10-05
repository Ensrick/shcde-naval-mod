using System;
using System.IO;
using System.Reflection;
using Path=System.IO.Path;
using CrusaderDE;
using Noesis;
using SHCDESE.API;

namespace ByzantineNaval
{
    // A separate Food-page button; the game's Hunter button is never repurposed.
    internal sealed class FishingBuildButton
    {
        private static readonly FieldInfo VmField=typeof(MainViewModel).GetField("instance",BindingFlags.NonPublic|BindingFlags.Static);
        private readonly FishingPlacementAction placement;
        private readonly string iconPath;
        private HUD_Main hud;
        private Grid grid;
        private Button button;
        private bool failed;
        internal FishingBuildButton(FishingPlacementAction action,string assets)
        {placement=action;iconPath=Path.Combine(assets,"menu_fishing.png");}
        internal void Update()
        {
            if(failed)return;
            try
            {
                var vm=VmField?.GetValue(null) as MainViewModel;
                if(vm?.HUDmain==null){Detach();return;}
                if(!ReferenceEquals(hud,vm.HUDmain))Attach(vm.HUDmain,vm);
                bool show=!vm.IsMapEditorMode && vm.Show_HUD_Main && vm.SubMode==25 && vm.buildScreenID==6;
                button.Visibility=show?Visibility.Visible:Visibility.Hidden;
                PropEx.SetButtonVisibility(button,show?Visibility.Visible:Visibility.Hidden);
                button.IsHitTestVisible=show;
                button.IsEnabled=show && placement.CanAfford(GamePlayerManagerAPI.Instance.GetLocalPlayerId());
            }
            catch(Exception ex){failed=true;Detach();NavalLog.Error("Fishing Wharf Food button unavailable: "+ex);}
        }
        private void Attach(HUD_Main target,MainViewModel vm)
        {
            Detach();hud=target;
            grid=target.FindName("BuildMenuGrid") as Grid ?? throw new InvalidOperationException("BuildMenuGrid missing");
            Button hunter=target.FindName("ButtonBuildHunter") as Button ?? throw new InvalidOperationException("Native Hunter build button missing");
            // The native Farms page fills all five 100-pixel columns. Its
            // auto-width buttons report NaN, so treating Width as a rectangle
            // makes a false "free" slot over the Hunter. The parent clip
            // explicitly includes 50 pixels above BuildMenuGrid; use that
            // spare band, aligned with the Hunter, without covering a farm.
            float w=44,h=38;
            float x=hunter.Margin.Left,y=hunter.Margin.Top-54;
            button=new Button {Name="ByzantineFishingWharf",Width=w,Height=h,
                Margin=new Thickness(x,y,0,0),HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Top,Style=hunter.Style,Tag="Fishing Wharf",
                ToolTip="Fishing Wharf — click shore or adjacent water; five fishermen; native Hunter cost",
                Visibility=Visibility.Hidden,IsHitTestVisible=false};
            if(File.Exists(iconPath))
            {
                ImageSource icon=vm.LoadImageFile(File.ReadAllBytes(iconPath));
                PropEx.SetSprite1(button,icon);PropEx.SetSprite2(button,icon);
            }
            button.MouseEnter+=(_,__)=>target.SetRolloverOtherString("Fishing Wharf: five fishermen deliver Fish to your granary");
            button.MouseLeave+=(_,__)=>target.SetRolloverOtherString("");
            button.Click+=(_,__)=>{if(!placement.Begin())NavalLog.Warn("Fishing Wharf placement cursor did not arm");};
            PropEx.SetButtonVisibility(button,Visibility.Hidden);
            grid.Children.Add(button);
            NavalLog.Info("Fishing Wharf Food button attached at "+x+","+y+" ("+w+"x"+h+")");
        }
        private void Detach()
        {
            if(button!=null && grid!=null)grid.Children.Remove(button);
            button=null;grid=null;hud=null;
        }
    }
}

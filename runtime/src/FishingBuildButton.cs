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
            float w=hunter.Width>0&&!float.IsNaN(hunter.Width)?hunter.Width:44;
            float h=hunter.Height>0&&!float.IsNaN(hunter.Height)?hunter.Height:38;
            float x=Slot(target,w,h,out float y);
            button=new Button {Name="ByzantineFishingWharf",Width=w,Height=h,
                Margin=new Thickness(x,y,0,0),HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Top,Style=hunter.Style,Tag="Fishing Wharf",
                ToolTip="Fishing Wharf — builds only beside clear sea; five fishermen; native Hunter cost",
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
        private static float Slot(HUD_Main hud,float w,float h,out float y)
        {
            string[] names={"ButtonBuildGranary","ButtonBuildHunter","ButtonBuildDairyFarm","ButtonBuildAppleFarm",
                "ButtonBuildWheatFarm","ButtonBuildHopsFarm","ButtonBuildMill","ButtonBuildBaker","ButtonBuildBrewer","ButtonBuildInn"};
            for(int row=0;row<2;row++)for(int col=0;col<8;col++)
            {
                float x=3+col*47,top=3+row*41;bool occupied=false;
                foreach(string name in names)if(hud.FindName(name) is Button b &&
                    x<b.Margin.Left+b.Width+2 && x+w+2>b.Margin.Left &&
                    top<b.Margin.Top+b.Height+2 && top+h+2>b.Margin.Top){occupied=true;break;}
                if(!occupied){y=top;return x;}
            }
            throw new InvalidOperationException("No free native-sized Food menu slot for Fishing Wharf");
        }
        private void Detach()
        {
            if(button!=null && grid!=null)grid.Children.Remove(button);
            button=null;grid=null;hud=null;
        }
    }
}

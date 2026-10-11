using System;
using System.Linq;
using System.Reflection;
using ByzantineSdk;
using CrusaderDE;
using Noesis;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

namespace ByzantineNaval
{
    // Read-only prototype labels on the native building panel. Fish remains a
    // distinct saved resource; it is never represented as native Meat.
    internal sealed unsafe class FishingGranaryPanel
    {
        private static readonly FieldInfo VmField=typeof(MainViewModel).GetField("instance",BindingFlags.NonPublic|BindingFlags.Static);
        private readonly FishingController fishing;
        private bool fallbackMarket;
        private HUD_Buildings hud;
        private Grid root;
        private TextBlock label;
        private Image fishIcon;
        private Image reportsIcon;
        private TextBlock reportsCount;
        private Image marketIcon;
        private TextBlock marketCount;
        private bool failed;
        internal FishingGranaryPanel(FishingController source,bool showReadOnlyMarket){fishing=source;fallbackMarket=showReadOnlyMarket;}
        internal void SetMarketFallback(bool enabled)
        {
            if(fallbackMarket==enabled)return;
            fallbackMarket=enabled;Detach();
        }
        internal void Update()
        {
            if(failed)return;
            try
            {
                var vm=VmField?.GetValue(null) as MainViewModel;
                if(vm?.HUDBuildingPanel==null){Detach();return;}
                if(vm.HUDBuildingPanel.RefReportsFoodPanel==null)return;
                if(!ReferenceEquals(hud,vm.HUDBuildingPanel))Attach(vm.HUDBuildingPanel);
                label.Visibility=Visibility.Hidden;
                fishIcon.Visibility=Visibility.Hidden;
                reportsIcon.Visibility=reportsCount.Visibility=Visibility.Hidden;
                if(marketIcon!=null)marketIcon.Visibility=marketCount.Visibility=Visibility.Hidden;
                if(!vm.Show_HUD_Building || vm.IsMapEditorMode || GameData.Instance?.lastGameState==null)return;
                int owner=GamePlayerManagerAPI.Instance.GetLocalPlayerId();
                if(owner<1 || owner>8)return;
                lock(GameSimulationAPI.SyncRoot)
                {
                    string total=fishing.Store.Total(owner).ToString();
                    reportsCount.Text=total;
                    if(marketCount!=null)marketCount.Text=total;
                }
                reportsIcon.Visibility=reportsCount.Visibility=Visibility.Visible;
                if(marketIcon!=null)marketIcon.Visibility=marketCount.Visibility=Visibility.Visible;
                int id=GameData.Instance.lastGameState.in_structure;
                if(id<=0)return;
                lock(GameSimulationAPI.SyncRoot)
                {
                    if(!GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* b) || b==null ||
                       b->r_AliveState!=AliveState.IsAlive || b->r_PlayerIdOwner!=owner)return;
                    int global=(int)b->r_GlobalId;
                    if(b->r_BuildingType==eStructs.STRUCT_GRANARY)
                    {
                        int amount=fishing.Store.StockFor(global,b->r_PlayerIdOwner);
                        label.Text="Fish: "+amount+" / 100  (not yet edible)";
                        fishIcon.Visibility=Visibility.Visible;
                    }
                    else if(b->r_BuildingType==eStructs.STRUCT_HUNTERS_HUT)
                    {
                        var dock=fishing.Store.Docks.FirstOrDefault(d=>d.Global==global);
                        if(dock==null)return;
                        label.Text="Fishing Wharf  •  "+dock.Crew.Count+" / 5 crew  •  "+dock.Phase;
                    }
                    else return;
                }
                label.Visibility=Visibility.Visible;
            }
            catch(Exception ex){failed=true;Detach();NavalLog.Error("Fish building readout unavailable: "+ex);}
        }
        private void Attach(HUD_Buildings target)
        {
            Detach();hud=target;
            root=target.FindName("InBuildingLayoutRoot") as Grid ?? throw new InvalidOperationException("Native building layout missing");
            var template=target.FindName("Information") as TextBlock;
            label=new TextBlock {Name="ByzantineFishPlaceholder",Width=310,Height=30,FontSize=15,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
                Margin=new Thickness(0,0,18,64),Visibility=Visibility.Hidden,IsHitTestVisible=false};
            if(template!=null)label.Foreground=template.Foreground;
            root.Children.Add(label);
            fishIcon=new Image {Name="ByzantineFishIcon",Width=36,Height=24,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
                Margin=new Thickness(0,0,329,67),Visibility=Visibility.Hidden,IsHitTestVisible=false};
            fishIcon.Source=FishUiArt.Load(VmField?.GetValue(null) as MainViewModel,false);
            root.Children.Add(fishIcon);
            if(target.RefReportsFoodPanel==null)
                throw new InvalidOperationException("Native food report missing");
            reportsIcon=StockIcon(515,64,50);reportsCount=StockCount(515,42);
            reportsIcon.Source=fishIcon.Source;
            target.RefReportsFoodPanel.Children.Add(reportsIcon);
            target.RefReportsFoodPanel.Children.Add(reportsCount);
            if(fallbackMarket && target.RefTradingFoodPanel!=null)
            {
                marketIcon=StockIcon(490,52,50);marketCount=StockCount(490,20);
                marketIcon.Source=fishIcon.Source;
                target.RefTradingFoodPanel.Children.Add(marketIcon);
                target.RefTradingFoodPanel.Children.Add(marketCount);
            }
            NavalLog.Info("Fish stock icon attached to native Granary food report; Market entry owned by FishingMarketPanel");
        }
        private static Image StockIcon(int x,int bottom,int size)=>new Image
        {
            Width=size,Height=size,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
            Margin=new Thickness(x,0,0,bottom),Visibility=Visibility.Hidden,IsHitTestVisible=false
        };
        private static TextBlock StockCount(int x,int bottom)=>new TextBlock
        {
            Width=50,Height=28,FontSize=20,TextAlignment=TextAlignment.Center,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
            Margin=new Thickness(x,0,0,bottom),Visibility=Visibility.Hidden,IsHitTestVisible=false
        };
        private void Detach()
        {
            if(root!=null && label!=null)root.Children.Remove(label);
            if(root!=null && fishIcon!=null)root.Children.Remove(fishIcon);
            if(hud?.RefReportsFoodPanel!=null)
            {
                if(reportsIcon!=null)hud.RefReportsFoodPanel.Children.Remove(reportsIcon);
                if(reportsCount!=null)hud.RefReportsFoodPanel.Children.Remove(reportsCount);
            }
            if(hud?.RefTradingFoodPanel!=null)
            {
                if(marketIcon!=null)hud.RefTradingFoodPanel.Children.Remove(marketIcon);
                if(marketCount!=null)hud.RefTradingFoodPanel.Children.Remove(marketCount);
            }
            label=null;fishIcon=null;root=null;hud=null;
            reportsIcon=marketIcon=null;reportsCount=marketCount=null;
        }
    }
}

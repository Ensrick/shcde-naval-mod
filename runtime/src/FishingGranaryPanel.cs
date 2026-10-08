using System;
using System.Linq;
using System.Reflection;
using System.IO;
using ByzantineSdk;
using Path=System.IO.Path;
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
        private readonly string fishIconPath;
        private HUD_Buildings hud;
        private Grid root;
        private TextBlock label;
        private Image fishIcon;
        private bool failed;
        internal FishingGranaryPanel(FishingController source,string assets){fishing=source;fishIconPath=Path.Combine(assets,"fish_placeholder.png");}
        internal void Update()
        {
            if(failed)return;
            try
            {
                var vm=VmField?.GetValue(null) as MainViewModel;
                if(vm?.HUDBuildingPanel==null){Detach();return;}
                if(!ReferenceEquals(hud,vm.HUDBuildingPanel))Attach(vm.HUDBuildingPanel);
                label.Visibility=Visibility.Hidden;
                fishIcon.Visibility=Visibility.Hidden;
                if(!vm.Show_HUD_Building || vm.IsMapEditorMode || GameData.Instance?.lastGameState==null)return;
                int id=GameData.Instance.lastGameState.in_structure;
                if(id<=0)return;
                lock(GameSimulationAPI.SyncRoot)
                {
                    if(!GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* b) || b==null ||
                       b->r_AliveState!=AliveState.IsAlive || b->r_PlayerIdOwner!=GamePlayerManagerAPI.Instance.GetLocalPlayerId())return;
                    int global=(int)b->r_GlobalId;
                    if(b->r_BuildingType==eStructs.STRUCT_GRANARY)
                    {
                        fishing.Store.Fish.TryGetValue(global,out int amount);
                        label.Text="Fish: "+amount+" / 100  (stored placeholder)";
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
            if(File.Exists(fishIconPath))fishIcon.Source=(VmField?.GetValue(null) as MainViewModel)?.LoadImageFile(File.ReadAllBytes(fishIconPath));
            root.Children.Add(fishIcon);
        }
        private void Detach()
        {
            if(root!=null && label!=null)root.Children.Remove(label);
            if(root!=null && fishIcon!=null)root.Children.Remove(fishIcon);
            label=null;fishIcon=null;root=null;hud=null;
        }
    }
}

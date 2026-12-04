using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Input;
using ByzantineSdk;
using CrusaderDE;
using MonoMod.RuntimeDetour;
using Noesis;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

namespace ByzantineNaval
{
    // Fish has a mod-owned inventory ID and never enters the game's fixed
    // goods arrays. The existing trade view, gold label, buttons and back
    // command remain native. Its two Buy/Sell commands are temporarily routed
    // to this ledger only while a validated Fish selection is on screen.
    internal sealed unsafe class FishingMarketPanel : IDisposable
    {
        internal const int BuyPrice=4,SellPrice=2,GranaryCapacity=100;
        private delegate void Refresh(FatControler self);
        private static readonly FieldInfo VmField=typeof(MainViewModel).GetField("instance",BindingFlags.NonPublic|BindingFlags.Static);
        private readonly FishingController fishing;
        private readonly Hook refreshHook;
        private readonly Refresh nativeRefresh;
        private readonly FishCommand fishCommand;
        private readonly FishCommand cycleCommand;
        private HUD_Buildings hud;
        private MainViewModel vm;
        private Button marketButton,priceButton,prevButton,nextButton;
        private TextBlock marketCount,priceText;
        private ImageSource normal,hover;
        private ICommand oldBuy,oldSell,oldPrev,oldNext;
        private bool commandsHeld;
        private Visibility oldAuto;
        private bool selected,ready,failed;
        private int owner,anchor,slot,waiting;
        private uint global;
        internal bool Disabled=>failed;

        internal FishingMarketPanel(FishingController source,string nativeXaml)
        {
            fishing=source;fishCommand=new FishCommand(Trade);cycleCommand=new FishCommand(Cycle);
            // Hash the on-disk game assembly, never the loaded assembly's Location: the SE
            // KillSwitch preloader patches Assembly-CSharp in memory, so its Location is
            // empty and 0.2.7 disabled the Fish Market at every launch ("Path is empty", FWP-D1-02).
            using(var sha=SHA256.Create())
                if(Hex(sha.ComputeHash(File.ReadAllBytes(ManagedAssemblyPath)))!=
                   "bc8b6a395f01d48557db413600c8dd8d1fdfd3abdf97bfbbb68a3c56b04fd789" ||
                   Hex(sha.ComputeHash(File.ReadAllBytes(nativeXaml)))!=
                   "2fc64ba15eed1db69aeae846379c0d2dff24b1df4dd1c070ab0c24cbd34a90c2")
                    throw new InvalidDataException("Managed Market UI changed; Fish trade binding requires re-audit");
            var method=typeof(FatControler).GetMethod("NoesisGUIUpdateChecksInGame")
                ?? throw new MissingMethodException("FatControler.NoesisGUIUpdateChecksInGame");
            refreshHook=new Hook(method,(Refresh)AfterNativeRefresh);
            nativeRefresh=refreshHook.GenerateTrampoline<Refresh>();
        }
        internal static string ManagedAssemblyPath =>
            System.IO.Path.Combine(global::BepInEx.Paths.ManagedPath,"Assembly-CSharp.dll");
        public void Dispose(){Clear();refreshHook.Dispose();Detach();}
        private static string Hex(byte[] bytes)=>BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        private void AfterNativeRefresh(FatControler self){nativeRefresh(self);Update();}
        private bool InTrade => vm!=null && vm.Show_HUD_Building && GameData.Instance?.app_sub_mode==57 &&
            GameData.Instance.lastGameState?.app_sub_mode==57;
        private bool Available(out int player)
        {
            player=0;
            if(GameData.Instance?.app_mode!=16 || GameData.Instance.lastGameState==null ||
               GamePlayerManagerAPI.Instance==null || GameNetworkAPI.IsMultiplayerGame())return false;
            player=GamePlayerManagerAPI.Instance.GetLocalPlayerId();
            return player>=1 && player<=8;
        }
        private bool CanTrade(out int player) => Available(out player) && (GameData.Instance.lastGameState.gotMarket&1)!=0;
        internal void Update()
        {
            if(failed)return;
            try
            {
                vm=VmField?.GetValue(null) as MainViewModel;
                if(vm?.HUDBuildingPanel?.RefTradingFoodPanel==null || vm.HUDBuildingPanel.RefTradingTradePanel==null)
                {Clear();Detach();return;}
                if(!ReferenceEquals(hud,vm.HUDBuildingPanel))Attach(vm.HUDBuildingPanel);
                bool available=Available(out int player) && !vm.IsMapEditorMode;
                marketButton.Visibility=marketCount.Visibility=priceButton.Visibility=priceText.Visibility=
                    available?Visibility.Visible:Visibility.Hidden;
                if(available)
                {
                    lock(GameSimulationAPI.SyncRoot)marketCount.Text=fishing.Store.Total(player).ToString();
                }
                if(!selected)return;
                bool valid=Validate();
                if(!selected)return;
                if(InTrade)HoldCommands();
                if(!valid || !ready)
                {if(InTrade)hud.RefTradeBuyButton.IsEnabled=hud.RefTradeSellButton.IsEnabled=false;return;}
                // FatControler and the Medium plugin both refresh this native
                // panel. Re-project Fish after their update, every time.
                hud.RefTrade_GoTo_Auto.Visibility=Visibility.Hidden;
                vm.TradeGoodsImage=normal;vm.SpriteWidth1=72;vm.SpriteHeight1=48;
                int prev=(int)vm.goodsSpriteEnumFromGoodsEnum((global::Enums.Goods)anchor);
                vm.TradePrevGoodsImage=vm.GameSprites[prev];vm.SetSpriteWidth3(prev,50);
                int nextGood=NextNative();
                int next=(int)vm.goodsSpriteEnumFromGoodsEnum((global::Enums.Goods)nextGood);
                vm.TradeNextGoodsImage=vm.GameSprites[next];vm.SetSpriteWidth4(next,50);
                int count;lock(GameSimulationAPI.SyncRoot)count=fishing.Store.Total(owner);
                vm.TradeGoodsAmountText=count.ToString();
                int qty=KeyManager.instance!=null && KeyManager.instance.isShiftDown()?25:5;
                vm.BuyText=QuantityText(vm.BuyText,"TEXT_IN_TRADEPOST_006",qty);
                vm.SellText=QuantityText(vm.SellText,"TEXT_IN_TRADEPOST_007",qty);
                vm.BuyPriceText=(qty*BuyPrice).ToString();vm.SellPriceText=(qty*SellPrice).ToString();
                bool can=CanTrade(out int current) && current==owner;
                hud.RefTradeBuyButton.IsEnabled=can;
                hud.RefTradeSellButton.IsEnabled=can && count>=qty;
            }
            catch(Exception ex){Fail(ex);}
        }
        private static string QuantityText(string native,string key,int amount) =>
            !string.IsNullOrEmpty(native) && Regex.IsMatch(native,@"\d+$")?
                Regex.Replace(native,@"\d+$",amount.ToString()):Translate.Instance.lookUpText(key)+"  "+amount;
        private void OpenFish()
        {
            try
            {
                if(failed || !CanTrade(out int player))return;
                int candidate=10;
                // The native good is a screen-context anchor, never surrogate Fish.
                // At least one visible food is needed to enter native mode 57.
                foreach(int good in new[]{10,13,11,12})
                    if(good<vm.AllStoredGoodsVisible.Count && vm.AllStoredGoodsVisible[good]){candidate=good;break;}
                if(candidate>=vm.AllStoredGoodsVisible.Count || !vm.AllStoredGoodsVisible[candidate])return;
                Clear();selected=true;ready=false;owner=player;anchor=candidate;waiting=120;
                oldAuto=hud.RefTrade_GoTo_Auto.Visibility;
                vm.ButtonNewTradeGoodsTypeCommand.Execute(candidate.ToString());
                Update();
            }
            catch(Exception ex){Fail(ex);}
        }
        private bool Validate()
        {
            if(!Available(out int player) || player!=owner || vm.IsMapEditorMode){Clear();return false;}
            if(!ready)
            {
                if(InTrade && Identity(GameData.Instance.lastGameState.in_structure,owner,out uint id) &&
                    GameData.Instance.lastGameState.trading_current_goods==anchor)
                {slot=GameData.Instance.lastGameState.in_structure;global=id;ready=true;return true;}
                if(--waiting<=0)Clear();
                return false;
            }
            if(!InTrade || GameData.Instance.lastGameState.in_structure!=slot ||
               GameData.Instance.lastGameState.trading_current_goods!=anchor ||
               !Identity(slot,owner,out uint live) || live!=global)
            {Clear();return false;}
            return true;
        }
        private static bool Identity(int id,int owner,out uint globalId)
        {
            globalId=0;
            lock(GameSimulationAPI.SyncRoot)
            {
                if(id<=0 || !GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* b) || b==null ||
                   b->r_AliveState!=AliveState.IsAlive || b->r_PlayerIdOwner!=owner)return false;
                globalId=b->r_GlobalId;return globalId!=0;
            }
        }
        private void HoldCommands()
        {
            if(hud==null)return;
            if(!commandsHeld)
            {
                oldBuy=hud.RefTradeBuyButton.Command;oldSell=hud.RefTradeSellButton.Command;
                oldPrev=prevButton.Command;oldNext=nextButton.Command;
                if(oldBuy==null || oldSell==null || oldPrev==null || oldNext==null)
                    throw new InvalidOperationException("Native Market trade/navigation commands not bound");
                commandsHeld=true;
            }
            hud.RefTradeBuyButton.Command=fishCommand;hud.RefTradeSellButton.Command=fishCommand;
            prevButton.Command=nextButton.Command=cycleCommand;
        }
        private void Clear()
        {
            if(hud!=null)
            {
                if(commandsHeld && ReferenceEquals(hud.RefTradeBuyButton.Command,fishCommand))hud.RefTradeBuyButton.Command=oldBuy;
                if(commandsHeld && ReferenceEquals(hud.RefTradeSellButton.Command,fishCommand))hud.RefTradeSellButton.Command=oldSell;
                if(commandsHeld && ReferenceEquals(prevButton.Command,cycleCommand))prevButton.Command=oldPrev;
                if(commandsHeld && ReferenceEquals(nextButton.Command,cycleCommand))nextButton.Command=oldNext;
                if(selected)hud.RefTrade_GoTo_Auto.Visibility=oldAuto;
            }
            oldBuy=oldSell=oldPrev=oldNext=null;commandsHeld=false;selected=ready=false;slot=owner=anchor=waiting=0;global=0;
        }
        private int NextNative()
        {
            foreach(int candidate in new[]{16,2,4,6,7,17,19,21,18,20,22,23,24})
                if(candidate<vm.AllStoredGoodsVisible.Count && vm.AllStoredGoodsVisible[candidate])return candidate;
            return anchor;
        }
        private void Cycle(object parameter)
        {
            try
            {
                if(!selected || !ready || !Validate())return;
                int target=(parameter as string)=="0"?anchor:NextNative();
                Clear();
                vm.ButtonNewTradeGoodsTypeCommand.Execute(target.ToString());
                Update();
            }
            catch(Exception ex){Fail(ex);}
        }
        private void Trade(object parameter)
        {
            // Even on a stale or invalid selection, do not forward to the
            // native anchor's Buy/Sell command.
            if(!selected || !ready || !Validate())return;
            string action=parameter as string;
            if(action!="1" && action!="2")return;
            bool buy=action=="1";
            int qty=KeyManager.instance!=null && KeyManager.instance.isShiftDown()?25:5;
            string message;
            bool success=false;
            try
            {
                lock(GameSimulationAPI.SyncRoot)
                {
                    if(!fishing.IsReady){message="Fish data is unavailable for this map.";}
                    else if(!CanTrade(out int player) || player!=owner){message="Build a market to trade Fish.";}
                    else
                    {
                        fishing.Store.Reconcile(globalId=>
                        {
                            GameBuilding* g=FishingController.Building(globalId,out _);
                            return g!=null && g->r_AliveState==AliveState.IsAlive &&
                                g->r_BuildingType==eStructs.STRUCT_GRANARY?g->r_PlayerIdOwner:0;
                        });
                        var granaries=new List<FishingStore.GranarySpace>();
                        foreach(int id in GameBuildingManagerAPI.Instance.GetAllAliveBuildings())
                        {
                            if(!GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* g) || g==null ||
                               g->r_AliveState!=AliveState.IsAlive || g->r_PlayerIdOwner!=owner ||
                               g->r_BuildingType!=eStructs.STRUCT_GRANARY)continue;
                            granaries.Add(new FishingStore.GranarySpace((int)g->r_GlobalId,owner,GranaryCapacity));
                        }
                        int gold=GamePlayerManagerAPI.Instance.GetPlayerGold(owner);
                        if(!GamePlayerManagerAPI.Instance.SetPlayerGold(owner,gold))message="Player wallet unavailable.";
                        else
                        {
                            success=fishing.Store.Trade(owner,buy,qty,buy?BuyPrice:SellPrice,ref gold,granaries,out message);
                            if(success)
                            {
                                GamePlayerManagerAPI.Instance.SetPlayerGold(owner,gold);
                                vm.AllStoredGoods[15]=gold;
                            }
                        }
                    }
                }
                if(success)vm.TradeErrorText=message;
                else{hud.RefTradeErrorAnination.Seek(TimeSpan.Zero);vm.TradeErrorText=message;hud.RefTradeErrorAnination.Begin();}
                Update();
            }
            catch(Exception ex){Fail(ex);}
        }
        private void Attach(HUD_Buildings target)
        {
            Clear();Detach();hud=target;
            normal=FishUiArt.Load(vm,false);hover=FishUiArt.Load(vm,true);
            prevButton=target.FindName("TradePrevGood") as Button ?? throw new InvalidOperationException("Native trade previous button missing");
            nextButton=target.FindName("TradeNextGood") as Button ?? throw new InvalidOperationException("Native trade next button missing");
            var native=target.FindName("TradeBread") as Button ?? throw new InvalidOperationException("Native food trade button missing");
            marketButton=new Button {Name="ByzantineTradeFish",Width=50,Height=50,Style=native.Style,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
                Margin=new Thickness(490,0,0,52)};
            PropEx.SetSprite1(marketButton,normal);PropEx.SetSprite2(marketButton,hover);
            marketButton.Click+=(s,e)=>OpenFish();
            marketButton.MouseEnter+=(s,e)=>vm.HUDmain.SetRolloverOtherString("Fish");
            marketButton.MouseLeave+=(s,e)=>vm.HUDmain.SetRolloverOtherString("");
            marketCount=new TextBlock {Width=50,Height=28,FontSize=20,TextAlignment=TextAlignment.Center,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
                Margin=new Thickness(490,0,0,20),IsHitTestVisible=false};
            target.RefTradingFoodPanel.Children.Add(marketButton);
            target.RefTradingFoodPanel.Children.Add(marketCount);
            var priceNative=target.FindName("BreadPrice") as Button ?? throw new InvalidOperationException("Native food price button missing");
            priceButton=new Button {Name="ByzantineFishPrice",Width=34,Height=34,Style=priceNative.Style,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
                Margin=new Thickness(242,0,0,102)};
            PropEx.SetSprite1(priceButton,normal);PropEx.SetSprite2(priceButton,hover);
            priceButton.Click+=(s,e)=>OpenFish();
            priceText=new TextBlock {Text=BuyPrice+"/"+SellPrice,Width=50,Height=28,FontSize=16,
                TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(234,0,0,74),IsHitTestVisible=false};
            target.RefTradingPricesPanel.Children.Add(priceButton);
            target.RefTradingPricesPanel.Children.Add(priceText);
            NavalLog.Info("Fish entry attached to native Market food and prices panels; manual trades use saved Fish stock only");
        }
        private void Detach()
        {
            if(hud?.RefTradingFoodPanel!=null)
            {if(marketButton!=null)hud.RefTradingFoodPanel.Children.Remove(marketButton);
             if(marketCount!=null)hud.RefTradingFoodPanel.Children.Remove(marketCount);}
            if(hud?.RefTradingPricesPanel!=null)
            {if(priceButton!=null)hud.RefTradingPricesPanel.Children.Remove(priceButton);
             if(priceText!=null)hud.RefTradingPricesPanel.Children.Remove(priceText);}
            hud=null;marketButton=priceButton=prevButton=nextButton=null;marketCount=priceText=null;
        }
        private void Fail(Exception ex)
        {Clear();failed=true;Detach();NavalLog.Error("Fish market disabled: "+ex);}
        private sealed class FishCommand : ICommand
        {
            private readonly Action<object> action;
            internal FishCommand(Action<object> target){action=target;}
            public bool CanExecute(object parameter)=>true;
            public void Execute(object parameter)=>action(parameter);
            public event System.EventHandler CanExecuteChanged {add{} remove{}}
        }
    }
}

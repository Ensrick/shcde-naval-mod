using System;
using System.Linq;
using ByzantineNaval;

internal static class FishingTests
{
    internal static void Run(Action<bool,string> check)
    {
        for(int d=0;d<4;d++)
        {
            int direction=d;
            bool Sea(int x,int y) => direction==0?y<0:direction==1?x>=3:direction==2?y>=3:x<0;
            int anchorY=d==2?-1:0;
            check(FishingSite.TryFind(0,anchorY,(x,y)=>!Sea(x,y),Sea,out var s),"Valid coast facing "+d);
            check(s.Direction==d,"Wrong dock direction "+d);
            check(ShipFootprint.Fits(s.BerthX,s.BerthY,Sea),"Berth hull crosses coast");
            int[] dx={0,1,0,-1},dy={-1,0,1,0};
            int waterX=1+dx[d]*2,waterY=1+dy[d]*2;
            check(FishingSite.TryFindNear(waterX,waterY,(x,y)=>!Sea(x,y),Sea,out var fromWater) &&
                  fromWater.Direction==d && Sea(waterX,waterY),"Water-side click did not resolve to shore "+d);
            // Native Hunter rotation 0 uses the land access at (x+1,y+3),
            // observed in the Archipelago carrier audit. This must remain
            // reachable even when the logical fishing berth faces south.
            check(!Sea(fromWater.X+1,fromWater.Y+3),"Wharf access tile is sea for coast direction "+d);
            check(FishingSite.TryFindNear(1,1,(x,y)=>!Sea(x,y),Sea,out var fromLand) &&
                  fromLand.Direction==d,"Shore-land click did not resolve "+d);
        }
        check(!FishingSite.TryFind(0,0,(x,y)=>y<3,(x,y)=>y>=3,out _),
              "South-facing carrier accepted with its native access tile under water");
        bool NorthSea(int x,int y)=>y<0;
        check(!FishingSite.TryFindNear(1,-1,(x,y)=>!NorthSea(x,y),NorthSea,
                  (x,y)=>y!=3,out _),"Wharf accepted an entrance disconnected from the Keep");
        check(FishingSite.TryFindNear(1,-1,(x,y)=>!NorthSea(x,y),NorthSea,
                  (x,y)=>y==3,out _),"Wharf rejected an entrance connected to the Keep");
        check(!FishingSite.TryFindNear(25,25,(x,y)=>true,(x,y)=>x>30,out _),"Distant inland click snapped to coast");
        bool CornerSea(int x,int y)=>x<0 || y<0;
        check(FishingSite.TryFindNear(-1,1,(x,y)=>!CornerSea(x,y),CornerSea,out var west) &&
              west.Direction==3 && FishingSite.TryFindFacing(west.X,west.Y,west.Direction,
                  (x,y)=>!CornerSea(x,y),CornerSea,out var same) &&
              same.BerthX==west.BerthX && same.BerthY==west.BerthY,
              "Water-side facing was lost at a two-sided coast");
        check(!FishingSite.TryFind(0,0,(x,y)=>true,(x,y)=>false,out _),"Inland dock accepted");
        check(!FishingSite.TryFind(0,0,(x,y)=>y>=0,(x,y)=>y==-1,out _),"One tile water strip accepted");
        check(!FishingSite.TryFind(0,0,(x,y)=>y>=0 && y<3,(x,y)=>y<0,out _),"Dock without land approach accepted");
        check(ShipTraffic.Blocks(false,false) && ShipTraffic.Blocks(true,true),"Within-class traffic broken");
        check(!ShipTraffic.Blocks(true,false) && !ShipTraffic.Blocks(false,true),"Civilian/military exception asymmetric");
        var store=new FishingStore();
        check(store.Deposit(100,1,12,5)==5 && store.StockFor(100,1)==5,"Overflow catch lost or duplicated");
        check(store.Deposit(100,1,7,0)==0 && store.StockFor(100,1)==5,"Full granary accepted catch");
        check(store.Deposit(101,2,7,100)==7 && store.StockFor(100,1)==5 && store.StockFor(101,2)==7,"Different granaries pooled incorrectly");
        check(store.StockFor(100,2)==0,"Enemy read another player's Fish stock");
        check(store.Total(1)==5 && store.Total(2)==7,"Player Fish overview pooled ownership");
        var tradeGranaries=new[]{new FishingStore.GranarySpace(100,1,10),new FishingStore.GranarySpace(101,2,100)};
        int wallet=20;
        check(store.Trade(1,true,5,4,ref wallet,tradeGranaries,out _) && wallet==0 && store.StockFor(100,1)==10,
              "Buying Fish did not atomically fill owned Granary");
        byte[] full=store.Save();
        check(!store.Trade(1,true,5,4,ref wallet,tradeGranaries,out _) && full.SequenceEqual(store.Save()) && wallet==0,
              "Full Fish trade mutated stock or wallet");
        check(store.Trade(1,false,5,2,ref wallet,tradeGranaries,out _) && wallet==10 && store.StockFor(100,1)==5,
              "Selling Fish did not update stock and gold");
        check(!store.Trade(2,false,10,2,ref wallet,tradeGranaries,out _) && store.StockFor(100,1)==5,
              "Fish trade spent a foreign Granary's stock");
        check(!store.Trade(1,false,10,2,ref wallet,tradeGranaries,out _) && store.StockFor(100,1)==5,
              "Partial Fish sale occurred");
        var duplicate=new[]{new FishingStore.GranarySpace(100,1,10),new FishingStore.GranarySpace(100,1,10)};
        wallet=100;
        check(!store.Trade(1,true,10,4,ref wallet,duplicate,out _) && wallet==100 && store.StockFor(100,1)==5,
              "Duplicate Granary provided extra Fish capacity");
        store.Fish[102]=4;store.FishOwner[102]=2;
        var captured=new[]{new FishingStore.GranarySpace(102,1,100)};
        check(!store.Trade(1,true,5,4,ref wallet,captured,out _) && store.Fish[102]==4 && wallet==100,
              "Fish trade overwrote foreign stock without reconciliation");
        store.Fish.Remove(102);store.FishOwner.Remove(102);
        store.Reconcile(g=>g==100?1:g==101?2:0);
        check(store.StockFor(100,1)==5 && store.StockFor(101,2)==7,"Valid stock was pruned");
        var planned=new FishingDock{RandomState=70};
        planned.PlanVoyage();
        check(planned.CastsPlanned>=2 && planned.CastsPlanned<=3 && planned.Cargo==0,
              "Fishing voyage did not plan multiple stops");
        foreach(int stopCount in new[]{2,3})
        {
            var voyage=new FishingDock{CastsPlanned=stopCount};
            int workTicks=0;
            for(int stop=0;stop<stopCount;stop++)
            {
                workTicks+=voyage.CastTicks(480)+voyage.HaulTicks(480);
                voyage.FinishHaul(12);
                check(voyage.Cargo>0 && voyage.Cargo<=12,"Fish catch escaped voyage limit");
            }
            check(voyage.Cargo==12 && voyage.CastsCompleted==stopCount &&
                  voyage.CastsTotal==stopCount && workTicks>=480 && workTicks<=482,
                  "Repeated net hauls changed total Fish yield or work time for "+stopCount+" stops");
            try{voyage.FinishHaul(12);check(false,"Extra net haul was accepted");}
            catch(System.InvalidOperationException){}
        }
        var dock=new FishingDock{Global=13,Owner=1,Boat=18,Site=new FishingSite{X=3,Y=7,Direction=2,BerthX=4,BerthY=14},
            Phase=FishingPhase.Hauling,Remaining=30,Cargo=4,CastsPlanned=3,CastsCompleted=1,CastsTotal=7,RandomState=70};
        dock.Crew.AddRange(new[]{20,21,22,23,24});dock.Aboard.UnionWith(dock.Crew);store.Docks.Add(dock);
        byte[] bytes=store.Save();var copy=new FishingStore();copy.Load(bytes);
        check(copy.Save().SequenceEqual(bytes) && copy.Docks[0].CastsPlanned==3 &&
              copy.Docks[0].CastsCompleted==1 && copy.Docks[0].CastsTotal==7 &&
              copy.Docks[0].Phase==FishingPhase.Hauling,"Multi-stop Fish save differs after roundtrip");
        for(int i=0;i<100;i++)check(dock.Next(49)==copy.Docks[0].Next(49),"Reload changed trip random stream");
        byte[] before=copy.Save();
        try{copy.Reconcile(g=>g==100?2:throw new System.InvalidOperationException("native lookup failed"));}
        catch(System.InvalidOperationException){}
        check(before.SequenceEqual(copy.Save()),"Failed owner lookup partially pruned Fish");
        try{copy.Load(bytes.Take(bytes.Length-1).ToArray());check(false,"Truncated data accepted");}catch(System.IO.IOException){}
        check(before.SequenceEqual(copy.Save()),"Failed load partially mutated live stock");
        try{copy.Load(bytes.Concat(new byte[]{1}).ToArray());check(false,"Trailing data accepted");}catch(System.IO.InvalidDataException){}
        check(before.SequenceEqual(copy.Save()),"Trailing data partially mutated live stock");
        copy.Reconcile(g=>g==100?2:0);
        check(copy.Fish.Count==0 && copy.FishOwner.Count==0,"Deleted or captured granary retained Fish");
        check(copy.Total(1)==0 && copy.Total(2)==0,"Pruned Fish remained in player total");
        byte[] versionTwo;
        using(var stream=new System.IO.MemoryStream())using(var writer=new System.IO.BinaryWriter(stream))
        {
            writer.Write(0x46495348);writer.Write(2);writer.Write(1);
            foreach(int value in new[]{13,1,18,0,0,21,22,450,(int)FishingPhase.Fishing,1,12,3,7,2,4,14})writer.Write(value);
            writer.Write(70u);writer.Write(0);writer.Write(0);versionTwo=stream.ToArray();
        }
        copy.Load(versionTwo);
        check(copy.Docks.Count==1 && copy.Docks[0].CastsPlanned==1 && copy.Docks[0].CastsCompleted==0 &&
              copy.Docks[0].CastsTotal==1 && copy.Docks[0].Remaining==450,
              "Version-two fishing voyage was not migrated as one remaining cast");
        copy.Docks[0].FinishHaul(12);
        check(copy.Docks[0].Cargo==12 && copy.Docks[0].CastsCompleted==1,
              "Migrated version-two voyage changed the twelve-Fish catch");
        byte[] legacy;
        using(var stream=new System.IO.MemoryStream())using(var writer=new System.IO.BinaryWriter(stream))
        {
            writer.Write(0x46495348);writer.Write(1);writer.Write(0);writer.Write(1);
            writer.Write(100);writer.Write(5);legacy=stream.ToArray();
        }
        copy.Load(legacy);
        check(copy.StockFor(100,1)==5 && copy.FishOwner[100]==0,"Version-one Fish save was not preserved");
        copy.Reconcile(g=>g==100?1:0);
        check(copy.Total(1)==5 && copy.FishOwner[100]==1,"Legacy Fish stock did not adopt live granary owner");
        var upgraded=new FishingStore();upgraded.Load(copy.Save());
        check(upgraded.Total(1)==5,"Upgraded Fish save lost owner or stock");
        SaveState(check,bytes,versionTwo,legacy);
        QueuedSaveState(check,bytes,versionTwo,legacy);
    }

    // Exercises the actual framework-free production provider. Public DTO/status
    // dispatch remains in the real adapter and is qualified with the plugin.
    private static void SaveState(Action<bool,string> check,byte[] versionThree,byte[] versionTwo,byte[] versionOne)
    {
        var state=new FishingSaveState(new object());
        check(!state.IsReady && !state.TryCapture(out _) && state.Store.Docks.Count==0,
              "Uninitialized Fish provider allowed capture or exposed old docks");
        state.BeginMission(1);long firstEpoch=state.Epoch;
        state.Prepare(versionThree);
        var incoming=state.Store;
        check(!state.IsReady && !state.TryCapture(out _) && incoming.Docks.Count==1 && incoming.Docks[0].Global==13,
              "Prepared Fish tags were unavailable before native initialization or ordinary work opened early");
        check(incoming.Save().SequenceEqual(versionThree) && state.Epoch>firstEpoch,
              "Prepared Fish changed the complete private payload or did not reset its consumer epoch");
        state.BeginMission(1);state.EndMission(999);
        check(ReferenceEquals(incoming,state.Store) && !state.IsReady,
              "Repeated initialization checkpoint or an unmatched end erased incoming Fish");
        state.CompleteArchive();
        check(!state.IsReady && !state.TryCapture(out _),"Archive Post alone opened Fish simulation/capture");
        state.StartMission(1,false,false);
        bool capturedReady=state.TryCapture(out byte[] captured);
        check(state.IsReady && ReferenceEquals(incoming,state.Store) && capturedReady && captured.SequenceEqual(versionThree),
              "Successful Fish start did not retain the exact prepared store/payload");
        captured[0]^=1;
        check(state.TryCapture(out byte[] owned) && owned.SequenceEqual(versionThree),
              "A captured byte array was borrowed mutable Fish state");
        var d=state.Store.Docks[0];
        check(d.Phase==FishingPhase.Hauling && d.Remaining==30 && d.Cargo==4 && d.Boat==18 &&
              d.CastsPlanned==3 && d.CastsCompleted==1 && d.CastsTotal==7 &&
              d.Crew.SequenceEqual(new[]{20,21,22,23,24}) && d.Aboard.SetEquals(d.Crew),
              "Provider restoration changed voyage, boat, cargo, casts or crew custody");
        var reference=new FishingStore();reference.Load(versionThree);
        for(int i=0;i<32;i++)check(d.Next(49)==reference.Docks[0].Next(49),"Provider changed the saved voyage RNG stream");

        long oldEpoch=state.Epoch;
        state.BeginMission(2);
        check(!state.IsReady && state.Store.Docks.Count==0 && state.Store.Fish.Count==0 && state.Epoch>oldEpoch,
              "New mission exposed previous-world Fish before its archive result");
        state.PrepareEmpty();state.CompleteArchive();state.StartMission(2,false,false);
        check(state.IsReady && state.TryCapture(out byte[] empty) && empty.SequenceEqual(new FishingStore().Save()),
              "Explicit no-record/out-of-scope preparation did not reset private Fish");
        state.EndMission(2);
        check(!state.IsReady && state.Store.Docks.Count==0 && !state.TryCapture(out _),
              "Ended Fish mission remained mutable or capturable");

        long rawSession=9;
        foreach(byte[] raw in new[]{versionOne,versionTwo,versionThree})
        {
            check(FishingSaveState.ValidateLegacy(raw),"A supported raw Fish version was not recognized");
            long mission=++rawSession;
            state.BeginMission(mission);state.Prepare(raw);state.StartMission(mission,false,false);
            check(!state.IsReady,"Managed start before archive completion opened Fish state");
            state.CompleteArchive();
            var decoded=new FishingStore();decoded.Load(raw);
            check(state.IsReady && state.TryCapture(out byte[] saved) && saved.SequenceEqual(decoded.Save()),
                  "Raw Fish provider roundtrip changed its established payload migration");
            state.EndMission(mission);
        }
        state.BeginMission(13);state.Prepare(versionOne);state.CompleteArchive();state.StartMission(13,false,false);
        check(state.Store.StockFor(100,1)==5 && state.Store.FishOwner[100]==0,
              "Version-one legacy stock was adopted or moved during persistence restoration");

        state.BeginMission(14);
        try{state.Prepare(versionThree.Take(versionThree.Length-1).ToArray());check(false,"Provider accepted truncated Fish");}
        catch(System.IO.IOException){}
        state.StartMission(14,false,false);
        check(!state.IsReady && !state.TryCapture(out _) && state.Store.Docks.Count==0,
              "Failed preparation left previous tags visible or enabled an empty successful capture");
        state.BeginMission(15);state.RejectPreparation();
        try{state.CompleteArchive();check(false,"Rejected Fish archive completed successfully");}
        catch(System.IO.InvalidDataException){}
        state.StartMission(15,true,false);
        check(!state.IsReady && !state.TryCapture(out _),"Rejected record became a blank editor success");
        check(!FishingSaveState.ValidateLegacy(new byte[]{1,2,3,4}),"Non-Fish bytes were accepted as a legacy record");
        try{FishingSaveState.ValidateLegacy(versionThree.Concat(new byte[]{1}).ToArray());check(false,"Legacy validation ignored trailing bytes");}
        catch(System.IO.InvalidDataException){}

        state.BeginMission(16);state.StartMission(16,true,false);
        check(state.IsReady && state.Store.Docks.Count==0 && state.TryCapture(out _),
              "Blank editor creation without an archive could not start an empty Fish ledger");
        state.BeginMission(17);state.StartMission(17,false,false);
        check(!state.IsReady && !state.TryCapture(out _),"NewGame without archive evidence was assumed blank");
        state.BeginMission(18);state.StartMission(18,true,true);
        check(!state.IsReady,"Late start replay synthesized an empty Fish restoration");
        state.BeginMission(19);state.Prepare(versionThree);state.EndMission(19);
        check(!state.IsReady && state.Store.Docks.Count==0 && !state.TryCapture(out _),
              "Failed/ended native initialization exposed its incoming tags or allowed capture");
        state.BeginMission(20);state.Prepare(versionThree);incoming=state.Store;
        state.EndMission(19);state.BeginMission(20);
        check(ReferenceEquals(incoming,state.Store),"Old-session cleanup erased a replacement's incoming Fish");
    }

    private static FishingSaveState ReadyProvider(byte[] bytes)
    {
        var state=new FishingSaveState(new object());
        state.BeginMission(1);state.Prepare(bytes);state.CompleteArchive();state.StartMission(1,false,false);
        return state;
    }

    // Pure provider transitions in the ordering produced by queued lifecycle
    // notifications. This does not substitute for the actual adapter/queue test.
    private static void QueuedSaveState(Action<bool,string> check,byte[] versionThree,byte[] versionTwo,byte[] versionOne)
    {
        var state=ReadyProvider(versionThree);
        state.BeginMission(2);state.Prepare(versionTwo);
        var incoming=state.Store;byte[] expected=incoming.Save();
        // An observer of Started A can initiate B before later observers receive A.
        state.StartMission(1,false,false);
        check(ReferenceEquals(incoming,state.Store) && !state.IsReady && !state.TryCapture(out _),
              "Queued Started A poisoned newer Prepared B");
        state.StartMission(2,false,true);
        check(ReferenceEquals(incoming,state.Store) && !state.IsReady,
              "A replayed start poisoned a current pending Fish archive");
        state.CompleteArchive();state.StartMission(2,false,false);
        check(state.IsReady && state.TryCapture(out byte[] savedB) && savedB.SequenceEqual(expected),
              "Prepared B could not complete after stale or replayed starts were ignored");

        state=ReadyProvider(versionThree);
        state.BeginMission(2);state.Prepare(versionOne);incoming=state.Store;expected=incoming.Save();
        state.BeginMission(2); // Queued Before B follows B's synchronous Prepared delivery.
        check(ReferenceEquals(incoming,state.Store),"Queued Before B erased B's already prepared store");
        state.BeginMission(1); // An older queued Before cannot roll the identity back.
        check(ReferenceEquals(incoming,state.Store) && !state.IsReady,
              "An older Before notification replaced newer incoming Fish");
        state.CompleteArchive();state.StartMission(2,false,false);
        check(state.IsReady && state.TryCapture(out savedB) && savedB.SequenceEqual(expected),
              "Queued Before notifications prevented exact newer Fish restoration");

        state=ReadyProvider(versionThree);
        state.BeginMission(2);state.Prepare(versionThree);incoming=state.Store;expected=incoming.Save();
        state.EndMission(1);
        check(ReferenceEquals(incoming,state.Store) && !state.IsReady,
              "Stale End A retired pending B");
        state.CompleteArchive();state.StartMission(2,false,false);
        check(state.IsReady && state.TryCapture(out savedB) && savedB.SequenceEqual(expected),
              "Pending B lost its complete payload after stale End A");

        state=ReadyProvider(versionThree);
        state.BeginMission(2);state.Prepare(versionTwo);incoming=state.Store;expected=incoming.Save();
        state.EndMission(2); // Exact failed/ended initialization closes B permanently.
        check(!state.IsReady && !state.TryCapture(out _) && state.Store.Docks.Count==0 &&
              state.Store.Fish.Count==0 && incoming.Save().SequenceEqual(expected),
              "Exact End B exposed its tags, captured them, or changed retained managed bytes");
        state.BeginMission(2);
        bool terminalRejected=false;
        try{state.Prepare(versionThree);}catch(InvalidOperationException){terminalRejected=true;}
        state.StartMission(2,false,false);
        check(terminalRejected && !state.IsReady && !state.TryCapture(out _) && state.Store.Docks.Count==0,
              "Queued notifications revived a terminal Fish identity");
        state.BeginMission(3);state.Prepare(versionThree);state.CompleteArchive();state.StartMission(3,false,false);
        check(state.IsReady && state.TryCapture(out savedB) && savedB.SequenceEqual(versionThree),
              "A terminal identity blocked a genuinely newer Fish mission");

        state=ReadyProvider(versionThree);
        bool unknownThrew=false;
        try{state.BeginMission(0);}catch(ArgumentOutOfRangeException){unknownThrew=true;}
        check(!unknownThrew && !state.IsReady && !state.TryCapture(out _) &&
              state.Store.Docks.Count==0 && state.Store.Fish.Count==0,
              "Unknown preparation borrowed the active Fish identity or left its store exposed");
        bool unknownRejected=false;
        try{state.Prepare(versionThree);}catch(InvalidOperationException){unknownRejected=true;}
        state.BeginMission(1);state.StartMission(1,false,false);
        check(unknownRejected && !state.IsReady && !state.TryCapture(out _),
              "An unknown preparation or old queued start reopened the prior Fish mission");
        state.BeginMission(2);state.Prepare(versionThree);state.CompleteArchive();state.StartMission(2,false,false);
        check(state.IsReady && state.TryCapture(out savedB) && savedB.SequenceEqual(versionThree),
              "Unknown preparation prevented a later known Fish mission from loading");

        state=new FishingSaveState(new object());
        state.BeginMission(1);state.Prepare(versionThree);state.CompleteArchive();
        var previous=state.Store;Exception replacementFailure=null;
        try{state.Prepare(versionOne);}catch(Exception error){replacementFailure=error;}
        check(replacementFailure==null && !ReferenceEquals(previous,state.Store) && !state.IsReady && !state.TryCapture(out _),
              "A repeated valid pending archive could not replace its previous Prepared store");
        incoming=state.Store;expected=incoming.Save();state.BeginMission(1);
        check(ReferenceEquals(incoming,state.Store),"Same-session Before erased the latest Prepared archive");
        state.CompleteArchive();
        check(!state.IsReady && !state.TryCapture(out _),"Latest Loaded archive bypassed its required Started notification");
        state.StartMission(1,false,false);
        var legacy=new FishingStore();legacy.Load(versionOne);
        check(state.IsReady && state.TryCapture(out savedB) && savedB.SequenceEqual(legacy.Save()) &&
              savedB.SequenceEqual(expected),
              "Same-session archive replacement retained old bytes or failed to reset Loaded before completion");
    }
}

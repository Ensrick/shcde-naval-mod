using System;
using System.IO;
using APIShared;
using APIShared.Savegames;

namespace ByzantineNaval
{
    // Process-owned callbacks capture managed save state, never a disposable
    // controller, hook, region or native pointer. There is no unregistration.
    internal sealed class FishingSaveAdapter
    {
        private readonly object sync;
        internal readonly FishingSaveState State;
        private VersionedSaveDataHandle handle;
        private IMissionLifecycleCapability missions;
        private bool observing;
        private bool preparedCallbackCompleted;
        private VersionedSaveLoadStatus preparedStatus;
        private long preparedSession;
        internal VersionedSaveDataHandle Handle=>handle;

        private FishingSaveAdapter(object syncRoot)
        {sync=syncRoot;State=new FishingSaveState(syncRoot);}

        internal static FishingSaveAdapter Register(string ownerGuid,object syncRoot)
        {
            var adapter=new FishingSaveAdapter(syncRoot);
            var registration=new VersionedSaveDataRegistration(ownerGuid,FishingController.SaveKey,1,1,
                new[]{FishingSaveState.EntryName},adapter.Capture,adapter.Loaded)
            {
                Scope=VersionedSaveScope.SaveGamesAndMaps,
                LegacyReader=ReadLegacy,
                Prepared=adapter.Prepared
            };
            if(!VersionedSaveData.TryRegister(registration,out adapter.handle,out string reason))
                throw new InvalidOperationException("Fish save registration failed: "+reason);
            return adapter;
        }

        internal bool ObserveMissions(ModApiClient client,out string reason)
        {
            if(observing){reason=string.Empty;return true;}
            if(!client.TryGetMissionLifecycle(out IMissionLifecycleCapability capability,out NativeCapabilityDiagnostic diagnostic))
            {reason="Fish mission lifecycle is unavailable: "+diagnostic;return false;}
            // Neither registration protocol replays a missed archive. Do not
            // initialize an already running mission as an empty successful load.
            if(capability.Current!=null)
            {reason="Fish save registration must precede the first mission load.";return false;}
            missions=capability;
            if(!capability.TryRegisterObserver("fishing-save",Started,Ended,Initializing,out diagnostic))
            {missions=null;reason="Fish mission observer registration failed: "+diagnostic;return false;}
            observing=true;reason=string.Empty;return true;
        }

        private static bool ReadLegacy(byte[] data,VersionedSaveEntries entries,out int version)
        {
            version=1;
            if(!FishingSaveState.ValidateLegacy(data))return false;
            entries.Set(FishingSaveState.EntryName,data);return true;
        }
        private void Prepared(VersionedSaveLoad load)
        {
            lock(sync)
            {
                long id=load.MissionSessionId;
                // Bind the registry's causal attempt before queued Before/End/
                // Start observers. Current is never a fallback for unknown0.
                State.BeginMission(id);
                if(id==0)
                {
                    preparedSession=0;preparedCallbackCompleted=false;
                    throw new InvalidDataException("The Fish archive has no owned mission association.");
                }
                if(State.SessionId!=id)return; // An older archive cannot replace B.
                preparedSession=id;preparedCallbackCompleted=false;preparedStatus=load.Status;
                try
                {
                    if(load.Status==VersionedSaveLoadStatus.Restored)
                    {
                        if(!load.Entries.TryGetValue(FishingSaveState.EntryName,out byte[] bytes))
                            throw new InvalidDataException("The Fish state entry is missing.");
                        State.Prepare(bytes);
                    }
                    else if(load.Status==VersionedSaveLoadStatus.NoRecord || load.Status==VersionedSaveLoadStatus.OutOfScope)
                        State.PrepareEmpty();
                    else throw new InvalidDataException("Fish data could not be restored: "+load.Status);
                    preparedCallbackCompleted=true;
                }
                catch {State.RejectPreparation();throw;}
            }
        }
        private void Loaded(VersionedSaveLoad load)
        {
            lock(sync)
            {
                long id=load.MissionSessionId;
                if(id==0)
                {
                    State.BeginMission(0);preparedSession=0;preparedCallbackCompleted=false;
                    throw new InvalidDataException("The completed Fish archive has no owned mission association.");
                }
                if(id<State.SessionId)return;
                if(id>State.SessionId)State.BeginMission(id);
                if(!preparedCallbackCompleted || id!=preparedSession || load.Status!=preparedStatus)
                {
                    State.RejectPreparation();
                    throw new InvalidDataException("The Fish load did not complete its preparation.");
                }
                State.CompleteArchive();
            }
        }
        private void Initializing(MissionLifecycleNotification notification)
        {
            if(notification.IsBeforeInitialization)State.BeginMission(notification.Context.SessionId);
        }
        private void Started(MissionLifecycleNotification notification)
        {
            // An earlier observer can synchronously load B while StartA is still
            // queued. Re-read actual ready metadata here; a stale notice must
            // neither start A nor invalidate B's already Prepared payload.
            var current=missions?.Current;
            if(notification.IsReplay || current==null || current.SessionId!=notification.Context.SessionId)return;
            State.StartMission(notification.Context.SessionId,notification.Context.StartKind==MissionStartKind.EditorCreated,false);
        }
        private void Ended(MissionLifecycleNotification notification)=>
            State.EndMission(notification.Context.SessionId);
        private bool Capture(VersionedSaveWriter writer)
        {
            lock(sync)
            {
                if(!State.TryCapture(out byte[] bytes))return false;
                writer.Write(FishingSaveState.EntryName,bytes);return true;
            }
        }
    }
}

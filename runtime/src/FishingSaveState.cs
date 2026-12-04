using System;
using System.IO;
using System.Threading;

namespace ByzantineNaval
{
    // Private managed persistence only. Positive lifecycle attempt IDs increase
    // within this process; archive callbacks can arrive before queued notices.
    // An ID is not an archive generation, native lifetime or import authority.
    internal sealed class FishingSaveState
    {
        internal const string EntryName="state";
        private const int Empty=0, Loading=1, Ready=2, Blocked=3;
        private readonly object sync;
        private readonly FishingStore empty=new FishingStore();
        private FishingStore store=new FishingStore();
        private int phase;
        private long session,epoch;
        private bool prepared,loaded,started,terminal,unknownArchive;

        internal FishingSaveState(object syncRoot)
        { sync=syncRoot??throw new ArgumentNullException(nameof(syncRoot)); }

        internal bool IsReady=>Volatile.Read(ref phase)==Ready;
        internal long Epoch=>Volatile.Read(ref epoch);
        internal long SessionId=>Volatile.Read(ref session);
        // Incoming tags must be visible during native initialization, as with the
        // old raw Pre-load callback. Failed/retired worlds expose no old tags.
        internal FishingStore Store
        {
            get
            {
                int current=Volatile.Read(ref phase);
                return current==Loading || current==Ready?Volatile.Read(ref store):empty;
            }
        }

        internal void BeginMission(long sessionId)
        {
            if(sessionId<0)throw new ArgumentOutOfRangeException(nameof(sessionId));
            lock(sync)
            {
                if(sessionId==0)
                {
                    // Unknown archive association cannot borrow the latest ready
                    // mission. Retain managed bytes, but revoke their exposure.
                    long unknownEpoch=checked(epoch+1);
                    phase=Blocked;unknownArchive=true;
                    prepared=loaded=started=false;epoch=unknownEpoch;return;
                }
                // Keep the terminal high-water identity too: an old queued
                // Before or Start cannot resurrect an ended attempt.
                if(sessionId<=session)return;
                long next=checked(epoch+1);
                var fresh=new FishingStore();
                phase=Loading;session=sessionId;store=fresh;
                prepared=loaded=started=terminal=unknownArchive=false;epoch=next;
            }
        }

        // Called only by Prepared after the complete archive read. Parsing and
        // reference publication touch no game objects, owners, workers or pools.
        internal void Prepare(byte[] bytes)=>Prepare(true,bytes);
        internal void PrepareEmpty()=>Prepare(false,null);
        private void Prepare(bool hasPayload,byte[] bytes)
        {
            lock(sync)
            {
                try
                {
                    if(session==0 || terminal || unknownArchive || (phase!=Loading && phase!=Blocked))
                        throw new InvalidOperationException("Fish preparation requires a known pending mission archive.");
                    var incoming=new FishingStore();
                    if(hasPayload)incoming.Load(bytes);
                    long next=checked(epoch+1);
                    // Several genuine registry archive windows can belong to one
                    // attempt. The latest Prepared replaces managed state; the
                    // registry, not this session stamp, owns callback pairing.
                    phase=Loading;store=incoming;prepared=true;loaded=false;epoch=next;
                }
                catch
                {
                    if(!terminal)phase=Blocked;
                    prepared=loaded=started=false;
                    // The framework records a failed Prepared callback and retains
                    // the original record. The gate closes independently of that.
                    throw;
                }
            }
        }

        internal void RejectPreparation()
        {lock(sync){if(!terminal)phase=Blocked;prepared=loaded=started=false;}}

        internal void CompleteArchive()
        {
            lock(sync)
            {
                if(terminal || unknownArchive || phase!=Loading || !prepared)
                {
                    if(!terminal)phase=Blocked;
                    throw new InvalidDataException("The Fish archive did not complete its preparation.");
                }
                if(loaded)return; // Acknowledgement never reapplies the payload.
                loaded=true;
                if(started)phase=Ready;
            }
        }

        internal void StartMission(long sessionId,bool blankEditor,bool replay)
        {
            lock(sync)
            {
                // In particular, queued StartA after PreparedB must leave B
                // untouched. The real adapter also checks freshly read Current.
                if(replay || sessionId<=0 || session!=sessionId || terminal || phase!=Loading)return;
                // Blank editor creation has no archive. NewGame can load an
                // authored map, so it still needs an explicit archive result.
                if(!prepared && blankEditor)
                {started=true;phase=Ready;return;}
                if(!prepared){phase=Blocked;return;}
                started=true;
                if(prepared && loaded)phase=Ready;
            }
        }

        internal void EndMission(long sessionId)
        {
            lock(sync)
            {
                if(sessionId<=0 || session!=sessionId || terminal)return;
                long next=checked(epoch+1);
                // Retain managed incoming state until the next load, but expose
                // no tags and allow no capture after failed/ended initialization.
                phase=Empty;terminal=true;
                loaded=started=false;epoch=next;
            }
        }

        internal bool TryCapture(out byte[] bytes)
        {
            lock(sync)
            {
                bytes=null;
                if(phase!=Ready)return false;
                bytes=store.Save();return true;
            }
        }

        internal static bool ValidateLegacy(byte[] data)
        {
            // BinaryWriter's little-endian 0x46495348 marker, before any envelope.
            if(data==null || data.Length<4 || data[0]!=0x48 || data[1]!=0x53 || data[2]!=0x49 || data[3]!=0x46)return false;
            new FishingStore().Load(data); // Includes v1/v2/v3 and trailing-byte validation.
            return true;
        }
    }
}

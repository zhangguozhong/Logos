using System;
using System.IO;
using System.Security.Cryptography;

namespace Logos.Storage
{
    public sealed partial class StorageBatchProcessor
    {
        private const long MappedReplayTicks = TimeSpan.TicksPerHour;
        private const long MappedRetryTicks = 100 * TimeSpan.TicksPerMillisecond;
        private const int MappedMaxBackoffShift = 4;
        private readonly bool mappedRequested;
        private MappedSealedBuffer mappedBuffer;
        private string mappedControlKeyId;
        private bool mappedInitialized, mappedNormal, mappedError;
        private int mappedRecoverySlot, mappedRecoveryRetries;
        private VerifiedFileHeader earlyHeader;
        private KeyMaterial earlyKey; // Borrowed from the journal until its disposal.
        private LogClassMask earlyBlocked, quarantinedLiveClasses;
        private bool earlyTurnTaken, reopenForReplay;
        private long leftInMemorySlotFull, leftInMemoryBlockTooLarge, leftInMemoryQuota;
        private struct EarlyOwner
        {
            internal bool Owned;
            internal LogLevel Level;
            internal long Sequence;
            internal LogStorageOutcome Outcome;
        }
        private readonly EarlyOwner[] earlyOwners;
        private int EarlyOwnedCount
        {
            get
            {
                int count = 0;
                if (earlyOwners != null)
                    foreach (var owner in earlyOwners) if (owner.Owned) count++;
                return count;
            }
        }

        LogClassMask IEarlyStartupProcessor.EarlyStartupClasses => EarlyStartupClasses;
        internal LogClassMask EarlyStartupClasses => !completed && !earlyTurnTaken && earlyHeader != null && mappedBuffer != null
            && journal.Status == JournalStatus.Recovering && !startupSettled && !transitioning
            && !journal.Clear.IsActive && clearTargets == null && System.Threading.Volatile.Read(ref pendingClear) == null
            && journal.TimeDecision.IsConfirmed && !journal.TimeDecision.RequiresConfirmation
            && observation.UtcNow.Ticks / TimeSpan.TicksPerDay == earlyHeader.DayId
            ? LogClassMask.All & ~earlyBlocked : LogClassMask.None;

        private bool TryPrepareEarlyMapping()
        {
            if (!mappedRequested || mappedInitialized || startupSettled || !journal.EarlyMapEligible
                || clearTargets != null || System.Threading.Volatile.Read(ref pendingClear) != null) return false;
            if (!journal.TryOpenEarlyMap(out mappedBuffer, out earlyHeader, out earlyKey)) return false;
            mappedControlKeyId = journal.MappedControlKeyId;
            mappedInitialized = true;
            return true;
        }

        private BatchTransferResult TryTransferEarly(ILogRecordView record, WorkerControlContext context)
        {
            bool isError = record.Level >= LogLevel.Error;
            var group = isError ? LogClassMask.ErrorFatal : LogClassMask.Normal;
            if ((EarlyStartupClasses & group) == 0 || outcomeSequence > ulong.MaxValue - OutcomeReserve)
                return Pause(TransferPauseReason.Backpressure);
            var staging = isError ? error : normal;
            if (!staging.IsEmpty) return Pause(TransferPauseReason.Backpressure);
            int slot = -1;
            long utc = observation.UtcNow.Ticks;
            try
            {
                if (mappedBuffer.SelectSlot(isError, StorageRuntimeLimits.MinWireBlockBytes, true) < 0)
                {
                    leftInMemorySlotFull++;
                    return HoldEarlyHead(group);
                }
                if (staging.TryStage(record, earlyHeader, earlyKey, context.NowTicks, out _) != StageResult.Staged ||
                    !staging.TrySeal(earlyHeader, earlyKey, 0, journal.WriteGeneration, out _))
                    return HoldEarlyHead(group);
                int candidate = mappedBuffer.SelectSlot(isError, staging.SealedLength, true);
                if (candidate < 0)
                {
                    leftInMemoryBlockTooLarge++;
                    return HoldEarlyHead(group);
                }
                if (!journal.CanReserveEarlySlot(mappedBuffer, isError, staging.SealedLength))
                {
                    leftInMemoryQuota++;
                    return HoldEarlyHead(group);
                }
                if ((EarlyStartupClasses & group) == 0) return HoldEarlyHead(group);
                slot = candidate;
                mappedBuffer.Publish(slot, staging.SealedBytes, earlyHeader, journal.CleanupGeneration,
                    utc, Add(utc, MappedReplayTicks), staging.SealedLease.SealedDigest);
                RegisterEarlyPublication(slot, record, staging.SealedLength);
                return new BatchTransferResult(1);
            }
            catch (Exception ex) when (IsMappedFailure(ex))
            {
                if (slot < 0) return HoldEarlyHead(group);
                // A failed marker write may already be visible. Only an authenticated byte-for-byte
                // readback can transfer ownership. A confirmed empty marker leaves the input pinned.
                var checkedMarker = CheckPublication(slot, earlyHeader, utc, staging.SealedBytes);
                if (checkedMarker == MappedSealedBuffer.State.Empty) return HoldEarlyHead(group);
                if (checkedMarker == MappedSealedBuffer.State.Ready)
                {
                    RegisterEarlyPublication(slot, record, staging.SealedLength);
                    return new BatchTransferResult(1);
                }
                earlyBlocked = LogClassMask.All;
                reopenForReplay = true;
                return Failed(AdmissionReason.UncertainIo);
            }
            finally
            {
                staging.ReleaseStartupScratch();
                PublishHealth();
            }
        }

        private BatchTransferResult HoldEarlyHead(LogClassMask group)
        {
            earlyBlocked |= group;
            return Pause(TransferPauseReason.Backpressure);
        }

        private void RegisterEarlyPublication(int slot, ILogRecordView record, int bytes)
        {
            earlyTurnTaken = true;
            earlyOwners[slot] = new EarlyOwner { Owned = true, Level = record.Level, Sequence = record.Sequence };
            mappedBlocksPublished++;
            mappedBytesPublished += bytes;
        }

        private void FinishEarlyOwner(int slot, AdmissionReason reason)
        {
            if (earlyOwners == null || slot < 0 || slot >= earlyOwners.Length) return;
            ref var owner = ref earlyOwners[slot];
            if (!owner.Owned || owner.Outcome.Sequence != 0) return;
            bool committed = reason == AdmissionReason.Accepted;
            var kind = committed ? LogStorageOutcomeKind.Committed : LogStorageOutcomeKind.Dropped;
            owner.Outcome = new LogStorageOutcome(NextOutcomeSequence(), kind, reason, PreparedRecordSlot.Counts(owner.Level, 1));
            if (committed) committedCount++; else droppedCount++;
            NotifyRecordTerminal(owner.Sequence, kind, reason, null);
            if (owner.Level >= LogLevel.Error) incidentInfoObserver?.ResolveIncidentTrigger(owner.Sequence, committed);
        }

        private void FinishEarlyOwners(AdmissionReason reason)
        {
            if (earlyOwners != null)
                for (int i = 0; i < earlyOwners.Length; i++) FinishEarlyOwner(i, reason);
        }

        private bool PeekEarlyOutcome(ref LogStorageOutcome outcome, bool found)
        {
            if (earlyOwners != null)
                foreach (var owner in earlyOwners)
                    if (owner.Outcome.Sequence > 0 && (!found || owner.Outcome.Sequence < outcome.Sequence))
                    {
                        outcome = owner.Outcome;
                        found = true;
                    }
            return found;
        }

        private bool AckEarlyOutcome(ulong sequence)
        {
            if (earlyOwners != null && sequence != 0)
                for (int i = 0; i < earlyOwners.Length; i++)
                    if (earlyOwners[i].Outcome.Sequence == sequence) { earlyOwners[i] = default; return true; }
            return false;
        }
        private long mappedNextRecovery;
        private long mappedBlocksPublished, mappedBytesPublished, mappedBlocksRecovered, mappedBlocksRejected;

        // 恢复和初始化均在目录所有者的 worker 上执行；每个 tick 最多处理一个槽。
        private bool StepMappedStartup(WorkerControlContext context)
        {
            if (!mappedRequested)
                return false;
            if (mappedBuffer != null && mappedControlKeyId != journal.MappedControlKeyId)
            {
                StopMapping();
                mappedInitialized = false;
                mappedRecoverySlot = 0;
            }
            if (mappedInitialized && mappedRecoverySlot == 2)
                return false;
            if (journal.DirectoryInventoryInProgress)
            {
                journal.StepDirectoryInventory(JournalStepContext.FromWorker(context));
                return true;
            }
            try
            {
                if (reopenForReplay)
                {
                    reopenForReplay = false;
                    mappedBuffer?.Dispose();
                    mappedBuffer = null;
                    mappedInitialized = false;
                }
                if (!mappedInitialized)
                {
                    mappedInitialized = true;
                    mappedBuffer = journal.OpenMappedSealedBuffer();
                    if (mappedBuffer == null)
                    {
                        FinishEarlyOwners(AdmissionReason.UncertainIo);
                        mappedRecoverySlot = 2;
                    }
                    else
                    {
                        mappedControlKeyId = journal.MappedControlKeyId;
                    }
                    return true;
                }

                if (context.NowTicks < mappedNextRecovery)
                    return true;
                int slot = mappedBuffer.NextReplaySlot();
                if (slot < 0)
                {
                    if (!mappedBuffer.IsV2 && journal.TryRemoveDrainedLegacy(mappedBuffer))
                    {
                        mappedBuffer = null;
                        mappedInitialized = false;
                    }
                    else mappedRecoverySlot = 2;
                    earlyHeader = null;
                    earlyKey = null;
                    return true;
                }
                var result = JournalAppendResult.NotReady;
                bool trusted = CanUseMappedTime();
                var state = trusted
                    ? mappedBuffer.Read(slot, journal.CurrentHeader, journal.CleanupGeneration, observation.UtcNow.Ticks,
                        (wire, offset) => journal.RecoverMappedAppend(wire, offset, mappedBuffer, slot, rate, context.NowTicks),
                        out result)
                    : MappedSealedBuffer.State.Stale;

                if (state == MappedSealedBuffer.State.Ready &&
                    (result == JournalAppendResult.IoFailed || result == JournalAppendResult.DirectoryLimit ||
                     result == JournalAppendResult.Uncertain || result == JournalAppendResult.NotReady))
                {
                    long now = context.NowTicks;
                    long retry = result == JournalAppendResult.NotReady
                        ? rate.NextAvailableTicks(MappedSealedBuffer.IsErrorSlot(slot), mappedBuffer.SlotLength(slot), now)
                        : now;
                    if (retry > now) mappedNextRecovery = retry;
                    else if (mappedRecoveryRetries < MappedMaxBackoffShift)
                        mappedNextRecovery = Add(now, MappedRetryTicks << mappedRecoveryRetries++);
                    else
                    {
                        // Keep the durable candidate for another directory-owner session. A
                        // persistent per-class denial must not prevent ordinary Ready admission.
                        StopMapping();
                    }
                    return true;
                }

                if (state != MappedSealedBuffer.State.Empty && mappedBuffer.HasSlot(slot))
                {
                    bool committed = result == JournalAppendResult.Committed;
                    mappedBuffer.Retire(slot, durable: !committed);
                    FinishEarlyOwner(slot, committed ? AdmissionReason.Accepted : AdmissionReason.UncertainIo);
                    if (committed) mappedBlocksRecovered++;
                    else mappedBlocksRejected++;
                }

                mappedRecoveryRetries = 0;
                mappedNextRecovery = 0;
                return true;
            }
            catch (Exception ex) when (IsMappedFailure(ex))
            {
                StopMapping();
                return true;
            }
        }

        private bool CanUseMappedTime() => journal.CurrentHeader != null
            && journal.TimeDecision.IsConfirmed && !journal.TimeDecision.RequiresConfirmation
            && observation.UtcNow.Ticks / TimeSpan.TicksPerDay == journal.CurrentHeader.DayId;

        private MappedSealedBuffer.State CheckPublication(int slot, VerifiedFileHeader header, long utc, ArraySegment<byte> expected)
        {
            try
            {
                mappedBuffer.Transition?.Invoke("readback");
                var state = mappedBuffer.Read(slot, header, journal.CleanupGeneration, utc,
                    (wire, offset) => wire.SequenceEqual(expected.AsSpan()) ? JournalAppendResult.Committed : JournalAppendResult.InvalidBlock,
                    out var verified);
                return state == MappedSealedBuffer.State.Ready && verified != JournalAppendResult.Committed
                    ? MappedSealedBuffer.State.Invalid : state;
            }
            catch (Exception ex) when (IsMappedFailure(ex))
            {
                return MappedSealedBuffer.State.Invalid;
            }
        }

        private void PublishMapped(BoundedBlockStaging staging, bool isError)
        {
            var group = isError ? LogClassMask.ErrorFatal : LogClassMask.Normal;
            if (mappedBuffer == null || (quarantinedLiveClasses & group) != 0 || !CanUseMappedTime()) return;
            long utc = observation.UtcNow.Ticks;
            try
            {
                mappedBuffer.Publish(isError, staging.SealedBytes, journal.CurrentHeader,
                    journal.CleanupGeneration, utc, Add(utc, MappedReplayTicks), staging.SealedLease.SealedDigest);
            }
            catch (Exception ex) when (IsMappedFailure(ex))
            {
                var state = CheckPublication(isError ? 5 : 4, journal.CurrentHeader, utc, staging.SealedBytes);
                if (state == MappedSealedBuffer.State.Empty) return;
                if (state != MappedSealedBuffer.State.Ready)
                {
                    // This class's marker might be durable. Detach its memory owner exactly once
                    // and leave the other class's live publication and binding intact.
                    quarantinedLiveClasses |= group;
                    Publish(staging, AdmissionReason.UncertainIo);
                    return;
                }
            }
            mappedBlocksPublished++;
            mappedBytesPublished += staging.SealedLength;
            if (isError) mappedError = true;
            else mappedNormal = true;
        }

        private void QuarantineLive(bool isError)
        {
            quarantinedLiveClasses |= isError ? LogClassMask.ErrorFatal : LogClassMask.Normal;
            if (isError) mappedError = false;
            else mappedNormal = false;
        }

        private JournalAppendResult AppendMappedOrMemory(BoundedBlockStaging staging, bool isError)
        {
            if (mappedBuffer == null || !(isError ? mappedError : mappedNormal))
                return journal.TryAppend(staging.SealedLease);
            try
            {
                if (CanUseMappedTime())
                    return mappedBuffer.AppendLive(isError, journal, staging.SealedLease);
                if (!RetireMapped(staging, false))
                    return JournalAppendResult.Uncertain;
                return journal.TryAppend(staging.SealedLease);
            }
            catch (Exception ex) when (IsMappedFailure(ex))
            {
                QuarantineLive(isError);
                return JournalAppendResult.Uncertain;
            }
        }

        private bool RetireMapped(BoundedBlockStaging staging, bool committed, bool uncertain = false)
        {
            bool isError = ReferenceEquals(staging, error);
            if (mappedBuffer == null || !(isError ? mappedError : mappedNormal))
                return true;
            if (uncertain)
            {
                // 保留已绑定偏移的密文，交给重启后的日文件恢复重新判定。
                QuarantineLive(isError);
                return true;
            }
            try
            {
                mappedBuffer.Retire(isError, durable: !committed);
                if (isError) mappedError = false;
                else mappedNormal = false;
                return true;
            }
            catch (Exception ex) when (IsMappedFailure(ex))
            {
                // 未确认退休时，不把候选报告成确定丢弃，也不重新追加同一记忆块。
                QuarantineLive(isError);
                return committed;
            }
        }

        private void StopMapping()
        {
            FinishEarlyOwners(clearTargets != null && earlyHeader != null && clearTargets.Contains(earlyHeader.DayId)
                ? AdmissionReason.Cleared : AdmissionReason.UncertainIo);
            earlyHeader = null;
            earlyKey = null;
            reopenForReplay = false;
            var buffer = mappedBuffer;
            mappedBuffer = null;
            mappedControlKeyId = null;
            mappedInitialized = true;
            mappedRecoverySlot = 2;
            mappedRecoveryRetries = 0;
            mappedNextRecovery = 0;
            mappedNormal = mappedError = false;
            quarantinedLiveClasses = LogClassMask.None;
            buffer?.Dispose();
        }

        private static bool IsMappedFailure(Exception ex) => ex is IOException
            || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is CryptographicException
            || ex is InvalidDataException || ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is TypeLoadException;
    }
}

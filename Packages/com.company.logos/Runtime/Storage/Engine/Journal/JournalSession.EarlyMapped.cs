using System;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;

namespace Logos.Storage
{
    public sealed partial class JournalSession
    {
        internal bool EarlyMappingRequested { get; set; }
        private int earlyCursor;
        private bool inventoryComplete, inventoryRejected, earlyOpened, earlyMissing;
        private long earlyDay, earlyCleanup, earlyNormal, earlyError;
        private long earlyDirectoryActual, earlyDirectoryNormal, earlyDirectoryError;
        private FrozenStorageOptions earlyLimits;
        private JournalDayState earlyToday;
        private KeyMaterial earlyKey;
        private VerifiedFileHeader earlyHeader;

        // 先核实状态行和物理占用，历史密文的逐块认证仍由原恢复流程完成。
        private bool StepEarlyInventory(JournalStepContext context)
        {
            if (!EarlyMappingRequested || !initialRecovery || inventoryComplete || inventoryRejected)
                return false;
            try
            {
                if (earlyCursor == 0)
                {
                    earlyDay = requestedDay;
                    earlyCleanup = CleanupGeneration;
                }
                if (!EarlyAuthorityValid || store.RequiresGlobalRepair
                    || files.Exists(Path.Combine(directory, MappedSealedBuffer.FileName)))
                    return RejectInventory();
                if (earlyCursor < 1024)
                {
                    int count = Math.Min(64, 1024 - earlyCursor);
                    store.ReadDayPage(earlyCursor, count, scratch);
                    for (int i = 0; i < count; i++)
                    {
                        int index = earlyCursor++;
                        int end = (i + 1) * 1024;
                        for (int offset = i * 1024; offset < end; offset += Vector<byte>.Count)
                        {
                            if (new Vector<byte>(scratch, offset) == Vector<byte>.Zero) continue;
                            var row = store.ReadDay(index, out _);
                            if (!TrustEarlyRow(index, row)) return RejectInventory();
                            break;
                        }
                        if (context.ShouldYield || context.StopRequested) break;
                    }
                    return true;
                }
                directoryQuota.Step(context);
                if (!directoryQuota.IsReady)
                    return directoryQuota.InventoryInProgress || RejectInventory();
                if (!directoryQuota.AllowsEarlyInventory) return RejectInventory();
                earlyLimits = earlyDay == global.HighestDay ? DeriveEffectiveOptions() : configured;
                earlyDirectoryActual = directoryQuota.ActualBytes;
                earlyDirectoryNormal = checked(directoryQuota.NormalBytes + directoryQuota.UnknownBytes + directoryQuota.UploadBytes);
                earlyDirectoryError = checked(directoryQuota.ErrorBytes + directoryQuota.UnknownBytes);
                earlyMissing = !files.Exists(DayPath(earlyDay));
                if (earlyToday == null && (!earlyMissing || earlyDay == global.HighestDay)) return RejectInventory();
                inventoryComplete = true;
                directoryQuota.RestartScan();
                return true;
            }
            catch (Exception ex) when (IsEarlyFailure(ex))
            {
                return RejectInventory();
            }
        }

        private bool RejectInventory()
        {
            inventoryRejected = true;
            directoryQuota.RestartScan();
            return false;
        }

        private bool TrustEarlyRow(int index, JournalDayState row)
        {
            if (row == null || store.LastDayRequiresRepair || row.DayId % 1024 != index
                || row.DayId > global.HighestDay || row.CleanupGeneration > earlyCleanup
                || !Wire.Equal(row.DirectoryId, global.DirectoryId)) return false;
            bool todaySlot = index == earlyDay % 1024;
            if (todaySlot && (row.DayId != earlyDay || row.Tombstone)) return false;
            string path = DayPath(row.DayId);
            bool exists = files.Exists(path);
            if (row.Tombstone) return row.DeletionPhase == 2 && !exists;
            if (exists != row.Exists) return false;
            long physical = 0;
            if (exists)
            {
                var info = files.GetEntryInfo(path);
                if (!info.IsRegularFile || info.Length < row.CommittedEnd) return false;
                physical = info.Length;
            }
            if (row.NormalBytes < 0 || row.ErrorBytes < 0
                || checked(row.NormalBytes + row.ErrorBytes) != row.CommittedEnd || physical < row.CommittedEnd)
                return false;
            // 仅接受物理尾部位于已认证意图边界内的行。尾部仍按未知占用计费，
            // 正式恢复必须校验密文后才能结算意图并重放早写槽。
            if (row.Intent != null)
            {
                var intent = row.Intent;
                if (!exists || row.CommittedEnd < StorageRuntimeLimits.FileHeaderBytes
                    || intent.DayId != row.DayId || intent.CleanupGeneration != row.CleanupGeneration
                    || intent.Start != row.CommittedEnd || intent.PreviousCommittedEnd != intent.Start
                    || intent.ExpectedEnd <= intent.Start || physical > intent.ExpectedEnd)
                    return false;
                long length = intent.ExpectedEnd - intent.Start;
                if (length < BlockCodec.MinPhysicalWireBlockBytes || length > StorageRuntimeLimits.MaxWireBlockBytes)
                    return false;
            }
            directoryQuota.ClassifyDay(row.DayId, row.NormalBytes, row.ErrorBytes);
            if (todaySlot)
            {
                earlyToday = row;
                earlyNormal = checked(row.NormalBytes + (physical - row.CommittedEnd));
                earlyError = checked(row.ErrorBytes + (physical - row.CommittedEnd));
            }
            return true;
        }

        private bool EarlyAuthorityValid => Status == JournalStatus.Recovering && initialRecovery
            && earlyDay == requestedDay && requestedDay >= global.HighestDay && earlyCleanup == CleanupGeneration
            && TimeDecision.IsConfirmed && !TimeDecision.RequiresConfirmation && !Clear.IsActive;

        internal bool EarlyMapEligible => inventoryComplete && !earlyOpened && EarlyAuthorityValid;
        internal bool TryOpenEarlyMap(out MappedSealedBuffer map, out VerifiedFileHeader header, out KeyMaterial key)
        {
            map = null;
            header = null;
            key = null;
            CheckThread();
            if (!EarlyMapEligible || !VerifyEarlyOwner()) return false;
            earlyOpened = true;
            string path = Path.Combine(lease.CanonicalPath, MappedSealedBuffer.V2FileName);
            try
            {
                bool exists = files.Exists(path);
                if (exists && !files.GetEntryInfo(path).IsRegularFile) return false;
                if (!exists)
                {
                    int n = MappedSealedBuffer.V2FileBytes;
                    earlyDirectoryActual = checked(earlyDirectoryActual + n);
                    earlyDirectoryNormal = checked(earlyDirectoryNormal + n);
                    earlyDirectoryError = checked(earlyDirectoryError + n);
                    if (!EarlyFits(0, 0)) return false;
                }
                if (!earlyMissing) earlyKey = JournalIo.Acquire(keys, earlyToday.DataKeyId);
                if (!earlyMissing)
                {
                    using (var stream = files.Open(DayPath(earlyDay), FileMode.Open, FileAccess.Read))
                    {
                        var bytes = new byte[StorageRuntimeLimits.FileHeaderBytes];
                        JournalIo.ReadExactly(stream, bytes, 0, bytes.Length);
                        earlyHeader = FileHeaderCodec.Verify(bytes, earlyKey);
                    }
                    if (!Wire.Equal(earlyToday.HeaderHash, earlyHeader.Hash)
                        || !HeaderMatchesDay(earlyHeader)) return false;
                }
                map = MappedSealedBuffer.OpenV2(path, !exists, controlKey);
                if (earlyMissing)
                {
                    var pendingId = map.ReadPendingKeyId(earlyDay, earlyCleanup, global.DirectoryId);
                    earlyKey = JournalIo.Acquire(keys, pendingId);
                    earlyHeader = map.ReadPendingHeader(earlyDay, earlyCleanup, global.DirectoryId, earlyKey);
                    if (earlyHeader == null)
                    {
                        if (map.NextReplaySlot() >= 0) { map.Dispose(); map = null; return false; }
                        earlyHeader = FileHeaderCodec.Create(earlyDay, earlyLimits.MaxDailyFileBytes,
                            earlyLimits.ErrorFatalReservedBytesPerDay, global.PolicyVersion, global.DirectoryId, earlyKey);
                        map.WritePendingHeader(earlyHeader, earlyCleanup);
                    }
                    if (!HeaderMatchesDay(earlyHeader)) { map.Dispose(); map = null; return false; }
                }
                header = earlyHeader;
                key = earlyKey;
                return true;
            }
            catch (Exception ex) when (IsEarlyFailure(ex))
            {
                map?.Dispose();
                map = null;
                return false;
            }
        }

        private bool HeaderMatchesDay(VerifiedFileHeader h) => h.DayId == earlyDay
            && h.MaxDailyFileBytes == earlyLimits.MaxDailyFileBytes
            && h.ErrorFatalReservedBytesPerDay == earlyLimits.ErrorFatalReservedBytesPerDay
            && h.PolicyVersion == global.PolicyVersion && Wire.Equal(h.DirectoryId, global.DirectoryId);

        private KeyMaterial AcquireNewDayKey()
        {
            if (!EarlyMappingRequested) return JournalIo.Acquire(keys, null);
            if (earlyHeader != null && earlyMissing && earlyDay == current.DayId && earlyCleanup == CleanupGeneration)
                return JournalIo.Acquire(keys, earlyHeader.KeyId);
            VerifyOwner();
            string path = Path.Combine(lease.CanonicalPath, MappedSealedBuffer.V2FileName);
            string id = null;
            if (files.Exists(path) && files.GetEntryInfo(path).IsRegularFile)
            {
                try
                {
                    using (var map = MappedSealedBuffer.OpenV2(path, false, controlKey))
                        id = map.ReadPendingKeyId(current.DayId, CleanupGeneration, global.DirectoryId);
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException) { }
            }
            return JournalIo.Acquire(keys, id);
        }

        private VerifiedFileHeader ReusableStartupHeader()
        {
            if (!EarlyMappingRequested) return null;
            if (earlyHeader != null && earlyMissing && earlyDay == current.DayId
                && earlyCleanup == CleanupGeneration && earlyHeader.KeyId == dataKey.KeyId && HeaderMatchesDay(earlyHeader))
                return FileHeaderCodec.Verify(earlyHeader.CopyBytes(), dataKey);
            // 即使本次冷启动未获准早写，已发布的待建头仍可能属于之前的进程。
            // 只读回当前目录、日期及清理代次共同认证过的头。此路径不能创建新映射。
            VerifyOwner();
            string path = Path.Combine(lease.CanonicalPath, MappedSealedBuffer.V2FileName);
            try
            {
                if (!files.Exists(path) || !files.GetEntryInfo(path).IsRegularFile) return null;
                using (var map = MappedSealedBuffer.OpenV2(path, false, controlKey))
                {
                    var header = map.ReadPendingHeader(current.DayId, CleanupGeneration, global.DirectoryId, dataKey);
                    return header != null && header.PolicyVersion == current.PolicyVersion
                        && header.MaxDailyFileBytes == current.FileLimit
                        && header.ErrorFatalReservedBytesPerDay == current.ErrorLimit ? header : null;
                }
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException) { return null; }
        }

        internal bool CanReserveEarlySlot(MappedSealedBuffer map, bool error, int length)
        {
            CheckThread();
            if (!VerifyEarlyOwner()) return false;
            if (length <= 0 || !EarlyAuthorityValid || !inventoryComplete || map == null || !map.IsV2) return false;
            long n = error ? 0 : length, e = error ? length : 0;
            for (int i = 0; i < 6; i++)
            {
                if (!map.HasSlot(i)) continue;
                int bytes = map.SlotLength(i);
                if (bytes <= 0 || bytes > StorageRuntimeLimits.MaxWireBlockBytes) return false;
                if (MappedSealedBuffer.IsErrorSlot(i)) e += bytes; else n += bytes;
            }
            return EarlyFits(n, e);
        }

        private bool VerifyEarlyOwner()
        {
            try { VerifyOwner(); return true; }
            catch (JournalBlockedException ex)
            {
                Block(ex.Reason);
                return false;
            }
        }

        private bool EarlyFits(long n, long e)
        {
            n += earlyMissing ? StorageRuntimeLimits.FileHeaderBytes : 0;
            return earlyNormal <= earlyLimits.MaxDailyFileBytes - earlyLimits.ErrorFatalReservedBytesPerDay - n
                && earlyError <= earlyLimits.ErrorFatalReservedBytesPerDay - e
                && earlyDirectoryActual <= earlyLimits.MaxDirectoryBytes - n - e
                && earlyDirectoryNormal <= earlyLimits.DirectoryNormalBytes - n
                && earlyDirectoryError <= earlyLimits.DirectoryErrorBytes - e;
        }

        internal bool TryRemoveDrainedLegacy(MappedSealedBuffer map)
        {
            CheckThread();
            VerifyOwner();
            if (map == null || map.IsV2 || map.HasSlot(false) || map.HasSlot(true)) return false;
            map.Dispose();
            files.DeleteFile(Path.Combine(lease.CanonicalPath, MappedSealedBuffer.FileName));
            directoryQuota.RestartScan();
            return true;
        }

        private static bool IsEarlyFailure(Exception ex) => ex is IOException || ex is InvalidDataException
            || ex is UnauthorizedAccessException || ex is CryptographicException || ex is StorageFormatException
            || ex is JournalBlockedException || ex is NotSupportedException || ex is OverflowException;
    }
}

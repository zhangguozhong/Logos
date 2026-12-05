using System;
using System.Collections.Generic;
using System.Text;

namespace Logos.Storage
{
    /// <summary>工作线程独占的固定白名单编码器。不跨调用保留记录或借用批次。</summary>
    public sealed partial class RecordCodec : IDisposable
    {
        private readonly int maxMessage,
            maxStack,
            coreByteLimit;
        private readonly char[] sanitized;
        private readonly ILogTextSanitizer sanitizer;
        private bool disposed;
        private static readonly Encoding WriteUtf8 = new UTF8Encoding(false, false),
            ReadUtf8 = new UTF8Encoding(false, true);
        public int MaximumEncodedSingleRecordBytes
        {
            get;
        }
#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
        internal bool ExactPreflightForBenchmark { get; set; }
        internal bool LegacyTransferForBenchmark { get; set; }
#else
        private const bool ExactPreflightForBenchmark = false;
        private const bool LegacyTransferForBenchmark = false;
#endif
        internal bool SupportsIncidentPrefixes => sanitizer is CredentialTextSanitizer;
        public int WorkspaceBytes => sanitized.Length * sizeof(char);

        public RecordCodec(LoggingOptions options, ILogTextSanitizer sanitizer = null)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            options.Validate();
            maxMessage = options.MaxMessageChars;
            maxStack = options.MaxStackChars;
            coreByteLimit = options.EffectiveRecordByteLimit;
            int maxTextUnits = Math.Min(
                checked(maxMessage + maxStack),
                (coreByteLimit - LoggingOptions.FixedRecordBytes) / 2
            );
            // 元数据也占同一 UTF-16 预算，其 wire/cost 比不超过文本的 3/2，原最坏上界仍覆盖 trailer。
            MaximumEncodedSingleRecordBytes = checked(
                4 + 72 + 6 * LogRecord.MaxIdLength * 3 + 3 * maxTextUnits
            );
            if (MaximumEncodedSingleRecordBytes > 65536)
                throw new ArgumentException(
                    "UTF8 worst case of legal Core records must fit a 64 KiB block.",
                    nameof(options)
                );
            this.sanitizer = sanitizer ?? new CredentialTextSanitizer();
            sanitized = new char[Math.Max(maxMessage, maxStack)];
        }

        /// <summary>向调用者暂存区写入一条带长度前缀的记录；正文 schema 和数量前缀另占 4 字节。</summary>
        public bool TryEncode(
            LogRecord record,
            byte[] destination,
            int offset,
            int capacity,
            out int written,
            out RecordEncodeFailure failure
        )
        => TryEncodeCore(record, destination, offset, capacity, out written, out failure, false);

        internal bool TryEncodeView(ILogRecordView record, byte[] destination, int offset, int capacity,
            out int written, out RecordEncodeFailure failure)
            => TryEncodeCore(record, destination, offset, capacity, out written, out failure, false);

        internal bool TryEncodeSanitized(ILogRecordView record, byte[] destination, int offset, int capacity,
            out int written, out RecordEncodeFailure failure)
            => TryEncodeCore(record, destination, offset, capacity, out written, out failure, true);

        private bool TryEncodeCore(ILogRecordView record, byte[] destination, int offset, int capacity,
            out int written, out RecordEncodeFailure failure, bool alreadySanitized)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(RecordCodec));
            written = 0;
            failure = RecordEncodeFailure.InvalidRecord;
            if (record == null)
                return false;
            if (
                destination == null
                || offset < 0
                || capacity < 0
                || offset > destination.Length - capacity
            )
                throw new ArgumentException("Invalid destination slice.");
            if (
                record.MessageLength > maxMessage
                || record.Stack.Length > maxStack
                || RecordMemoryCost.Estimate(record.MessageLength, record.Stack.Length, record.DiagnosticMetadata) > coreByteLimit
            )
            {
                failure = RecordEncodeFailure.RecordTooLarge;
                return false;
            }
            // UTF-8 每个 UTF-16 单元最多三个字节，脱敏器也不能扩长。六个标识均在构造时限长。
            // 上界能放下时直接编码；小切片和接近协议上限的记录仍按原规则检查，失败前不触碰目标区。
            string idText = record.GetIdForEncoding(out bool appendSequence);
            int digits = appendSequence ? DecimalDigits(record.Sequence) : 0;
            int diagnosticBytes = DiagnosticSize(record.DiagnosticMetadata);
            int upperBound = 72 + diagnosticBytes + 3 * (3 * LogRecord.MaxIdLength + 3 * LogContext.MaxIdLength
                + record.MessageLength + record.Stack.Length);
            if (ExactPreflightForBenchmark || upperBound > capacity || upperBound > 65532)
            {
                int required =
                    72
                    + WriteUtf8.GetByteCount(record.SourceId)
                    + WriteUtf8.GetByteCount(record.EventTypeId)
                    + WriteUtf8.GetByteCount(idText) + digits
                    + ((historical || alreadySanitized) ? WriteUtf8.GetByteCount(record.MessageSpan) : 3 * record.MessageLength)
                    + ((historical || alreadySanitized) ? WriteUtf8.GetByteCount(record.Stack) : 3 * record.Stack.Length)
                    + WriteUtf8.GetByteCount(record.Context.AppSessionId)
                    + WriteUtf8.GetByteCount(record.Context.UnityInstanceId)
                    + WriteUtf8.GetByteCount(record.Context.UnityVisitId)
                    + diagnosticBytes;
                if (required > 65532 || required > capacity)
                {
                    failure = RecordEncodeFailure.DestinationTooSmall;
                    return false;
                }
            }
            int at = offset;
            try
            {
                Wire.Put32(destination, at, 0);
                at += 4;
                destination[at++] = (byte)record.Level;
                destination[at++] = (byte)(
                    (record.MessageTruncated ? 1 : 0) | (record.StackTruncated ? 2 : 0)
                );
                Wire.Put16(destination, at, 0);
                at += 2;
                Wire.Put64(destination, at, record.Sequence);
                at += 8;
                Wire.Put64(destination, at, record.UtcTimestamp.Ticks);
                at += 8;
                Wire.Put64(destination, at, record.MonotonicTimestamp);
                at += 8;
                Wire.Put64(destination, at, record.Context.IdentityContextVersion);
                at += 8;
                WriteText(record.SourceId, destination, ref at, LegacyTransferForBenchmark);
                WriteText(record.EventTypeId, destination, ref at, LegacyTransferForBenchmark);
                if (appendSequence)
                    WriteAutomaticId(idText, record.Sequence, digits, destination, ref at);
                else
                    WriteText(idText, destination, ref at, LegacyTransferForBenchmark);
                if (historical || alreadySanitized)
                {
                    if (record.HasBorrowedText)
                    {
                        int n = WriteUtf8.GetBytes(record.MessageSpan, destination.AsSpan(at + 4));
                        Wire.Put32(destination, at, (uint)n);
                        at += 4 + n;
                    }
                    else
                        WriteText(record.Message, destination, ref at, LegacyTransferForBenchmark);
                    WriteText(record.Stack, destination, ref at, LegacyTransferForBenchmark);
                }
                else if (
                    !WriteSanitized(null, destination, ref at, record)
                    || !WriteSanitized(record.Stack, destination, ref at)
                )
                {
                    failure = RecordEncodeFailure.SanitizeFailed;
                    Array.Clear(destination, offset, at - offset);
                    return false;
                }
                WriteText(record.Context.AppSessionId, destination, ref at, LegacyTransferForBenchmark);
                WriteText(record.Context.UnityInstanceId, destination, ref at, LegacyTransferForBenchmark);
                WriteText(record.Context.UnityVisitId, destination, ref at, LegacyTransferForBenchmark);
                WriteDiagnostic(record.DiagnosticMetadata, destination, ref at);
                Wire.Put32(destination, offset, (uint)(at - offset - 4));
                written = at - offset;
                failure = RecordEncodeFailure.None;
                return true;
            }
            finally
            {
                Array.Clear(sanitized, 0, sanitized.Length);
            }
        }

        // 先把文本交给脱敏器，再把允许写出的字符编码到目标区间；脱敏失败会使整条记录编码失败。
        private bool WriteSanitized(string input, byte[] destination, ref int at, ILogRecordView messageRecord = null)
        {
            int n;
            try
            {
                bool ok;
                int length;
                if (messageRecord != null && messageRecord.HasBorrowedText && sanitizer is CredentialTextSanitizer builtin)
                {
                    var text = messageRecord.MessageSpan;
                    length = text.Length;
                    ok = builtin.TrySanitize(text, sanitized, length, out n);
                }
                else
                {
                    input = messageRecord == null ? input : messageRecord.Message;
                    length = input.Length;
                    ok = sanitizer.TrySanitize(input, sanitized, length, out n);
                }
                if (!ok || n < 0 || n > length)
                    return false;
            }
            catch (Exception)
            {
                return false;
            }
#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
            if (LegacyTransferForBenchmark)
            {
                int bytes = WriteUtf8.GetByteCount(sanitized, 0, n);
                Wire.Put32(destination, at, (uint)bytes);
                at += 4;
                at += WriteUtf8.GetBytes(sanitized, 0, n, destination, at);
            }
            else
#endif
            {
                int written = WriteUtf8.GetBytes(sanitized, 0, n, destination, at + 4);
                Wire.Put32(destination, at, (uint)written);
                at += 4 + written;
            }
            Array.Clear(sanitized, 0, n);
            return true;
        }

        private static int DecimalDigits(long value)
        {
            int digits = 1;
            while (value >= 10)
            {
                value /= 10;
                digits++;
            }
            return digits;
        }

        // 序号由 LogRecord 保证非负。前缀沿用同一个 UTF-8 编码器，十进制后缀直接填入目标切片。
        private static void WriteAutomaticId(string prefix, long sequence, int digits, byte[] destination, ref int at)
        {
            int prefixBytes = WriteUtf8.GetBytes(prefix, 0, prefix.Length, destination, at + 4);
            int length = prefixBytes + digits;
            Wire.Put32(destination, at, (uint)length);
            at += 4 + length;
            int cursor = at;
            do
            {
                destination[--cursor] = (byte)('0' + sequence % 10);
                sequence /= 10;
            } while (sequence != 0);
        }

        // 容量已由调用方校验。先写 UTF-8 正文，再用编码器返回值回填长度，避免字段被再次扫描。
        private static void WriteText(string text, byte[] destination, ref int at, bool legacy = false)
        {
#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
            if (legacy)
            {
                int bytes = WriteUtf8.GetByteCount(text);
                Wire.Put32(destination, at, (uint)bytes);
                at += 4;
                at += WriteUtf8.GetBytes(text, 0, text.Length, destination, at);
                return;
            }
#endif
            int written = WriteUtf8.GetBytes(text, 0, text.Length, destination, at + 4);
            Wire.Put32(destination, at, (uint)written);
            at += 4 + written;
        }

        internal static void WriteBlockContext(LogContext context, byte[] destination)
        {
            int at = 4;
            WriteText(context.DiagnosticUserId ?? "", destination, ref at);
            var device = context.Device;
            Wire.Put16(destination, at, (ushort)(device == null ? 0 : 1));
            at += 2;
            if (device == null)
                return;
            WriteText(device.Platform, destination, ref at);
            WriteText(device.Model, destination, ref at);
            WriteText(device.OperatingSystem, destination, ref at);
            WriteText(device.AppVersion, destination, ref at);
            WriteText(device.UnityVersion, destination, ref at);
        }

        // 仅供测试便利。生产路径将 TryEncode 结果直接追加到预分配的类别槽位。
        internal byte[] Encode(IReadOnlyList<LogRecord> records)
        {
            if (records == null || records.Count < 1 || records.Count > 256)
                throw new StorageFormatException();
            byte[] buffer = new byte[65536];
            try
            {
                Wire.Put16(buffer, 0, 1);
                Wire.Put16(buffer, 2, (ushort)records.Count);
                int at = 4;
                foreach (var record in records)
                {
                    if (record.DiagnosticMetadata != null)
                        Wire.Put16(buffer, 0, 2);
                    int n;
                    RecordEncodeFailure reason;
                    if (!TryEncode(record, buffer, at, buffer.Length - at, out n, out reason))
                    {
                        if (reason == RecordEncodeFailure.SanitizeFailed)
                            throw new SanitizeFailedException();
                        throw new StorageFormatException();
                    }
                    at += n;
                }
                return Wire.Slice(buffer, 0, at);
            }
            finally
            {
                Wire.Clear(buffer);
            }
        }

        public LogRecord[] Decode(byte[] body) => Decode(body, 0, body?.Length ?? 0);

        public LogRecord[] Decode(byte[] body, int offset, int length)
        {
            return ParseRecords(body, offset, length, default, out _);
        }

        internal BlockMetadata VerifyRecords(byte[] body, int length, BlockCodec.VerifiedDecode verified)
        {
            ParseRecords(body, 0, length, verified, out var metadata);
            return metadata;
        }

        private LogRecord[] ParseRecords(byte[] body, int offset, int length, BlockCodec.VerifiedDecode verified, out BlockMetadata metadata)
        {
            metadata = null;
            if (disposed)
                throw new ObjectDisposedException(nameof(RecordCodec));
            if (
                body == null
                || offset < 0
                || length < 79
                || length > 65536
                || offset > body.Length - length
            )
                throw new StorageFormatException();
            try
            {
                int at = offset,
                    end = offset + length;
                int schema = Wire.U16(body, at);
                if (schema < 1 || schema > 3)
                    throw new StorageFormatException();
                int count = Wire.U16(body, at + 2);
                at += 4;
                if (count < 1 || count > 256 || count > (length - 4) / 75)
                    throw new StorageFormatException();
                string user = null;
                LogDeviceSnapshot device = null;
                if (schema == 3)
                {
                    user = ReadText(body, ref at, 128, end);
                    if (user.Length == 0)
                        user = null;
                    if (end - at < 2)
                        throw new StorageFormatException();
                    int present = Wire.U16(body, at);
                    at += 2;
                    if (present > 1 || (present == 0 && user == null))
                        throw new StorageFormatException();
                    if (present == 1)
                        device = new LogDeviceSnapshot(ReadDeviceField(body, ref at, end), ReadDeviceField(body, ref at, end),
                            ReadDeviceField(body, ref at, end), ReadDeviceField(body, ref at, end), ReadDeviceField(body, ref at, end));
                }
                var records = !verified.Present ? new LogRecord[count] : Array.Empty<LogRecord>();
                int firstContextStart = 0, firstContextLength = 0;
                for (int i = 0; i < count; i++)
                {
                    if (end - at < 4)
                        throw new StorageFormatException();
                    uint recordLength = Wire.U32(body, at);
                    at += 4;
                    if (recordLength < 71 || recordLength > end - at)
                        throw new StorageFormatException();
                    int recordEnd = at + (int)recordLength;
                    byte level = body[at++],
                        flags = body[at++];
                    if (level > 5 || flags > 3 || Wire.U16(body, at) != 0)
                        throw new StorageFormatException();
                    at += 2;
                    long sequence = Wire.I64(body, at);
                    at += 8;
                    long utc = Wire.I64(body, at);
                    at += 8;
                    long mono = Wire.I64(body, at);
                    at += 8;
                    long version = Wire.I64(body, at);
                    at += 8;
                    if (verified.Present)
                    {
                        if (sequence < 0 || mono < 0 || version < 0 || utc < 0 || utc > DateTime.MaxValue.Ticks)
                            throw new StorageFormatException();
                        SkipText(body, ref at, 128, recordEnd, true);
                        SkipText(body, ref at, 128, recordEnd, false);
                        int idAt = at;
                        SkipText(body, ref at, 128, recordEnd, true);
                        SkipText(body, ref at, LogRecord.MaxMessageLength, recordEnd, false);
                        SkipText(body, ref at, LogRecord.MaxStackLength, recordEnd, false);
                        if (metadata == null)
                        {
                            firstContextStart = at;
                            var context = new LogContext(ReadText(body, ref at, 128, recordEnd),
                                ReadText(body, ref at, 128, recordEnd), ReadText(body, ref at, 128, recordEnd),
                                version, user, device);
                            firstContextLength = at - firstContextStart;
                            metadata = verified.First(context, (LogLevel)level, utc, sequence);
                        }
                        else
                        {
                            // 首条上下文已经严格解码。连同长度前缀比较，避免不同字段拼接后误判相等。
                            if (metadata.IdentityContextVersion != version || metadata.IsErrorClass != (level >= (byte)LogLevel.Error)
                                || firstContextLength > recordEnd - at
                                || !body.AsSpan(at, firstContextLength).SequenceEqual(body.AsSpan(firstContextStart, firstContextLength)))
                                throw new StorageFormatException();
                            at += firstContextLength;
                            metadata.RecordCount++;
                            metadata.MinimumUtcTicks = Math.Min(metadata.MinimumUtcTicks, utc);
                            metadata.MaximumUtcTicks = Math.Max(metadata.MaximumUtcTicks, utc);
                            metadata.MinimumSequence = Math.Min(metadata.MinimumSequence, sequence);
                            metadata.MaximumSequence = Math.Max(metadata.MaximumSequence, sequence);
                        }
                        if (schema >= 2 && at < recordEnd)
                        {
                            var tail = ReadDiagnostic(body, ref at, recordEnd, user, device);
                            tail.ValidateContainer((LogLevel)level, metadata.Context, ReadText(body, ref idAt, 128, recordEnd));
                        }
                        if (at != recordEnd) throw new StorageFormatException();
                        continue;
                    }
                    string source = ReadText(body, ref at, 128, recordEnd),
                        ev = ReadText(body, ref at, 128, recordEnd),
                        id = ReadText(body, ref at, 128, recordEnd),
                        message = ReadText(body, ref at, LogRecord.MaxMessageLength, recordEnd),
                        stack = ReadText(body, ref at, LogRecord.MaxStackLength, recordEnd),
                        app = ReadText(body, ref at, 128, recordEnd),
                        instance = ReadText(body, ref at, 128, recordEnd),
                        visit = ReadText(body, ref at, 128, recordEnd);
                    DiagnosticRecordMetadata diagnostic = schema >= 2 && at < recordEnd ? ReadDiagnostic(body, ref at, recordEnd, user, device) : null;
                    if (at != recordEnd)
                        throw new StorageFormatException();
                    records[i] = new LogRecord(
                        (LogLevel)level,
                        source,
                        ev,
                        id,
                        sequence,
                        new DateTime(utc, DateTimeKind.Utc),
                        mono,
                        message,
                        stack,
                        new LogContext(app, instance, visit, version, user, device),
                        (flags & 1) != 0,
                        (flags & 2) != 0,
                        null, false, diagnostic
                    );
                }
                if (at != end)
                    throw new StorageFormatException();
                return records;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is OverflowException)
            {
                throw new StorageFormatException();
            }
        }

        private static string ReadDeviceField(byte[] body, ref int at, int end)
        {
            string field = ReadText(body, ref at, LogDeviceSnapshot.MaxFieldLength, end);
            if (string.IsNullOrWhiteSpace(field))
                throw new StorageFormatException();
            return field;
        }

        // 正文只校验，短标识还须排除全空白；有界栈缓冲无需依赖业务的文本上限配置。
        private static void SkipText(byte[] body, ref int at, int maxChars, int end, bool requiredId)
        {
            if (end - at < 4) throw new StorageFormatException();
            uint size = Wire.U32(body, at);
            at += 4;
            if (size > maxChars * 3 || size > end - at) throw new StorageFormatException();
            int count = ReadUtf8.GetCharCount(body, at, (int)size);
            if (count > maxChars) throw new StorageFormatException();
            if (requiredId)
            {
                if (count == 0) throw new StorageFormatException();
                // 严格 UTF-8 校验已经完成，常见 ASCII 标识无需再次解码。
                bool hasContent = false;
                for (int j = at; j < at + size; j++)
                {
                    byte value = body[j];
                    if (value < 128 && !char.IsWhiteSpace((char)value)) { hasContent = true; break; }
                }
                if (!hasContent)
                {
                    Span<char> chars = stackalloc char[128];
                    try
                    {
                        ReadUtf8.GetChars(body.AsSpan(at, (int)size), chars);
                        for (int j = 0; j < count; j++)
                            if (!char.IsWhiteSpace(chars[j])) { hasContent = true; break; }
                    }
                    finally { chars.Clear(); }
                    if (!hasContent) throw new StorageFormatException();
                }
            }
            at += (int)size;
        }

        private static string ReadText(byte[] body, ref int at, int maxChars, int end)
        {
            if (end - at < 4)
                throw new StorageFormatException();
            uint size = Wire.U32(body, at);
            at += 4;
            if (size > (uint)(maxChars * 3) || size > end - at)
                throw new StorageFormatException();
            string value = ReadUtf8.GetString(body, at, (int)size);
            at += (int)size;
            if (value.Length > maxChars)
                throw new StorageFormatException();
            return value;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            Array.Clear(sanitized, 0, sanitized.Length);
            disposed = true;
        }
    }
}

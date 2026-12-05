using System;
using System.Globalization;
using System.Threading;
namespace Logos
{
    public sealed class LogRecord : ILogRecordView
    {
        public DiagnosticRecordMetadata DiagnosticMetadata
        {
            get;
        }
        public const int MaxIdLength = 128;
        public const int MaxMessageLength = 8192;
        public const int MaxStackLength = 16384;
        // 仅标识本次入队来源。显式 API 可以使用同一 SourceId，故不能按字符串判断。
        internal bool IsUnitySidecar { get; }
        public LogLevel Level
        {
            get;
        }
        public QuotaDayTag? QuotaDayTag
        {
            get;
        }
        public string SourceId
        {
            get;
        }
        public string EventTypeId
        {
            get;
        }
        private string recordId;
        private readonly string recordPrefix;
        // 公开读取仍返回稳定标识。流水线只保存会话前缀和序号，首次读取公开属性时才生成字符串。
        public string RecordId
        {
            get
            {
                string value = Volatile.Read(ref recordId);
                if (value != null)
                    return value;
                value = recordPrefix + Sequence.ToString(CultureInfo.InvariantCulture);
                return Interlocked.CompareExchange(ref recordId, value, null) ?? value;
            }
        }
        // 编码器只读一次缓存。并发读取公开属性时，两种表示对应完全相同的 ID。
        internal string GetIdForEncoding(out bool appendSequence)
        {
            string value = Volatile.Read(ref recordId);
            appendSequence = value == null;
            return value ?? recordPrefix;
        }
        bool ILogRecordView.IsUnitySidecar => IsUnitySidecar;
        internal bool HasBorrowedText => false;
        internal int MessageLength => Message.Length;
        internal ReadOnlySpan<char> MessageSpan => Message.AsSpan();
        bool ILogRecordView.HasBorrowedText => false;
        int ILogRecordView.MessageLength => MessageLength;
        ReadOnlySpan<char> ILogRecordView.MessageSpan => MessageSpan;
        string ILogRecordView.GetIdForEncoding(out bool appendSequence) => GetIdForEncoding(out appendSequence);

        public long Sequence
        {
            get;
        }
        // UTC 用于跨系统定位事件；另存的单调时间用于实例内的耗时与先后判断，二者的起点不同。
        public DateTime UtcTimestamp
        {
            get;
        }
        public long MonotonicTimestamp
        {
            get;
        }
        public string Message
        {
            get;
        }
        public string Stack
        {
            get;
        }
        public LogContext Context
        {
            get;
        }
        public bool MessageTruncated
        {
            get;
        }
        public bool StackTruncated
        {
            get;
        }
        public LogRecord(LogLevel level, string sourceId, string eventTypeId, string recordId, long sequence, DateTime utcTimestamp, long monotonicTimestamp, string message, string stack, LogContext context, bool messageTruncated = false, bool stackTruncated = false, QuotaDayTag? quotaDayTag = null, DiagnosticRecordMetadata diagnosticMetadata = null)
            : this(level, sourceId, eventTypeId, recordId, sequence, utcTimestamp, monotonicTimestamp, message, stack, context,
                messageTruncated, stackTruncated, quotaDayTag, false, diagnosticMetadata)
        {
            if (diagnosticMetadata != null && diagnosticMetadata.Kind != DiagnosticRecordKind.Event)
                throw new ArgumentException("Synthetic records require trusted construction.", nameof(diagnosticMetadata));
        }
        // 仅内部流水线使用延迟路径；不改变外部显式 ID 构造器的验证和异常时机。
        internal LogRecord(LogLevel level, string sourceId, string eventTypeId, string recordId, long sequence, DateTime utcTimestamp,
            long monotonicTimestamp, string message, string stack, LogContext context, bool messageTruncated, bool stackTruncated,
            QuotaDayTag? quotaDayTag, bool deferRecordId, DiagnosticRecordMetadata diagnosticMetadata = null, bool unitySidecar = false)
        {
            if (level < LogLevel.Trace || level > LogLevel.Fatal)
                throw new ArgumentOutOfRangeException(nameof(level));
            if (sequence < 0)
                throw new ArgumentOutOfRangeException(nameof(sequence));
            if (monotonicTimestamp < 0)
                throw new ArgumentOutOfRangeException(nameof(monotonicTimestamp));
            if (utcTimestamp.Kind != DateTimeKind.Utc)
                throw new ArgumentException("UTC DateTime required.", nameof(utcTimestamp));
            Context = context ?? throw new ArgumentNullException(nameof(context));
            SourceId = LogContext.RequireId(sourceId, nameof(sourceId));
            string identity = LogContext.RequireId(recordId, nameof(recordId));
            if (deferRecordId)
            {
                // Int64 的非负序号最多 19 位，避免把输入验证延后到消费者线程。
                if (identity.Length > MaxIdLength - 19)
                    throw new ArgumentException("Record prefix exceeds model limit.", nameof(recordId));
                recordPrefix = identity;
            }
            else
                this.recordId = identity;
            EventTypeId = BoundedText(eventTypeId, MaxIdLength, nameof(eventTypeId));
            Message = BoundedText(message, MaxMessageLength, nameof(message));
            Stack = BoundedText(stack, MaxStackLength, nameof(stack));
            diagnosticMetadata?.ValidateContainer(level, Context, identity);
            DiagnosticMetadata = diagnosticMetadata;
            IsUnitySidecar = unitySidecar;
            Level = level;
            QuotaDayTag = quotaDayTag;
            Sequence = sequence;
            UtcTimestamp = utcTimestamp;
            MonotonicTimestamp = monotonicTimestamp;
            MessageTruncated = messageTruncated;
            StackTruncated = stackTruncated;
        }

        internal LogRecord WithStartupDay(QuotaDayTag tag) => Copy(Message, Stack, tag);

        internal LogRecord CopyStorageDescriptor() => Copy(string.Empty, string.Empty, QuotaDayTag);

        private LogRecord Copy(string message, string stack, QuotaDayTag? tag)
        {
            string identity = GetIdForEncoding(out bool deferred);
            return new LogRecord(Level, SourceId, EventTypeId, identity, Sequence, UtcTimestamp,
                MonotonicTimestamp, message, stack, Context, MessageTruncated, StackTruncated, tag,
                deferred, DiagnosticMetadata, IsUnitySidecar);
        }

        private static string BoundedText(string value, int limit, string name)
        {
            if (value != null && value.Length > limit)
                throw new ArgumentException("Text exceeds model limit.", name);
            return value ?? string.Empty;
        }
    }
}

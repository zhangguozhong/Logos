using System;
using System.Globalization;

namespace Logos
{
    internal interface ILogRecordView
    {
        DiagnosticRecordMetadata DiagnosticMetadata { get; }
        bool IsUnitySidecar { get; }
        LogLevel Level { get; }
        QuotaDayTag? QuotaDayTag { get; }
        string SourceId { get; }
        string EventTypeId { get; }
        string RecordId { get; }
        string GetIdForEncoding(out bool appendSequence);
        long Sequence { get; }
        DateTime UtcTimestamp { get; }
        long MonotonicTimestamp { get; }
        string Message { get; }
        bool HasBorrowedText { get; }
        int MessageLength { get; }
        ReadOnlySpan<char> MessageSpan { get; }
        string Stack { get; }
        LogContext Context { get; }
        bool MessageTruncated { get; }
        bool StackTruncated { get; }
    }

    internal static class LogRecordViews
    {
        internal static LogRecord CopyForRetention(this ILogRecordView source, QuotaDayTag? day)
        {
            string id = source.GetIdForEncoding(out bool deferred);
            return new LogRecord(source.Level, source.SourceId, source.EventTypeId, id, source.Sequence,
                source.UtcTimestamp, source.MonotonicTimestamp, source.Message, source.Stack, source.Context,
                source.MessageTruncated, source.StackTruncated, day, deferred, source.DiagnosticMetadata, source.IsUnitySidecar);
        }

        internal static void CopyStorageDescriptorTo(this ILogRecordView source, BorrowedLogRecord destination)
        {
            string id = source.GetIdForEncoding(out bool deferred);
            destination.Initialize(source.Level, source.SourceId, source.EventTypeId, id, source.Sequence,
                source.UtcTimestamp, source.MonotonicTimestamp, string.Empty, string.Empty, source.Context,
                source.MessageTruncated, source.StackTruncated, source.QuotaDayTag, deferred, source.DiagnosticMetadata, source.IsUnitySidecar);
        }
    }

    // 只有生产者预留、消费者队首或存储工作区可以拥有该记录。公开 API 不接收这种可复用对象。
    internal sealed class BorrowedLogRecord : ILogRecordView
    {
        public DiagnosticRecordMetadata DiagnosticMetadata { get; private set; }
        public bool IsUnitySidecar { get; private set; }
        public LogLevel Level { get; private set; }
        public QuotaDayTag? QuotaDayTag { get; private set; }
        public string SourceId { get; private set; }
        public string EventTypeId { get; private set; }
        public long Sequence { get; private set; }
        public DateTime UtcTimestamp { get; private set; }
        public long MonotonicTimestamp { get; private set; }
        public string Stack { get; private set; }
        public LogContext Context { get; private set; }
        public bool MessageTruncated { get; private set; }
        public bool StackTruncated { get; private set; }
        private string identity, cachedId;
        private object message;
        public string RecordId => cachedId ?? (cachedId = identity + Sequence.ToString(CultureInfo.InvariantCulture));
        public string GetIdForEncoding(out bool appendSequence)
        {
            appendSequence = cachedId == null;
            return cachedId ?? identity;
        }
        public bool HasBorrowedText => message is ShortLogText;
        public string Message => message is ShortLogText text ? text.Text : (string)message;
        public ReadOnlySpan<char> MessageSpan => message is ShortLogText text ? text.Span : ((string)message).AsSpan();
        public int MessageLength => MessageSpan.Length;

        internal void ClearBorrowedFields(bool clearText = true)
        {
            if (clearText && message is ShortLogText text) text.Clear();
            message = null;
            Context = null;
            SourceId = EventTypeId = Stack = identity = cachedId = null;
            DiagnosticMetadata = null;
        }

        internal static ILogRecordView Create(BorrowedLogRecord buffer, LogLevel level, string source, string eventType,
            string prefix, long sequence, DateTime utc, long ticks, object text, string stack, LogContext context,
            bool textTruncated, bool stackTruncated, QuotaDayTag? day, DiagnosticRecordMetadata diagnostic, bool sidecar)
        {
            if (buffer == null)
                return new LogRecord(level, source, eventType, prefix, sequence, utc, ticks, (string)text, stack, context,
                    textTruncated, stackTruncated, day, true, diagnostic, sidecar);
            buffer.Initialize(level, source, eventType, prefix, sequence, utc, ticks, text, stack, context,
                textTruncated, stackTruncated, day, true, diagnostic, sidecar);
            return buffer;
        }

        internal void Initialize(LogLevel level, string source, string eventType, string id, long sequence,
            DateTime utc, long ticks, object text, string stack, LogContext context, bool textTruncated,
            bool stackTruncated, QuotaDayTag? day, bool deferred, DiagnosticRecordMetadata diagnostic, bool sidecar)
        {
            // 调用方已验证标识、等级、正文、UTC 与序号。外部时钟及诊断载荷仍需在提交前验证。
            if (ticks < 0) throw new ArgumentOutOfRangeException(nameof(ticks));
            if (utc.Kind != DateTimeKind.Utc) throw new ArgumentException("UTC DateTime required.", nameof(utc));
            diagnostic?.ValidateContainer(level, context, id);
            identity = id;
            cachedId = deferred ? null : id;
            SourceId = source;
            EventTypeId = eventType ?? string.Empty;
            Sequence = sequence;
            UtcTimestamp = utc;
            MonotonicTimestamp = ticks;
            message = text ?? string.Empty;
            Stack = stack ?? string.Empty;
            Context = context;
            Level = level;
            QuotaDayTag = day;
            MessageTruncated = textTruncated;
            StackTruncated = stackTruncated;
            DiagnosticMetadata = diagnostic;
            IsUnitySidecar = sidecar;
        }
    }
}

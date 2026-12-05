using System;

namespace Logos
{
    // InfoFormat 同步租用线程数组。插值处理器和重入调用保留独立的内联缓冲。
    internal unsafe struct InfoTextBuffer
    {
        private const int InlineChars = ShortLogText.Capacity * 2;
        private const int Limit = LogRecord.MaxMessageLength + 1;
        private fixed char inlineText[InlineChars];
        private char[] overflow;
        private int length;

        [ThreadStatic] private static char[] scratch;
        [ThreadStatic] private static bool scratchInUse;
        private bool direct;

        internal void BeginDirect()
        {
            if (scratchInUse) return;
            overflow = scratch ?? (scratch = new char[1025]);
            scratchInUse = direct = true;
        }

        internal void EndDirect()
        {
            if (!direct) return;
            overflow = null;
            direct = scratchInUse = false;
        }

        internal bool HasDirectNumericTail => direct && overflow.Length - length >= ShortLogText.Capacity;
        internal Span<char> DirectNumericTail => overflow.AsSpan(length, ShortLogText.Capacity);
        internal Span<char> DirectTail => overflow.AsSpan(length);

        private void EnsureDirectCapacity(int required)
        {
            if (required <= overflow.Length) return;
            int capacity = Math.Min(Limit, Math.Max(required, overflow.Length * 2));
            // 超过当前配置的正文仍需按旧规则格式化、计费。超出的工作数组仅本次使用。
            int retainedLimit = Math.Max(1025, LogosLog.FormatScratchLimit);
            if (required <= retainedLimit) capacity = Math.Min(capacity, retainedLimit);
            Array.Resize(ref overflow, capacity);
            if (capacity <= retainedLimit) scratch = overflow;
        }

        internal void CommitDirect(int written, int alignment)
        {
            if (alignment == 0 || Math.Abs((long)alignment) <= written)
            {
                length += written;
                return;
            }
            AppendDirect(DirectTail.Slice(0, written), alignment);
        }

        private void AppendDirect(ReadOnlySpan<char> text, int alignment)
        {
            if (alignment == 0)
            {
                int copied = Math.Min(text.Length, Limit - length);
                EnsureDirectCapacity(length + copied);
                text.Slice(0, copied).CopyTo(DirectTail);
                length += copied;
                return;
            }
            long padding = Math.Max(0L, Math.Abs((long)alignment) - text.Length);
            int count = (int)Math.Min(Limit - length, text.Length + padding);
            EnsureDirectCapacity(length + count);
            var target = DirectTail.Slice(0, count);
            int leading = alignment > 0 ? (int)Math.Min(padding, count) : 0;
            int chars = Math.Min(text.Length, count - leading);
            // CommitDirect 的源文本可能位于 target 开头，先移动再填充前导空格。
            text.Slice(0, chars).CopyTo(target.Slice(leading));
            target.Slice(0, leading).Fill(' ');
            target.Slice(leading + chars).Fill(' ');
            length += count;
        }

        internal void Append(ReadOnlySpan<char> text, int alignment)
        {
            if (direct)
            {
                AppendDirect(text, alignment);
                return;
            }
            long padding = Math.Max(0L, Math.Abs((long)alignment) - text.Length);
            int count = (int)Math.Min(Limit - length, text.Length + padding);
            if (count == 0) return;
            fixed (char* local = inlineText)
            {
                var inline = new Span<char>(local, InlineChars);
                if (length + count > InlineChars && (overflow == null || overflow.Length < length + count))
                {
                    int capacity = Math.Min(Limit, Math.Max(length + count, (overflow?.Length ?? InlineChars) * 2));
                    var larger = new char[capacity];
                    (overflow == null ? inline : overflow.AsSpan()).Slice(0, length).CopyTo(larger);
                    overflow = larger;
                }
                var target = (overflow == null ? inline : overflow.AsSpan()).Slice(length, count);
                int leading = alignment > 0 ? (int)Math.Min(padding, count) : 0;
                int copied = Math.Min(text.Length, count - leading);
                target.Slice(0, leading).Fill(' ');
                text.Slice(0, copied).CopyTo(target.Slice(leading));
                target.Slice(leading + copied).Fill(' ');
                length += count;
            }
        }

        internal AdmissionResult Submit(string eventTypeId)
        {
            fixed (char* local = inlineText)
            {
                ReadOnlySpan<char> message = overflow == null ?
                    new ReadOnlySpan<char>(local, length) : overflow.AsSpan(0, length);
                return LogosLog.Info(message, eventTypeId);
            }
        }
    }
}

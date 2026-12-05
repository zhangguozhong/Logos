using System;

namespace Logos
{
    // 仅在同步准入期间借用调用者的字符。返回调用者前必须完成向队列自有内存的复制。
    internal readonly ref struct LogMessageInput
    {
        private readonly ReadOnlySpan<char> head, tail;
        private readonly long number;
        private readonly int numberChars;
        internal bool Provided { get; }
        internal int Length => (int)Math.Min(int.MaxValue, (long)head.Length + numberChars + tail.Length);

        internal LogMessageInput(ReadOnlySpan<char> text)
        {
            head = text;
            tail = default;
            number = 0;
            numberChars = 0;
            Provided = true;
        }

        internal LogMessageInput(string prefix, long value, string suffix)
        {
            head = prefix.AsSpan();
            tail = suffix.AsSpan();
            number = value;
            ulong magnitude = Magnitude(value);
            int digits = value < 0 ? 2 : 1;
            while (magnitude >= 10) { digits++; magnitude /= 10; }
            numberChars = digits;
            Provided = true;
        }

        private static ulong Magnitude(long value) => value < 0 ? (ulong)(-(value + 1)) + 1 : (ulong)value;

        private char BoundaryChar(int index)
        {
            if (index < head.Length) return head[index];
            index -= head.Length;
            // 数字和负号均为 ASCII；这里仅供代理对判断使用。
            return index < numberChars ? '0' : tail[index - numberChars];
        }

        internal int BoundedLength(int limit, out bool truncated)
        {
            truncated = Length > limit;
            if (!truncated) return Length;
            return limit > 0 && char.IsSurrogatePair(BoundaryChar(limit - 1), BoundaryChar(limit)) ? limit - 1 : limit;
        }

        internal void CopyTo(Span<char> destination)
        {
            int first = Math.Min(destination.Length, head.Length);
            head.Slice(0, first).CopyTo(destination);
            destination = destination.Slice(first);
            if (destination.IsEmpty) return;
            Span<char> digits = stackalloc char[20];
            ulong value = Magnitude(number);
            int at = numberChars;
            do
            {
                digits[--at] = (char)('0' + value % 10);
                value /= 10;
            } while (value != 0);
            if (number < 0) digits[0] = '-';
            int count = Math.Min(destination.Length, numberChars);
            digits.Slice(0, count).CopyTo(destination);
            destination = destination.Slice(count);
            tail.Slice(0, destination.Length).CopyTo(destination);
        }

        // 对可保留记录的外部处理器和超出短缓冲的正文提供独立的不可变字符串。
        internal string Materialize(int length)
        {
            if (length == 0) return string.Empty;
            if (length <= head.Length) return new string(head.Slice(0, length));
            if (length <= ShortLogText.Capacity)
            {
                Span<char> local = stackalloc char[ShortLogText.Capacity];
                CopyTo(local.Slice(0, length));
                return new string(local.Slice(0, length));
            }
            // ref struct 不得逃逸；超长的分段正文在这里使用有界临时区并立即清理。
            char[] scratch = System.Buffers.ArrayPool<char>.Shared.Rent(length);
            try
            {
                CopyTo(scratch.AsSpan(0, length));
                return new string(scratch, 0, length);
            }
            finally
            {
                Array.Clear(scratch, 0, length);
                System.Buffers.ArrayPool<char>.Shared.Return(scratch);
            }
        }
    }

    internal sealed class ShortLogText
    {
        internal const int Capacity = 128;
        private readonly char[] chars = new char[Capacity];
        private int length;
        private string text;
        internal ReadOnlySpan<char> Span => chars.AsSpan(0, length);
        internal string Text => text ?? (text = length == 0 ? string.Empty : new string(chars, 0, length));
        public override string ToString() => Text;

        internal Span<char> BeginWrite(int count)
        {
            if (length != 0 || text != null) Clear();
            length = count;
            return chars.AsSpan(0, count);
        }

        internal void Clear()
        {
            Array.Clear(chars, 0, length);
            length = 0;
            text = null;
        }
    }
}

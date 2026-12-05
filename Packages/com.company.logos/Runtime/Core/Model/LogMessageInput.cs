using System;

namespace Logos
{
    // 仅在同步准入期间借用调用者的字符。返回调用者前必须完成向队列自有内存的复制。
    internal readonly ref struct LogMessageInput
    {
        private readonly ReadOnlySpan<char> input;
        private readonly string prefix, suffix;
        private ReadOnlySpan<char> Head => numberChars == 0 ? input : prefix.AsSpan();
        private readonly long number;
        private readonly int numberChars;
        internal bool Provided { get; }
        internal int Length => (int)Math.Min(int.MaxValue, (long)Head.Length + numberChars + (suffix?.Length ?? 0));

        internal LogMessageInput(ReadOnlySpan<char> text)
        {
            input = text;
            prefix = suffix = null;
            number = 0;
            numberChars = 0;
            Provided = true;
        }

        internal LogMessageInput(string prefix, long value, string suffix)
        {
            input = default;
            this.prefix = prefix;
            this.suffix = suffix;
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
            var head = Head;
            if (index < head.Length) return head[index];
            index -= head.Length;
            // 数字和负号均为 ASCII；这里仅供代理对判断使用。
            return index < numberChars ? '0' : suffix[index - numberChars];
        }

        internal int BoundedLength(int limit, out bool truncated)
        {
            truncated = Length > limit;
            if (!truncated) return Length;
            return limit > 0 && char.IsSurrogatePair(BoundaryChar(limit - 1), BoundaryChar(limit)) ? limit - 1 : limit;
        }

        internal void CopyTo(Span<char> destination)
        {
            var head = Head;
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
            suffix.AsSpan(0, destination.Length).CopyTo(destination);
        }

        // 对可保留记录的外部处理器和超出短缓冲的正文提供独立的不可变字符串。
        internal string Materialize(int length)
        {
            if (length == 0) return string.Empty;
            if (length <= Head.Length) return new string(Head.Slice(0, length));
            // 非借用路径直接填充最终字符串。状态是值类型，回调不捕获闭包。
            return string.Create(length, (prefix, number, suffix), FillString);
        }

        private static readonly System.Buffers.SpanAction<char, (string, long, string)> FillString = Fill;

        private static void Fill(Span<char> output, (string, long, string) parts)
        {
            new LogMessageInput(parts.Item1, parts.Item2, parts.Item3).CopyTo(output);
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

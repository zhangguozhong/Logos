using System;

namespace Logos
{
    // 仅在同步准入期间借用调用者的字符。返回调用者前必须完成向队列自有内存的复制。
    internal readonly ref struct LogMessageInput
    {
        private readonly ReadOnlySpan<char> input;
        private readonly DecimalInfoTemplate deferred;
        private readonly ReadOnlySpan<int> arguments;
        private readonly Span<char> destination;
        private readonly MixedFormatValue[] mixed;
        private readonly string prefix, suffix;
        private ReadOnlySpan<char> Head => numberChars == 0 ? input : prefix.AsSpan();
        private readonly long number;
        private readonly int numberChars;
        internal bool Provided { get; }
        internal int Length => (int)Math.Min(int.MaxValue, (long)Head.Length + numberChars + (suffix?.Length ?? 0));

        internal LogMessageInput(ReadOnlySpan<char> text) : this()
        {
            input = text;
            prefix = suffix = null;
            number = 0;
            numberChars = 0;
            Provided = true;
        }

        internal LogMessageInput(string prefix, long value, string suffix) : this()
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

        // input 的长度在准入前已精确计算；队列预留成功后才会读取其中的字符。
        internal LogMessageInput(DecimalInfoTemplate template, ReadOnlySpan<int> values, Span<char> target)
            : this((ReadOnlySpan<char>)target)
        {
            deferred = template;
            arguments = values;
            destination = target;
        }

        internal LogMessageInput(DecimalInfoTemplate template, MixedFormatValue[] values, Span<char> target)
            : this((ReadOnlySpan<char>)target)
        {
            deferred = template;
            mixed = values;
            destination = target;
        }

        internal void RenderIfDeferred()
        {
            if (mixed != null) deferred.RenderMixed(mixed, destination);
            else if (deferred != null) deferred.Render(arguments, destination);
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

        // 只有截断点可能改变借槽类型（129/513）时才需要检查代理对。
        // 延迟正文尚未写入 destination，此时只读取布局与实参中的边界字符。
        internal int ReservationTextLength(int limit)
        {
            int length = Length;
            if (length <= limit) return length;
            if (limit != ShortLogText.Capacity + 1 && limit != ShortLogText.MediumCapacity + 1)
                return limit;
            if (deferred == null) return BoundedLength(limit, out _);
            return char.IsSurrogatePair(deferred.BoundaryChar(limit - 1, arguments, mixed),
                deferred.BoundaryChar(limit, arguments, mixed)) ? limit - 1 : limit;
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
        internal const int MediumCapacity = 512;
        private readonly char[] chars;
        internal ShortLogText(int capacity = Capacity) => chars = new char[capacity];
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

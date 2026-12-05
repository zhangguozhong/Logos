#if LOGOS_CSHARP10_INTERPOLATION
using System;
using System.Runtime.CompilerServices;

#if !NET6_0_OR_GREATER
// Unity 的 .NET Standard 2.1 配置未提供该编译器标记。它只在本程序集内部使用。
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Struct)]
    internal sealed class InterpolatedStringHandlerAttribute : Attribute { }
}
#endif

namespace Logos
{
    public static partial class LogosLog
    {
        /// <summary>C# 10 调用方直接写入各插值项，普通 Info 使用原有准入和存储策略。</summary>
        public static AdmissionResult Info(ref LogosInfoInterpolatedStringHandler message, string eventTypeId = null)
            => message.Submit(eventTypeId);
    }

    // 编译器为每次调用创建独立值。即使插值表达式抛异常或触发嵌套日志，也没有池租约需要归还。
    [InterpolatedStringHandler]
    public unsafe struct LogosInfoInterpolatedStringHandler
    {
        private const int InlineChars = ShortLogText.Capacity;
        // 多保留一个字符，使原准入代码仍可判定截断并处理 UTF-16 代理对。
        private const int Limit = LogRecord.MaxMessageLength + 1;
        private fixed char inlineText[InlineChars];
        private char[] overflow;
        private int length;

        public LogosInfoInterpolatedStringHandler(int literalLength, int formattedCount)
        {
            this = default;
        }

        public void AppendLiteral(string text) => Append(text.AsSpan(), 0);
        public void AppendFormatted(string value, int alignment = 0, string format = null)
            => Append(value.AsSpan(), alignment);
        public void AppendFormatted(bool value, int alignment = 0, string format = null)
            => Append((value ? bool.TrueString : bool.FalseString).AsSpan(), alignment);
        public void AppendFormatted(char value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[1];
            text[0] = value;
            Append(text, alignment);
        }

        public void AppendFormatted(int value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(long value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(uint value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(ulong value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(double value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(float value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(decimal value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(short value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(ushort value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(byte value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(sbyte value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                Append(text.Slice(0, written), alignment);
            else
                Append(value.ToString(format, null).AsSpan(), alignment);
        }

        // 保留其他类型的普通插值语义。装箱和业务 ToString 的开销属于该回退分支。
        public void AppendFormatted(object value, int alignment = 0, string format = null)
        {
            string text = value is IFormattable formattable ? formattable.ToString(format, null) : value?.ToString();
            Append(text.AsSpan(), alignment);
        }

        private void Append(ReadOnlySpan<char> text, int alignment)
        {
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
#endif

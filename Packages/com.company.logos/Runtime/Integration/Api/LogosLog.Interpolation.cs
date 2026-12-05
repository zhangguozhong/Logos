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
        private InfoTextBuffer buffer;

        public LogosInfoInterpolatedStringHandler(int literalLength, int formattedCount)
        {
            this = default;
        }

        public void AppendLiteral(string text) => buffer.Append(text.AsSpan(), 0);
        public void AppendFormatted(string value, int alignment = 0, string format = null)
            => buffer.Append(value.AsSpan(), alignment);
        public void AppendFormatted(bool value, int alignment = 0, string format = null)
            => buffer.Append((value ? bool.TrueString : bool.FalseString).AsSpan(), alignment);
        public void AppendFormatted(char value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[1];
            text[0] = value;
            buffer.Append(text, alignment);
        }

        public void AppendFormatted(int value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(long value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(uint value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(ulong value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(double value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(float value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(decimal value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(short value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(ushort value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(byte value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        public void AppendFormatted(sbyte value, int alignment = 0, string format = null)
        {
            Span<char> text = stackalloc char[InlineChars];
            if (value.TryFormat(text, out int written, format.AsSpan(), null))
                buffer.Append(text.Slice(0, written), alignment);
            else
                buffer.Append(value.ToString(format, null).AsSpan(), alignment);
        }

        // 保留其他类型的普通插值语义。装箱和业务 ToString 的开销属于该回退分支。
        public void AppendFormatted(object value, int alignment = 0, string format = null)
        {
            string text = value is IFormattable formattable ? formattable.ToString(format, null) : value?.ToString();
            buffer.Append(text.AsSpan(), alignment);
        }

        internal AdmissionResult Submit(string eventTypeId) => buffer.Submit(eventTypeId);
    }
}
#endif

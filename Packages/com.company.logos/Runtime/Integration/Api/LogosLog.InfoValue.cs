using System;

namespace Logos
{
    internal delegate void WriteInfoValue<T>(ref InfoTextBuffer output, T value, int alignment, ReadOnlySpan<char> format);

    // 每个闭合参数类型只选择一次强类型委托，常用值类型在逐条调用时无需装箱。
    internal static class InfoValue<T>
    {
        internal static readonly WriteInfoValue<T> Write = Select();
        private static WriteInfoValue<T> Select()
        {
            if (typeof(T) == typeof(int)) return (WriteInfoValue<T>)(object)(WriteInfoValue<int>)InfoValue.Write;
            if (typeof(T) == typeof(uint)) return (WriteInfoValue<T>)(object)(WriteInfoValue<uint>)InfoValue.Write;
            if (typeof(T) == typeof(long)) return (WriteInfoValue<T>)(object)(WriteInfoValue<long>)InfoValue.Write;
            if (typeof(T) == typeof(ulong)) return (WriteInfoValue<T>)(object)(WriteInfoValue<ulong>)InfoValue.Write;
            if (typeof(T) == typeof(byte)) return (WriteInfoValue<T>)(object)(WriteInfoValue<byte>)InfoValue.Write;
            if (typeof(T) == typeof(sbyte)) return (WriteInfoValue<T>)(object)(WriteInfoValue<sbyte>)InfoValue.Write;
            if (typeof(T) == typeof(short)) return (WriteInfoValue<T>)(object)(WriteInfoValue<short>)InfoValue.Write;
            if (typeof(T) == typeof(ushort)) return (WriteInfoValue<T>)(object)(WriteInfoValue<ushort>)InfoValue.Write;
            if (typeof(T) == typeof(float)) return (WriteInfoValue<T>)(object)(WriteInfoValue<float>)InfoValue.Write;
            if (typeof(T) == typeof(double)) return (WriteInfoValue<T>)(object)(WriteInfoValue<double>)InfoValue.Write;
            if (typeof(T) == typeof(decimal)) return (WriteInfoValue<T>)(object)(WriteInfoValue<decimal>)InfoValue.Write;
            if (typeof(T) == typeof(bool)) return (WriteInfoValue<T>)(object)(WriteInfoValue<bool>)InfoValue.Write;
            if (typeof(T) == typeof(char)) return (WriteInfoValue<T>)(object)(WriteInfoValue<char>)InfoValue.Write;
            if (typeof(T) == typeof(string)) return (WriteInfoValue<T>)(object)(WriteInfoValue<string>)InfoValue.Write;
            return WriteOther;
        }

        private static void WriteOther(ref InfoTextBuffer output, T value, int alignment, ReadOnlySpan<char> format)
        {
            string text = value is IFormattable item ? item.ToString(format.IsEmpty ? null : format.ToString(), null) : value?.ToString();
            output.Append(text.AsSpan(), alignment);
        }
    }

    internal static class InfoValue
    {
        internal static void Write(ref InfoTextBuffer output, int value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, uint value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, long value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, ulong value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, byte value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, sbyte value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, short value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, ushort value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, float value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, double value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, decimal value, int alignment, ReadOnlySpan<char> format)
        {
            if (output.HasDirectNumericTail)
            {
                // 保持原数值格式化器 128 字符的首次尝试及 ToString 回退顺序。
                // 区域设置可由业务派生，额外或缺少一次调用都可能改变异常优先级。
                if (value.TryFormat(output.DirectNumericTail, out int count, format, null))
                    output.CommitDirect(count, alignment);
                else
                    output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
                return;
            }
            Span<char> text = stackalloc char[ShortLogText.Capacity];
            if (value.TryFormat(text, out int written, format, null)) output.Append(text.Slice(0, written), alignment);
            else output.Append(value.ToString(format.IsEmpty ? null : format.ToString(), null).AsSpan(), alignment);
        }

        internal static void Write(ref InfoTextBuffer output, bool value, int alignment, ReadOnlySpan<char> format)
            => output.Append((value ? bool.TrueString : bool.FalseString).AsSpan(), alignment);

        internal static void Write(ref InfoTextBuffer output, char value, int alignment, ReadOnlySpan<char> format)
        {
            Span<char> text = stackalloc char[1];
            text[0] = value;
            output.Append(text, alignment);
        }

        internal static void Write(ref InfoTextBuffer output, string value, int alignment, ReadOnlySpan<char> format)
            => output.Append(value.AsSpan(), alignment);
    }
}

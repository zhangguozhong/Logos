using System;

namespace Logos
{
    public static partial class LogosLog
    {
        // 用值类型保存实参。按编号二分定位，2 个参数只携带 2 个值，15 个最多分派 4 次。
        public static AdmissionResult InfoFormat<T0>(string template, T0 arg0)
            => SubmitFormat(template, Value(arg0));

        public static AdmissionResult InfoFormat<T0, T1>(string template, T0 arg0, T1 arg1)
            => SubmitFormat(template, Join(1, Value(arg0), Value(arg1)));

        public static AdmissionResult InfoFormat<T0, T1, T2>(string template, T0 arg0, T1 arg1, T2 arg2)
            => SubmitFormat(template, Join(1,
                Value(arg0),
                Join(1, Value(arg1), Value(arg2))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3>(string template, T0 arg0, T1 arg1, T2 arg2, T3 arg3)
            => SubmitFormat(template, Join(2,
                Join(1, Value(arg0), Value(arg1)),
                Join(1, Value(arg2), Value(arg3))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
            => SubmitFormat(template, Join(2,
                Join(1, Value(arg0), Value(arg1)),
                Join(1,
                    Value(arg2),
                    Join(1, Value(arg3), Value(arg4)))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5)
            => SubmitFormat(template, Join(3,
                Join(1,
                    Value(arg0),
                    Join(1, Value(arg1), Value(arg2))),
                Join(1,
                    Value(arg3),
                    Join(1, Value(arg4), Value(arg5)))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6)
            => SubmitFormat(template, Join(3,
                Join(1,
                    Value(arg0),
                    Join(1, Value(arg1), Value(arg2))),
                Join(2,
                    Join(1, Value(arg3), Value(arg4)),
                    Join(1, Value(arg5), Value(arg6)))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7)
            => SubmitFormat(template, Join(4,
                Join(2,
                    Join(1, Value(arg0), Value(arg1)),
                    Join(1, Value(arg2), Value(arg3))),
                Join(2,
                    Join(1, Value(arg4), Value(arg5)),
                    Join(1, Value(arg6), Value(arg7)))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8)
            => SubmitFormat(template, Join(4,
                Join(2,
                    Join(1, Value(arg0), Value(arg1)),
                    Join(1, Value(arg2), Value(arg3))),
                Join(2,
                    Join(1, Value(arg4), Value(arg5)),
                    Join(1,
                        Value(arg6),
                        Join(1, Value(arg7), Value(arg8))))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9)
            => SubmitFormat(template, Join(5,
                Join(2,
                    Join(1, Value(arg0), Value(arg1)),
                    Join(1,
                        Value(arg2),
                        Join(1, Value(arg3), Value(arg4)))),
                Join(2,
                    Join(1, Value(arg5), Value(arg6)),
                    Join(1,
                        Value(arg7),
                        Join(1, Value(arg8), Value(arg9))))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9,
            T10 arg10)
            => SubmitFormat(template, Join(5,
                Join(2,
                    Join(1, Value(arg0), Value(arg1)),
                    Join(1,
                        Value(arg2),
                        Join(1, Value(arg3), Value(arg4)))),
                Join(3,
                    Join(1,
                        Value(arg5),
                        Join(1, Value(arg6), Value(arg7))),
                    Join(1,
                        Value(arg8),
                        Join(1, Value(arg9), Value(arg10))))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9,
            T10 arg10, T11 arg11)
            => SubmitFormat(template, Join(6,
                Join(3,
                    Join(1,
                        Value(arg0),
                        Join(1, Value(arg1), Value(arg2))),
                    Join(1,
                        Value(arg3),
                        Join(1, Value(arg4), Value(arg5)))),
                Join(3,
                    Join(1,
                        Value(arg6),
                        Join(1, Value(arg7), Value(arg8))),
                    Join(1,
                        Value(arg9),
                        Join(1, Value(arg10), Value(arg11))))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9,
            T10 arg10, T11 arg11, T12 arg12)
            => SubmitFormat(template, Join(6,
                Join(3,
                    Join(1,
                        Value(arg0),
                        Join(1, Value(arg1), Value(arg2))),
                    Join(1,
                        Value(arg3),
                        Join(1, Value(arg4), Value(arg5)))),
                Join(3,
                    Join(1,
                        Value(arg6),
                        Join(1, Value(arg7), Value(arg8))),
                    Join(2,
                        Join(1, Value(arg9), Value(arg10)),
                        Join(1, Value(arg11), Value(arg12))))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9,
            T10 arg10, T11 arg11, T12 arg12, T13 arg13)
            => SubmitFormat(template, Join(7,
                Join(3,
                    Join(1,
                        Value(arg0),
                        Join(1, Value(arg1), Value(arg2))),
                    Join(2,
                        Join(1, Value(arg3), Value(arg4)),
                        Join(1, Value(arg5), Value(arg6)))),
                Join(3,
                    Join(1,
                        Value(arg7),
                        Join(1, Value(arg8), Value(arg9))),
                    Join(2,
                        Join(1, Value(arg10), Value(arg11)),
                        Join(1, Value(arg12), Value(arg13))))));

        public static AdmissionResult InfoFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
            string template,
            T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4,
            T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9,
            T10 arg10, T11 arg11, T12 arg12, T13 arg13, T14 arg14)
            => SubmitFormat(template, Join(7,
                Join(3,
                    Join(1,
                        Value(arg0),
                        Join(1, Value(arg1), Value(arg2))),
                    Join(2,
                        Join(1, Value(arg3), Value(arg4)),
                        Join(1, Value(arg5), Value(arg6)))),
                Join(4,
                    Join(2,
                        Join(1, Value(arg7), Value(arg8)),
                        Join(1, Value(arg9), Value(arg10))),
                    Join(2,
                        Join(1, Value(arg11), Value(arg12)),
                        Join(1, Value(arg13), Value(arg14))))));

        private static void AppendTemplateLiteral(ref InfoTextBuffer output, ReadOnlySpan<char> literal, bool escaped)
        {
            int brace;
            while (escaped && (brace = literal.IndexOfAny('{','}'))>=0)
            {
                output.Append(literal.Slice(0,brace+1),0);
                literal=literal.Slice(brace+2);
            }
            output.Append(literal,0);
        }

        private static FormatValue<T> Value<T>(T value) => new FormatValue<T>(value);

        private static FormatGroup<L, R> Join<L, R>(int leftCount, L left, R right)
            where L : struct, IFormatArgs where R : struct, IFormatArgs
            => new FormatGroup<L, R>(leftCount, left, right);

        private static AdmissionResult SubmitFormat<T>(string template, T args) where T : struct, IFormatArgs
        {
            if (template == null) return new AdmissionResult(AdmissionReason.InvalidInput);
            var output = new InfoTextBuffer();
            var parser = new InfoTemplate(template);
            try
            {
                var plan = DecimalInfoTemplate.Acquire(template);
                if (plan != null)
                {
                    try
                    {
                        Span<int> values = stackalloc int[15];
                        int used = 0;
                        if (plan.IsDecimal && args.CopyNonnegativeInts(values, ref used))
                        {
                            var arguments = values.Slice(0, used);
                            int length = plan.Measure(arguments);
                            if (length >= 0)
                            {
                                Span<char> target = stackalloc char[length];
                                return TryInfo(new LogMessageInput(plan, arguments, target), null);
                            }
                        }
                        // 自定义格式、可执行用户代码的值以及越界索引仍按原顺序逐字段求值。
                        if (!plan.HasFormat && System.Globalization.CultureInfo.CurrentCulture.GetType() == typeof(System.Globalization.CultureInfo))
                        {
                            var mixed = plan.MixedArguments;
                            used = 0;
                            try
                            {
                                string sign = System.Globalization.NumberFormatInfo.CurrentInfo.NegativeSign;
                                if (args.CopyMixed(mixed, sign, ref used) && plan.MaxIndex < used)
                                {
                                    int length = plan.MeasureMixed(mixed);
                                    if (length >= 0)
                                    {
                                        Span<char> target = stackalloc char[length];
                                        return TryInfo(new LogMessageInput(plan, mixed, target), null);
                                    }
                                }
                            }
                            finally { Array.Clear(mixed, 0, used); }
                        }
                        output.BeginDirect();
                        int cursor=0;
                        for (int i=0;i<plan.Count;i++)
                        {
                            var field=plan.At(i);
                            AppendTemplateLiteral(ref output,template.AsSpan(cursor,field.Start-cursor),plan.HasEscapedLiterals);
                            if (!args.TryWrite(field.Index,ref output,field.Alignment,template.AsSpan(field.FormatStart,field.FormatLength)))
                                return new AdmissionResult(AdmissionReason.InvalidInput);
                            cursor=field.End;
                        }
                        AppendTemplateLiteral(ref output,template.AsSpan(cursor),plan.HasEscapedLiterals);
                        return output.Submit(null);
                    }
                    finally { plan.Release(); }
                }
                output.BeginDirect();
                while (parser.Next(ref output, out int index, out int alignment, out var format))
                {
                    if (!args.TryWrite(index, ref output, alignment, format))
                        return new AdmissionResult(AdmissionReason.InvalidInput);
                }
                return parser.Valid ? output.Submit(null) : new AdmissionResult(AdmissionReason.InvalidInput);
            }
            catch (FormatException) { return new AdmissionResult(AdmissionReason.InvalidInput); }
            catch (Exception) { return new AdmissionResult(AdmissionReason.ConstructionFailed); }
            finally { output.EndDirect(); }
        }
    }

    internal interface IFormatArgs
    {
        bool CopyNonnegativeInts(Span<int> values, ref int used);
        bool CopyMixed(MixedFormatValue[] values, string sign, ref int used);
        bool TryWrite(int index, ref InfoTextBuffer output, int alignment, ReadOnlySpan<char> format);
    }

    internal readonly struct FormatValue<T> : IFormatArgs
    {
        private readonly T value;
        internal FormatValue(T value) => this.value = value;

        public bool CopyNonnegativeInts(Span<int> values, ref int used)
        {
            if (typeof(T) != typeof(int)) return false;
            int number = (int)(object)value;
            if (number < 0) return false;
            values[used++] = number;
            return true;
        }

        public bool CopyMixed(MixedFormatValue[] values, string sign, ref int used)
        {
            MixedFormatValue packed;
            if (typeof(T) == typeof(int)) packed = MixedFormatValue.Signed(Read<int>(value), sign);
            else if (typeof(T) == typeof(long)) packed = MixedFormatValue.Signed(Read<long>(value), sign);
            else if (typeof(T) == typeof(string)) packed = MixedFormatValue.Text(Read<string>(value));
            else if (typeof(T) == typeof(uint)) packed = MixedFormatValue.Integer(Read<uint>(value));
            else if (typeof(T) == typeof(ulong)) packed = MixedFormatValue.Integer(Read<ulong>(value));
            else if (typeof(T) == typeof(short)) packed = MixedFormatValue.Signed(Read<short>(value), sign);
            else if (typeof(T) == typeof(ushort)) packed = MixedFormatValue.Integer(Read<ushort>(value));
            else if (typeof(T) == typeof(sbyte)) packed = MixedFormatValue.Signed(Read<sbyte>(value), sign);
            else if (typeof(T) == typeof(byte)) packed = MixedFormatValue.Integer(Read<byte>(value));
            else if (typeof(T) == typeof(char)) packed = MixedFormatValue.Character(Read<char>(value));
            else if (typeof(T) == typeof(bool)) packed = MixedFormatValue.Text(Read<bool>(value) ? bool.TrueString : bool.FalseString);
            else return false;
            values[used++] = packed;
            return true;
        }

        private static U Read<U>(T source)
        {
#if UNITY_5_3_OR_NEWER
            return Unity.Collections.LowLevel.Unsafe.UnsafeUtility.As<T, U>(ref source);
#else
            return System.Runtime.CompilerServices.Unsafe.As<T, U>(ref source);
#endif
        }

        public bool TryWrite(int index, ref InfoTextBuffer output, int alignment, ReadOnlySpan<char> format)
        {
            if (index != 0) return false;
            InfoValue<T>.Write(ref output, value, alignment, format);
            return true;
        }
    }

    internal readonly struct FormatGroup<L, R> : IFormatArgs
        where L : struct, IFormatArgs where R : struct, IFormatArgs
    {
        private readonly int leftCount;
        private readonly L left;
        private readonly R right;

        internal FormatGroup(int leftCount, L left, R right)
        {
            this.leftCount = leftCount;
            this.left = left;
            this.right = right;
        }

        public bool CopyNonnegativeInts(Span<int> values, ref int used)
            => left.CopyNonnegativeInts(values, ref used) && right.CopyNonnegativeInts(values, ref used);

        public bool CopyMixed(MixedFormatValue[] values, string sign, ref int used)
            => left.CopyMixed(values, sign, ref used) && right.CopyMixed(values, sign, ref used);

        public bool TryWrite(int index, ref InfoTextBuffer output, int alignment, ReadOnlySpan<char> format)
            => index < leftCount ? left.TryWrite(index, ref output, alignment, format)
                : right.TryWrite(index - leftCount, ref output, alignment, format);
    }

    // 扫描字面量与占位符。失败时整条拒绝，避免部分消息进入队列。
    internal ref struct InfoTemplate
    {
        private readonly ReadOnlySpan<char> text;
        private int pos;
        internal bool Valid { get; private set; }
        internal InfoTemplate(string template) { text = template.AsSpan(); pos = 0; Valid = true; }

        internal bool Next(ref InfoTextBuffer output, out int index, out int alignment, out ReadOnlySpan<char> format)
        {
            index = alignment = 0;
            format = default;
            while (pos < text.Length)
            {
                int start = pos;
                while (pos < text.Length && text[pos] != '{' && text[pos] != '}') pos++;
                output.Append(text.Slice(start, pos - start), 0);
                if (pos == text.Length) return false;
                char brace = text[pos++];
                if (pos < text.Length && text[pos] == brace)
                {
                    output.Append(text.Slice(pos++, 1), 0);
                    continue;
                }
                if (brace == '}' || !Number(out index) || index > 14) return Valid = false;
                SkipSpaces();
                if (Take(','))
                {
                    SkipSpaces();
                    bool negative = Take('-');
                    if (!Number(out alignment)) return Valid = false;
                    if (negative) alignment = -alignment;
                    SkipSpaces();
                }
                if (Take(':'))
                {
                    start = pos;
                    while (pos < text.Length && text[pos] != '}' && text[pos] != '{') pos++;
                    format = text.Slice(start, pos - start);
                }
                if (!Take('}')) return Valid = false;
                return true;
            }
            return false;
        }

        private bool Number(out int value)
        {
            value = 0;
            int start = pos;
            while (pos < text.Length && text[pos] >= '0' && text[pos] <= '9')
            {
                int digit = text[pos++] - '0';
                if (value > (int.MaxValue - digit) / 10) return false;
                value = value * 10 + digit;
            }
            return pos > start;
        }

        private bool Take(char expected)
        {
            if (pos == text.Length || text[pos] != expected) return false;
            pos++;
            return true;
        }

        private void SkipSpaces() { while (Take(' ')) { } }
    }
}

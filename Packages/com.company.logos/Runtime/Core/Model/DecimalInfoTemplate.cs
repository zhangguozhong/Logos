using System;

namespace Logos
{
    // 每线程缓存反复出现的模板布局，槽内仅保留模板引用和字段位置。
    internal sealed class DecimalInfoTemplate
    {
        internal const int MaxChars = 256;
        private const int MaxFields = 32;
        [ThreadStatic] private static Cache cache;
        private string template;
        private readonly Field[] fields = new Field[MaxFields];
        private int count, literalChars, highestIndex;
        private bool compatible, decimalOnly, escapedLiterals, hasFormat;
        internal bool HasFormat => hasFormat;
        internal int MaxIndex => highestIndex;
        internal MixedFormatValue[] MixedArguments => cache.Mixed ?? (cache.Mixed = new MixedFormatValue[15]);
        internal bool HasEscapedLiterals => escapedLiterals;
        internal int Count => count;
        internal string Text => template;
        internal Field At(int index) => fields[index];
        internal bool IsDecimal => decimalOnly;

        internal struct Field
        {
            // 模板最多 512 个字符。对齐宽度仍为完整 int，不能按模板长度截断。
            internal ushort Start, End, FormatStart;
            internal byte Index;
            internal int Alignment;
            internal int FormatLength => FormatStart == 0 ? 0 : End - 1 - FormatStart;
        }

        private sealed class Cache
        {
            internal readonly DecimalInfoTemplate[] Slots = new DecimalInfoTemplate[16];
            internal readonly string[] Recent = new string[4];
            internal int NextSlot, NextRef;
            internal DecimalInfoTemplate Last;
            internal bool Leased;
            internal MixedFormatValue[] Mixed;
            internal Cache()
            {
                for (int i=0; i<Slots.Length; i++) Slots[i]=new DecimalInfoTemplate();
            }
        }

        internal static DecimalInfoTemplate Acquire(string text)
        {
            if (text.Length > 512) return null;
            var owner = cache ?? (cache = new Cache());
            if (owner.Leased) return null;
            // 固定模板直接租用上一次的槽。多模板查找和二次准入留在未命中路径。
            var last = owner.Last;
            if (last != null && ReferenceEquals(last.template, text))
            {
                if (!last.compatible) return null;
                owner.Leased = true;
                return last;
            }
            return AcquireOther(owner, text);
        }

        private static DecimalInfoTemplate AcquireOther(Cache owner, string text)
        {
            int slot = 0;
            while (slot < owner.Slots.Length && !ReferenceEquals(owner.Slots[slot].template, text))
                slot++;
            if (slot == owner.Slots.Length)
            {
                int probe = 0;
                while (probe < owner.Recent.Length && !ReferenceEquals(owner.Recent[probe], text))
                    probe++;
                if (probe == owner.Recent.Length)
                {
                    owner.Recent[owner.NextRef++ & 3] = text;
                    return null;
                }
                owner.Recent[probe] = null;
                slot = owner.NextSlot++ & 15;
                var replacing = owner.Slots[slot];
                replacing.template = text;
                replacing.compatible = replacing.Parse();
            }
            var entry = owner.Slots[slot];
            owner.Last = entry;
            if (!entry.compatible) return null;
            owner.Leased = true;
            return entry;
        }

        internal void Release() => cache.Leased=false;

        private bool Parse()
        {
            count=0; literalChars=template.Length; highestIndex=-1; decimalOnly=true; escapedLiterals=false; hasFormat=false;
            for(int p=0;p<template.Length;p++)
            {
                char brace=template[p];
                if(brace!='{' && brace!='}') continue;
                if(p+1<template.Length && template[p+1]==brace){p++; literalChars--; decimalOnly=false; escapedLiterals=true; continue;}
                if(brace=='}' || count==MaxFields) return false;
                var field=new Field {Start=(ushort)p++};
                if(!Number(ref p,out int index) || index>14) return false;
                field.Index=(byte)index;
                Spaces(ref p);
                if(p<template.Length && template[p]==',')
                {
                    decimalOnly=false; p++; Spaces(ref p);
                    bool neg=p<template.Length && template[p]=='-';
                    if(neg)p++;
                    if(!Number(ref p,out field.Alignment)) return false;
                    if(neg) field.Alignment=-field.Alignment;
                    Spaces(ref p);
                }
                if(p<template.Length && template[p]==':')
                {
                    hasFormat=true; decimalOnly=false; field.FormatStart=(ushort)++p;
                    while(p<template.Length && template[p]!='}' && template[p]!='{')p++;
                }
                if(p==template.Length || template[p]!='}') return false;
                field.End=(ushort)(p+1); fields[count++]=field;
                highestIndex=Math.Max(highestIndex,field.Index);
                literalChars-=field.End-field.Start;
            }
            return count!=0;
        }

        private void Spaces(ref int p){while(p<template.Length && template[p]==' ')p++;}
        private bool Number(ref int p,out int value)
        {
            value=0; int start=p;
            while(p<template.Length && template[p]>='0' && template[p]<='9')
            {
                int digit=template[p++]-'0';
                if(value>(int.MaxValue-digit)/10)return false;
                value=value*10+digit;
            }
            return p>start;
        }

        internal int Measure(ReadOnlySpan<int> values)
        {
            if (!decimalOnly || highestIndex >= values.Length) return -1;
            int length = literalChars;
            for (int i = 0; i < count; i++)
            {
                int value = values[fields[i].Index];
                int digits = 1;
                while (value >= 10) { value /= 10; digits++; }
                length += digits;
            }
            return length <= MaxChars ? length : -1;
        }

        // 精确计费只接受调用线程已证明可无异常输出的实参和布局。
        // 较长的正文交给常规草稿路径，避免按用户配置在栈上申请大块空间。
        internal int MeasureMixed(MixedFormatValue[] values)
        {
            long length = literalChars;
            for (int i = 0; i < count; i++)
            {
                var field = fields[i];
                length += Math.Max(Math.Abs(field.Alignment), values[field.Index].Length);
            }
            return length <= 512 ? (int)length : -1;
        }

        // 只用于决定跨 128/512 阈值的代理对截断。数字和对齐空格均不是代理项。
        internal char BoundaryChar(int index, ReadOnlySpan<int> integers, MixedFormatValue[] mixed)
        {
            int cursor = 0;
            for (int i = 0; i <= count; i++)
            {
                int end = i == count ? template.Length : fields[i].Start;
                while (cursor < end)
                {
                    char literal = template[cursor++];
                    if (index-- == 0) return literal;
                    if (escapedLiterals && (literal == '{' || literal == '}')) cursor++;
                }
                if (i == count) break;
                var field = fields[i];
                if (mixed != null)
                {
                    ref var value = ref mixed[field.Index];
                    int width = Math.Max(value.Length, Math.Abs(field.Alignment));
                    if (index < width)
                    {
                        int at = index - (field.Alignment > 0 ? width - value.Length : 0);
                        return at >= 0 && at < value.Length ? value.BoundaryChar(at) : ' ';
                    }
                    index -= width;
                }
                else
                {
                    int digits = 1;
                    for (int n = integers[field.Index]; n >= 10; n /= 10) digits++;
                    if (index < digits) return '0';
                    index -= digits;
                }
                cursor = field.End;
            }
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        internal void RenderMixed(MixedFormatValue[] values, Span<char> target)
        {
            int src = 0;
            for (int i = 0; i < count; i++)
            {
                var field = fields[i];
                CopyLiteral(template.AsSpan(src, field.Start - src), ref target);
                ref var value = ref values[field.Index];
                int padding = Math.Max(0, Math.Abs(field.Alignment) - value.Length);
                if (field.Alignment > 0) Pad(ref target, padding);
                value.Render(target.Slice(0, value.Length));
                target = target.Slice(value.Length);
                if (field.Alignment < 0) Pad(ref target, padding);
                src = field.End;
            }
            CopyLiteral(template.AsSpan(src), ref target);
        }

        private void CopyLiteral(ReadOnlySpan<char> text, ref Span<char> target)
        {
            if (!escapedLiterals)
            {
                text.CopyTo(target);
                target = target.Slice(text.Length);
                return;
            }
            int written = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                target[written++] = c;
                if (c == '{' || c == '}') i++;
            }
            target = target.Slice(written);
        }

        private static void Pad(ref Span<char> target, int count)
        {
            target.Slice(0, count).Fill(' ');
            target = target.Slice(count);
        }

        internal void Render(ReadOnlySpan<int> values, Span<char> target)
        {
            int src = 0, dest = 0;
            for (int i = 0; i < count; i++)
            {
                var field = fields[i];
                int literal = field.Start - src;
                template.AsSpan(src, literal).CopyTo(target.Slice(dest));
                dest += literal;
                if (!values[field.Index].TryFormat(target.Slice(dest), out int written))
                    throw new InvalidOperationException("十进制正文长度不符");
                dest += written;
                src = field.End;
            }
            template.AsSpan(src).CopyTo(target.Slice(dest));
        }
    }
    // 每线程最多十五项。只暂借不可变字符串，并在本次同步调用退出时清除引用。
    // 对负整数同时捕获符号字符串；异步改动区域设置不会使预估长度和实际渲染分离。
    internal readonly struct MixedFormatValue
    {
        private readonly ulong magnitude;
        private readonly string prefix;
        private readonly int digits;
        private readonly char character;
        internal int Length { get; }

        private MixedFormatValue(ulong value, string prefix, int digits, char character, int length)
        {
            magnitude = value;
            this.prefix = prefix;
            this.digits = digits;
            this.character = character;
            Length = length;
        }

        internal static MixedFormatValue Text(string text)
            => new MixedFormatValue(0, text ?? string.Empty, 0, default, text?.Length ?? 0);

        internal static MixedFormatValue Character(char value)
            => new MixedFormatValue(0, null, 0, value, 1);

        internal static MixedFormatValue Signed(long number, string sign)
            => number < 0 ? Integer((ulong)(-(number + 1)) + 1, sign) : Integer((ulong)number, null);

        internal static MixedFormatValue Integer(ulong value, string sign = null)
        {
            ulong v = value;
            int digits = 1;
            while (v >= 10) { digits++; v /= 10; }
            return new MixedFormatValue(value, sign, digits, default, digits + (sign?.Length ?? 0));
        }

        internal char BoundaryChar(int index)
        {
            if (digits == 0 && prefix == null) return character;
            return prefix != null && index < prefix.Length ? prefix[index] : '0';
        }

        internal void Render(Span<char> target)
        {
            if (digits == 0 && prefix == null) { target[0] = character; return; }
            prefix.AsSpan().CopyTo(target);
            ulong value = magnitude;
            for (int i = 0; i < digits; i++)
            {
                target[target.Length - i - 1] = (char)('0' + value % 10);
                value /= 10;
            }
        }
    }

}

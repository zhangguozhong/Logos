using System;
using System.Threading;

namespace Logos.Storage
{
    // 只共享短期工作区。密钥、epoch、哈希实例和块序号仍由各 codec 独占。
    internal sealed class BlockCodecBuffers
    {
        internal readonly byte[] Compressed = new byte[65536];
        internal readonly byte[] Payload = new byte[65536];
        internal readonly byte[] Plaintext = new byte[65536];
        internal readonly byte[] Header = new byte[256];
        internal readonly byte[] Context = new byte[2048];
        internal int Bytes => Compressed.Length + Payload.Length + Plaintext.Length + Header.Length + Context.Length;
        private int busy;
        private int owners;

        // 跨线程误用或钩子重入立即失败。各操作通过 using 在异常出口归还借用。
        internal Lease Enter()
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
                throw new InvalidOperationException("Codec workspace already in use.");
            return new Lease(this);
        }

        internal readonly struct Lease : IDisposable
        {
            private readonly BlockCodecBuffers buffers;
            internal Lease(BlockCodecBuffers buffers) => this.buffers = buffers;
            public void Dispose() => Volatile.Write(ref buffers.busy, 0);
        }

        internal void Attach()
        {
            using var lease = Enter();
            owners++;
        }

        // 调用者已经持有借用。最后一方释放时擦除全部数组，幸存者仍可独立使用。
        internal void DetachWhileHeld()
        {
            if (--owners != 0) return;
            Wire.Clear(Compressed);
            Wire.Clear(Payload);
            Wire.Clear(Plaintext);
            Wire.Clear(Header);
            Wire.Clear(Context);
        }
    }
}

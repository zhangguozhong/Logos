using System;
using System.Threading;
using UnityEngine;

namespace Logos
{
    internal sealed class UnityErrorLogCollector
    {
        // 单个原子字的关闭位与计数共同决定是否仍可取得回调使用权。
        private const long Closed = 1L << 62;
        private long state, filtered;
        private readonly LoggingPipeline pipeline;
        private readonly Application.LogCallback callback;
        [ThreadStatic] private static bool inCallback;

        internal UnityErrorLogCollector(LoggingPipeline pipeline)
        {
            this.pipeline = pipeline;
            callback = OnLogMessage;
            Application.logMessageReceivedThreaded += callback;
        }

        internal bool IsDrained => Volatile.Read(ref state) == Closed;
        internal long CollectorFilteredCount => Interlocked.Read(ref filtered);
#if UNITY_EDITOR
        // 并发测试在预检和正式准入之间挂起指定回调。
        internal Action BeforeAdmissionForTest;
#endif
        internal void Uninstall()
        {
            long seen;
            do
            {
                seen = Volatile.Read(ref state);
                if ((seen & Closed) != 0) return;
            } while (Interlocked.CompareExchange(ref state, seen | Closed, seen) != seen);
            Application.logMessageReceivedThreaded -= callback;
        }

        private bool TryEnter()
        {
            long seen;
            do
            {
                seen = Volatile.Read(ref state);
                if ((seen & Closed) != 0) return false;
            } while (Interlocked.CompareExchange(ref state, seen + 1, seen) != seen);
            return true;
        }

        internal void OnLogMessage(string message, string stack, LogType type)
        {
            string eventId;
            switch (type)
            {
                case LogType.Exception: eventId = "unity.exception"; break;
                case LogType.Error: eventId = "unity.error"; break;
                case LogType.Assert: eventId = "unity.assert"; break;
                default: return;
            }
            if (inCallback || !TryEnter()) return;
            inCallback = true;
            try
            {
                if (!pipeline.CurrentPolicySnapshot.AllowsUnitySidecarEvent(eventId))
                {
                    Interlocked.Increment(ref filtered);
                    return;
                }
#if UNITY_EDITOR
                BeforeAdmissionForTest?.Invoke();
#endif
                pipeline.TryAccept(LogLevel.Error, LogSource.Unity, message ?? string.Empty, stack ?? string.Empty,
                    eventId, pipeline.Generation, unitySidecar: true);
            }
            finally
            {
                inCallback = false;
                Interlocked.Decrement(ref state);
            }
        }
    }
}

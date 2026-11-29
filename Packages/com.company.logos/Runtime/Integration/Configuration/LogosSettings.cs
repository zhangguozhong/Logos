using System;
using System.Threading;
using UnityEngine;
namespace Logos
{
    /// <summary>在所属 Unity 主线程上读取一次。工作线程只接收自有的托管值。</summary>
    [CreateAssetMenu(menuName = "Logos/Settings", fileName = "LogosSettings")]
    public sealed class LogosSettings : ScriptableObject
    {
        [SerializeField] private bool captureUnityErrors;
        [SerializeField] private UnityErrorCaptureScope unityErrorScope = UnityErrorCaptureScope.ExceptionsOnly;
        [SerializeField] private int unityErrorCountCapacity = 6, unityErrorByteCapacity = 16 * 1024;
        [SerializeField] private int unityErrorCountsPerSecond = 2, unityErrorBytesPerSecond = 4 * 1024;
        [SerializeField] private bool enabled = true;
        [SerializeField] private bool diagnosticsEnabled, diagnosticAggregationEnabled, diagnosticIncidentEnabled, diagnosticBudgetEnabled;
        // 旧资产的该值仍影响普通通道的 Warn 预留，保留序列化兼容。
        [SerializeField, HideInInspector] private bool consecutiveUnityInfo = true;
#if UNITY_EDITOR
        internal bool LegacyRunWorkerForBenchmark { get; set; }
        internal bool LegacyRepeatSummaryForBenchmark { get; set; }
#endif
        [SerializeField] private int diagnosticVersion = 1;
        [SerializeField] private int minimumLevel = (int)LogLevel.Info;
        [SerializeField] private int normalQueueCount = 512, errorQueueCount = 128;
        [SerializeField] private int normalQueueBytes = 512 * 1024, errorQueueBytes = 128 * 1024;
        [SerializeField] private int maxMessageChars = 1024, maxStackChars = 4096, recordByteLimit;
        [SerializeField] private int batchCount = 64, batchBytes = 64 * 1024;
        [SerializeField] private int workerBudgetMilliseconds = 2, workerWindowMilliseconds = 100, workerWindowBudgetMilliseconds = 10;
        [SerializeField] private int normalCountCapacity = 100, normalByteCapacity = 64 * 1024, normalCountsPerSecond = 80, normalBytesPerSecond = 48 * 1024;
        [SerializeField] private int errorCountCapacity = 20, errorByteCapacity = 64 * 1024, errorCountsPerSecond = 20, errorBytesPerSecond = 16 * 1024;
        /// <summary>启动时是否安装 Unity 错误监听器。修改后须重新初始化会话。</summary>
        public bool CaptureUnityErrors
        {
            get => captureUnityErrors;
            set => captureUnityErrors = value;
        }

        /// <summary>已订阅会话的过滤档位。主线程调用 TryUpdatePolicy 后生效。</summary>
        public UnityErrorCaptureScope UnityErrorScope
        {
            get => unityErrorScope;
            set => unityErrorScope = value;
        }

        /// <summary>Unity 错误来源的突发条数容量，下次初始化生效。</summary>
        public int UnityErrorCountCapacity
        {
            get => unityErrorCountCapacity;
            set => unityErrorCountCapacity = value;
        }

        /// <summary>Unity 错误来源的突发字节容量，下次初始化生效，实际容量至少容纳一条最大合法载荷。</summary>
        public int UnityErrorByteCapacity
        {
            get => unityErrorByteCapacity;
            set => unityErrorByteCapacity = value;
        }

        /// <summary>Unity 错误来源每秒补充的条数，下次初始化生效。</summary>
        public int UnityErrorCountsPerSecond
        {
            get => unityErrorCountsPerSecond;
            set => unityErrorCountsPerSecond = value;
        }

        /// <summary>Unity 错误来源每秒补充的字节数，下次初始化生效。</summary>
        public int UnityErrorBytesPerSecond
        {
            get => unityErrorBytesPerSecond;
            set => unityErrorBytesPerSecond = value;
        }

        private PolicySnapshot CreatePolicy(bool subscribed) =>
            new PolicySnapshot(enabled, (LogLevel)minimumLevel, unityErrorScope:
                subscribed ? unityErrorScope : UnityErrorCaptureScope.Disabled);

        internal bool TryCreatePolicy(int mainThreadId, bool subscribed, out PolicySnapshot policy)
        {
            policy = null;
            if (Thread.CurrentThread.ManagedThreadId != mainThreadId)
                return false;
            try
            {
                policy = CreatePolicy(subscribed);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        // 固定来源和等级子桶保留 LoggingOptions 的开发默认值。
        // Unity 资产只能在所属主线程读取。启动前将字段转换为托管配置和策略快照，后台工作不再访问这个资产。
        internal bool TryCreateSnapshot(int mainThreadId, out LoggingOptions options, out PolicySnapshot policy)
        {
            options = null;
            policy = null;
            // 访问任何序列化 Unity 资源字段前先检查。所有者提供捕获的主线程 ID。
            if (mainThreadId <= 0 || Thread.CurrentThread.ManagedThreadId != mainThreadId)
                return false;
            try
            {
                var values = new LoggingOptions
                {
                    Diagnostics = new DiagnosticOptions { Version = diagnosticVersion, Enabled = diagnosticsEnabled, AggregationEnabled = diagnosticAggregationEnabled, IncidentEnabled = diagnosticIncidentEnabled, BudgetEnabled = diagnosticBudgetEnabled },
                    ConsecutiveUnityInfo = consecutiveUnityInfo,
#if UNITY_EDITOR
                    LegacyRunWorkerForBenchmark = LegacyRunWorkerForBenchmark,
                    LegacyRepeatSummaryForBenchmark = LegacyRepeatSummaryForBenchmark,
#endif
                    NormalQueueCount = normalQueueCount,
                    ErrorQueueCount = errorQueueCount,
                    NormalQueueBytes = normalQueueBytes,
                    ErrorQueueBytes = errorQueueBytes,
                    MaxMessageChars = maxMessageChars,
                    MaxStackChars = maxStackChars,
                    RecordByteLimit = recordByteLimit,
                    BatchCount = batchCount,
                    BatchBytes = batchBytes,
                    WorkerBudgetTicks = workerBudgetMilliseconds * TimeSpan.TicksPerMillisecond,
                    WorkerWindowTicks = workerWindowMilliseconds * TimeSpan.TicksPerMillisecond,
                    WorkerWindowBudgetTicks = workerWindowBudgetMilliseconds * TimeSpan.TicksPerMillisecond,
                    NormalRate = new RateBudget(normalCountCapacity, normalByteCapacity, normalCountsPerSecond, normalBytesPerSecond),
                    ErrorRate = new RateBudget(errorCountCapacity, errorByteCapacity, errorCountsPerSecond, errorBytesPerSecond)
                };
                values.CaptureUnityErrors = captureUnityErrors;
                if (captureUnityErrors)
                {
                    int payloadLimit = LoggingOptions.RatePayloadBytes(values.EffectiveRecordByteLimit);
                    values.SourceErrorBudgets[(int)LogSource.Unity] = new RateBudget(unityErrorCountCapacity,
                        Math.Max(payloadLimit, unityErrorByteCapacity), unityErrorCountsPerSecond, unityErrorBytesPerSecond);
                }
                var rules = CreatePolicy(captureUnityErrors);
                options = values.Freeze();
                policy = rules;
                return true;
            }
            catch (Exception)
            {
                options = null;
                policy = null;
                return false;
            }
        }
    }
}

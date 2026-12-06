# Logos Unity 包

在业务 asmdef 中引用 `Logos`。主线程通过 `LogosSdk.TryInitialize` 选择自定义处理器、本地留存或带上传的留存。应用负责提供密钥、更新诊断 UID 并管理宿主卸载。包导入后可从 Package Manager 的 Samples 中选择示例。

| 接入任务 | 文档与示例 |
|---|---|
| 初始化、重复初始化和冲突处理 | [开始使用](Documentation~/getting-started.md) · [内存采集示例](Samples~/BasicCapture/README.md) |
| 选择线上等级与关键事件 | [分级与准入结果](Documentation~/log-levels.md) |
| 配置本地文件和密钥 | [本地留存](Documentation~/local-journal.md) · [密钥与时间](Documentation~/key-and-time-providers.md) · [本地留存示例](Samples~/LocalJournal/README.md) |
| 登录、切号、暂停与卸载 | [身份与生命周期](Documentation~/Lifecycle.md) |
| 按 UID 回捞并注入上传服务 | [传输接入](Documentation~/transport.md) · [HTTP 适配器](Documentation~/Http-README.md) · [注入上传示例](Samples~/InjectedUpload/README.md) |

<a id="low-allocation-info"></a>

## C# 9 高频 Info 的 0 B 写法

初始化内置本地存储后，在业务事件发生时调用。普通 Info 的固定正文和事件 ID 可直接使用字符串字面量。业务已经持有的消息字符串也可原样传入。

```csharp
using Logos;

static void OnCheckoutOpened()
{
    LogosLog.Info("进入结算页", "checkout.open");
}

static void OnRetryScheduled(int taskId, int attempt)
{
    LogosLog.InfoFormat("任务 {0} 开始第 {1} 次重试", taskId, attempt);
}
```

在默认 C# 9 下，`"任务 " + taskId`、`$"任务 {taskId}"` 和 `string.Format(...)` 都会在日志方法收到参数前生成正文。即使使用 `InfoFormat`，传入 `taskId.ToString()` 也会提前生成字符串。像上例一样把整数直接传给固定模板，可以省掉这些业务侧临时字符串。模板支持 1～15 个参数，可以重复引用同一个编号。

<a id="model-logging"></a>

### 复杂 Model 如何记录

假设订单模型已有整数订单号、状态枚举和明细列表。可以在状态变化时读取三个现成值，组成一条可搜索的业务日志：

```csharp
LogosLog.InfoFormat("订单 {0} 状态码 {1} 明细数 {2}",
    order.Id, (int)order.Status, order.Items.Count);
```

这里假定 `Items` 是已加载的列表，三个属性只读取现有数据。优先选择能关联同一笔业务、解释状态变化的字段。传入整个 `order` 会依赖模型的格式化实现；属性内部若拼接文本、复制集合或序列化，取值本身仍可能分配。需要汇总集合时优先使用已有的计数或统计值。

**确实需要完整快照时**，由业务先判断是否命中一次性排障条件或采样，再对当时的模型生成快照。先限定字段、集合长度并移除凭据等敏感内容，再序列化和提交。JSON 字符串会分配，长正文还受 SDK 截断限制；需要保证完整的大快照时，应保存为独立诊断文件，只在日志里记录可关联的快照 ID。

**0 B 的适用条件。** 这里测量的是一次普通 Info 准入在生产线程产生的托管分配。使用内置存储、模板缓存稳定、按常见基础类型格式化且成功借到记录和文本缓冲时，最多 128 个 UTF-16 单元的正文可走短槽；129～512 个单元还需要可用的中号槽。首次使用模板、复杂格式、自定义对象、消息过长、池满或队列高水位时均可能产生分配。生产线程的测量不包含 worker，Android 和 iOS 的实际帧耗时仍需真机验证。[格式语法与准入结果](Documentation~/log-levels.md)

# Logos

Logos 为原生 Android / iOS App 中的 Unity 运行时收集线上问题现场。一个 UPM 包提供 显式业务日志采集、分级准入、加密本地留存和按诊断 UID 回捞。应用可以注入自己的上传服务。

## 安装

在 Unity 2022.3 的 Package Manager 中选择 **Add package from git URL**，输入下方地址，然后在业务程序集引用 `Logos`。当前包版本为 `0.4.0-preview.1`。

```text
https://github.com/zhangguozhong/Logos.git?path=/Packages/com.company.logos
```

## 接入顺序

1. 在 Unity 主线程初始化并保留返回的会话。线上留存模式还需提供密钥，并等待存储就绪。[初始化](Packages/com.company.logos/Documentation~/getting-started.md) · [本地留存](Packages/com.company.logos/Documentation~/local-journal.md)
2. 使用 `LogosLog` 记录业务日志，默认仅接收显式上报。宿主可选择采集 Unity 异常，或同时采集 Error 和 Assert。在关键业务节点使用 `KeyInfo`，登录、切号和登出时更新诊断 UID。[分级与丢弃](Packages/com.company.logos/Documentation~/log-levels.md) · [登录、切号与安全卸载](Packages/com.company.logos/Documentation~/Lifecycle.md)
3. 需要回捞时注入上传服务并提供当前授权。宿主卸载前在主线程轮询停止入口，直到会话允许卸载。[上传与回捞](Packages/com.company.logos/Documentation~/transport.md)

## 高频业务日志怎么写

Unity 2022.3 默认使用 C# 9。在业务脚本顶部添加 `using Logos;`。固定消息或已有字符串直接传给 `Info`；消息包含变量时，用固定模板和已有参数调用 `InfoFormat`。

```csharp
LogosLog.Info("进入结算页", "checkout.open");
LogosLog.InfoFormat("下载任务 {0} 已完成 {1}%", taskId, percent);
```

业务侧用 `+` 拼接变量、用 `$"..."` 插值或调用 `ToString()` 都可能在进入 SDK 前创建字符串，即使日志随后被限流，这笔成本也已经发生。复杂 Model 优先记录排障需要的 ID、状态码和数量。[Model 示例与完整快照的处理](Packages/com.company.logos/README.md#model-logging)

使用内置本地存储时，常见短消息在缓存稳定且成功借到缓冲的条件下，提交一次可达到**生产线程 GC Alloc 0 B**。初始化、后台写入和业务参数求值各有自己的分配成本。[包内用法与回退条件](Packages/com.company.logos/README.md#low-allocation-info)

## 性能与适用范围

本机 Unity 编辑器的三档五对测试中，默认实现的后台线程 CPU 波动在 100 条/s 时超过 15% 门槛，1,000 和 10,000 条/s 两档在本轮达标。Android/iOS 真机帧耗时、持续能耗及宿主卸载仍待验证。[最新压测结果](Docs/benchmarks/unity-mixed-load.md)

[文档导航](Docs/README.md) · [验收标准](Docs/acceptance.md)

## 离线读取回捞日志

排障人员可单独下载 logos-cli，用导出密钥将一个或多个回捞批次合并为文本或 JSONL 时间线。Unity 应用继续通过上方的 UPM 地址安装 SDK。[中文使用说明](cli/README.md) · [下载 logos-cli](https://github.com/zhangguozhong/Logos/releases/tag/logos-cli-v0.1.0)

桌面版支持拖入批次、解密导出、定位首个异常和按 UID、日期或关键词筛选。图形工具独立于 Unity 包。[GUI 使用说明](gui/README.md) · [下载桌面版](https://github.com/zhangguozhong/Logos/releases/tag/logos-decoder-v0.1.0)

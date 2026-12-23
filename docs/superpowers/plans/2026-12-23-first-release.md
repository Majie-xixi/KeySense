# KeySense 首版 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** 在 Windows 桌面离线完成指法与英文训练，保留历史并按弱项复练。

**Architecture:** Core 定义消息，Engine 持有训练状态，Infrastructure 管理持久化，App 转发和渲染，Tests 独立运行。

**Tech Stack:** .NET 10、WPF、MVVM Toolkit、SQLite、xUnit。

**Spec:** [架构 v1.1](../specs/2026-12-23-keysense-design.md)

## Global Constraints

不上传数据，不保存逐键历史。仅虚构测试输入。计时、判分、切题不得进入 App。以下路径相对各自的 src/KeySense.* 工程，测试在 tests/KeySense.Tests。

## Review Focus

- 焦点切换或绘制频率不改变结果。
- 词中退格修复不丢失首错。
- 低速仍能解锁，手动解锁不清除弱项。
- 重试保存不重复累计，坏课程可以回退。
- 输入法事件不能造成双重输入。

### Task 1 独立训练
- [x] Core/Models.cs 定义 Input、Snapshot、Round，Tests/SessionTests.cs 先断言 pant 对 plant 只漏一字、cat dog 计 7 字符、跳词计分母、12 秒间隔扣 7 秒、不同刷新次数结果一致。
- [x] dotnet test 先验证缺失 Session，再在 Engine/Session.cs 实现 Session.Send(Input)、Snapshot Read()，使用 TimeProvider，Engine/Alignment.cs 实现最少编辑对齐。复跑测试应通过。

### Task 2 调度与保存
- [x] Tests/ProgressTests.cs 断言 29/30 次边界、低速 95%、手动解锁重启保留、重复保存相同 Round 只有一条、损坏课程回退。
- [x] dotnet test 验证失败后在 Engine/Coach.cs 实现选课与解锁，Infrastructure/Store.cs 提供 Save(Round)、History() 和汇总导出，按唯一 ID 写入。复跑测试。

### Task 3 桌面与交付
- [x] App/MainWindow.xaml 和 MainWindow.xaml.cs 绑定快照，键盘转发不重复，加入进度、手动解锁、历史、报告、导入和保存重试。App/App.xaml.cs 组装依赖。
- [x] dotnet test、dotnet publish src/KeySense.App -c Release，使用临时数据目录验证启动及输入，检查隐私边界。只交付本地文件。


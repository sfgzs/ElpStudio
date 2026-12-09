# C# WPF：离线设备点检模拟台

此 EplStudio 原生 C# WPF 工程使用 `project.json` 清单和纯 C# 控件构造源码，不包含 Visual Studio `.csproj` 或 XAML。它演示数据绑定、命令、事件驱动 UI 和不会阻塞窗口的异步操作；只模拟两台本地设备，不连接 PLC、串口、网络或真实生产线，“开始点检”不会写入任何设备。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → WPF 工业点检模拟台”打开工程，按 F5（生成并运行）显示窗口。窗体和控件由 `MainWindow.cs` 中的 C# 代码创建；`Program.cs` 负责启动 WPF `Application`。

选择模拟设备并点击“开始点检”。进度条、设备状态和状态消息会随模拟过程更新；窗口仍可移动和响应操作。点击“取消”会取消当前等待并恢复按钮状态。每个模拟步骤约 350 毫秒。

## 阅读路线

1. `MainWindow.cs` 通过 WPF `Binding` 把设备列表、所选设备、进度、状态和命令连接到 ViewModel；进度属性是只读状态，因此 ProgressBar 使用 `Mode=OneWay`。
2. `Program.cs` 创建 `Application` 并运行主窗口；不需要 XAML 标记编译或 Visual Studio 工程。
3. `EquipmentViewModel` 实现 `INotifyPropertyChanged`，通过 `ICommand` 控制开始/取消，使用 `CancellationTokenSource` 管理操作生命周期，并把错误写到 UI 状态区。
4. `LocalEquipmentSimulator` 用 `Task.Delay(..., token)` 模拟耗时 I/O；异步等待不阻塞 WPF Dispatcher。模拟器通过接口注入，测试可替换为确定性实现。
5. 点击取消后观察状态变为“已取消”；模拟器故障时 ViewModel 明确显示错误而不会报告“正常”。

## 边界与要求

- 目标框架为 `net8.0-windows` 并启用 WPF，只能在 Windows 桌面运行；需要 Windows 上的 .NET 8 SDK。
- 业务状态和模拟器放在 ViewModel 层；当前项目不含 PLC 驱动、真实设备写操作或凭据。
- 真实设备项目还需设计权限、连接超时、取消/断线、操作确认和审计；不能把本例的 UI 状态或模拟结果当现场设备状态。
- ViewModel 的平台无关状态流由 `EplStudio.Tests` 单元测试覆盖，无需启动窗口即可测试成功、取消和错误路径。

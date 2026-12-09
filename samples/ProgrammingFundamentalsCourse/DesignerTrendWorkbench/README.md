# C# 设计器案例：实时趋势曲线

设计器目前支持教学常用控件，但没有图表控件。本案例演示一种可扩展做法：**在 `forms/MainForm.json` 里放一个 `Border` 作为绘图占位容器，由 C# code-behind 往里面注入 `Canvas` + `Polyline` + `DispatcherTimer`**，界面布局仍由设计器决定，复杂可视化交给代码。呼应 EPL 案例 `TemperaturePressureTrend`、`IndustrialHistorianDemo`，但这里是 C# 独立路径。

## 运行

从“文件 → 教学案例 → C# 与 .NET”打开工程并按 F5：选择设备，点“开始采集”，每 300 ms 追加一个点并刷新折线与状态栏；切换设备会清空曲线；再次点击按钮停止。

## 教学点

- **占位容器模式**：设计器负责控件位置与尺寸（`趋势容器.Width/Height`），code-behind 负责 `Child`、`PointCollection` 和定时器。这样不用为每种图表控件都改代码生成器。
- **确定性仿真**：`TrendRules.NextValue` 用 `sin` 公式而非随机数，课堂上每次运行曲线一致，也方便写断言；**仿真值不是真实采集值，不能作为报警或控制依据**。
- **规则与 UI 解耦**：`TrendRules` 只返回 `double` 与 `(double X, double Y)` 元组，不引用任何 WPF 类型，因此可被不启动窗口的测试直接引用；`ToPoints` 负责把数值映射到画布并做 `[0,1]` 钳位。
- `Format` 用 `CultureInfo.InvariantCulture`，避免不同区域设置把小数点写成逗号（这是本课程反复强调的坑）。
- `ComboBox.SelectionChangedHandler` → `SelectionChanged`、`Button.ClickHandler` → `Click`，与生成器契约一致。

## 文件职责

| 文件 | 说明 |
|---|---|
| `forms/MainForm.json` | Label / TextBlock / ComboBox / Button / Border 占位 / StatusBar |
| `MainForm.cs` | 注入 Canvas + Polyline、DispatcherTimer 采样、事件方法 |
| `TrendRules.cs` | 可单测的确定性公式、阈值、格式化、坐标映射 |
| `Program.cs` | `[STAThread] Main` |
| 构建期 `Designer.g.cs` | 控件字段、Canvas 坐标、已声明事件的绑定 |

## 练习

1. 在设计器里把 `Border` 拉宽，观察 `ToPoints` 如何按新宽度重新分布采样点。
2. 给 `TrendRules` 增加阈值线数据，在 `重绘` 里再画一条 `Polyline`。
3. 为 `ToPoints` 补空序列、单点、超范围值与零尺寸的边界测试。

## 边界

没有图表库、缩放、游标、历史持久化或真实设备驱动；`DispatcherTimer` 在 UI 线程上按 300 ms 触发，关闭窗口后随应用结束。阈值只是教学演示，不是工业报警逻辑。

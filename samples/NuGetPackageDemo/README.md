# NuGet 包教学案例

本案例演示在 EplStudio C# 工程中使用 .NET 自带的 `System.Text.Json` 与第三方 NuGet 包 `Newtonsoft.Json`。两种序列化器分别执行对象往返，并逐字段检查姓名、年级、分数列表和计算属性；`JObject` 演示动态配置，损坏 JSON 会被捕获并给出可读提示。程序将控制台输出设为无 BOM UTF-8，确保 IDE 控制台中的中文正常显示。

## 直接运行

1. 在 EplStudio 的“文件 → 教学案例”中打开“NuGet 包：JSON 序列化与还原”，或打开本目录的 `project.json`。
2. 确认工程语言为 C#，并在“文件 → 管理 NuGet 包…”查看已配置的 `Newtonsoft.Json` 13.0.3。
3. 点击“生成并运行”。首次运行会连接 NuGet 源还原包；IDE 下方“程序控制台”会分别显示系统 JSON 与 Newtonsoft JSON、每个字段的往返校验、动态配置和损坏配置的恢复提示，不会额外打开命令窗口。使用“调试运行”时会生成调试符号，但不会启动 Windows 外部实时调试器。
4. 断开网络但保留本机 NuGet 缓存后再次运行，可观察 NuGet 使用全局包缓存；首次还原仍需要可访问配置的包源。

## 手动添加与版本练习

1. 在包管理器中移除 `Newtonsoft.Json`，保存工程后重新生成。编译器会指出 `Newtonsoft` 命名空间和类型无法解析。
2. 重新添加 `Newtonsoft.Json`，可搜索包名并选择稳定版本；保存并生成后即可使用。
3. 尝试将版本切换到另一个明确版本并再次生成。工程清单保存的是固定版本，恢复和编译使用该版本及其传递依赖。
4. 不要为了消除错误而随意升级版本；先查看包的目标框架、依赖、许可与安全公告，再做升级并运行验证。

## 工程结构与关键概念

- `project.json` 的 `Language` 为 `csharp`，`EntryFile` 指向 `main.cs`，`NuGetPackages` 保存包 ID 和版本。
- `main.cs` 中的 `using Newtonsoft.Json;` 是 C# 命名空间导入；它不会下载或添加包。实际包引用由工程的 NuGet 包清单提供。
- 生成时 EplStudio 先按清单还原包，再用还原后的程序集编译，并把运行所需的依赖文件部署到程序输出目录。
- `System.Text.Json` 随 .NET 提供，无需添加包；`Newtonsoft.Json` 由 `project.json` 固定引用 13.0.3，用于演示第三方依赖管理。两者各自序列化再反序列化同一学生对象，并校验姓名、年级、分数集合和平均分。此练习展示基本差别，不代表所有配置/多态场景下行为完全相同。
- 如果还原失败，先检查网络、NuGet 源、包 ID/版本和 `dotnet` SDK；若编译报找不到类型，检查包管理器清单与代码中的命名空间；若启动时报缺少程序集，检查输出目录和部署依赖。

## JSON 错误恢复

示例中的 `JObject.Parse` 使用独立损坏 JSON 输入，捕获 `JsonReaderException` 后显示纠正提示；示例不会把损坏配置静默替换成有效默认值。实际应用还应对必需字段和业务范围做校验，参见 `ProgrammingFundamentalsCourse/CSharpBasics` 的第 13 课。输出目录中的 NuGet 运行依赖由 IDE 还原并部署；首次还原需要配置可用的包源，离线运行则需要本机已有对应版本缓存。

## NuGet 配置的等价形式

在普通 SDK 风格 C# 项目中，同一引用通常写在 `.csproj`：

```xml
<ItemGroup>
  <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
</ItemGroup>
```

EplStudio 教学工程将包声明存放在 `project.json` 的 `NuGetPackages` 中，由 IDE 生成临时还原工程，因此无需手动维护 `.csproj`。

# EPL 调用 NuGet 包教学案例

本案例演示 **EPL 工程直接使用 NuGet 包 API**，不是 C# 工程。EPL 代码连续并嵌套调用 `Newtonsoft.Json` 的序列化、泛型反序列化和 JSON Token 比较方法，展示从包配置、还原、编译到运行的完整流程。

## 运行步骤

1. 在 EplStudio 的“文件 → 教学案例”中打开“EPL 调用 NuGet 包”，或打开本目录的 `project.json`。
2. 点击“文件 → 管理 NuGet 包…”，确认工程包含 `Newtonsoft.Json` 13.0.3。这里的包引用保存于 `project.json`，而不是 `using` 或 `引用` 语句。
3. 点击“生成并运行”。首次运行需要还原包，联网访问 NuGet 源；成功后控制台会显示 JSON 字符串、还原文本及多个 API 调用的往返校验结果。
4. 也可以移除包再生成，观察编译器报告找不到 `Newtonsoft` 命名空间；重新添加包后再次生成。

## EPL 调用写法

```epl
文本 原始文本 = "你好，NuGet！";
文本 JSON文本 = Newtonsoft.Json.JsonConvert.SerializeObject(原始文本);
文本 还原文本 = Newtonsoft.Json.JsonConvert.DeserializeObject<文本>(JSON文本);
逻辑 JSON结构一致 = Newtonsoft.Json.Linq.JToken.DeepEquals(
    Newtonsoft.Json.Linq.JToken.Parse(JSON文本),
    Newtonsoft.Json.Linq.JToken.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(还原文本)));
输出(JSON文本);
输出(还原文本);
输出(JSON结构一致);
```

EPL 以完整类型名调用静态 API；一个表达式中可嵌套多个 NuGet 方法调用，泛型方法也可在方法名后指定类型参数。此处 `文本` 会转译为 C# `string`，`Newtonsoft.Json.JsonConvert.DeserializeObject<文本>(...)` 会生成针对已还原 NuGet 程序集的 `DeserializeObject<string>(...)` 调用。`JToken.DeepEquals` 内部再调用两个 `JToken.Parse` 和一次序列化，演示同一包中不同类型和方法的组合调用。输入方法名时，NuGet 语义补全也会提供泛型类型参数占位符；选中补全项时，说明提示会读取 NuGet 包随附的 XML 文档，显示方法用途、参数及返回值说明。

## 关键概念

- `project.json` 中的 `NuGetPackages` 指定包 ID 和固定版本；包管理器负责维护此清单。
- NuGet 包提供编译期引用及运行期依赖；EplStudio 生成时先还原依赖，再编译并部署运行需要的文件。
- C# 的 `using Newtonsoft.Json;` 仅导入命名空间，不会下载包。EPL 的 `引用 页面名;` 是代码页引用，也不是 NuGet 包安装指令。
- 遇到还原失败，检查网络、包源和版本；遇到编译错误，确认包清单里有包且代码中的完整类型名正确；运行时缺少程序集则保留构建日志并检查部署输出。
- 升级版本前，先确认包支持目标框架，检查传递依赖和安全公告，然后重新生成并验证。

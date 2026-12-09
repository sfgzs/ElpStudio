# C# 特性、反射校验与插件发现

`CSharpBasics` 讲了类与属性，但没有讲「给成员贴标签、运行时读取」；`ToolboxPluginDemo` 是 EPL 工具箱插件清单。本案例用最小可测模型补齐这块空白。

## 运行

打开工程按 F5，输入 1–4 运行单课、0 全部、`q` 退出，或带 `--all`。只扫描本程序集内的类型，不加载外部 DLL、不访问文件系统。

| 课 | 内容 |
|---|---|
| 1 | `[RequiredField]` 自定义特性 + `GetCustomAttribute` + `PropertyInfo.GetValue` 校验 |
| 2 | `[ValidatorPlugin]` 标记 + `Assembly.GetTypes()` 扫描，最小插件发现 |
| 3 | 类型元数据与 `AttributeUsage` |
| 4 | 反射代价、缓存与源生成器的取舍说明 |

## 教学要点

- **特性本身不做任何事**：`[RequiredField]` 只是元数据，行为完全由 `ReflectionRules.Validate` 决定。这是理解数据注解、序列化特性和 ORM 映射的基础。
- **校验规则可单测**：`Validate` 对空记录返回 1 条错误、对合法记录返回 0 条；`DiscoverValidatorTypes` 断言能找到 `DeviceValidator`。
- **插件发现要限定范围**：本例只扫描传入的 `Assembly`，不递归加载目录里的 DLL；真实插件系统还要处理版本冲突、卸载（`AssemblyLoadContext`）、权限与失败隔离。

## 边界

不实现 `AssemblyLoadContext` 卸载、动态编译、表达式树缓存或源生成器；`Validate` 只处理字符串空值，不处理范围、正则或嵌套对象。

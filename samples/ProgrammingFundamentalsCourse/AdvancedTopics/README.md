# C# 进阶：泛型、LINQ、多态与异步

这是 EplStudio 原生 C# 控制台工程，用 `project.json` 声明入口，不需要 Visual Studio `.csproj`。它把 `CSharpBasics` 之后最常单独考察的四个知识点放在一个小例子里：LINQ 筛选与投影、泛型方法、继承/多态、`async/await` 与取消令牌。

## 在 EplStudio 中运行

从“文件 → 教学案例 → C# 与 .NET → C# 进阶：泛型、LINQ 与异步”打开工程并按 F5。程序设置 UTF-8 输出后依次打印筛选结果、泛型返回值、多态描述、取消演示和临时文件往返结果。按 Ctrl+C 可触发文件练习的取消分支。

预期输出片段：

```text
LINQ 筛选结果：
76 分：合格
91 分：优秀
84 分：合格
泛型方法返回：EPL → C#
[通过] 取消令牌可中止等待，OperationCanceledException 已按预期处理。
异步文件读回 3 行。
```

## 阅读顺序

| 文件 | 知识点 |
|---|---|
| `Program.cs` | 组合调用、取消令牌超时演示、Ctrl+C 处理、UTF-8 输出 |
| `AdvancedTopicRules.cs` | 可独立测试的 LINQ/泛型/多态规则与临时文件往返 |

`FormatPassingScores` 先 `Where` 再 `Select`，阈值和等级边界集中在一处；`Echo<T>` 展示泛型方法保留调用方类型；`Inspector`/`Technician` 继承抽象 `Animal` 并各自覆盖 `Describe()`；`RoundTripTempFileAsync` 用 `WriteAllTextAsync`/`ReadAllTextAsync` 与取消令牌，并在 `finally` 中删除系统临时目录里的文件。

## 练习与边界

- 把 `FormatPassingScores(scores, 90)` 改为按优秀过滤，确认只保留 91 分。
- 给 `Echo<T>` 传入 `int`、`string` 或自定义类型，观察类型推断。
- 新增一个 `Animal` 子类并放入数组，确认 `DescribeWorkers` 不需修改就能多态输出。
- 在文件往返前取消令牌，确认 `OperationCanceledException` 被按预期处理且临时文件仍被清理。

示例只在系统临时目录创建 UTF-8 文本文件，不访问网络、数据库、硬件或用户资料；异常和清理失败会写入错误输出，不伪装成功。行为测试位于 `src/EplStudio.Tests/AdvancedTopicsTests.cs`。

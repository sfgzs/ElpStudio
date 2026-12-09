# EPL 语言能力多窗口实训台

## 学习目标

把第 16 阶段新增的十二个 EPL 能力实训案例整合到六个子窗口：语法、类型、诊断、报表、属性与边界。原控制台案例保留为可脚本化 --all 自测版，本工作台提供可交互的多窗口版本。

**本工程是多窗口综合工作台**：原先分散的 12 个同类单窗体案例已按主题整合到本工程的不同子窗口，用一个总览窗体导航。所有子窗口共享 `main.e` 中的静态变量，通过 `Xxx.窗口打开;` 互相跳转，`MainForm.窗口打开;` 返回总览。

## 子窗口

| 窗体 | 标题 | 功能 |
|---|---|---|
| `SyntaxLab` | 八课语法选择器 | 按课号分派语法演示并输出 [通过] 断言；把控制台版 EplSyntaxLessons 的八课搬到窗口里逐课查看。 |
| `TypesLab` | 结构体、枚举、接口与可空值 | 对照值复制与引用复制、枚举状态迁移、接口多态与可空值；把控制台版类型案例变成可点选的说明表。 |
| `DiagnosticsLab` | 异常分类、线程计划与正则测试 | 选择异常类型生成捕获分支、生成线程执行计划、实时测试正则规则；把三个控制台诊断案例合成一个交互窗口。 |
| `ReportLab` | 分页文本、HTML 预览与 CSV 导出 | 用真实报表 API 生成分页文本、导出 HTML 打印预览与 CSV，并演示目标已存在时明确拒绝覆盖。 |
| `PropertyLab` | 窗体与控件属性代码控制 | 用统一属性 API 读取、写入、读回并恢复窗体属性，同时列出控件属性目录；把属性工作台与窗体运行时案例合并。 |
| `BoundaryLab` | 能力边界对照与编译错误排查 | 列出 EPL↔C# 能力对照与六个真实修复过的编译错误；把边界对照与排错案例合并成速查窗口。 |

## 已并入的原案例

- `EplSyntaxLessons`
- `EplOopTypesLab`
- `EplExceptionHandlingLab`
- `EplThreadingLab`
- `EplRegexLab`
- `EplReportPrintLab`
- `EplDesignerPropertyWorkbench`
- `EplWindowRuntimeLab`
- `EplUnsafeInteropLab`
- `EplCaseSelfTestLab`
- `EplCapabilityBoundaryLab`
- `EplCompileErrorClinic`

这些目录仍然保留在 `samples/` 下，作为**单知识点速查版**；本工作台是**整合实训版**。教学菜单的「EPL 多窗口综合实训」分组优先推荐本工作台。

## 关键知识点

- 原控制台案例保留为 --all 自测版。
- 报表 API 会写文件，目标已存在时明确拒绝覆盖。
- 统一属性 API 与属性面板读写同一份数据。
- 能力边界明确哪些特性必须切到 C#。

1. 多窗体工程的 `project.json` 必须列出 `FormNames` 与 `MainFormName`。
2. 所有 `forms/*.e` 会合并成同一个 EPL 程序，因此**子程序名与控件名必须全局唯一**；本工程用纯中文前缀区分。
3. `引用 main;` 引入入口文件的静态变量；`引用 <窗体名>;` 后可用 `<窗体名>.窗口打开;`。
4. `设置控件文本` / `控件文本` 按控件名查找，名字重复会串到别的窗体。

## 边界

- 全部离线运行：不访问公网、不连接真实 PLC/设备、不写用户目录，也不打开数据库服务。
- 网络/协议子窗口演示的是**帧格式、状态机、配置校验与计划生成**，需要连接真实端点时请改用对应的单知识点案例并按其 README 获得授权。
- 本工作台不替代生产网络客户端；TLS 证书校验、凭据保护与超时/取消策略请按各原案例说明处理。

## 自动验证

`EplMultiWindowSuiteTests` 断言：工程清单与 `FormNames` 齐全、每个子窗口控件数达标、控件名与 `ClickHandler` 全局唯一且都有对应子程序、README 列出全部已并入案例。`verification-temp/verify_epl_suites.py` 用真实编译宿主逐个构建，要求 `Ok=true` 且 0 错误 0 警告。

# EPL 数据与数据库多窗口实训

## 学习目标

把 CSV 表格、只读数据浏览、SQLite 台账、数据库选型、远程连接与管理后台六个分散案例整合为五个子窗口；补齐「只读浏览 vs 可编辑 CRUD」「自动写入误区」的对照，以及远程连接的完整检查清单。

**本工程是多窗口综合工作台**：原先分散的 6 个同类单窗体案例已按主题整合到本工程的不同子窗口，用一个总览窗体导航。所有子窗口共享 `main.e` 中的静态变量，通过 `Xxx.窗口打开;` 互相跳转，`MainForm.窗口打开;` 返回总览。

## 子窗口

| 窗体 | 标题 | 功能 |
|---|---|---|
| `CsvLab` | CSV 解析、转义与生成 | 拆分 CSV 字段、演示逗号/引号/换行转义规则、生成带引号字段；把原 CSV 表格案例的语法规则单独做透。 |
| `SqliteReadLab` | SQLite 只读浏览与查询计划 | 生成只读查询计划、校验最大读取行数、说明 DatabaseTable 与 DataGrid 的边界；整合原只读表浏览案例。 |
| `SqliteCrudLab` | 参数化 CRUD、事务与分页 | 生成参数化 INSERT/UPDATE/DELETE 与绑定计划、说明事务原子性、计算分页 LIMIT/OFFSET；把原 SQLite 台账案例的写入流程拆成可核对的步骤。 |
| `DbSelectionLab` | 数据库选型与迁移清单 | 生成 SQLite / SQL Server / MySQL 对照表、校验场景规模、输出迁移检查清单；收拢原数据库选型案例的分阶段计划。 |
| `RemoteCheckLab` | 远程连接配置校验与清单 | 校验主机/端口/库类型并生成连接前检查清单；整合原远程连接案例，强调只连自己有权访问的测试环境。 |

## 已并入的原案例

- `CsvDataGridDemo`
- `DatabaseTableViewerDemo`
- `SqliteAssetLedger`
- `DatabaseSelectionWorkbench`
- `RemoteDatabaseConnectivityLab`
- `AdminPortalWorkbench`

这些目录仍然保留在 `samples/` 下，作为**单知识点速查版**；本工作台是**整合实训版**。教学菜单的「EPL 多窗口综合实训」分组优先推荐本工作台。

## 关键知识点

- CSV 转义规则与行列数一致性是导入前置条件。
- DatabaseTable 只读，写入必须走参数化 SQL。
- 主表写入与审计事件放在同一事务里提交。
- SQLite 单写者模型不适合高频多写者场景。
- 远程连接只做配置校验，不主动连接生产主机。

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

# SQLite DatabaseTable 只读数据浏览实训

> **已并入综合工作台**：本案例已并入 [`EplDataSuiteWorkbench`](../EplDataSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例专门演示工具箱中的 `DatabaseTable`：从随案例分发的 SQLite 文件读取 `Assets` 表和 `PriorityAssets` 视图，自动生成列并以只读方式显示。无需安装或启动数据库服务。

## 使用步骤

1. 从“教学案例 → 工具箱控件实训 → SQLite DatabaseTable 只读数据浏览实训”打开案例。
2. 窗体加载时会显示完整设备台账及重点巡检视图，并统计两者的记录数。
3. 点击“刷新两个数据表”重新读取 SQLite 数据。
4. 在设计器中选择任一 `DatabaseTable`，可调整数据库路径、表/视图名称和最大读取行数。最大行数范围为 1–10000。

## 数据文件与路径

样例数据库位于 `resources/DatabaseTableViewerDemo.sqlite`。项目编译时，编译宿主会把项目 `resources` 目录复制到生成程序旁边；控件和 EPL 刷新函数都使用相同的相对路径。因此数据库必须在窗体创建之前存在，不能等到 `LoadedHandler` 才创建，否则 `DatabaseTable` 初始化读取会先失败。

这是随案例提供的只读样例库。`DatabaseTable` 会在创建控件时读取数据库，默认只读，并通过“刷新两个数据表”重新加载。案例没有对这个资源库执行写入；练习建库、迁移、参数化 CRUD 和可编辑表格，请使用“SQLite 设备台账”案例。若想尝试修改 SQL 或数据，请先复制整个案例及数据库文件。

数据库课程其余案例：`DatabaseSelectionWorkbench` 介绍选型并练习基础 SQLite CRUD；`SqliteAssetLedger` 深入迁移、分页、事务、备份恢复和 CSV；`RemoteDatabaseConnectivityLab` 由用户显式操作 MySQL、SQL Server 或 Access 连接测试。远程连接只应指向你有权访问的测试环境。

## DatabaseTable 与 DataGrid

- `DatabaseTable`：从 SQLite 的表或视图直接读取数据，自动生成列，只读，适合快速浏览。
- `DataGrid`：可通过 EPL 填充/绑定数据；配合 SQLite 编辑 API 可以执行显式编辑、提交或撤销工作流。
- 两者不要混为“自动写入数据库”：`DatabaseTable` 不提供行编辑或自动保存。

引用 main;
引用 Production;
引用 Quality;
引用 Maintenance;
引用 Traceability;

子程序 初始化总览() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\mes.db";
		如果 (!工作区.FileExists("mes.db")) { SQLite创建数据库(数据库路径); }
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS LineStatus (Id INTEGER PRIMARY KEY CHECK (Id = 1), IsRunning INTEGER NOT NULL DEFAULT 0, CurrentBatch TEXT NOT NULL DEFAULT '', UpdatedAtUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')))",
			"CREATE TABLE IF NOT EXISTS Batches (Id INTEGER PRIMARY KEY AUTOINCREMENT, BatchCode TEXT NOT NULL UNIQUE, ProductName TEXT NOT NULL, PlannedQuantity INTEGER NOT NULL CHECK (PlannedQuantity > 0), ProducedCount INTEGER NOT NULL DEFAULT 0, InspectedCount INTEGER NOT NULL DEFAULT 0, DefectCount INTEGER NOT NULL DEFAULT 0, Status TEXT NOT NULL CHECK (Status IN ('计划','生产中','已完成')), CreatedAtUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), CompletedAtUtc TEXT NOT NULL DEFAULT '')",
			"CREATE INDEX IF NOT EXISTS IX_Batches_StatusCreated ON Batches (Status, CreatedAtUtc)",
			"CREATE TABLE IF NOT EXISTS TraceEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), BatchCode TEXT NOT NULL DEFAULT '', Area TEXT NOT NULL, EventType TEXT NOT NULL, Operator TEXT NOT NULL, Notes TEXT NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_TraceEvents_BatchTime ON TraceEvents (BatchCode, TimestampUtc)",
			"CREATE TABLE IF NOT EXISTS MaintenanceOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, Equipment TEXT NOT NULL, BatchCode TEXT NOT NULL DEFAULT '', Priority TEXT NOT NULL, Description TEXT NOT NULL, AssignedTo TEXT NOT NULL DEFAULT '', Status TEXT NOT NULL CHECK (Status IN ('待处理','处理中','已完成')), CreatedAtUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), CompletedAtUtc TEXT NOT NULL DEFAULT '')",
			"CREATE INDEX IF NOT EXISTS IX_MaintenanceOrders_Status ON MaintenanceOrders (Status, CreatedAtUtc)",
			"INSERT INTO LineStatus (Id, IsRunning, CurrentBatch) SELECT 1, 0, '' WHERE NOT EXISTS (SELECT 1 FROM LineStatus WHERE Id = 1)"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		文本[] 恢复命令 = [
			"UPDATE LineStatus SET IsRunning = 0, UpdatedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = 1 AND IsRunning = 1",
			"INSERT INTO TraceEvents (BatchCode, Area, EventType, Operator, Notes) SELECT CurrentBatch, '生产', '应用启动恢复停机', '系统', '离线模拟状态已恢复为停止' FROM LineStatus WHERE Id = 1 AND changes() > 0"
		];
		变量 恢复参数 = [[], []];
		SQLite执行事务(数据库路径, 恢复命令, 恢复参数);
		刷新总览();
		设置控件文本("状态信息", "MES 综合案例就绪 · schema v" + 结构版本 + " · 共享本地 SQLite · 全部数据离线模拟");
		总览看板提示条.可见性 = "Collapsed";
		总览追加日志("总览初始化：schema v" + 结构版本 + "，模拟产线已恢复停机。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "MES 初始化失败：" + 错误.Message);
		总览看板提示条.可见性 = "Visible";
		设置控件文本("总览看板提示条", "总览初始化失败：" + 错误.Message);
		总览追加日志("总览初始化失败：" + 错误.Message);
	}
}

子程序 刷新总览() {
	尝试 {
		模拟产线运行中 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT IsRunning FROM LineStatus WHERE Id = 1")) == 1;
		当前批次 = Convert.ToString(SQLite查询单值(数据库路径, "SELECT CurrentBatch FROM LineStatus WHERE Id = 1"));
		如果 (当前批次 == "") { 当前批次 = "—"; }
		变量 总产量 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(ProducedCount), 0) FROM Batches");
		变量 已检数量 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(InspectedCount), 0) FROM Batches");
		变量 不良数量 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(DefectCount), 0) FROM Batches");
		变量 抽检不良率 = SQLite查询单值(数据库路径, "SELECT CASE WHEN COALESCE(SUM(InspectedCount), 0) = 0 THEN 0 ELSE ROUND(100.0 * SUM(DefectCount) / SUM(InspectedCount), 2) END FROM Batches");
		变量 待处理工单 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM MaintenanceOrders WHERE Status <> '已完成'");
		变量 未完成批次 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Batches WHERE Status <> '已完成'");
		变量 已完成批次 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Batches WHERE Status = '已完成'");
		变量 批次总数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Batches");
		变量 批次完成率 = 0;
		如果 (批次总数 > 0) { 批次完成率 = Convert.ToInt32(Convert.ToDouble(已完成批次) * 100 / Convert.ToDouble(批次总数)); }
		设置控件文本("产线状态", 模拟产线运行中 ? "运行中" : "停止");
		设置控件文本("批次状态", 当前批次);
		设置控件文本("生产统计", "产出：" + 总产量 + " · 已检：" + 已检数量 + " · 不良：" + 不良数量 + " · 抽检不良率：" + 抽检不良率 + "%");
		设置控件文本("待办统计", "待处理工单：" + 待处理工单 + " · 未完成批次：" + 未完成批次);
		设置控件文本("状态信息", "共享 MES 数据已刷新 · 产线 " + (模拟产线运行中 ? "运行" : "停止") + " · 当前批次 " + 当前批次);
		产线状态.字号 = 30;
		产线状态.前景 = 模拟产线运行中 ? "#FF1B7F3A" : "#FFB54708";
		批次状态.字号 = 20;
		批次状态.前景 = "#FF145DA0";
		设置控件文本("总览看板不良率", 抽检不良率 + " %");
		总览看板不良率.字号 = 30;
		总览看板不良率.前景 = "#FFB42318";
		设置控件文本("总览看板待办", 待处理工单);
		总览看板待办.字号 = 30;
		总览看板待办.前景 = "#FF6941C6";
		总览看板达成进度.值 = 批次完成率;
		如果 (模拟产线运行中) {
			总览看板状态灯.填充 = "#FF1B7F3A";
			设置控件文本("总览看板状态灯文本", "产线运行中 · 模拟");
		} 否则 {
			总览看板状态灯.填充 = "#FFB54708";
			设置控件文本("总览看板状态灯文本", "产线停止 · 模拟");
		}
		列表<文本> 摘要 = new 列表<文本>();
		摘要.添加("已完成批次：" + 已完成批次 + " / " + 批次总数 + " · 占比 " + 批次完成率 + " %");
		摘要.添加("未完成批次：" + 未完成批次 + " · 待处理工单：" + 待处理工单);
		摘要.添加("当前批次：" + 当前批次 + " · 产出 " + 总产量 + " · 已检 " + 已检数量);
		总览看板待办列表.数据源 = 摘要;
		总览看板提示条.可见性 = "Collapsed";
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "刷新总览失败：" + 错误.Message);
		总览看板提示条.可见性 = "Visible";
		设置控件文本("总览看板提示条", "刷新总览失败：" + 错误.Message);
		总览追加日志("刷新总览失败：" + 错误.Message);
	}
}

子程序 打开生产窗口() { Production.窗口打开; }
子程序 打开质量窗口() { Quality.窗口打开; }
子程序 打开维修窗口() { Maintenance.窗口打开; }
子程序 打开追溯窗口() { Traceability.窗口打开; }
子程序 显示方案说明() {
	设置控件文本("状态信息", "方案：共享 SQLite + 五个独立窗体；业务记录通过 TraceEvents 串成按批次可查的事件链。安全：不会对真实设备发出命令。");
	总览追加日志("查看方案说明：共享库 + 五窗体，事件链按批次追溯。");
}

子程序 总览追加日志(行) {
	设置控件文本("总览看板日志", 控件文本("总览看板日志") + "\n" + 行);
}

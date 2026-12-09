引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\traceability.db";
		如果 (!工作区.FileExists("traceability.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS Recipes (Id INTEGER PRIMARY KEY AUTOINCREMENT, RecipeCode TEXT NOT NULL UNIQUE, ProductName TEXT NOT NULL, Version TEXT NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1)",
			"CREATE TABLE IF NOT EXISTS RecipeMaterials (Id INTEGER PRIMARY KEY AUTOINCREMENT, RecipeCode TEXT NOT NULL, RecipeVersion TEXT NOT NULL, MaterialCode TEXT NOT NULL, TargetQuantity REAL NOT NULL, Unit TEXT NOT NULL)",
			"CREATE TABLE IF NOT EXISTS ProductionBatches (Id INTEGER PRIMARY KEY AUTOINCREMENT, BatchCode TEXT NOT NULL UNIQUE, RecipeCode TEXT NOT NULL, RecipeVersion TEXT NOT NULL, ProductName TEXT NOT NULL, PlannedQuantity INTEGER NOT NULL CHECK (PlannedQuantity > 0), Status TEXT NOT NULL CHECK (Status IN ('生产中','已完成')), CreatedAtUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), CompletedAtUtc TEXT NOT NULL DEFAULT '')",
			"CREATE INDEX IF NOT EXISTS IX_ProductionBatches_CreatedAt ON ProductionBatches (CreatedAtUtc)",
			"CREATE TABLE IF NOT EXISTS BatchTrace (Id INTEGER PRIMARY KEY AUTOINCREMENT, BatchId INTEGER NOT NULL, BatchCode TEXT NOT NULL, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), EventType TEXT NOT NULL, ProcessStep TEXT NOT NULL, MaterialLot TEXT NOT NULL, ActualQuantity REAL NOT NULL CHECK (ActualQuantity >= 0), Operator TEXT NOT NULL, Notes TEXT NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_BatchTrace_BatchTime ON BatchTrace (BatchCode, TimestampUtc)",
			"INSERT INTO Recipes (RecipeCode, ProductName, Version, IsActive) SELECT 'T-01', '番茄酱', '2', 1 WHERE NOT EXISTS (SELECT 1 FROM Recipes WHERE RecipeCode = 'T-01')",
			"INSERT INTO Recipes (RecipeCode, ProductName, Version, IsActive) SELECT 'J-02', '苹果汁', '1', 1 WHERE NOT EXISTS (SELECT 1 FROM Recipes WHERE RecipeCode = 'J-02')",
			"INSERT INTO RecipeMaterials (RecipeCode, RecipeVersion, MaterialCode, TargetQuantity, Unit) SELECT 'T-01', '2', '番茄原浆', 70, 'kg' WHERE NOT EXISTS (SELECT 1 FROM RecipeMaterials WHERE RecipeCode = 'T-01' AND RecipeVersion = '2' AND MaterialCode = '番茄原浆')",
			"INSERT INTO RecipeMaterials (RecipeCode, RecipeVersion, MaterialCode, TargetQuantity, Unit) SELECT 'T-01', '2', '饮用水', 20, 'kg' WHERE NOT EXISTS (SELECT 1 FROM RecipeMaterials WHERE RecipeCode = 'T-01' AND RecipeVersion = '2' AND MaterialCode = '饮用水')",
			"INSERT INTO RecipeMaterials (RecipeCode, RecipeVersion, MaterialCode, TargetQuantity, Unit) SELECT 'T-01', '2', '调味料', 10, 'kg' WHERE NOT EXISTS (SELECT 1 FROM RecipeMaterials WHERE RecipeCode = 'T-01' AND RecipeVersion = '2' AND MaterialCode = '调味料')",
			"INSERT INTO RecipeMaterials (RecipeCode, RecipeVersion, MaterialCode, TargetQuantity, Unit) SELECT 'J-02', '1', '苹果浓缩汁', 30, 'kg' WHERE NOT EXISTS (SELECT 1 FROM RecipeMaterials WHERE RecipeCode = 'J-02' AND RecipeVersion = '1' AND MaterialCode = '苹果浓缩汁')",
			"INSERT INTO RecipeMaterials (RecipeCode, RecipeVersion, MaterialCode, TargetQuantity, Unit) SELECT 'J-02', '1', '饮用水', 70, 'kg' WHERE NOT EXISTS (SELECT 1 FROM RecipeMaterials WHERE RecipeCode = 'J-02' AND RecipeVersion = '1' AND MaterialCode = '饮用水')"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		刷新批次();
		设置控件文本("操作状态", "配方与批次追溯库就绪 · schema v" + 结构版本 + " · 本地离线仿真");
		追加看板日志("看板初始化完成 · 配方与批次追溯库 schema v" + 结构版本);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "追溯库初始化失败：" + 错误.Message);
	}
}

子程序 刷新批次() {
	尝试 {
		变量 总数 = SQLite刷新表格分页("批次表格", 数据库路径, "ProductionBatches", 1, 100, "CreatedAtUtc", 真, "Status", "");
		批次总数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM ProductionBatches"));
		生产中批次 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM ProductionBatches WHERE Status = '生产中'"));
		已完成批次 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM ProductionBatches WHERE Status = '已完成'"));
		设置控件文本("操作状态", "批次列表已刷新 · 当前 " + 总数 + " 条");
		刷新追溯();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新批次失败：" + 错误.Message);
	}
}

子程序 创建批次() {
	尝试 {
		文本 配方文本 = Convert.ToString(配方选择.SelectedItem);
		文本 批次编码 = 控件文本("批次号");
		整数 计划数 = Convert.ToInt32(控件文本("计划数量"));
		文本 配方编码 = 配方文本 == "番茄酱 T-01 · v2" ? "T-01" : 配方文本 == "苹果汁 J-02 · v1" ? "J-02" : "";
		如果 (配方编码 == "" || 批次编码 == "" || 计划数 <= 0) {
			设置控件文本("操作状态", "请选择有效配方，填写唯一批次号和大于零的计划数量。");
			返回;
		}
		文本[] 创建批次SQL = [
			"INSERT INTO ProductionBatches (BatchCode, RecipeCode, RecipeVersion, ProductName, PlannedQuantity, Status) SELECT $p0, RecipeCode, Version, ProductName, $p1, '生产中' FROM Recipes WHERE RecipeCode = $p2 AND IsActive = 1",
			"INSERT INTO BatchTrace (BatchId, BatchCode, EventType, ProcessStep, MaterialLot, ActualQuantity, Operator, Notes) SELECT Id, BatchCode, '批次创建', '建档', '', 0, '系统', '配方版本已快照保存' FROM ProductionBatches WHERE BatchCode = $p0 AND changes() > 0"
		];
		变量 创建批次参数 = [[批次编码, 计划数, 配方编码], [批次编码]];
		变量 创建结果 = SQLite执行事务(数据库路径, 创建批次SQL, 创建批次参数);
		如果 (创建结果[0] == 0) {
			设置控件文本("操作状态", "创建失败：批次号可能重复，或所选配方已停用。");
			返回;
		}
		设置控件文本("追溯批次号", 批次编码);
		刷新批次();
		设置控件文本("操作状态", "批次 " + 批次编码 + " 已建立；配方编号和版本已固定到批次记录。");
		追加看板日志("创建批次 " + 批次编码 + " · 配方 " + 配方编码 + " · 计划 " + 计划数 + " kg · 版本已快照");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "创建批次失败：请检查批次号和计划数量。" + 错误.Message);
	}
}

子程序 添加追溯记录() {
	尝试 {
		文本 批次编码 = 控件文本("追溯批次号");
		文本 工序 = Convert.ToString(工序选择.SelectedItem);
		文本 物料批号文本 = 控件文本("物料批号");
		小数 实投数量 = Convert.ToDouble(控件文本("实际数量"));
		文本 记录人名称 = 控件文本("记录人");
		文本 备注 = 控件文本("追溯备注");
		如果 (批次编码 == "" || 工序 == "" || 记录人名称 == "" || 实投数量 < 0) {
			设置控件文本("操作状态", "批次号、工序和记录人不能为空，实投数量不能为负数。");
			返回;
		}
		如果 (工序 == "备料" && 物料批号文本 == "") {
			设置控件文本("操作状态", "备料工序必须填写原料批号以支持物料追溯。");
			返回;
		}
		文本[] 命令 = [
			"INSERT INTO BatchTrace (BatchId, BatchCode, EventType, ProcessStep, MaterialLot, ActualQuantity, Operator, Notes) SELECT Id, BatchCode, '生产追溯', $p0, $p1, $p2, $p3, $p4 FROM ProductionBatches WHERE BatchCode = $p5 AND Status = '生产中' AND $p2 >= 0"
		];
		变量 追溯参数 = [[工序, 物料批号文本, 实投数量, 记录人名称, 备注, 批次编码]];
		变量 追溯结果 = SQLite执行事务(数据库路径, 命令, 追溯参数);
		如果 (追溯结果[0] == 0) {
			设置控件文本("操作状态", "记录失败：批次不存在或已完成，无法继续添加生产记录。");
			返回;
		}
		刷新追溯();
		设置控件文本("操作状态", "批次 " + 批次编码 + " 的 " + 工序 + " 追溯记录已保存。");
		追加看板日志("追溯记录 · 批次 " + 批次编码 + " · 工序 " + 工序 + " · 实投 " + 实投数量 + " · 记录人 " + 记录人名称);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "添加追溯记录失败：" + 错误.Message);
	}
}

子程序 完成批次() {
	尝试 {
		文本 批次编码 = 控件文本("追溯批次号");
		文本 处理人名称 = 控件文本("记录人");
		如果 (批次编码 == "" || 处理人名称 == "") {
			设置控件文本("操作状态", "请输入批次号和操作人后再完成批次。");
			返回;
		}
		文本[] 完工SQL = [
			"UPDATE ProductionBatches SET Status = '已完成', CompletedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE BatchCode = $p0 AND Status = '生产中'",
			"INSERT INTO BatchTrace (BatchId, BatchCode, EventType, ProcessStep, MaterialLot, ActualQuantity, Operator, Notes) SELECT Id, BatchCode, '批次完成', '完工', '', 0, $p1, '批次关闭' FROM ProductionBatches WHERE BatchCode = $p0 AND Status = '已完成' AND NOT EXISTS (SELECT 1 FROM BatchTrace WHERE BatchId = ProductionBatches.Id AND EventType = '批次完成')"
		];
		变量 完工参数 = [[批次编码], [批次编码, 处理人名称]];
		变量 完工结果 = SQLite执行事务(数据库路径, 完工SQL, 完工参数);
		如果 (完工结果[0] == 0) {
			设置控件文本("操作状态", "完成失败：批次不存在或已完成。");
			返回;
		}
		刷新批次();
		刷新追溯();
		设置控件文本("操作状态", "批次 " + 批次编码 + " 已完成，后续追溯记录将被拒绝。");
		追加看板日志("完成批次 " + 批次编码 + " · 处理人 " + 处理人名称 + " · 后续追溯记录将被拒绝");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "完成批次失败：" + 错误.Message);
	}
}

子程序 刷新追溯() {
	尝试 {
		文本 批次编码 = 控件文本("追溯批次号");
		SQLite刷新表格分页("追溯表格", 数据库路径, "BatchTrace", 1, 100, "TimestampUtc", 真, "BatchCode", 批次编码);
		追溯记录数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM BatchTrace"));
		刷新看板外观();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新追溯流水失败：" + 错误.Message);
	}
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	如果 (批次总数 == 0) {
		配方状态灯.填充 = "#FFB54708";
		配方状态文本.文本 = "● 等待创建批次";
		配方状态文本.前景 = "#FFB54708";
		配方提示条.可见性 = "Visible";
	} 否则 如果 (生产中批次 == 0) {
		配方状态灯.填充 = "#FF1B7F3A";
		配方状态文本.文本 = "● 全部批次已完成";
		配方状态文本.前景 = "#FF1B7F3A";
		配方提示条.可见性 = "Collapsed";
	} 否则 {
		配方状态灯.填充 = "#FF1B7F3A";
		配方状态文本.文本 = "● 生产进行中";
		配方状态文本.前景 = "#FF1B7F3A";
		配方提示条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	配方批次总数.文本 = 批次总数;
	配方批次总数.字号 = 30;
	配方批次总数.前景 = "#FF145DA0";
	配方生产中.文本 = 生产中批次;
	配方生产中.字号 = 30;
	配方生产中.前景 = 生产中批次 > 0 ? "#FFB54708" : "#FF667085";
	配方已完成.文本 = 已完成批次;
	配方已完成.字号 = 30;
	配方已完成.前景 = "#FF14804A";
	配方追溯数.文本 = 追溯记录数;
	配方追溯数.字号 = 30;
	配方追溯数.前景 = "#FF1769AA";
	' 进度条：已完成批次 / 批次总数（属性 API 驱动）
	配方完成进度.最大值 = 100;
	配方完成进度.值 = 批次总数 > 0 ? 已完成批次 / Convert.ToDouble(批次总数) * 100.0 : 0.0;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	小数 完成率 = 批次总数 > 0 ? 已完成批次 / Convert.ToDouble(批次总数) * 100.0 : 0.0;
	文本[] 摘要行 = [
		"批次：" + 批次总数 + " 个 · 生产中 " + 生产中批次 + " · 已完成 " + 已完成批次,
		"追溯记录：" + 追溯记录数 + " 条 · 完成率 " + 完成率 + "%",
		"配方版本在批次创建时冻结快照",
		"批次完成后拒绝新的追溯记录",
		"数据库：traceability.db · 本机离线"
	];
	配方摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(配方日志.文本);
	如果 (现有日志 == "") {
		配方日志.文本 = "· " + 消息;
	} 否则 {
		配方日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

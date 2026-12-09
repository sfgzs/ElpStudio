引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\production.db";
		如果 (!工作区.FileExists("production.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS WorkOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, WorkOrderNo TEXT NOT NULL UNIQUE CHECK(length(trim(WorkOrderNo)) BETWEEN 1 AND 40), ProductCode TEXT NOT NULL CHECK(length(trim(ProductCode)) BETWEEN 1 AND 40), PlannedQty INTEGER NOT NULL CHECK(PlannedQty > 0), GoodQty INTEGER NOT NULL DEFAULT 0 CHECK(GoodQty >= 0), ScrapQty INTEGER NOT NULL DEFAULT 0 CHECK(ScrapQty >= 0), Status TEXT NOT NULL CHECK(Status IN ('生产中','待检','已放行')), CreatedAtUtc TEXT NOT NULL DEFAULT(strftime('%Y-%m-%dT%H:%M:%fZ','now')), CHECK(GoodQty + ScrapQty <= PlannedQty))",
			"CREATE INDEX IF NOT EXISTS IX_WorkOrders_StatusCreated ON WorkOrders(Status, CreatedAtUtc)",
			"CREATE TABLE IF NOT EXISTS ProductionEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, WorkOrderId INTEGER NOT NULL REFERENCES WorkOrders(Id), EventKey TEXT NOT NULL UNIQUE CHECK(length(trim(EventKey)) BETWEEN 1 AND 80), EventType TEXT NOT NULL, TimestampUtc TEXT NOT NULL DEFAULT(strftime('%Y-%m-%dT%H:%M:%fZ','now')), Operator TEXT NOT NULL CHECK(length(trim(Operator)) BETWEEN 1 AND 40), Message TEXT NOT NULL, GoodDelta INTEGER NOT NULL DEFAULT 0 CHECK(GoodDelta >= 0), ScrapDelta INTEGER NOT NULL DEFAULT 0 CHECK(ScrapDelta >= 0))",
			"CREATE INDEX IF NOT EXISTS IX_ProductionEvents_WorkOrderTime ON ProductionEvents(WorkOrderId, TimestampUtc)",
			"CREATE TABLE IF NOT EXISTS QualityInspections (Id INTEGER PRIMARY KEY AUTOINCREMENT, WorkOrderId INTEGER NOT NULL REFERENCES WorkOrders(Id), InspectionNo TEXT NOT NULL CHECK(length(trim(InspectionNo)) BETWEEN 1 AND 80), TimestampUtc TEXT NOT NULL DEFAULT(strftime('%Y-%m-%dT%H:%M:%fZ','now')), SampleQty INTEGER NOT NULL CHECK(SampleQty > 0), DefectCount INTEGER NOT NULL CHECK(DefectCount >= 0 AND DefectCount <= SampleQty), Decision TEXT NOT NULL CHECK(Decision IN ('合格','隔离')), Inspector TEXT NOT NULL CHECK(length(trim(Inspector)) BETWEEN 1 AND 40), UNIQUE(WorkOrderId, InspectionNo))",
			"CREATE INDEX IF NOT EXISTS IX_QualityInspections_WorkOrderTime ON QualityInspections(WorkOrderId, TimestampUtc)"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		刷新全部数据();
		设置控件文本("操作状态", "工业工单数据库已就绪 · schema v" + 结构版本 + " · 当前工作区持久化存储");
		更新状态栏("就绪 · SQLite 本地生产流程仿真");
		追加看板日志("看板初始化完成 · 工单/事件/抽检数据库 schema v" + 结构版本);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "生产实训数据库初始化失败：" + 错误.Message);
		更新状态栏("数据库初始化失败 · 查看操作状态");
	}
}

子程序 创建工单() {
	尝试 {
		文本 工单号 = 控件文本("工单号");
		文本 产品编码 = 控件文本("产品编码");
		工单号 = 工单号.Trim();
		产品编码 = 产品编码.Trim();
		整数 计划数量 = Convert.ToInt32(控件文本("计划数量"));
		如果 (工单号 == "" || 产品编码 == "" || 计划数量 <= 0) {
			设置控件文本("操作状态", "工单号、产品编码不能为空，计划数量必须大于 0。");
			返回;
		}
		文本[] 命令 = [
			"INSERT INTO WorkOrders (WorkOrderNo, ProductCode, PlannedQty, Status) VALUES ($p0, $p1, $p2, '生产中')",
			"INSERT INTO ProductionEvents (WorkOrderId, EventKey, EventType, Operator, Message) SELECT last_insert_rowid(), $p0, '工单创建', $p1, '工单创建并进入生产中' WHERE changes() > 0"
		];
		变量 参数组 = [[工单号, 产品编码, 计划数量], [工单号 + "-CREATE", "调度员"]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		刷新全部数据();
		设置控件文本("操作状态", "工单 " + 工单号 + " 已建立并进入生产中；创建事件与工单同事务提交。");
		追加看板日志("创建工单 " + 工单号 + " · 产品 " + 产品编码 + " · 计划 " + 计划数量);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "创建工单失败（工单号不可重复）：" + 错误.Message);
	}
}

子程序 提交报工() {
	尝试 {
		文本 工单号 = 控件文本("报工工单号");
		文本 流水号 = 控件文本("报工流水号");
		文本 操作员 = 控件文本("报工人员");
		工单号 = 工单号.Trim();
		流水号 = 流水号.Trim();
		操作员 = 操作员.Trim();
		整数 良品数 = Convert.ToInt32(控件文本("报工良品数"));
		整数 不良数 = Convert.ToInt32(控件文本("报工不良数"));
		如果 (工单号 == "" || 流水号 == "" || 操作员 == "" || 良品数 < 0 || 不良数 < 0 || 良品数 + 不良数 <= 0) {
			设置控件文本("操作状态", "请填写工单、唯一流水号和操作员；报工数量必须为非负数且合计大于 0。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE WorkOrders SET GoodQty = GoodQty + $p0, ScrapQty = ScrapQty + $p1, Status = CASE WHEN GoodQty + ScrapQty + $p0 + $p1 = PlannedQty THEN '待检' ELSE '生产中' END WHERE WorkOrderNo = $p2 AND Status = '生产中' AND GoodQty + ScrapQty + $p0 + $p1 <= PlannedQty AND NOT EXISTS (SELECT 1 FROM ProductionEvents WHERE EventKey = $p3)",
			"INSERT INTO ProductionEvents (WorkOrderId, EventKey, EventType, Operator, Message, GoodDelta, ScrapDelta) SELECT Id, $p0, '生产报工', $p1, $p2, $p3, $p4 FROM WorkOrders WHERE WorkOrderNo = $p5 AND changes() > 0"
		];
		变量 参数组 = [[良品数, 不良数, 工单号, 流水号], [流水号, 操作员, "良品 " + 良品数 + " / 不良 " + 不良数, 良品数, 不良数, 工单号]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		刷新全部数据();
		如果 (结果[0] == 1) {
			设置控件文本("操作状态", "报工已原子提交 · " + 工单号 + " · 良品 " + 良品数 + " / 不良 " + 不良数 + "；重复流水号会整体回滚。");
		} 否则 {
			设置控件文本("操作状态", "报工未应用：工单不存在/已完工，或数量会超过计划数；没有追加事件。");
		}
		追加看板日志("报工 " + 工单号 + " · 良品 " + 良品数 + " / 不良 " + 不良数 + " · " + (结果[0] == 1 ? "已原子提交" : "未应用"));
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "报工失败（重复流水号或数据库约束拒绝，事务已回滚）：" + 错误.Message);
	}
}

子程序 记录抽检() {
	尝试 {
		文本 工单号 = 控件文本("检验工单号");
		文本 检验编号 = 控件文本("检验编号");
		文本 检验员 = 控件文本("检验员");
		工单号 = 工单号.Trim();
		检验编号 = 检验编号.Trim();
		检验员 = 检验员.Trim();
		整数 抽样数 = Convert.ToInt32(控件文本("抽样数量"));
		整数 不良数 = Convert.ToInt32(控件文本("样本不良数"));
		如果 (工单号 == "" || 检验编号 == "" || 检验员 == "" || 抽样数 <= 0 || 不良数 < 0 || 不良数 > 抽样数) {
			设置控件文本("操作状态", "请填写有效工单、检验编号和检验员；抽样数须大于 0，不良数在 0 到抽样数之间。");
			返回;
		}
		文本[] 命令 = [
			"INSERT INTO QualityInspections (WorkOrderId, InspectionNo, SampleQty, DefectCount, Decision, Inspector) SELECT Id, $p1, $p2, $p3, CASE WHEN $p3 = 0 THEN '合格' ELSE '隔离' END, $p4 FROM WorkOrders WHERE WorkOrderNo = $p0 AND Status = '待检' AND $p2 <= GoodQty + ScrapQty",
			"INSERT INTO ProductionEvents (WorkOrderId, EventKey, EventType, Operator, Message) SELECT WorkOrderId, $p0, '质量抽检', Inspector, '检验 ' || InspectionNo || '：' || Decision FROM QualityInspections WHERE Id = last_insert_rowid() AND changes() > 0"
		];
		变量 参数组 = [[工单号, 检验编号, 抽样数, 不良数, 检验员], [检验编号 + "-QC"]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		刷新全部数据();
		如果 (结果[0] == 1) {
			设置控件文本("操作状态", "抽检已记录 · 样本不良数 " + 不良数 + " · " + (不良数 == 0 ? "合格，可进入放行审批" : "隔离，不可放行"));
		} 否则 {
			设置控件文本("操作状态", "未记录抽检：工单尚未报满计划数、状态不在待检，或抽样数超出完工数量。");
		}
		追加看板日志("抽检 " + 检验编号 + " · 样本 " + 抽样数 + " · 不良 " + 不良数 + " · " + (结果[0] == 1 ? (不良数 == 0 ? "合格" : "隔离") : "未记录"));
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "抽检失败（检验编号重复或约束不满足，事务已回滚）：" + 错误.Message);
	}
}

子程序 质量放行() {
	尝试 {
		文本 工单号 = 控件文本("放行工单号");
		文本 审核人 = 控件文本("审核人");
		工单号 = 工单号.Trim();
		审核人 = 审核人.Trim();
		如果 (工单号 == "" || 审核人 == "") {
			设置控件文本("操作状态", "放行工单号和审核人不能为空。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE WorkOrders SET Status = '已放行' WHERE WorkOrderNo = $p0 AND Status = '待检' AND GoodQty + ScrapQty = PlannedQty AND EXISTS (SELECT 1 FROM QualityInspections WHERE WorkOrderId = WorkOrders.Id AND Decision = '合格' AND Id = (SELECT MAX(Id) FROM QualityInspections WHERE WorkOrderId = WorkOrders.Id))",
			"INSERT INTO ProductionEvents (WorkOrderId, EventKey, EventType, Operator, Message) SELECT Id, $p0, '质量放行', $p1, '最近一次抽检合格，审核放行' FROM WorkOrders WHERE WorkOrderNo = $p2 AND Status = '已放行' AND changes() > 0"
		];
		变量 参数组 = [[工单号], [工单号 + "-RELEASE", 审核人, 工单号]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		刷新全部数据();
		如果 (结果[0] == 1) {
			设置控件文本("操作状态", "工单 " + 工单号 + " 已通过最近一次合格抽检并由 " + 审核人 + " 放行；状态与审计事件同事务提交。");
		} 否则 {
			设置控件文本("操作状态", "放行被阻止：须完成计划报工且最近一次检验合格；请检查工单和检验记录。");
		}
		追加看板日志("质量放行 " + 工单号 + " · " + (结果[0] == 1 ? "成功（最近一次抽检合格）" : "被阻止"));
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "放行失败（工单已处理或审计流水冲突，事务已回滚）：" + 错误.Message);
	}
}

子程序 刷新全部数据() {
	尝试 {
		变量 工单数 = SQLite刷新表格分页("工单列表", 数据库路径, "WorkOrders", 1, 200, "CreatedAtUtc", 真, "WorkOrderNo", "");
		变量 检验数 = SQLite刷新表格分页("检验列表", 数据库路径, "QualityInspections", 1, 100, "TimestampUtc", 真, "InspectionNo", "");
		变量 事件数 = SQLite刷新表格分页("事件列表", 数据库路径, "ProductionEvents", 1, 100, "TimestampUtc", 真, "EventType", "");
		工单总数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders"));
		生产中工单 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders WHERE Status = '生产中'"));
		待检工单 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders WHERE Status = '待检'"));
		已放行工单 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders WHERE Status = '已放行'"));
		抽检记录数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM QualityInspections"));
		事件记录数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM ProductionEvents"));
		设置控件文本("操作状态", "数据刷新完成 · 工单 " + 工单数 + " · 抽检 " + 检验数 + " · 事件 " + 事件数);
		刷新看板外观();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新生产数据失败：" + 错误.Message);
	}
}

子程序 更新状态栏(状态) {
	设置控件文本("状态栏", 状态);
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	如果 (工单总数 == 0) {
		MES状态灯.填充 = "#FFB54708";
		MES状态文本.文本 = "● 等待创建工单";
		MES状态文本.前景 = "#FFB54708";
		MES提示条.可见性 = "Visible";
	} 否则 如果 (生产中工单 > 0) {
		MES状态灯.填充 = "#FF1B7F3A";
		MES状态文本.文本 = "● 生产进行中";
		MES状态文本.前景 = "#FF1B7F3A";
		MES提示条.可见性 = "Collapsed";
	} 否则 如果 (待检工单 > 0) {
		MES状态灯.填充 = "#FFB54708";
		MES状态文本.文本 = "● 有待检工单";
		MES状态文本.前景 = "#FFB54708";
		MES提示条.可见性 = "Collapsed";
	} 否则 {
		MES状态灯.填充 = "#FF1B7F3A";
		MES状态文本.文本 = "● 全部工单已放行";
		MES状态文本.前景 = "#FF1B7F3A";
		MES提示条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	MES工单总数.文本 = 工单总数;
	MES工单总数.字号 = 30;
	MES工单总数.前景 = "#FF145DA0";
	MES生产中.文本 = 生产中工单;
	MES生产中.字号 = 30;
	MES生产中.前景 = 生产中工单 > 0 ? "#FF175CD3" : "#FF667085";
	MES待检.文本 = 待检工单;
	MES待检.字号 = 30;
	MES待检.前景 = 待检工单 > 0 ? "#FFB54708" : "#FF667085";
	MES已放行.文本 = 已放行工单;
	MES已放行.字号 = 30;
	MES已放行.前景 = "#FF14804A";
	' 进度条：已放行工单 / 工单总数（属性 API 驱动）
	MES放行进度.最大值 = 100;
	MES放行进度.值 = 工单总数 > 0 ? 已放行工单 / Convert.ToDouble(工单总数) * 100.0 : 0.0;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	小数 放行率 = 工单总数 > 0 ? 已放行工单 / Convert.ToDouble(工单总数) * 100.0 : 0.0;
	文本[] 摘要行 = [
		"工单 " + 工单总数 + " · 生产中 " + 生产中工单 + " · 待检 " + 待检工单 + " · 已放行 " + 已放行工单,
		"抽检记录 " + 抽检记录数 + " 条 · 生产事件 " + 事件记录数 + " 条 · 放行率 " + 放行率 + "%",
		"报工边界：良品 + 不良 ≤ 计划数量",
		"放行条件：完工且最近一次抽检合格",
		"数据库：production.db · 单机离线"
	];
	MES摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(MES日志.文本);
	如果 (现有日志 == "") {
		MES日志.文本 = "· " + 消息;
	} 否则 {
		MES日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\maintenance.db";
		如果 (!工作区.FileExists("maintenance.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS WorkOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, Equipment TEXT NOT NULL, WorkType TEXT NOT NULL CHECK (WorkType IN ('故障维修','计划保养','点检任务')), Priority TEXT NOT NULL CHECK (Priority IN ('高','中','低')), Description TEXT NOT NULL, AssignedTo TEXT NOT NULL, Status TEXT NOT NULL CHECK (Status IN ('待派工','已派工','处理中','已完成')), CreatedAtUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), StartedAtUtc TEXT NOT NULL DEFAULT '', CompletedAtUtc TEXT NOT NULL DEFAULT '')",
			"CREATE INDEX IF NOT EXISTS IX_WorkOrders_StatusPriority ON WorkOrders (Status, Priority)",
			"CREATE INDEX IF NOT EXISTS IX_WorkOrders_CreatedAt ON WorkOrders (CreatedAtUtc)",
			"CREATE TABLE IF NOT EXISTS WorkOrderEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), WorkOrderId INTEGER NOT NULL, EventType TEXT NOT NULL, Operator TEXT NOT NULL, Notes TEXT NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_WorkOrderEvents_OrderTime ON WorkOrderEvents (WorkOrderId, TimestampUtc)",
			"INSERT INTO WorkOrders (Equipment, WorkType, Priority, Description, AssignedTo, Status) SELECT '循环泵 P-204', '故障维修', '高', '检查轴承温度偏高并确认润滑状态', '维修员 A', '待派工' WHERE NOT EXISTS (SELECT 1 FROM WorkOrders)",
			"INSERT INTO WorkOrders (Equipment, WorkType, Priority, Description, AssignedTo, Status) SELECT '包装机 PK-301', '计划保养', '中', '检查传动带张紧度并清理传感器', '维修员 B', '处理中' WHERE NOT EXISTS (SELECT 1 FROM WorkOrders WHERE Equipment = '包装机 PK-301' AND Description = '检查传动带张紧度并清理传感器')"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		刷新工单();
		刷新统计();
		设置控件文本("操作状态", "维护工单库已就绪 · schema v" + 结构版本 + " · 本地离线演示");
		隐藏提示();
		追加日志("看板初始化：工单库已就绪，schema v" + 结构版本 + "。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "工单库初始化失败：" + 错误.Message);
		显示提示("工单库初始化失败：" + 错误.Message);
		追加日志("初始化失败：" + 错误.Message);
	}
}

子程序 刷新工单() {
	尝试 {
		变量 总数 = SQLite刷新表格分页("工单表格", 数据库路径, "WorkOrders", 1, 100, "CreatedAtUtc", 真, "Status", "");
		刷新事件();
		设置控件文本("操作状态", "工单列表已刷新 · 当前 " + 总数 + " 条");
		刷新统计();
		隐藏提示();
		追加日志("刷新工单：当前 " + 总数 + " 条。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新工单失败：" + 错误.Message);
		显示提示("刷新工单失败：" + 错误.Message);
		追加日志("刷新工单失败：" + 错误.Message);
	}
}

子程序 刷新统计() {
	变量 待派工数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders WHERE Status = $p0", ["待派工"]);
	变量 处理中数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders WHERE Status = $p0", ["处理中"]);
	变量 已完成数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders WHERE Status = $p0", ["已完成"]);
	变量 工单总数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM WorkOrders");
	变量 完成率 = 0;
	如果 (工单总数 > 0) {
		完成率 = Convert.ToInt32(Convert.ToDouble(已完成数) * 100 / Convert.ToDouble(工单总数));
	}
	设置控件文本("待派工统计", 待派工数);
	设置控件文本("处理中统计", 处理中数);
	设置控件文本("已完成统计", 已完成数);
	设置控件文本("工单看板完成率", 完成率 + " %");
	待派工统计.字号 = 30;
	待派工统计.前景 = "#FFB54708";
	处理中统计.字号 = 30;
	处理中统计.前景 = "#FF145DA0";
	已完成统计.字号 = 30;
	已完成统计.前景 = "#FF1B7F3A";
	工单看板完成率.字号 = 30;
	工单看板完成率.前景 = "#FF6941C6";
	工单看板完成进度.值 = 完成率;
	如果 (完成率 >= 80) {
		工单看板状态灯.填充 = "#FF1B7F3A";
		设置控件文本("工单看板状态灯文本", "维护健康度良好");
	} 否则 如果 (完成率 >= 40) {
		工单看板状态灯.填充 = "#FFB54708";
		设置控件文本("工单看板状态灯文本", "维护积压 · 关注");
	} 否则 {
		工单看板状态灯.填充 = "#FFB42318";
		设置控件文本("工单看板状态灯文本", "维护积压 · 告警");
	}
	列表<文本> 摘要 = new 列表<文本>();
	摘要.添加("待派工：" + 待派工数 + " 单");
	摘要.添加("处理中：" + 处理中数 + " 单");
	摘要.添加("已完成：" + 已完成数 + " 单");
	摘要.添加("完成率：" + 完成率 + " %");
	工单看板状态列表.数据源 = 摘要;
}

子程序 刷新事件() {
	尝试 {
		SQLite刷新表格分页("事件表格", 数据库路径, "WorkOrderEvents", 1, 100, "TimestampUtc", 真, "EventType", "");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新工单事件失败：" + 错误.Message);
		显示提示("刷新工单事件失败：" + 错误.Message);
	}
}

子程序 创建工单() {
	尝试 {
		文本 设备 = Convert.ToString(设备选择.SelectedItem);
		文本 类型 = Convert.ToString(工单类型.SelectedItem);
		文本 等级 = Convert.ToString(优先级.SelectedItem);
		文本 执行人名称 = 控件文本("执行人");
		文本 描述 = 控件文本("任务描述");
		如果 (设备 == "" || 类型 == "" || 等级 == "" || 执行人名称 == "" || 描述 == "") {
			设置控件文本("操作状态", "设备、工单类型、优先级、执行人和任务描述均不能为空。");
			显示提示("创建工单失败：必填字段不能为空。");
			返回;
		}
		文本[] 命令 = [
			"INSERT INTO WorkOrders (Equipment, WorkType, Priority, Description, AssignedTo, Status) VALUES ($p0, $p1, $p2, $p3, $p4, '待派工')",
			"INSERT INTO WorkOrderEvents (WorkOrderId, EventType, Operator, Notes) VALUES (last_insert_rowid(), '创建', $p0, $p1)"
		];
		变量 参数组 = [[设备, 类型, 等级, 描述, 执行人名称], [执行人名称, 描述]];
		SQLite执行事务(数据库路径, 命令, 参数组);
		变量 最新编号 = SQLite查询单值(数据库路径, "SELECT MAX(Id) FROM WorkOrders");
		设置控件文本("工单编号", 最新编号);
		刷新工单();
		设置控件文本("操作状态", "工单 " + 最新编号 + " 已创建并进入待派工状态。");
		隐藏提示();
		追加日志("创建工单 " + 最新编号 + "：" + 设备 + " · " + 等级 + "优先级。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "创建工单失败：" + 错误.Message);
		显示提示("创建工单失败：" + 错误.Message);
		追加日志("创建工单失败：" + 错误.Message);
	}
}

子程序 派工() {
	尝试 {
		整数 编号 = Convert.ToInt32(控件文本("工单编号"));
		文本 处理人名称 = 控件文本("处理人");
		如果 (处理人名称 == "") {
			设置控件文本("操作状态", "处理人不能为空；未执行派工。");
			显示提示("派工失败：处理人不能为空。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE WorkOrders SET Status = '已派工', AssignedTo = $p0 WHERE Id = $p1 AND Status = '待派工'",
			"INSERT INTO WorkOrderEvents (WorkOrderId, EventType, Operator, Notes) SELECT $p0, '派工', $p1, $p2 WHERE changes() > 0"
		];
		变量 参数组 = [[处理人名称, 编号], [编号, 处理人名称, "派工至维修人员"]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) {
			设置控件文本("操作状态", "派工失败：工单不存在或当前状态不是待派工。");
			显示提示("派工失败：工单不存在或当前状态不是待派工。");
			返回;
		}
		刷新工单();
		设置控件文本("操作状态", "工单 " + 编号 + " 已派工给 " + 处理人名称 + "；事件已追溯记录。");
		隐藏提示();
		追加日志("派工：工单 " + 编号 + " → " + 处理人名称 + "。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "派工失败：请输入有效工单编号。" + 错误.Message);
		显示提示("派工失败：请输入有效工单编号。");
		追加日志("派工失败：" + 错误.Message);
	}
}

子程序 开始处理() {
	尝试 {
		整数 编号 = Convert.ToInt32(控件文本("工单编号"));
		文本 处理人名称 = 控件文本("处理人");
		如果 (处理人名称 == "") {
			设置控件文本("操作状态", "处理人不能为空；未开始工单。");
			显示提示("开始处理失败：处理人不能为空。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE WorkOrders SET Status = '处理中', AssignedTo = $p0, StartedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = $p1 AND Status = '已派工'",
			"INSERT INTO WorkOrderEvents (WorkOrderId, EventType, Operator, Notes) SELECT $p0, '开始处理', $p1, $p2 WHERE changes() > 0"
		];
		变量 参数组 = [[处理人名称, 编号], [编号, 处理人名称, "维修处理开始"]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) {
			设置控件文本("操作状态", "开始处理失败：工单不存在或当前状态不是已派工。");
			显示提示("开始处理失败：工单不存在或当前状态不是已派工。");
			返回;
		}
		刷新工单();
		设置控件文本("操作状态", "工单 " + 编号 + " 已进入处理中状态。");
		隐藏提示();
		追加日志("开始处理：工单 " + 编号 + "。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "开始处理失败：请输入有效工单编号。" + 错误.Message);
		显示提示("开始处理失败：请输入有效工单编号。");
		追加日志("开始处理失败：" + 错误.Message);
	}
}

子程序 标记完工() {
	尝试 {
		整数 编号 = Convert.ToInt32(控件文本("工单编号"));
		文本 处理人名称 = 控件文本("处理人");
		如果 (处理人名称 == "") {
			设置控件文本("操作状态", "处理人不能为空；未标记完工。");
			显示提示("完工失败：处理人不能为空。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE WorkOrders SET Status = '已完成', CompletedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = $p1 AND Status = '处理中'",
			"INSERT INTO WorkOrderEvents (WorkOrderId, EventType, Operator, Notes) SELECT $p0, '完工', $p1, $p2 WHERE changes() > 0"
		];
		变量 参数组 = [[处理人名称, 编号], [编号, 处理人名称, "工单处理完成"]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) {
			设置控件文本("操作状态", "完工登记失败：工单不存在或当前状态不是处理中。");
			显示提示("完工登记失败：工单不存在或当前状态不是处理中。");
			返回;
		}
		刷新工单();
		设置控件文本("操作状态", "工单 " + 编号 + " 已完成；状态变更与事件流水已在事务中保存。");
		隐藏提示();
		追加日志("标记完工：工单 " + 编号 + "，事件已在事务中保存。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "完工登记失败：请输入有效工单编号。" + 错误.Message);
		显示提示("完工登记失败：请输入有效工单编号。");
		追加日志("完工登记失败：" + 错误.Message);
	}
}

子程序 显示提示(信息) {
	设置控件文本("工单看板提示条", 信息);
	工单看板提示条.可见性 = "Visible";
}

子程序 隐藏提示() {
	工单看板提示条.可见性 = "Collapsed";
}

子程序 追加日志(行) {
	设置控件文本("工单看板日志", 控件文本("工单看板日志") + "\n" + 行);
}

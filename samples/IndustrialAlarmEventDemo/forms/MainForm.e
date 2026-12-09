引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\alarms.db";
		如果 (!工作区.FileExists("alarms.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS Alarms (Id INTEGER PRIMARY KEY AUTOINCREMENT, Tag TEXT NOT NULL, Message TEXT NOT NULL, Severity TEXT NOT NULL CHECK (Severity IN ('高','中','低')), Value REAL NOT NULL, LimitValue REAL NOT NULL, Unit TEXT NOT NULL, RaisedAtUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), Status TEXT NOT NULL CHECK (Status IN ('未确认','已确认','已恢复')), AcknowledgedBy TEXT NOT NULL DEFAULT '', AcknowledgedAtUtc TEXT NOT NULL DEFAULT '', RestoredAtUtc TEXT NOT NULL DEFAULT '')",
			"CREATE INDEX IF NOT EXISTS IX_Alarms_SeverityStatus ON Alarms (Severity, Status)",
			"CREATE INDEX IF NOT EXISTS IX_Alarms_RaisedAt ON Alarms (RaisedAtUtc)",
			"CREATE TABLE IF NOT EXISTS AlarmEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), AlarmId INTEGER NOT NULL, EventType TEXT NOT NULL, Operator TEXT NOT NULL, Message TEXT NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_AlarmEvents_Timestamp ON AlarmEvents (TimestampUtc)",
			"INSERT INTO Alarms (Tag, Message, Severity, Value, LimitValue, Unit, RaisedAtUtc, Status) SELECT 'P-101.TEMP.HI', '反应釜温度高高', '高', 86.4, 80.0, '°C', strftime('%Y-%m-%dT%H:%M:%fZ','now','-12 minutes'), '未确认' WHERE NOT EXISTS (SELECT 1 FROM Alarms)",
			"INSERT INTO Alarms (Tag, Message, Severity, Value, LimitValue, Unit, RaisedAtUtc, Status) SELECT 'P-204.VIB.HI', '循环泵振动偏高', '中', 7.8, 6.0, 'mm/s', strftime('%Y-%m-%dT%H:%M:%fZ','now','-9 minutes'), '已确认' WHERE NOT EXISTS (SELECT 1 FROM Alarms WHERE Tag = 'P-204.VIB.HI')",
			"INSERT INTO Alarms (Tag, Message, Severity, Value, LimitValue, Unit, RaisedAtUtc, Status) SELECT 'T-302.LEVEL.LO', '缓冲罐液位低', '低', 18.5, 25.0, '%', strftime('%Y-%m-%dT%H:%M:%fZ','now','-5 minutes'), '未确认' WHERE NOT EXISTS (SELECT 1 FROM Alarms WHERE Tag = 'T-302.LEVEL.LO')",
			"INSERT INTO AlarmEvents (AlarmId, EventType, Operator, Message) SELECT Id, '报警发生', '系统', Message FROM Alarms WHERE NOT EXISTS (SELECT 1 FROM AlarmEvents)",
			"UPDATE Alarms SET AcknowledgedBy = '演示操作员', AcknowledgedAtUtc = RaisedAtUtc WHERE Tag = 'P-204.VIB.HI' AND Status = '已确认' AND AcknowledgedBy = ''",
			"INSERT INTO AlarmEvents (AlarmId, EventType, Operator, Message) SELECT Id, '报警发生', '系统', Message FROM Alarms WHERE NOT EXISTS (SELECT 1 FROM AlarmEvents WHERE AlarmId = Alarms.Id AND EventType = '报警发生')",
			"INSERT INTO AlarmEvents (TimestampUtc, AlarmId, EventType, Operator, Message) SELECT AcknowledgedAtUtc, Id, '确认', AcknowledgedBy, '迁移补全既有确认记录' FROM Alarms WHERE Status = '已确认' AND AcknowledgedBy <> '' AND NOT EXISTS (SELECT 1 FROM AlarmEvents WHERE AlarmId = Alarms.Id AND EventType = '确认')"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		刷新报警();
		刷新事件();
		刷新统计();
		设置控件文本("当前状态", "报警库就绪 · schema v" + 结构版本 + " · 本地离线仿真");
		追加看板日志("看板初始化完成 · 报警数据库 schema v" + 结构版本 + " · 演示报警已加载");
	} 捕获(异常 错误) {
		设置控件文本("当前状态", "报警库初始化失败：" + 错误.Message);
	}
}

子程序 刷新报警() {
	尝试 {
		文本 等级 = Convert.ToString(等级筛选.SelectedItem);
		如果 (等级 == "" || 等级 == "全部") { 等级 = ""; }
		变量 总数 = SQLite刷新表格分页("报警表格", 数据库路径, "Alarms", 1, 200, "RaisedAtUtc", 真, "Severity", 等级);
		刷新统计();
		设置控件文本("当前状态", "报警列表已刷新 · 当前筛选匹配 " + 总数 + " 条 · 等级：" + (等级 == "" ? "全部" : 等级));
	} 捕获(异常 错误) {
		设置控件文本("当前状态", "刷新报警失败：" + 错误.Message);
	}
}

子程序 刷新事件() {
	尝试 {
		变量 总数 = SQLite刷新表格分页("事件表格", 数据库路径, "AlarmEvents", 1, 100, "TimestampUtc", 真, "EventType", "");
		设置控件文本("累计事件统计", "事件记录：" + 总数);
		报警事件数 = Convert.ToInt32(总数);
		刷新看板外观();
	} 捕获(异常 错误) {
		设置控件文本("当前状态", "刷新事件失败：" + 错误.Message);
	}
}

子程序 刷新统计() {
	变量 未确认数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Alarms WHERE Status = $p0", ["未确认"]);
	变量 高等级数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Alarms WHERE Severity = $p0 AND Status <> $p1", ["高", "已恢复"]);
	设置控件文本("未确认统计", "未确认：" + 未确认数);
	设置控件文本("高等级统计", "高等级：" + 高等级数);
	报警总数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Alarms"));
	报警未确认数 = Convert.ToInt32(未确认数);
	报警高等级数 = Convert.ToInt32(高等级数);
	报警已恢复数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Alarms WHERE Status = $p0", ["已恢复"]));
	刷新看板外观();
}

子程序 确认报警() {
	尝试 {
		整数 编号 = Convert.ToInt32(控件文本("报警编号"));
		文本 操作员名称 = 控件文本("操作员");
		如果 (操作员名称 == "") {
			设置控件文本("当前状态", "操作员不能为空；未执行确认。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE Alarms SET Status = '已确认', AcknowledgedBy = $p0, AcknowledgedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = $p1 AND Status = '未确认'",
			"INSERT INTO AlarmEvents (AlarmId, EventType, Operator, Message) SELECT $p0, '确认', $p1, $p2 WHERE changes() > 0"
		];
		变量 参数组 = [[操作员名称, 编号], [编号, 操作员名称, "操作员确认报警"]];
		变量 事务结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (事务结果[0] == 0) {
			设置控件文本("当前状态", "未找到该编号的未确认报警；记录可能不存在或已处置。");
			返回;
		}
		刷新报警();
		刷新事件();
		刷新统计();
		设置控件文本("当前状态", "报警 " + 编号 + " 已由 " + 操作员名称 + " 确认；事件已记录。");
		追加看板日志("确认报警 " + 编号 + " · 操作员 " + 操作员名称 + " · 已追加确认事件");
	} 捕获(异常 错误) {
		设置控件文本("当前状态", "确认失败：" + 错误.Message);
	}
}

子程序 模拟恢复() {
	尝试 {
		整数 编号 = Convert.ToInt32(控件文本("报警编号"));
		文本 操作员名称 = 控件文本("操作员");
		如果 (操作员名称 == "") {
			设置控件文本("当前状态", "操作员不能为空；未执行恢复。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE Alarms SET Status = '已恢复', RestoredAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = $p0 AND Status <> '已恢复'",
			"INSERT INTO AlarmEvents (AlarmId, EventType, Operator, Message) SELECT $p0, '模拟恢复', $p1, $p2 WHERE changes() > 0"
		];
		变量 参数组 = [[编号], [编号, 操作员名称, "模拟过程值恢复至正常范围"]];
		变量 事务结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (事务结果[0] == 0) {
			设置控件文本("当前状态", "未找到该编号的待恢复报警，或报警已经恢复。");
			返回;
		}
		刷新报警();
		刷新事件();
		刷新统计();
		设置控件文本("当前状态", "报警 " + 编号 + " 已模拟恢复；确认状态和恢复状态分别记录。");
		追加看板日志("模拟恢复 " + 编号 + " · 操作员 " + 操作员名称 + " · 确认历史保留");
	} 捕获(异常 错误) {
		设置控件文本("当前状态", "模拟恢复失败：" + 错误.Message);
	}
}

子程序 模拟新报警() {
	尝试 {
		文本[] 命令 = [
			"INSERT INTO Alarms (Tag, Message, Severity, Value, LimitValue, Unit, Status) VALUES ($p0, $p1, $p2, $p3, $p4, $p5, '未确认')",
			"INSERT INTO AlarmEvents (AlarmId, EventType, Operator, Message) VALUES (last_insert_rowid(), '报警发生', $p0, $p1)"
		];
		变量 参数组 = [["P-204.BRG.TEMP", "泵组轴承温度高", "高", 91.2, 85.0, "°C"], ["系统", "离线仿真生成新报警"]];
		SQLite执行事务(数据库路径, 命令, 参数组);
		变量 最新编号 = SQLite查询单值(数据库路径, "SELECT MAX(Id) FROM Alarms");
		刷新报警();
		刷新事件();
		刷新统计();
		设置控件文本("报警编号", 最新编号);
		设置控件文本("当前状态", "已生成一条高等级模拟报警，编号 " + 最新编号 + "；请观察列表和事件流水。");
		追加看板日志("模拟新报警 · 编号 " + 最新编号 + " · P-204.BRG.TEMP 高等级");
	} 捕获(异常 错误) {
		设置控件文本("当前状态", "生成模拟报警失败：" + 错误.Message);
	}
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	如果 (报警未确认数 > 0) {
		报警状态灯.填充 = "#FFB42318";
		报警状态文本.文本 = "● 存在未确认报警";
		报警状态文本.前景 = "#FFB42318";
		报警提示条.文本 = "⚠ 存在 " + 报警未确认数 + " 条未确认报警：请按流程确认或模拟恢复。";
		报警提示条.可见性 = "Visible";
	} 否则 如果 (报警总数 > 0) {
		报警状态灯.填充 = "#FF1B7F3A";
		报警状态文本.文本 = "● 报警已全部处置";
		报警状态文本.前景 = "#FF1B7F3A";
		报警提示条.可见性 = "Collapsed";
	} 否则 {
		报警状态灯.填充 = "#FFB54708";
		报警状态文本.文本 = "● 等待报警数据";
		报警状态文本.前景 = "#FFB54708";
		报警提示条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	未确认统计.文本 = 报警未确认数;
	未确认统计.字号 = 30;
	未确认统计.前景 = 报警未确认数 > 0 ? "#FFB42318" : "#FF667085";
	高等级统计.文本 = 报警高等级数;
	高等级统计.字号 = 30;
	高等级统计.前景 = 报警高等级数 > 0 ? "#FFD92D20" : "#FF667085";
	累计事件统计.文本 = 报警事件数;
	累计事件统计.字号 = 30;
	累计事件统计.前景 = "#FF344054";
	报警已恢复数.文本 = 报警已恢复数;
	报警已恢复数.字号 = 30;
	报警已恢复数.前景 = "#FF14804A";
	' 进度条：已处置报警 / 报警总数（属性 API 驱动）
	报警处置进度.最大值 = 100;
	报警处置进度.值 = 报警总数 > 0 ? (报警总数 - 报警未确认数) / Convert.ToDouble(报警总数) * 100.0 : 0.0;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	小数 处置率 = 报警总数 > 0 ? (报警总数 - 报警未确认数) / Convert.ToDouble(报警总数) * 100.0 : 0.0;
	文本[] 摘要行 = [
		"报警 " + 报警总数 + " 条 · 未确认 " + 报警未确认数 + " · 已恢复 " + 报警已恢复数,
		"高等级未恢复：" + 报警高等级数 + " · 事件记录：" + 报警事件数 + " 条",
		"处置率：" + 处置率 + "% · 确认与恢复分别记录",
		"筛选等级：" + Convert.ToString(等级筛选.SelectedItem),
		"数据库：alarms.db · 不读取 PLC"
	];
	报警摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(报警日志.文本);
	如果 (现有日志 == "") {
		报警日志.文本 = "· " + 消息;
	} 否则 {
		报警日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\historian.db";
		如果 (!工作区.FileExists("historian.db")) {
			SQLite创建数据库(数据库路径);
		}
		SQLite配置历史数据库(数据库路径);
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS Samples (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), Tag TEXT NOT NULL, Value REAL NOT NULL, Unit TEXT NOT NULL, Quality INTEGER NOT NULL DEFAULT 192, BatchId INTEGER NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_Samples_TagTimestamp ON Samples (Tag, TimestampUtc)",
			"CREATE INDEX IF NOT EXISTS IX_Samples_Timestamp ON Samples (TimestampUtc)"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		温度趋势.ClearPoints = 真;
		压力趋势.ClearPoints = 真;
		查询并回放();
		设置控件文本("运行状态", "历史数据库已就绪 · schema v" + 结构版本 + " · SQLite WAL · 仅离线仿真");
		追加看板日志("看板初始化完成 · 本地 historian schema v" + 结构版本 + " · WAL 已启用");
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "历史库初始化失败：" + 错误.Message);
	}
}

子程序 开始采集() {
	如果 (模拟运行中 == 假) {
		模拟运行中 = 真;
		历史采样器.Start();
		设置控件文本("运行状态", "采集运行中 · 每 2 秒提交一批 4 个点位 · 仅在本机生成模拟数据");
		刷新看板外观();
		追加看板日志("采集启动 · 每 2 秒一个事务提交 4 个模拟点位");
	}
}

子程序 暂停采集() {
	模拟运行中 = 假;
	历史采样器.Stop();
	设置控件文本("运行状态", "采集已暂停；已提交的历史记录保留在本地 SQLite 数据库。");
	刷新看板外观();
	追加看板日志("采集暂停 · 已提交历史记录保留在本地数据库");
}

子程序 单步采样() {
	采集一个批次();
}

子程序 采集一个批次() {
	尝试 {
		采样序号++;
		小数 周期位置 = Convert.ToDouble(采样序号 % 20);
		温度 = 60.0 + 周期位置 * 0.8;
		压力 = 3.0 + Convert.ToDouble(采样序号 % 12) * 0.15;
		流量 = 30.0 + Convert.ToDouble(采样序号 % 10) * 1.2;
		功率 = 1.5 + 温度 * 0.025 + 压力 * 0.08;
		文本[] 命令 = [
			"INSERT INTO Samples (Tag, Value, Unit, BatchId) VALUES ($p0, $p1, $p2, $p3)",
			"INSERT INTO Samples (Tag, Value, Unit, BatchId) VALUES ($p0, $p1, $p2, $p3)",
			"INSERT INTO Samples (Tag, Value, Unit, BatchId) VALUES ($p0, $p1, $p2, $p3)",
			"INSERT INTO Samples (Tag, Value, Unit, BatchId) VALUES ($p0, $p1, $p2, $p3)"
		];
		变量 参数组 = [
			["温度", 温度, "°C", 采样序号],
			["压力", 压力, "bar", 采样序号],
			["流量", 流量, "L/min", 采样序号],
			["功率", 功率, "kW", 采样序号]
		];
		变量 写入结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		温度趋势.AddPoint = 温度;
		压力趋势.AddPoint = 压力;
		设置控件文本("温度读数", "温度：" + 温度 + " °C");
		设置控件文本("压力读数", "压力：" + 压力 + " bar");
		设置控件文本("样本统计", "已提交批次：" + 采样序号 + " · 本批写入：" + 写入结果[0] + "+" + 写入结果[1] + "+" + 写入结果[2] + "+" + 写入结果[3] + " 行");
		如果 (模拟运行中 == 假) {
			设置控件文本("运行状态", "单步采样完成：一个事务提交 4 个点位；可查询并回放近 10 分钟历史。");
		}
		刷新看板外观();
		追加看板日志("批次 " + 采样序号 + " · 温度 " + 温度 + " °C / 压力 " + 压力 + " bar / 流量 " + 流量 + " L/min / 功率 " + 功率 + " kW");
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "采集失败（本批事务已回滚）：" + 错误.Message);
	}
}

子程序 查询并回放() {
	尝试 {
		文本 点位 = Convert.ToString(点位筛选.SelectedItem);
		如果 (点位 == "") { 点位 = "全部"; }
		文本 表格筛选 = 点位 == "全部" ? "" : 点位;
		变量 总行数 = SQLite刷新表格分页("历史数据表", 数据库路径, "Samples", 1, 200, "TimestampUtc", 真, "Tag", 表格筛选);
		温度趋势.ClearPoints = 真;
		压力趋势.ClearPoints = 真;
		如果 (点位 == "全部" || 点位 == "温度") {
			变量 温度历史 = SQLite参数化查询(数据库路径, "SELECT TimestampUtc, Value FROM Samples WHERE Tag = $p0 AND TimestampUtc >= strftime('%Y-%m-%dT%H:%M:%fZ','now','-10 minutes') ORDER BY TimestampUtc ASC LIMIT 1000", ["温度"], 1000);
			温度趋势.AddHistory = [温度历史, "TimestampUtc", "Value"];
		}
		如果 (点位 == "全部" || 点位 == "压力") {
			变量 压力历史 = SQLite参数化查询(数据库路径, "SELECT TimestampUtc, Value FROM Samples WHERE Tag = $p0 AND TimestampUtc >= strftime('%Y-%m-%dT%H:%M:%fZ','now','-10 minutes') ORDER BY TimestampUtc ASC LIMIT 1000", ["压力"], 1000);
			压力趋势.AddHistory = [压力历史, "TimestampUtc", "Value"];
		}
		变量 样本数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Samples WHERE TimestampUtc >= strftime('%Y-%m-%dT%H:%M:%fZ','now','-10 minutes') AND ($p0 = '全部' OR Tag = $p0)", [点位]);
		设置控件文本("样本统计", "近 10 分钟记录：" + 样本数 + " · 表格匹配总数：" + 总行数 + " · 筛选点位：" + 点位);
		设置控件文本("运行状态", "历史查询完成：按 UTC 时间范围和点位索引读取；曲线按原始采集时间戳回放。");
		刷新看板外观();
		追加看板日志("历史查询 · 点位：" + 点位 + " · 近 10 分钟记录：" + 样本数 + " · 表格匹配：" + 总行数);
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "历史查询失败：" + 错误.Message);
	}
}

子程序 导出历史CSV() {
	尝试 {
		变量 CSV数据 = SQLite导出CSV(数据库路径, "Samples", 10000);
		工作区.WriteCsv("historian-export.csv", CSV数据);
		设置控件文本("运行状态", "历史 CSV 已导出到案例工作区 historian-export.csv（最多 10000 条）。");
		追加看板日志("历史 CSV 已导出 · historian-export.csv");
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "CSV 导出失败：" + 错误.Message);
	}
}

子程序 备份数据库() {
	尝试 {
		SQLite备份数据库(数据库路径, 工作区.BaseDirectory + "\\historian-backup.db");
		设置控件文本("运行状态", "SQLite 在线一致性备份已创建；若文件已存在，程序会拒绝覆盖。");
		追加看板日志("SQLite 在线备份完成 · historian-backup.db");
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "数据库备份失败：" + 错误.Message);
	}
}

子程序 校验数据库() {
	尝试 {
		SQLite校验数据库完整性(数据库路径);
		设置控件文本("运行状态", "SQLite PRAGMA integrity_check 通过；数据库结构及索引可正常读取。");
		追加看板日志("完整性检查通过 · PRAGMA integrity_check");
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "数据库完整性检查失败：" + 错误.Message);
	}
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	如果 (模拟运行中 == 真) {
		历史状态灯.填充 = "#FF1B7F3A";
		历史状态文本.文本 = "● 采集运行中";
		历史状态文本.前景 = "#FF1B7F3A";
		历史提示条.可见性 = "Visible";
	} 否则 如果 (采样序号 > 0) {
		历史状态灯.填充 = "#FFB54708";
		历史状态文本.文本 = "● 采集已暂停";
		历史状态文本.前景 = "#FFB54708";
		历史提示条.可见性 = "Collapsed";
	} 否则 {
		历史状态灯.填充 = "#FFB54708";
		历史状态文本.文本 = "● 离线仿真就绪";
		历史状态文本.前景 = "#FF667085";
		历史提示条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	温度读数.文本 = 温度 + " °C";
	温度读数.字号 = 30;
	温度读数.前景 = (温度 > 78.0) ? "#FFB42318" : "#FFB54735";
	压力读数.文本 = 压力 + " bar";
	压力读数.字号 = 30;
	压力读数.前景 = (压力 > 7.0) ? "#FFB42318" : "#FF257C72";
	历史流量读数.文本 = 流量 + " L/min";
	历史流量读数.字号 = 30;
	历史流量读数.前景 = "#FF145DA0";
	历史功率读数.文本 = 功率 + " kW";
	历史功率读数.字号 = 30;
	历史功率读数.前景 = "#FF8A341A";
	' 进度条：温度在 35–85 °C 量程内的位置（属性 API 驱动）
	历史温度进度.最小值 = 35;
	历史温度进度.最大值 = 85;
	历史温度进度.值 = 温度;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	文本[] 摘要行 = [
		"采集批次：" + 采样序号 + " · 每批 4 个点位",
		"温度 " + 温度 + " °C / 压力 " + 压力 + " bar",
		"流量 " + 流量 + " L/min / 功率 " + 功率 + " kW",
		"数据库：historian.db · SQLite WAL",
		"查询窗口：最近 10 分钟 UTC 样本"
	];
	历史摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(历史日志.文本);
	如果 (现有日志 == "") {
		历史日志.文本 = "· " + 消息;
	} 否则 {
		历史日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

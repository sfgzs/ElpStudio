引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\energy.db";
		如果 (!工作区.FileExists("energy.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS EnergySamples (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), PeriodNumber INTEGER NOT NULL, ElectricityKwh REAL NOT NULL, WaterM3 REAL NOT NULL, GasM3 REAL NOT NULL, ElectricityTotal REAL NOT NULL, WaterTotal REAL NOT NULL, GasTotal REAL NOT NULL, EstimatedCost REAL NOT NULL, TotalEstimatedCost REAL NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_EnergySamples_Timestamp ON EnergySamples (TimestampUtc)",
			"CREATE INDEX IF NOT EXISTS IX_EnergySamples_Period ON EnergySamples (PeriodNumber)"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		电能累计 = Convert.ToDouble(SQLite查询单值(数据库路径, "SELECT COALESCE(ElectricityTotal, 0) FROM EnergySamples ORDER BY PeriodNumber DESC, Id DESC LIMIT 1"));
		水量累计 = Convert.ToDouble(SQLite查询单值(数据库路径, "SELECT COALESCE(WaterTotal, 0) FROM EnergySamples ORDER BY PeriodNumber DESC, Id DESC LIMIT 1"));
		气量累计 = Convert.ToDouble(SQLite查询单值(数据库路径, "SELECT COALESCE(GasTotal, 0) FROM EnergySamples ORDER BY PeriodNumber DESC, Id DESC LIMIT 1"));
		累计费用 = Convert.ToDouble(SQLite查询单值(数据库路径, "SELECT COALESCE(TotalEstimatedCost, 0) FROM EnergySamples ORDER BY PeriodNumber DESC, Id DESC LIMIT 1"));
		采样序号 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COALESCE(MAX(PeriodNumber), 0) FROM EnergySamples"));
		刷新读数();
		刷新记录();
		设置控件文本("运行状态", "能源数据库就绪 · schema v" + 结构版本 + " · 已恢复累计读数 · 离线仿真");
		追加看板日志("看板初始化完成 · 本地能源数据库 schema v" + 结构版本);
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "能源数据库初始化失败：" + 错误.Message);
	}
}

子程序 开始模拟() {
	如果 (模拟运行中 == 假) {
		模拟运行中 = 真;
		能源时钟.Start();
		设置控件文本("运行状态", "能源模拟运行中 · 每 2 秒生成一个模拟 15 分钟周期。");
		刷新看板外观();
		追加看板日志("能源模拟启动 · 每 2 秒生成一个模拟 15 分钟计量周期");
	}
}

子程序 暂停模拟() {
	模拟运行中 = 假;
	能源时钟.Stop();
	设置控件文本("运行状态", "能源模拟已暂停；历史读数保留在本地数据库。");
	刷新看板外观();
	追加看板日志("能源模拟暂停 · 历史读数保留在本地 SQLite 数据库");
}

子程序 单步计量() {
	采集能源周期();
}

子程序 采集能源周期() {
	尝试 {
		采样序号 = 采样序号 + 1;
		小数 周期位置 = Convert.ToDouble(采样序号 % 8);
		当前电耗 = 42.0 + 周期位置 * 2.5;
		当前水耗 = 1.8 + Convert.ToDouble(采样序号 % 5) * 0.2;
		当前气耗 = 3.2 + Convert.ToDouble(采样序号 % 6) * 0.35;
		电能累计 = 电能累计 + 当前电耗;
		水量累计 = 水量累计 + 当前水耗;
		气量累计 = 气量累计 + 当前气耗;
		当前费用 = 当前电耗 * 0.80 + 当前水耗 * 3.0 + 当前气耗 * 2.5;
		累计费用 = 累计费用 + 当前费用;
		变量 参数 = [采样序号, 当前电耗, 当前水耗, 当前气耗, 电能累计, 水量累计, 气量累计, 当前费用, 累计费用];
		SQLite执行SQL(数据库路径, "INSERT INTO EnergySamples (PeriodNumber, ElectricityKwh, WaterM3, GasM3, ElectricityTotal, WaterTotal, GasTotal, EstimatedCost, TotalEstimatedCost) VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8);", 参数);
		电能趋势.AddPoint = 当前电耗;
		刷新读数();
		刷新记录();
		设置控件文本("运行状态", "模拟计量周期 " + 采样序号 + " 已保存；当前周期估算费用 ¥" + 当前费用 + "。");
		追加看板日志("周期 " + 采样序号 + " · 电 " + 当前电耗 + " kWh / 水 " + 当前水耗 + " m³ / 气 " + 当前气耗 + " m³ · 费用 ¥" + 当前费用);
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "能源采样失败：" + 错误.Message);
	}
}

子程序 刷新读数() {
	设置控件文本("电能读数", "电能累计：" + 电能累计 + " kWh");
	设置控件文本("水量读数", "用水累计：" + 水量累计 + " m³");
	设置控件文本("气量读数", "用气累计：" + 气量累计 + " m³");
	设置控件文本("本期能耗", "本期：电 " + 当前电耗 + " kWh · 水 " + 当前水耗 + " m³ · 气 " + 当前气耗 + " m³");
	设置控件文本("费用读数", "本期估算：¥" + 当前费用 + " · 累计估算：¥" + 累计费用);
	刷新看板外观();
}

子程序 刷新记录() {
	尝试 {
		变量 总数 = SQLite刷新表格分页("能源记录", 数据库路径, "EnergySamples", 1, 100, "PeriodNumber", 真, "", "");
		设置控件文本("运行状态", "能源历史记录已刷新 · 当前 " + 总数 + " 个周期");
	} 捕获(异常 错误) {
		设置控件文本("运行状态", "刷新能源历史失败：" + 错误.Message);
	}
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	如果 (模拟运行中 == 真) {
		能源状态灯.填充 = "#FF1B7F3A";
		能源状态文本.文本 = "● 采集中";
		能源状态文本.前景 = "#FF1B7F3A";
		能源提示条.可见性 = "Visible";
	} 否则 如果 (采样序号 > 0) {
		能源状态灯.填充 = "#FFB54708";
		能源状态文本.文本 = "● 已暂停";
		能源状态文本.前景 = "#FFB54708";
		能源提示条.可见性 = "Collapsed";
	} 否则 {
		能源状态灯.填充 = "#FFB54708";
		能源状态文本.文本 = "● 等待启动";
		能源状态文本.前景 = "#FF667085";
		能源提示条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	电能读数.文本 = 电能累计 + " kWh";
	电能读数.字号 = 30;
	电能读数.前景 = "#FF1769AA";
	水量读数.文本 = 水量累计 + " m³";
	水量读数.字号 = 30;
	水量读数.前景 = "#FF257C72";
	气量读数.文本 = 气量累计 + " m³";
	气量读数.字号 = 30;
	气量读数.前景 = "#FFB54735";
	能源费用读数.文本 = "¥" + 累计费用;
	能源费用读数.字号 = 30;
	能源费用读数.前景 = 累计费用 > 500.0 ? "#FFB42318" : "#FF8A341A";
	' 进度条：本期电耗相对 60 kWh 演示基准的负荷百分比（属性 API 驱动）
	能源负荷进度.最大值 = 100;
	能源负荷进度.值 = 当前电耗 / 60.0 * 100.0;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	文本[] 摘要行 = [
		"采样周期：" + 采样序号 + " 个 · 每个周期代表 15 分钟",
		"本期：电 " + 当前电耗 + " kWh · 水 " + 当前水耗 + " m³ · 气 " + 当前气耗 + " m³",
		"本期估算：¥" + 当前费用 + " · 累计估算：¥" + 累计费用,
		"演示费率：电 0.80 / 水 3.00 / 气 2.50",
		"数据库：energy.db · 全部读数为本地模拟"
	];
	能源摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(能源日志.文本);
	如果 (现有日志 == "") {
		能源日志.文本 = "· " + 消息;
	} 否则 {
		能源日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

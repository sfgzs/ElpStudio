引用 main;

子程序 平方根(输入值) {
	如果 (输入值 <= 0.0) { 返回 0.0; }
	小数 估计值 = 输入值 > 1.0 ? 输入值 : 1.0;
	整数 迭代次数 = 0;
	循环 (迭代次数 < 16) {
		估计值 = (估计值 + 输入值 / 估计值) / 2.0;
		迭代次数 = 迭代次数 + 1;
	}
	返回 估计值;
}

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\spc.db";
		如果 (!工作区.FileExists("spc.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS Subgroups (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), LotCode TEXT NOT NULL, SampleSize INTEGER NOT NULL CHECK (SampleSize > 0), DefectCount INTEGER NOT NULL CHECK (DefectCount >= 0 AND DefectCount <= SampleSize), DefectRate REAL NOT NULL, CenterLine REAL NOT NULL, Ucl REAL NOT NULL, Lcl REAL NOT NULL, IsOutOfControl INTEGER NOT NULL, SignalStatus TEXT NOT NULL, IsBaseline INTEGER NOT NULL, Inspector TEXT NOT NULL)",
			"CREATE INDEX IF NOT EXISTS IX_Subgroups_Timestamp ON Subgroups (TimestampUtc)",
			"CREATE INDEX IF NOT EXISTS IX_Subgroups_Lot ON Subgroups (LotCode, TimestampUtc)"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		不良率趋势.AddSeries = ["中心线", "#FF1769AA", "%"];
		不良率趋势.AddSeries = ["UCL", "#FFD92D20", "%"];
		不良率趋势.AddSeries = ["LCL", "#FF14804A", "%"];
		加载累计统计();
		刷新明细();
		设置控件文本("操作状态", "SPC 本地数据库就绪 · schema v" + 结构版本 + " · 固定子组容量 n=20 · 离线仿真");
		追加看板日志("看板初始化完成 · SPC 数据库 schema v" + 结构版本 + " · 固定子组容量 n=20");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "SPC 数据库初始化失败：" + 错误.Message);
	}
}

子程序 更新控制限() {
	中心线 = 平均不良率 * 100.0;
	小数 标准误差 = 平方根(平均不良率 * (1.0 - 平均不良率) / Convert.ToDouble(当前子组容量));
	上控制限 = (平均不良率 + 3.0 * 标准误差) * 100.0;
	下控制限 = (平均不良率 - 3.0 * 标准误差) * 100.0;
	如果 (上控制限 > 100.0) { 上控制限 = 100.0; }
	如果 (下控制限 < 0.0) { 下控制限 = 0.0; }
}

子程序 显示统计() {
	设置控件文本("平均不良率读数", "平均不良率：" + 中心线 + "%");
	设置控件文本("控制限读数", "LCL：" + 下控制限 + "% · CL：" + 中心线 + "% · UCL：" + 上控制限 + "%");
	设置控件文本("样本统计", "基线：" + 基线子组数 + "/5 组 · 子组：" + 累计子组数 + " · 检验：" + 累计检验数 + " · 不良：" + 累计不良数 + " · 越界：" + 越界点数);
}

子程序 加载累计统计() {
	累计子组数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Subgroups"));
	累计检验数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(SampleSize), 0) FROM Subgroups"));
	累计不良数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(DefectCount), 0) FROM Subgroups"));
	越界点数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(IsOutOfControl), 0) FROM Subgroups"));
	基线子组数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Subgroups WHERE IsBaseline = 1"));
	变量 基线检验数 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(SampleSize), 0) FROM Subgroups WHERE IsBaseline = 1");
	变量 基线不良数 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(DefectCount), 0) FROM Subgroups WHERE IsBaseline = 1");
	如果 (基线检验数 > 0) {
		平均不良率 = Convert.ToDouble(基线不良数) / Convert.ToDouble(基线检验数);
		更新控制限();
		显示统计();
		设置控件文本("判异状态", 基线子组数 < 5 ? "基线收集中 · 暂不判异" : "基线已冻结 · 趋势图显示本次打开后的新子组");
	}
	刷新看板外观();
}

子程序 记录子组() {
	尝试 {
		文本 批次编码 = 控件文本("批次号");
		整数 检验数 = Convert.ToInt32(控件文本("子组容量"));
		整数 不良数 = Convert.ToInt32(控件文本("本组不良数"));
		文本 检验员名称 = 控件文本("检验员");
		如果 (批次编码 == "" || 检验员名称 == "" || 检验数 != 20 || 不良数 < 0 || 不良数 > 检验数) {
			设置控件文本("操作状态", "请输入批次和检验员；子组容量固定为 20，不良数需在 0–20 范围内。");
			返回;
		}
		整数 既有基线组数 = Convert.ToInt32(SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Subgroups WHERE IsBaseline = 1"));
		变量 既有基线检验数 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(SampleSize), 0) FROM Subgroups WHERE IsBaseline = 1");
		变量 既有基线不良数 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(DefectCount), 0) FROM Subgroups WHERE IsBaseline = 1");
		整数 是否基线 = 既有基线组数 < 5 ? 1 : 0;
		如果 (是否基线 == 1) {
			小数 更新后基线检验数 = Convert.ToDouble(既有基线检验数) + Convert.ToDouble(检验数);
			小数 更新后基线不良数 = Convert.ToDouble(既有基线不良数) + Convert.ToDouble(不良数);
			平均不良率 = 更新后基线不良数 / 更新后基线检验数;
			更新控制限();
		} 否则 {
			平均不良率 = Convert.ToDouble(既有基线不良数) / Convert.ToDouble(既有基线检验数);
			更新控制限();
		}
		小数 本组不良率 = Convert.ToDouble(不良数) / Convert.ToDouble(检验数) * 100.0;
		整数 越界 = 是否基线 == 0 && (本组不良率 > 上控制限 || 本组不良率 < 下控制限) ? 1 : 0;
		文本 状态 = 是否基线 == 1 ? (既有基线组数 + 1 < 5 ? "基线收集中" : "基线建立") : (越界 == 1 ? "越界" : "界内");
		变量 参数 = [批次编码, 检验数, 不良数, 本组不良率, 中心线, 上控制限, 下控制限, 越界, 状态, 是否基线, 检验员名称];
		SQLite执行SQL(数据库路径, "INSERT INTO Subgroups (LotCode, SampleSize, DefectCount, DefectRate, CenterLine, Ucl, Lcl, IsOutOfControl, SignalStatus, IsBaseline, Inspector) VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8, $p9, $p10);", 参数);
		不良率趋势.AddPoint = 本组不良率;
		不良率趋势.AddSeriesPoint = ["中心线", 中心线];
		不良率趋势.AddSeriesPoint = ["UCL", 上控制限];
		不良率趋势.AddSeriesPoint = ["LCL", 下控制限];
		累计子组数 = 累计子组数 + 1;
		累计检验数 = 累计检验数 + 检验数;
		累计不良数 = 累计不良数 + 不良数;
		如果 (是否基线 == 1) { 基线子组数 = 基线子组数 + 1; }
		如果 (越界 == 1) { 越界点数 = 越界点数 + 1; }
		显示统计();
		设置控件文本("判异状态", 状态 == "基线收集中" ? "基线收集中 · 暂不判异" : 状态 == "基线建立" ? "基线已建立 · 后续子组开始判异" : 越界 == 1 ? "● 越界信号 · 请按质量流程复核" : "● 当前子组在控制限内");
		刷新明细();
		设置控件文本("操作状态", "批次 " + 批次编码 + " 的子组已记录 · 不良率 " + 本组不良率 + "% · " + 状态);
		追加看板日志("记录子组 " + 批次编码 + " · 不良 " + 不良数 + "/" + 检验数 + " · 不良率 " + 本组不良率 + "% · " + 状态);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "SPC 子组记录失败：" + 错误.Message);
	}
}

子程序 刷新明细() {
	尝试 {
		变量 总数 = SQLite刷新表格分页("子组明细", 数据库路径, "Subgroups", 1, 100, "TimestampUtc", 真, "LotCode", "");
		设置控件文本("操作状态", "SPC 子组明细已刷新 · 共 " + 总数 + " 组");
		追加看板日志("子组明细已刷新 · 共 " + 总数 + " 组");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新 SPC 明细失败：" + 错误.Message);
	}
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	如果 (越界点数 > 0) {
		Spc状态灯.填充 = "#FFB42318";
		Spc状态文本.文本 = "● 检出越界信号";
		Spc状态文本.前景 = "#FFB42318";
		Spc报警条.可见性 = "Visible";
	} 否则 如果 (基线子组数 < 5) {
		Spc状态灯.填充 = "#FFB54708";
		Spc状态文本.文本 = "● 基线收集中";
		Spc状态文本.前景 = "#FFB54708";
		Spc报警条.可见性 = "Collapsed";
	} 否则 {
		Spc状态灯.填充 = "#FF1B7F3A";
		Spc状态文本.文本 = "● 控制稳定";
		Spc状态文本.前景 = "#FF1B7F3A";
		Spc报警条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	平均不良率读数.文本 = 中心线 + "%";
	平均不良率读数.字号 = 30;
	平均不良率读数.前景 = "#FF145DA0";
	Spc上控制限.文本 = 上控制限 + "%";
	Spc上控制限.字号 = 30;
	Spc上控制限.前景 = "#FFD92D20";
	Spc下控制限.文本 = 下控制限 + "%";
	Spc下控制限.字号 = 30;
	Spc下控制限.前景 = "#FF14804A";
	Spc越界点数.文本 = 越界点数;
	Spc越界点数.字号 = 30;
	Spc越界点数.前景 = 越界点数 > 0 ? "#FFB42318" : "#FF14527A";
	' 进度条：前 5 个基线子组的收集进度（属性 API 驱动）
	Spc基线进度.最大值 = 100;
	Spc基线进度.值 = 基线子组数 / 5.0 * 100.0;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	文本[] 摘要行 = [
		"子组：" + 累计子组数 + " 组 · 检验：" + 累计检验数 + " 件 · 不良：" + 累计不良数 + " 件",
		"CL：" + 中心线 + "% · UCL：" + 上控制限 + "% · LCL：" + 下控制限 + "%",
		"基线：" + 基线子组数 + "/5 组 · 越界：" + 越界点数 + " 点",
		"子组容量 n=20 · 数据源：spc.db",
		"判异口径：基线冻结后按 3σ 控制限比较"
	];
	Spc摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(Spc日志.文本);
	如果 (现有日志 == "") {
		Spc日志.文本 = "· " + 消息;
	} 否则 {
		Spc日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

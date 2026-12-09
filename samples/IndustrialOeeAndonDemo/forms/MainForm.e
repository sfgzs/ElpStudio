引用 main;

子程序 初始化() {
	尝试 {
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\oee.db";
		如果 (!工作区.FileExists("oee.db")) {
			SQLite创建数据库(数据库路径);
		}
		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS OeeSamples (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimestampUtc TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')), PlannedMinutes INTEGER NOT NULL, RunMinutes INTEGER NOT NULL, DowntimeMinutes INTEGER NOT NULL, TotalCount INTEGER NOT NULL, GoodCount INTEGER NOT NULL, ScrapCount INTEGER NOT NULL, Availability REAL NOT NULL, Performance REAL NOT NULL, Quality REAL NOT NULL, Oee REAL NOT NULL CHECK (Oee >= 0 AND Oee <= 100), LineState TEXT NOT NULL, DowntimeReason TEXT NOT NULL, CHECK (PlannedMinutes >= 0 AND RunMinutes >= 0 AND DowntimeMinutes >= 0 AND RunMinutes + DowntimeMinutes <= PlannedMinutes), CHECK (TotalCount >= 0 AND GoodCount >= 0 AND ScrapCount >= 0 AND TotalCount = GoodCount + ScrapCount), CHECK (Availability >= 0 AND Availability <= 100 AND Performance >= 0 AND Performance <= 100 AND Quality >= 0 AND Quality <= 100))",
			"CREATE INDEX IF NOT EXISTS IX_OeeSamples_Timestamp ON OeeSamples (TimestampUtc)",
			"INSERT INTO OeeSamples (PlannedMinutes, RunMinutes, DowntimeMinutes, TotalCount, GoodCount, ScrapCount, Availability, Performance, Quality, Oee, LineState, DowntimeReason) SELECT 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, '停机', '' WHERE NOT EXISTS (SELECT 1 FROM OeeSamples)"
		];
		整数 结构版本 = SQLite执行迁移(数据库路径, 迁移);
		刷新Oee();
		刷新记录();
		设置控件文本("操作状态", "OEE 本地数据库就绪 · schema v" + 结构版本 + " · 完全离线仿真");
		追加看板日志("看板初始化完成 · 本地 OEE 数据库 schema v" + 结构版本);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "OEE 数据库初始化失败：" + 错误.Message);
	}
}

子程序 开始生产() {
	如果 (模拟运行中 == 假) {
		模拟运行中 = 真;
		产线时钟.Start();
		如果 (停机中 == 真) {
			设置控件文本("Andon状态", "● 停机 · " + Convert.ToString(停机原因.SelectedItem));
			设置控件文本("操作状态", "模拟时钟已恢复；产线仍处于停机状态，计划时间继续累计。");
		} 否则 {
			设置控件文本("Andon状态", "● 运行 · 产线模拟中");
			设置控件文本("操作状态", "生产模拟已启动；每个计时步长代表 1 个计划生产分钟。");
		}
		记录事件("启动", "操作员启动或恢复离线模拟时钟");
		追加看板日志("模拟时钟启动 · 每个计时步长代表 1 个计划生产分钟");
		刷新Oee();
	}
}

子程序 暂停模拟() {
	如果 (模拟运行中 == 假) {
		设置控件文本("操作状态", "模拟时钟已经暂停；未重复写入暂停事件。");
		返回;
	}
	产线时钟.Stop();
	模拟运行中 = 假;
	设置控件文本("Andon状态", "● 已暂停 · 模拟时钟停止");
	设置控件文本("操作状态", "模拟时钟已暂停；暂停期间不计入计划生产时间。");
	记录事件("暂停", "操作员暂停模拟时钟");
	刷新看板外观();
	追加看板日志("模拟时钟暂停 · 暂停期间不计入计划生产时间");
}

子程序 记录停机() {
	如果 (模拟运行中 == 假) {
		设置控件文本("操作状态", "请先开始生产模拟，再记录计划时间内的停机。");
		返回;
	}
	如果 (停机中 == 真) {
		设置控件文本("操作状态", "当前已处于停机状态；请选择恢复生产或保持停机。");
		返回;
	}
	停机中 = 真;
	文本 原因 = Convert.ToString(停机原因.SelectedItem);
	设置控件文本("Andon状态", "● 停机 · " + 原因);
	设置控件文本("操作状态", "已记录停机原因：" + 原因 + "；计划时钟继续累计，运行时间暂停。");
	记录事件("停机", 原因);
	追加看板日志("记录停机 · 原因：" + 原因 + " · 运行时间暂停，计划时钟继续累计");
	刷新Oee();
}

子程序 恢复生产() {
	如果 (模拟运行中 == 假 || 停机中 == 假) {
		设置控件文本("操作状态", "当前没有运行中的停机事件。");
		返回;
	}
	停机中 = 假;
	设置控件文本("Andon状态", "● 运行 · 产线模拟中");
	设置控件文本("操作状态", "已恢复生产；停机原因及持续时间保留在快照和事件记录中。");
	记录事件("恢复", "操作员确认模拟产线恢复");
	追加看板日志("产线恢复运行 · 停机原因与持续时间保留在快照和事件记录中");
	刷新Oee();
}

子程序 记录不良品() {
	如果 (不良品 >= 总产量) {
		设置控件文本("操作状态", "当前没有可登记为不良品的未判定产品；先启动生产模拟。");
		返回;
	}
	不良品 = 不良品 + 1;
	合格品 = 总产量 - 不良品;
	刷新Oee();
	设置控件文本("操作状态", "已登记 1 件模拟不良品；质量率和 OEE 已重新计算。");
	记录事件("质量", "操作员登记 1 件不良品");
	追加看板日志("登记 1 件模拟不良品 · 当前不良数 " + 不良品 + " 件");
}

子程序 推进模拟分钟() {
	尝试 {
		计划分钟 = 计划分钟 + 1;
		如果 (停机中 == 真) {
			停机分钟 = 停机分钟 + 1;
		} 否则 {
			运行分钟 = 运行分钟 + 1;
			总产量 = 总产量 + 11;
			如果 (运行分钟 % 4 == 0) {
				不良品 = 不良品 + 1;
			}
			合格品 = 总产量 - 不良品;
		}
		刷新Oee();
		保存快照();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "模拟采样失败：" + 错误.Message);
	}
}

子程序 刷新Oee() {
	可用率 = 0.0;
	性能率 = 0.0;
	质量率 = 0.0;
	OEE值 = 0.0;
	如果 (计划分钟 > 0) {
		可用率 = Convert.ToDouble(运行分钟) / Convert.ToDouble(计划分钟) * 100.0;
	}
	如果 (运行分钟 > 0) {
		小数 理论产量 = Convert.ToDouble(运行分钟) * 12.0;
		性能率 = Convert.ToDouble(总产量) / 理论产量 * 100.0;
		如果 (性能率 > 100.0) { 性能率 = 100.0; }
	}
	如果 (总产量 > 0) {
		质量率 = Convert.ToDouble(合格品) / Convert.ToDouble(总产量) * 100.0;
	}
	OEE值 = 可用率 * 性能率 * 质量率 / 10000.0;
	可用率进度.Value = 可用率;
	性能率进度.Value = 性能率;
	质量率进度.Value = 质量率;
	设置控件文本("Oee总值", "OEE  " + OEE值 + "%");
	设置控件文本("可用率读数", "可用率  " + 可用率 + "%");
	设置控件文本("性能率读数", "性能率  " + 性能率 + "%");
	设置控件文本("质量率读数", "质量率  " + 质量率 + "%");
	设置控件文本("产量统计", "总产量：" + 总产量 + " · 合格：" + 合格品 + " · 不良：" + 不良品);
	设置控件文本("计时统计", "计划：" + 计划分钟 + " 分钟 · 运行：" + 运行分钟 + " 分钟 · 停机：" + 停机分钟 + " 分钟 · 理想节拍：5 秒/件");
	刷新看板外观();
}

子程序 保存快照() {
	尝试 {
		文本 当前产线状态 = 停机中 ? "停机" : 模拟运行中 ? "运行" : "暂停";
		文本 当前停机原因 = 停机中 ? Convert.ToString(停机原因.SelectedItem) : "";
		变量 快照参数 = [计划分钟, 运行分钟, 停机分钟, 总产量, 合格品, 不良品, 可用率, 性能率, 质量率, OEE值, 当前产线状态, 当前停机原因];
		SQLite执行SQL(数据库路径, "INSERT INTO OeeSamples (PlannedMinutes, RunMinutes, DowntimeMinutes, TotalCount, GoodCount, ScrapCount, Availability, Performance, Quality, Oee, LineState, DowntimeReason) VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8, $p9, $p10, $p11);", 快照参数);
		刷新记录();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "写入 OEE 快照失败：" + 错误.Message);
	}
}

子程序 记录事件(事件类型, 说明) {
	尝试 {
		变量 事件快照参数 = [事件类型, 说明, 计划分钟, 运行分钟, 停机分钟, 总产量, 合格品, 不良品, 可用率, 性能率, 质量率, OEE值];
		SQLite执行SQL(数据库路径, "INSERT INTO OeeSamples (LineState, DowntimeReason, PlannedMinutes, RunMinutes, DowntimeMinutes, TotalCount, GoodCount, ScrapCount, Availability, Performance, Quality, Oee) VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8, $p9, $p10, $p11);", 事件快照参数);
		刷新记录();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "写入 Andon 事件失败：" + 错误.Message);
	}
}

子程序 刷新记录() {
	尝试 {
		SQLite刷新表格分页("生产记录", 数据库路径, "OeeSamples", 1, 100, "TimestampUtc", 真, "LineState", "");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新生产记录失败：" + 错误.Message);
	}
}

' —— 工业看板：界面状态全部由 EPL 代码通过“组件.属性”驱动 ——
子程序 刷新看板外观() {
	文本 当前停机原因 = Convert.ToString(停机原因.SelectedItem);
	' 状态灯：正常绿 #FF1B7F3A / 警告橙 #FFB54708 / 异常红 #FFB42318
	如果 (停机中 == 真) {
		Oee状态灯.填充 = "#FFB42318";
		Oee提示条.文本 = "⚠ 产线停机：" + 当前停机原因 + " · 计划时间继续累计，运行时间暂停";
		Oee提示条.可见性 = "Visible";
	} 否则 如果 (模拟运行中 == 真) {
		Oee状态灯.填充 = "#FF1B7F3A";
		如果 (计划分钟 >= 5 && OEE值 < 60.0) {
			Oee提示条.文本 = "⚠ OEE 偏低：" + OEE值 + "% · 请检查停机、性能与质量损失";
			Oee提示条.可见性 = "Visible";
		} 否则 {
			Oee提示条.可见性 = "Collapsed";
		}
	} 否则 {
		Oee状态灯.填充 = "#FFB54708";
		Oee提示条.可见性 = "Collapsed";
	}
	' KPI 卡数值 / 字号 / 前景色由属性 API 驱动
	Oee总值.文本 = OEE值 + "%";
	Oee总值.字号 = 30;
	Oee总值.前景 = (计划分钟 >= 5 && OEE值 < 60.0) ? "#FFB42318" : "#FF145DA0";
	可用率读数.文本 = 可用率 + "%";
	可用率读数.字号 = 30;
	可用率读数.前景 = (计划分钟 > 0 && 可用率 < 70.0) ? "#FFB54708" : "#FF2457A6";
	性能率读数.文本 = 性能率 + "%";
	性能率读数.字号 = 30;
	性能率读数.前景 = (运行分钟 > 0 && 性能率 < 80.0) ? "#FFB54708" : "#FFB54735";
	质量率读数.文本 = 质量率 + "%";
	质量率读数.字号 = 30;
	质量率读数.前景 = (总产量 > 0 && 质量率 < 95.0) ? "#FFB42318" : "#FF14804A";
	' 进度条数值由属性 API 驱动
	可用率进度.值 = 可用率;
	性能率进度.值 = 性能率;
	质量率进度.值 = 质量率;
	刷新看板摘要();
}

子程序 刷新看板摘要() {
	文本 当前班次状态 = 停机中 ? "停机" : 模拟运行中 ? "运行" : "暂停/等待";
	文本[] 摘要行 = [
		"班次状态：" + 当前班次状态,
		"计划 / 运行 / 停机：" + 计划分钟 + " / " + 运行分钟 + " / " + 停机分钟 + " 分钟",
		"OEE / 可用 / 性能 / 质量：" + OEE值 + "% / " + 可用率 + "% / " + 性能率 + "% / " + 质量率 + "%",
		"总产量 / 合格 / 不良：" + 总产量 + " / " + 合格品 + " / " + 不良品
	];
	Oee摘要表.数据源 = 摘要行;
}

子程序 追加看板日志(消息) {
	文本 现有日志 = Convert.ToString(Oee日志.文本);
	如果 (现有日志 == "") {
		Oee日志.文本 = "· " + 消息;
	} 否则 {
		Oee日志.文本 = 现有日志 + "\r\n· " + 消息;
	}
}

引用 main;
引用 MainForm;

子程序 初始化生产() {
	刷新批次();
	生产追加日志("生产看板初始化：读取批次与产线状态。");
}

子程序 创建生产批次() {
	尝试 {
		文本 批次编码 = 控件文本("批次号");
		文本 产品名称 = Convert.ToString(产品选择.SelectedItem);
		整数 计划数 = Convert.ToInt32(控件文本("计划数量"));
		如果 (批次编码 == "" || 产品名称 == "" || 计划数 <= 0) {
			设置控件文本("状态信息", "批次号和产品不能为空，计划数量必须大于 0。");
			生产追加日志("创建批次失败：必填项为空或计划数量无效。");
			返回;
		}
		文本[] 命令 = [
			"INSERT INTO Batches (BatchCode, ProductName, PlannedQuantity, Status) VALUES ($p0, $p1, $p2, '计划')",
			"INSERT INTO TraceEvents (BatchCode, Area, EventType, Operator, Notes) SELECT $p0, '生产', '创建批次', $p1, '计划数量 ' || $p2 WHERE changes() > 0"
		];
		变量 参数组 = [[批次编码, 产品名称, 计划数], [批次编码, 控件文本("操作员"), 计划数]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) {
			设置控件文本("状态信息", "批次创建失败：批次号可能已存在。");
			生产追加日志("创建批次失败：批次号可能已存在。");
			返回;
		}
		当前批次 = 批次编码;
		刷新批次();
		刷新总览();
		设置控件文本("状态信息", "批次 " + 批次编码 + " 已建立；可以启动产线。");
		生产追加日志("创建批次 " + 批次编码 + "：计划 " + 计划数 + " 件。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "创建批次失败：" + 错误.Message);
		生产追加日志("创建批次失败：" + 错误.Message);
	}
}

子程序 启动产线() {
	尝试 {
		文本 批次编码 = 控件文本("批次号");
		文本[] 命令 = [
			"UPDATE Batches SET Status = '生产中' WHERE BatchCode = $p0 AND Status IN ('计划','生产中') AND EXISTS (SELECT 1 FROM LineStatus WHERE Id = 1 AND IsRunning = 0)",
			"UPDATE LineStatus SET IsRunning = 1, CurrentBatch = $p0, UpdatedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = 1 AND IsRunning = 0 AND EXISTS (SELECT 1 FROM Batches WHERE BatchCode = $p0 AND Status = '生产中')",
			"INSERT INTO TraceEvents (BatchCode, Area, EventType, Operator, Notes) SELECT $p0, '生产', '启动产线', $p1, '离线模拟启动' WHERE changes() > 0"
		];
		变量 参数组 = [[批次编码], [批次编码], [批次编码, 控件文本("操作员")]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[1] == 0) {
			设置控件文本("状态信息", "启动失败：请确认批次处于计划或生产中状态，且当前没有运行中的产线。");
			生产追加日志("启动产线失败：批次状态或产线状态不满足条件。");
			返回;
		}
		当前批次 = 批次编码;
		模拟产线运行中 = 真;
		刷新批次();
		刷新总览();
		设置控件文本("状态信息", "产线已为批次 " + 批次编码 + " 启动（纯模拟）。");
		生产追加日志("启动产线：" + 批次编码 + "（离线模拟）。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "启动产线失败：" + 错误.Message);
		生产追加日志("启动产线失败：" + 错误.Message);
	}
}

子程序 停止产线() {
	尝试 {
		文本[] 命令 = [
			"UPDATE LineStatus SET IsRunning = 0, UpdatedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE Id = 1 AND IsRunning = 1",
			"INSERT INTO TraceEvents (BatchCode, Area, EventType, Operator, Notes) SELECT CurrentBatch, '生产', '停止产线', $p0, '离线模拟停止' FROM LineStatus WHERE Id = 1 AND changes() > 0"
		];
		变量 参数组 = [[], [控件文本("操作员")]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) {
			设置控件文本("状态信息", "产线当前未运行。");
			生产追加日志("停止产线：产线当前未运行。");
			返回;
		}
		模拟产线运行中 = 假;
		刷新总览();
		刷新批次();
		设置控件文本("状态信息", "产线已停止；当前批次仍可继续或稍后完工。");
		生产追加日志("停止产线：进入停止状态（离线模拟）。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "停止产线失败：" + 错误.Message);
		生产追加日志("停止产线失败：" + 错误.Message);
	}
}

子程序 记录产出() {
	尝试 {
		整数 数量 = Convert.ToInt32(控件文本("产出数量"));
		如果 (数量 <= 0) { 设置控件文本("状态信息", "产出数量必须大于 0。"); 生产追加日志("记录产出失败：数量必须大于 0。"); 返回; }
		文本[] 命令 = [
			"UPDATE Batches SET ProducedCount = ProducedCount + $p0 WHERE BatchCode = (SELECT CurrentBatch FROM LineStatus WHERE Id = 1 AND IsRunning = 1) AND Status = '生产中' AND ProducedCount + $p0 <= PlannedQuantity",
			"INSERT INTO TraceEvents (BatchCode, Area, EventType, Operator, Notes) SELECT BatchCode, '生产', '记录产出', $p0, '本次产出 ' || $p1 || ' 件' FROM Batches WHERE BatchCode = (SELECT CurrentBatch FROM LineStatus WHERE Id = 1) AND changes() > 0"
		];
		变量 参数组 = [[数量], [控件文本("操作员"), 数量]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) { 设置控件文本("状态信息", "记录失败：产线未运行，或本次数量会超过批次计划数。"); 生产追加日志("记录产出失败：产线未运行或超过计划数。"); 返回; }
		刷新批次();
		刷新总览();
		设置控件文本("状态信息", "已记录产出 " + 数量 + " 件，并写入批次追溯事件。");
		生产追加日志("记录产出 " + 数量 + " 件，写入追溯事件。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "记录产出失败：" + 错误.Message);
		生产追加日志("记录产出失败：" + 错误.Message);
	}
}

子程序 完成当前批次() {
	尝试 {
		文本 批次编码 = 控件文本("批次号");
		文本[] 命令 = [
			"UPDATE Batches SET Status = '已完成', CompletedAtUtc = strftime('%Y-%m-%dT%H:%M:%fZ','now') WHERE BatchCode = $p0 AND Status = '生产中' AND EXISTS (SELECT 1 FROM LineStatus WHERE Id = 1 AND IsRunning = 0)",
			"INSERT INTO TraceEvents (BatchCode, Area, EventType, Operator, Notes) SELECT $p0, '生产', '批次完工', $p1, '批次完成' WHERE changes() > 0",
			"UPDATE LineStatus SET CurrentBatch = '' WHERE Id = 1 AND IsRunning = 0 AND CurrentBatch = $p0 AND EXISTS (SELECT 1 FROM Batches WHERE BatchCode = $p0 AND Status = '已完成')"
		];
		变量 参数组 = [[批次编码], [批次编码, 控件文本("操作员")], [批次编码]];
		变量 结果 = SQLite执行事务(数据库路径, 命令, 参数组);
		如果 (结果[0] == 0) { 设置控件文本("状态信息", "完工失败：先停止产线，并确认批次仍在生产中。"); 生产追加日志("完工失败：产线未停止或批次状态不允许完工。"); 返回; }
		刷新批次();
		刷新总览();
		设置控件文本("状态信息", "批次 " + 批次编码 + " 已完工。");
		生产追加日志("批次 " + 批次编码 + " 已完工。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "完工失败：" + 错误.Message);
		生产追加日志("完工失败：" + 错误.Message);
	}
}

子程序 刷新批次() {
	SQLite刷新表格分页("生产批次", 数据库路径, "Batches", 1, 100, "CreatedAtUtc", 真, "Status", "");
	变量 运行中 = SQLite查询单值(数据库路径, "SELECT IsRunning FROM LineStatus WHERE Id = 1");
	变量 当前批 = Convert.ToString(SQLite查询单值(数据库路径, "SELECT CurrentBatch FROM LineStatus WHERE Id = 1"));
	如果 (当前批 == "") { 当前批 = "—"; }
	变量 本批产出 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(ProducedCount), 0) FROM Batches WHERE BatchCode = (SELECT CurrentBatch FROM LineStatus WHERE Id = 1)");
	变量 本批计划 = SQLite查询单值(数据库路径, "SELECT COALESCE(SUM(PlannedQuantity), 0) FROM Batches WHERE BatchCode = (SELECT CurrentBatch FROM LineStatus WHERE Id = 1)");
	变量 完成率 = 0;
	如果 (本批计划 > 0) { 完成率 = Convert.ToInt32(Convert.ToDouble(本批产出) * 100 / Convert.ToDouble(本批计划)); }
	如果 (Convert.ToInt32(运行中) == 1) {
		设置控件文本("生产看板产线值", "运行中");
		生产看板产线值.前景 = "#FF1B7F3A";
		生产看板状态灯.填充 = "#FF1B7F3A";
		设置控件文本("生产看板状态灯文本", "产线运行中 · 模拟");
		生产看板提示条.可见性 = "Collapsed";
	} 否则 {
		设置控件文本("生产看板产线值", "停止");
		生产看板产线值.前景 = "#FFB54708";
		生产看板状态灯.填充 = "#FFB54708";
		设置控件文本("生产看板状态灯文本", "产线停止 · 模拟");
		生产看板提示条.可见性 = "Visible";
	}
	生产看板产线值.字号 = 30;
	设置控件文本("生产看板批次值", 当前批);
	生产看板批次值.字号 = 20;
	生产看板批次值.前景 = "#FF145DA0";
	设置控件文本("生产看板产出值", 本批产出);
	生产看板产出值.字号 = 30;
	生产看板产出值.前景 = "#FF1B7F3A";
	设置控件文本("生产看板完成率值", 完成率 + " %");
	生产看板完成率值.字号 = 30;
	生产看板完成率值.前景 = "#FF6941C6";
	生产看板完成进度.值 = 完成率;
}

子程序 返回生产总览() { MainForm.窗口打开; }

子程序 生产追加日志(行) {
	设置控件文本("生产看板日志", 控件文本("生产看板日志") + "\n" + 行);
}

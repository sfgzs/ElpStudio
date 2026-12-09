子程序 初始化() {
	刷新数据();
}

子程序 刷新数据() {
	尝试 {
		SQLite刷新表格("资产总览", "resources/DatabaseTableViewerDemo.sqlite", "Assets", 100);
		SQLite刷新表格("重点巡检", "resources/DatabaseTableViewerDemo.sqlite", "PriorityAssets", 100);
		变量 总记录数 = SQLite查询单值("resources/DatabaseTableViewerDemo.sqlite", "SELECT COUNT(*) FROM Assets;");
		变量 重点记录数 = SQLite查询单值("resources/DatabaseTableViewerDemo.sqlite", "SELECT COUNT(*) FROM PriorityAssets;");
		设置控件文本("数据概况", "读取成功 · 设备总数：" + 总记录数 + " · 重点巡检：" + 重点记录数);
	} 捕获(异常 错误) {
		设置控件文本("数据概况", "读取失败：" + 错误.Message);
	}
}

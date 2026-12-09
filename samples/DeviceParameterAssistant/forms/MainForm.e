子程序 加载参数() {
	尝试 {
		如果 (!本地模板.FileExists("device-profile.json")) {
			本地模板.WriteJsonValue("device-profile.json", "address", "127.0.0.1");
			本地模板.WriteJsonValue("device-profile.json", "port", "502");
			本地模板.WriteJsonValue("device-profile.json", "timeoutMs", "3000");
			本地模板.WriteJsonValue("device-profile.json", "sampleIntervalMs", "1000");
			本地模板.WriteJsonValue("device-profile.json", "alarmThreshold", "80");
		}
		设置控件文本("设备地址输入", 本地模板.ReadJsonValue("device-profile.json", "address", "127.0.0.1"));
		设置控件文本("服务端口输入", 本地模板.ReadJsonValue("device-profile.json", "port", "502"));
		设置控件文本("通信超时输入", 本地模板.ReadJsonValue("device-profile.json", "timeoutMs", "3000"));
		设置控件文本("采样间隔输入", 本地模板.ReadJsonValue("device-profile.json", "sampleIntervalMs", "1000"));
		设置控件文本("报警阈值输入", 本地模板.ReadJsonValue("device-profile.json", "alarmThreshold", "80"));
		设置控件文本("操作状态", "已读取本地参数模板；当前未连接任何设备。");
		刷新参数看板(控件文本("设备地址输入"), 控件文本("服务端口输入"), 控件文本("通信超时输入"), 控件文本("采样间隔输入"), 控件文本("报警阈值输入"));
		设置控件文本("参数看板提示条", "已读取本地参数模板（DeviceParameterData/device-profile.json）；未连接任何设备。");
		参数看板提示条.可见性 = "Visible";
		追加日志("加载参数：读取本地 JSON 模板，未连接设备。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "读取参数失败：" + 错误.Message);
		参数看板状态灯.填充 = "#FFB42318";
		设置控件文本("参数看板状态灯文本", "模板读取失败");
		设置控件文本("参数看板提示条", "读取参数失败：" + 错误.Message);
		参数看板提示条.可见性 = "Visible";
		追加日志("读取参数失败：" + 错误.Message);
	}
}

子程序 保存参数() {
	尝试 {
		本地模板.WriteJsonValue("device-profile.json", "address", 控件文本("设备地址输入"));
		本地模板.WriteJsonValue("device-profile.json", "port", 控件文本("服务端口输入"));
		本地模板.WriteJsonValue("device-profile.json", "timeoutMs", 控件文本("通信超时输入"));
		本地模板.WriteJsonValue("device-profile.json", "sampleIntervalMs", 控件文本("采样间隔输入"));
		本地模板.WriteJsonValue("device-profile.json", "alarmThreshold", 控件文本("报警阈值输入"));
		设置控件文本("操作状态", "参数已保存到 DeviceParameterData/device-profile.json；文件只是离线模板，不会下发设备。");
		刷新参数看板(控件文本("设备地址输入"), 控件文本("服务端口输入"), 控件文本("通信超时输入"), 控件文本("采样间隔输入"), 控件文本("报警阈值输入"));
		设置控件文本("参数看板提示条", "参数已保存到本地模板；文件只是离线配置，不会下发任何设备。");
		参数看板提示条.可见性 = "Visible";
		追加日志("保存参数：写入本地模板（逐键写入，不是跨字段事务）。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "保存参数失败：" + 错误.Message + "。多字段保存不是事务，请重新加载核对。");
		参数看板状态灯.填充 = "#FFB42318";
		设置控件文本("参数看板状态灯文本", "模板保存失败");
		设置控件文本("参数看板提示条", "保存参数失败：" + 错误.Message + "；多字段保存不是事务。");
		参数看板提示条.可见性 = "Visible";
		追加日志("保存参数失败：" + 错误.Message);
	}
}

子程序 刷新参数看板(地址, 端口, 超时, 采样, 阈值) {
	设置控件文本("参数看板地址值", 地址);
	参数看板地址值.字号 = 20;
	参数看板地址值.前景 = "#FF145DA0";
	设置控件文本("参数看板端口值", 端口);
	参数看板端口值.字号 = 30;
	参数看板端口值.前景 = "#FF1B7F3A";
	设置控件文本("参数看板超时值", 超时);
	参数看板超时值.字号 = 30;
	参数看板超时值.前景 = "#FF6941C6";
	设置控件文本("参数看板阈值值", 阈值);
	参数看板阈值值.字号 = 30;
	参数看板阈值值.前景 = "#FFB54708";
	尝试 {
		整数 阈值数值 = Convert.ToInt32(阈值);
		如果 (阈值数值 < 0) { 阈值数值 = 0; }
		如果 (阈值数值 > 100) { 阈值数值 = 100; }
		参数看板阈值进度.值 = 阈值数值;
	} 捕获(异常 错误) {
		参数看板阈值进度.值 = 0;
	}
	参数看板状态灯.填充 = "#FF1B7F3A";
	设置控件文本("参数看板状态灯文本", "模板就绪 · 离线");
	列表<文本> 摘要 = new 列表<文本>();
	摘要.添加("设备地址：" + 地址);
	摘要.添加("服务端口：" + 端口);
	摘要.添加("通信超时：" + 超时 + " ms");
	摘要.添加("采样间隔：" + 采样 + " ms");
	摘要.添加("报警阈值：" + 阈值);
	参数看板参数列表.数据源 = 摘要;
}

子程序 追加日志(行) {
	设置控件文本("参数看板日志", 控件文本("参数看板日志") + "\n" + 行);
}

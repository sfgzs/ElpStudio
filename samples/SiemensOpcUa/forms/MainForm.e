' 使用前请在 PLC 中启用 OPC UA Server，并按实际服务器地址与地址空间修改端点和 NodeId。
' namespace 索引、NodeId 标识符、数据类型和认证方式均以 PLC 配置为准。
引用 main;

子程序 启动本机模拟服务器() {
	尝试 {
		SiemensUa.StartDemoServer();
		连接状态.Foreground = "#FF147D64";
		启动模拟服务器按钮.IsEnabled = 假;
		停止模拟服务器按钮.IsEnabled = 真;
		设置控件文本("连接状态", "本机模拟服务运行中：opc.tcp://127.0.0.1:4840");
		设置控件文本("操作结果", "模拟服务器已显式启动。连接客户端后浏览 Objects（i=85）查看 Demo 节点。温度值每秒变化。写入授权仍需单独启用。");
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "启动模拟服务失败：" + 错误.Message);
	}
}

子程序 停止本机模拟服务器() {
	尝试 {
		SiemensUa.Disconnect();
		SiemensUa.StopDemoServer();
		连接状态.Foreground = "#FF8A4B18";
		启动模拟服务器按钮.IsEnabled = 真;
		停止模拟服务器按钮.IsEnabled = 假;
		连接按钮.IsEnabled = 真;
		断开按钮.IsEnabled = 假;
		端点输入.IsEnabled = 真;
		应用端点按钮.IsEnabled = 真;
		设置控件文本("连接状态", "本机模拟服务已停止");
		设置控件文本("操作结果", "模拟服务器与客户端连接已停止。");
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "停止模拟服务失败：" + 错误.Message);
	}
}

子程序 连接() {
	如果 (应用端点() == 假) { 返回; }
	尝试 {
		SiemensUa.Connect();
		已连接 = 真;
		连接按钮.IsEnabled = 假;
		断开按钮.IsEnabled = 真;
		端点输入.IsEnabled = 假;
		应用端点按钮.IsEnabled = 假;
		连接状态.Foreground = "#FF147D64";
		设置控件文本("连接状态", "已连接：" + SiemensUa.地址);
			追加操作日志("CONNECT  " + SiemensUa.地址);
		设置控件文本("操作结果", "OPC UA Session 已建立。请使用 PLC 地址空间中存在的 NodeId。写入需单独显式授权。");
	} 捕获(异常 错误) {
		已连接 = 假;
		连接状态.Foreground = "#FFB42318";
		追加操作日志("CONNECT FAIL");
		设置控件文本("连接状态", "连接失败");
		设置控件文本("操作结果", 错误.Message);
	}
}

子程序 断开() {
	尝试 {
		SiemensUa.Disconnect();
		已连接 = 假;
		连接按钮.IsEnabled = 真;
		断开按钮.IsEnabled = 假;
		端点输入.IsEnabled = 真;
		应用端点按钮.IsEnabled = 真;
		连接状态.Foreground = "#FF8A4B18";
		追加操作日志("DISCONNECT");
		设置控件文本("连接状态", "已断开");
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "断开失败：" + 错误.Message);
	}
}

子程序 显式启用写入() {
	SiemensUa.AllowWrites = true;
	启用写入按钮.IsEnabled = 假;
	追加操作日志("WRITES ENABLED");
	设置控件文本("操作结果", "写入已显式启用。确认端点、NodeId、PLC 数据类型及设备安全后再执行写入。");
}

子程序 读取BOOL() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		逻辑 值 = SiemensUa.ReadBool(nodeId);
			读取次数++;
		更新统计();
		追加操作日志("READ   " + nodeId + " = " + 值);
		设置控件文本("操作结果", nodeId + " = " + 值);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "BOOL 读取失败：" + 错误.Message);
	}
}

子程序 读取Int32() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		整数 值 = SiemensUa.ReadInt32(nodeId);
			读取次数++;
		更新统计();
		追加操作日志("READ   " + nodeId + " = " + 值);
		设置控件文本("操作结果", nodeId + " = " + 值);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "Int32 读取失败：" + 错误.Message);
	}
}

子程序 读取字符串() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		文本 值 = SiemensUa.ReadString(nodeId);
			读取次数++;
		更新统计();
		追加操作日志("READ   " + nodeId + " = " + 值);
		设置控件文本("操作结果", nodeId + " = " + 值);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "字符串读取失败：" + 错误.Message);
	}
}

子程序 浏览节点() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
			追加操作日志("BROWSE " + nodeId);
		设置控件文本("操作结果", SiemensUa.BrowseNodeDescriptions(nodeId));
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "浏览失败：" + 错误.Message);
	}
}

子程序 订阅节点() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		SiemensUa.SubscribeToControl(nodeId, "操作结果");
		追加操作日志("SUBSCRIBE " + nodeId);
		设置控件文本("操作结果", "已订阅变化：" + nodeId);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "订阅失败：" + 错误.Message);
	}
}

子程序 取消订阅() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		SiemensUa.Unsubscribe(nodeId);
		追加操作日志("UNSUBSCRIBE " + nodeId);
		设置控件文本("操作结果", "已取消订阅：" + nodeId);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "取消订阅失败：" + 错误.Message);
	}
}

子程序 写入BOOL真并回读() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		SiemensUa.WriteValue(nodeId, 真);
		逻辑 实际值 = SiemensUa.ReadBool(nodeId);
			写入次数++;
		更新统计();
		追加操作日志("WRITE  BOOL " + nodeId + " = 真，回读 " + 实际值);
		设置控件文本("操作结果", "BOOL 写入真，回读值：" + 实际值);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "BOOL 写入/回读失败：" + 错误.Message);
	}
}

子程序 写入Int32并回读() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		整数 目标值 = 整数.Parse(控件文本("写入值输入"));
		SiemensUa.WriteValue(nodeId, 目标值);
		整数 实际值 = SiemensUa.ReadInt32(nodeId);
			写入次数++;
		更新统计();
		追加操作日志("WRITE  Int32 " + nodeId + " = " + 目标值 + "，回读 " + 实际值);
		设置控件文本("操作结果", "Int32 写入目标 " + 目标值 + "，回读值：" + 实际值);
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "Int32 写入/回读失败：" + 错误.Message);
	}
}

子程序 写入字符串并回读() {
	尝试 {
		变量 nodeId = 控件文本("NodeId输入");
		变量 目标值 = 控件文本("写入值输入");
		SiemensUa.WriteValue(nodeId, 目标值);
		文本 实际值 = SiemensUa.ReadString(nodeId);
			写入次数++;
		更新统计();
		追加操作日志("WRITE  String " + nodeId + " = " + 目标值);
		设置控件文本("操作结果", "字符串写入目标“" + 目标值 + "”，回读值：“" + 实际值 + "”");
	} 捕获(异常 错误) {
		设置控件文本("操作结果", "字符串写入/回读失败：" + 错误.Message);
	}
}

子程序 追加操作日志(消息) {
	日期时间 时刻 = 日期时间.当前;
	设置控件文本("操作日志", 控件文本("操作日志") + 时刻.ToString("HH:mm:ss") + "  " + 消息 + "\n");
}

子程序 更新统计() {
	设置控件文本("统计文本", "读取 " + 读取次数 + " · 写入 " + 写入次数);
}

子程序 清空操作日志() {
	设置控件文本("操作日志", "");
	追加操作日志("LOG CLEARED");
}

子程序 应用端点() {
	文本 端点文本 = 控件文本("端点输入");
	文本 超时文本 = 控件文本("超时输入");
	整数 超时值 = 0;
	如果 (端点文本 == "") {
		设置控件文本("操作结果", "端点不能为空，示例：opc.tcp://192.168.0.10:4840");
		返回 假;
	}
	逻辑 超时成功 = 整数.TryParse(超时文本, 超时值);
	如果 (超时成功 == 假 || 超时值 < 100 || 超时值 > 120000) {
		设置控件文本("操作结果", "超时必须是 100–120000 之间的整数（毫秒）。");
		返回 假;
	}
	尝试 {
		SiemensUa.地址 = 端点文本;
		SiemensUa.超时 = 超时值;
		追加操作日志("ENDPOINT  " + SiemensUa.地址 + " · " + 超时值 + " ms");
		设置控件文本("操作结果", "参数已写入组件：EndpointUrl=" + SiemensUa.地址 + "，TimeoutMs=" + 超时值 + "；重新连接后生效。");
		返回 真;
	} 捕获(异常 错误) {
		追加操作日志("ENDPOINT FAIL  " + 错误.Message);
		设置控件文本("操作结果", "端点应用失败：" + 错误.Message);
		返回 假;
	}
}

子程序 初始化() {
	读取次数 = 0;
	写入次数 = 0;
	已连接 = 假;
	连接按钮.IsEnabled = 真;
	断开按钮.IsEnabled = 假;
	启动模拟服务器按钮.IsEnabled = 真;
	停止模拟服务器按钮.IsEnabled = 假;
	端点输入.IsEnabled = 真;
	应用端点按钮.IsEnabled = 真;
	连接状态.Foreground = "#FF596579";
	操作结果.Foreground = "#FF182B45";
	更新统计();
	追加操作日志("READY  端点 " + SiemensUa.地址 + " · 超时 " + SiemensUa.超时 + " ms · 默认只读；写入需显式启用。");
}
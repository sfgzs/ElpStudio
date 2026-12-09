引用 main;
引用 发布订阅窗;
引用 Rpc调用窗;
引用 文件传输窗;
引用 日志统计窗;

子程序 中枢初始化() {
	客户端已连接 = 假;
	如果 (应用Broker参数() == 真) {
		设置日志("READY  ·  参数来自连接中枢，先连接 Client，再到各功能窗口测试发布、订阅、RPC 与文件传输。");
	}
}

子程序 应用Broker参数() {
	文本 主机 = 控件文本("代理地址输入");
	文本 端口文本 = 控件文本("代理端口输入");
	整数 端口值 = 0;
	逻辑 回环 = 假;
	如果 (主机 == "127.0.0.1" || 主机 == "localhost") { 回环 = 真; }
	如果 (回环 == 假) {
		Broker状态.Foreground = "#FFB42318";
		设置控件文本("Broker状态", "ERROR  ·  本机 Broker 仅允许绑定 127.0.0.1 或 localhost。");
		返回 假;
	}
	逻辑 端口成功 = 整数.TryParse(端口文本, 端口值);
	如果 (端口成功 == 假 || 端口值 < 1 || 端口值 > 65535) {
		Broker状态.Foreground = "#FFB42318";
		设置控件文本("Broker状态", "ERROR  ·  Broker 端口必须是 1–65535 之间的整数。");
		返回 假;
	}
	尝试 {
		MqttBroker.Close();
		MqttBroker.地址 = 主机;
		MqttBroker.端口 = 端口值;
		MqttBroker.Open();
		Broker状态.Foreground = "#FF147D64";
		设置控件文本("Broker状态", "RUNNING  ·  " + 主机 + ":" + 端口值 + "（仅回环监听）");
		输出("MQTT 本机 Broker 已启动：" + 主机 + ":" + 端口值);
		返回 真;
	} 捕获(异常 错误) {
		Broker状态.Foreground = "#FFB42318";
		设置控件文本("Broker状态", "ERROR  ·  Broker 启动失败：" + 错误.Message);
		输出("MQTT Broker 启动失败：" + 错误.Message);
		返回 假;
	}
}

子程序 应用客户端参数() {
	文本 主机 = 控件文本("客户端地址输入");
	文本 端口文本 = 控件文本("客户端端口输入");
	文本 客户端ID = 控件文本("客户端标识输入");
	整数 端口值 = 0;
	如果 (主机 == "") {
		客户端状态.Foreground = "#FFB42318";
		设置控件文本("客户端状态", "ERROR  ·  Client 地址不能为空。");
		返回 假;
	}
	逻辑 端口成功 = 整数.TryParse(端口文本, 端口值);
	如果 (端口成功 == 假 || 端口值 < 1 || 端口值 > 65535) {
		客户端状态.Foreground = "#FFB42318";
		设置控件文本("客户端状态", "ERROR  ·  Client 端口必须是 1–65535 之间的整数。");
		返回 假;
	}
	如果 (客户端ID == "") { 客户端ID = "epl-workbench-client"; }
	整数 保活值 = 15;
	整数.TryParse(控件文本("保活输入"), 保活值);
	整数 遗嘱QoS值 = 1;
	整数.TryParse(控件文本("遗嘱QoS"), 遗嘱QoS值);
	尝试 {
		如果 (MqttClient.IsConnected) { MqttClient.Close(); }
		如果 (MqttRpcServer.IsConnected) { MqttRpcServer.Close(); }
		MqttClient.地址 = 主机;
		MqttClient.端口 = 端口值;
		MqttClient.ClientId = 客户端ID;
		MqttClient.UseTls = 使用TLS.IsChecked;
		MqttClient.AllowUntrustedCertificates = 自签证书.IsChecked;
		MqttClient.KeepAliveSeconds = 保活值;
		MqttRpcServer.地址 = 主机;
		MqttRpcServer.端口 = 端口值;
		MqttRpcServer.ClientId = 客户端ID + "-rpc";
		MqttRpcServer.UseTls = 使用TLS.IsChecked;
		MqttRpcServer.AllowUntrustedCertificates = 自签证书.IsChecked;
		MqttRpcServer.KeepAliveSeconds = 保活值;
		返回 真;
	} 捕获(异常 错误) {
		客户端状态.Foreground = "#FFB42318";
		设置控件文本("客户端状态", "ERROR  ·  参数应用失败：" + 错误.Message);
		返回 假;
	}
}

子程序 应用连接参数() {
	如果 (应用Broker参数() == 假) { 返回; }
	如果 (应用客户端参数() == 假) { 返回; }
	追加日志("PARAMS  Broker " + 控件文本("代理地址输入") + ":" + 控件文本("代理端口输入") + " / Client " + 控件文本("客户端地址输入") + ":" + 控件文本("客户端端口输入") + "，重新连接后生效");
}

子程序 连接客户端() {
	如果 (应用客户端参数() == 假) { 返回; }
	文本 订阅主题 = 控件文本("订阅主题输入");
	如果 (订阅主题 == "") {
		显示连接错误("订阅主题不能为空，例如 factory/line1/#");
		返回;
	}
	尝试 {
		整数 遗嘱QoS值 = 1;
		整数.TryParse(控件文本("遗嘱QoS"), 遗嘱QoS值);
		MqttClient.LastWillTopic = 控件文本("遗嘱主题输入");
		MqttClient.LastWillPayload = 控件文本("遗嘱内容输入");
		MqttClient.LastWillQos = 遗嘱QoS值;
		MqttClient.LastWillRetained = 遗嘱保留.IsChecked;
		MqttClient.Open();
		MqttClient.Subscribe(订阅主题);
		MqttRpcServer.Open();
		MqttRpcServer.EnableRpcServer();
		客户端已连接 = 真;
		连接按钮.IsEnabled = 假;
		客户端状态.Foreground = "#FF147D64";
		文本 选项摘要 = "已订阅 " + 订阅主题;
		如果 (使用TLS.IsChecked) { 选项摘要 = 选项摘要 + " · TLS"; }
		如果 (控件文本("遗嘱主题输入") != "") { 选项摘要 = 选项摘要 + " · 遗嘱"; }
		设置控件文本("客户端状态", "CONNECTED  ·  " + 控件文本("客户端地址输入") + ":" + 控件文本("客户端端口输入") + " · " + 选项摘要);
		设置日志("CONNECTED  ·  业务 Client 与 RPC 服务 Client 均已就绪，可到各功能窗口操作");
		追加日志("CONNECT  " + 控件文本("客户端地址输入") + ":" + 控件文本("客户端端口输入") + " · subscribe " + 订阅主题);
		输出("MQTT Client 已连接，RPC 服务已订阅请求主题");
	} 捕获(异常 错误) {
		客户端已连接 = 假;
		客户端状态.Foreground = "#FFB42318";
		设置控件文本("客户端状态", "ERROR  ·  连接失败：" + 错误.Message);
		输出("MQTT 客户端连接失败：" + 错误.Message);
	}
}

子程序 显示连接错误(消息) {
	客户端状态.Foreground = "#FFB42318";
	设置控件文本("客户端状态", "ERROR  ·  " + 消息);
	输出("MQTT 连接校验失败：" + 消息);
}

子程序 重启Broker() {
	断开连接();
	如果 (应用Broker参数() == 真) {
		追加日志("BROKER RESTARTED  " + 控件文本("代理地址输入") + ":" + 控件文本("代理端口输入"));
	}
}

子程序 停止Broker() {
	尝试 {
		断开连接();
		MqttBroker.Close();
		Broker状态.Foreground = "#FF8A4B18";
		设置控件文本("Broker状态", "STOPPED  ·  本机 Broker 已关闭");
		输出("MQTT 本机 Broker 已停止");
	} 捕获(异常 错误) {
		报告错误("停止 Broker", 错误.Message);
	}
}

子程序 断开连接() {
	尝试 {
		MqttClient.Close();
		MqttRpcServer.Close();
		客户端已连接 = 假;
		连接按钮.IsEnabled = 真;
		设置控件文本("客户端状态", "DISCONNECTED  ·  可再次连接");
		设置日志("DISCONNECTED  ·  Broker 仍在本机运行");
	} 捕获(异常 错误) {
		报告错误("断开连接", 错误.Message);
	}
}

' 收到业务消息（MqttClient 的消息回调），计数并写日志。
子程序 收到消息() {
	收到计数 = 收到计数 + 1;
	追加日志("RECV  " + MqttClient.LastTopic + "  ·  " + MqttClient.LastPayload);
}

' 处理 RPC 请求（MqttRpcServer 的回调），回复 echo。
子程序 处理RPC请求() {
	尝试 {
		文本 请求ID = MqttRpcServer.LastRpcRequestId;
		文本 请求内容 = MqttRpcServer.LastRpcPayload;
		MqttRpcServer.ReplyRpc(请求ID, "echo: " + 请求内容);
	} 捕获(异常 错误) {
		输出("MQTT RPC 回复失败：" + 错误.Message);
	}
}

' ---------- 导航：打开各功能窗口 ----------
子程序 打开发布订阅() { 发布订阅窗.窗口打开; }
子程序 打开Rpc() { Rpc调用窗.窗口打开; }
子程序 打开文件() { 文件传输窗.窗口打开; }
子程序 打开日志() { 日志统计窗.窗口打开; }

' ---------- 供子窗调用的操作方法（子窗用裸名调用，例如 执行发布(...)）----------

' 应用消息选项：QoS 与保留标志，发布/订阅前调用。
子程序 应用消息选项(QoS值, 保留值) {
	如果 (QoS值 < 0 || QoS值 > 2) { QoS值 = 1; }
	MqttClient.QosLevel = QoS值;
	MqttClient.Retained = 保留值;
}

' 发布消息；返回 真 表示成功。
子程序 执行发布(主题, 内容, QoS值, 保留值) {
	如果 (客户端已连接 == 假) { 报告错误("发布", "尚未连接 Client，请先在连接中枢连接。"); 返回 假; }
	如果 (主题 == "") { 报告错误("发布", "发布主题不能为空，例如 factory/line1/status"); 返回 假; }
	尝试 {
		应用消息选项(QoS值, 保留值);
		MqttClient.Publish(主题, 内容);
		发布计数 = 发布计数 + 1;
		文本 保留标记 = " ";
		如果 (保留值) { 保留标记 = " [retained] "; }
		追加日志("PUBLISH  ·  QoS " + QoS值 + 保留标记 + "·  " + 主题);
		输出("MQTT 已发布状态消息");
		返回 真;
	} 捕获(异常 错误) {
		报告错误("发布", 错误.Message);
		返回 假;
	}
}

' 最近一条收到的消息，返回 "主题\n内容"。
子程序 最近消息() {
	如果 (客户端已连接 == 假) { 返回 "尚未连接"; }
	尝试 {
		返回 MqttClient.LastTopic + "\n" + MqttClient.LastPayload;
	} 捕获(异常 错误) {
		报告错误("读取最近消息", 错误.Message);
		返回 "";
	}
}

' 订阅主题；返回 真 表示成功。
子程序 执行订阅(主题, QoS值) {
	如果 (客户端已连接 == 假) { 报告错误("订阅", "尚未连接 Client，请先在连接中枢连接。"); 返回 假; }
	如果 (主题 == "") { 报告错误("订阅", "订阅主题不能为空，例如 factory/line1/#"); 返回 假; }
	尝试 {
		应用消息选项(QoS值, 假);
		MqttClient.Subscribe(主题);
		追加日志("SUBSCRIBE  QoS " + QoS值 + "  " + 主题);
		输出("MQTT 已订阅：" + 主题);
		返回 真;
	} 捕获(异常 错误) {
		报告错误("订阅", 错误.Message);
		返回 假;
	}
}

' 取消订阅主题；返回 真 表示成功。
子程序 执行取消订阅(主题) {
	如果 (客户端已连接 == 假) { 报告错误("取消订阅", "尚未连接 Client，请先在连接中枢连接。"); 返回 假; }
	如果 (主题 == "") { 报告错误("取消订阅", "取消订阅主题不能为空，需与订阅时一致"); 返回 假; }
	尝试 {
		MqttClient.Unsubscribe(主题);
		追加日志("UNSUBSCRIBE  " + 主题);
		输出("MQTT 已取消订阅：" + 主题);
		返回 真;
	} 捕获(异常 错误) {
		报告错误("取消订阅", 错误.Message);
		返回 假;
	}
}

' 发起一次 RPC 请求，返回响应文本。
子程序 执行RPC(请求内容) {
	如果 (客户端已连接 == 假) { 报告错误("RPC", "尚未连接 Client，请先在连接中枢连接。"); 返回 "尚未连接"; }
	尝试 {
		文本 回复 = MqttClient.RequestRpc("echo", 请求内容);
		RPC计数 = RPC计数 + 1;
		追加日志("RPC OK  ·  correlation ID 请求/响应完成");
		输出("MQTT RPC 响应：" + 回复);
		返回 回复;
	} 捕获(异常 错误) {
		报告错误("RPC", 错误.Message);
		返回 "RPC 失败：" + 错误.Message;
	}
}

' 发送文件；返回 真 表示成功。
子程序 执行发送文件(路径) {
	如果 (客户端已连接 == 假) { 报告错误("发送文件", "尚未连接 Client，请先在连接中枢连接。"); 返回 假; }
	尝试 {
		MqttClient.PublishFile(路径, "factory/line1/files");
		追加日志("FILE SENT  ·  已发送单条二进制文件消息（上限 10 MiB）");
		输出("MQTT 文件消息已发布");
		返回 真;
	} 捕获(异常 错误) {
		报告错误("发送文件", 错误.Message);
		返回 假;
	}
}

' 保存最近收到的文件，返回保存路径。
子程序 执行保存文件() {
	如果 (客户端已连接 == 假) { 报告错误("保存文件", "尚未连接 Client，请先在连接中枢连接. "); 返回 ""; }
	尝试 {
		文本 保存路径 = MqttClient.SaveLastFile("MqttReceivedFiles");
		追加日志("FILE SAVED  ·  " + 保存路径);
		输出("MQTT 文件已保存：" + 保存路径);
		返回 保存路径;
	} 捕获(异常 错误) {
		报告错误("保存文件", 错误.Message);
		返回 "";
	}
}

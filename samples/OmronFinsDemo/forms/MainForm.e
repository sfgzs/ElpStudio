引用 main;

子程序 十六进制数字(数字) {
	如果 (数字 == 0) { 返回 "0"; }
	否则 如果 (数字 == 1) { 返回 "1"; }
	否则 如果 (数字 == 2) { 返回 "2"; }
	否则 如果 (数字 == 3) { 返回 "3"; }
	否则 如果 (数字 == 4) { 返回 "4"; }
	否则 如果 (数字 == 5) { 返回 "5"; }
	否则 如果 (数字 == 6) { 返回 "6"; }
	否则 如果 (数字 == 7) { 返回 "7"; }
	否则 如果 (数字 == 8) { 返回 "8"; }
	否则 如果 (数字 == 9) { 返回 "9"; }
	否则 如果 (数字 == 10) { 返回 "A"; }
	否则 如果 (数字 == 11) { 返回 "B"; }
	否则 如果 (数字 == 12) { 返回 "C"; }
	否则 如果 (数字 == 13) { 返回 "D"; }
	否则 如果 (数字 == 14) { 返回 "E"; }
	返回 "F";
}

子程序 格式化字十六进制(值) {
	整数 数值 = Convert.ToInt32(值);
	整数 千位 = 数值 / 4096;
	整数 百位 = (数值 / 256) % 16;
	整数 十位 = (数值 / 16) % 16;
	整数 个位 = 数值 % 16;
	返回 十六进制数字(千位) + 十六进制数字(百位) + 十六进制数字(十位) + 十六进制数字(个位);
}

子程序 初始化() {
	UDP已连接 = 假;
	TCP已连接 = 假;
	UDP连接参数 = "";
	TCP连接参数 = "";
	上云次数 = 0;
	FinsUdp.AllowWrites = 假;
	FinsTcp.AllowWrites = 假;
	写入授权.IsChecked = 假;
	连接按钮.IsEnabled = 真;
	断开按钮.IsEnabled = 假;
	写入授权.IsEnabled = 假;
	写入按钮.IsEnabled = 假;
	操作状态.Foreground = "#FF596579";
	MQTT状态.Foreground = "#FF596579";
	设置控件文本("MQTT状态", "未连接");
	设置控件文本("操作状态", "未连接。默认只读；请选择 UDP 或 TCP 后创建连接。");
	设置控件文本("读出结果", "尚未读取。示例地址：DM100、CIO100.3、W100、H100、A100、EM100、EM0._100、TIM0、CNT0、IR0、DR0。");
	设置控件文本("写入结果", "写入默认关闭");
	更新统计();
}

子程序 当前连接参数() {
	返回 控件文本("目标地址") + "|" + 控件文本("端口") + "|" + 控件文本("超时毫秒") + "|" + 控件文本("目标节点") + "|" + 控件文本("源节点") + "|" + 控件文本("服务ID");
}

子程序 应用参数() {
	文本 地址文本 = 控件文本("目标地址");
	整数 端口值 = 0;
	整数 超时值 = 0;
	整数 目标节点值 = 0;
	整数 源节点值 = 0;
	整数 服务ID值 = 0;
	如果 (地址文本 == "") {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "IP 地址不能为空，例如 127.0.0.1。");
		返回 假;
	}
	逻辑 端口成功 = 整数.TryParse(控件文本("端口"), 端口值);
	逻辑 超时成功 = 整数.TryParse(控件文本("超时毫秒"), 超时值);
	逻辑 目标成功 = 整数.TryParse(控件文本("目标节点"), 目标节点值);
	逻辑 源成功 = 整数.TryParse(控件文本("源节点"), 源节点值);
	逻辑 服务成功 = 整数.TryParse(控件文本("服务ID"), 服务ID值);
	如果 (端口成功 == 假 || 端口值 < 1 || 端口值 > 65535) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "端口必须是 1–65535 之间的整数。");
		返回 假;
	}
	如果 (超时成功 == 假 || 超时值 < 100 || 超时值 > 120000) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "超时必须是 100–120000 之间的整数（毫秒）。");
		返回 假;
	}
	如果 (目标成功 == 假 || 目标节点值 < 0 || 目标节点值 > 127) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "目标节点 DA1 必须是 0–127 之间的整数（直连 PLC 用 0）。");
		返回 假;
	}
	如果 (源成功 == 假 || 源节点值 < 0 || 源节点值 > 127) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "源节点 SA1 必须是 0–127 之间的整数（通常 1）。");
		返回 假;
	}
	如果 (服务成功 == 假 || 服务ID值 < 0 || 服务ID值 > 255) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "服务 ID 必须是 0–255 之间的整数（通常 0）。");
		返回 假;
	}
	尝试 {
		FinsUdp.地址 = 地址文本;
		FinsUdp.端口 = 端口值;
		FinsUdp.超时 = 超时值;
		FinsUdp.DestinationNode = 目标节点值;
		FinsUdp.SourceNode = 源节点值;
		FinsUdp.ServiceId = 服务ID值;
		FinsUdp.AllowWrites = 假;
		FinsTcp.地址 = 地址文本;
		FinsTcp.端口 = 端口值;
		FinsTcp.超时 = 超时值;
		FinsTcp.DestinationNode = 目标节点值;
		FinsTcp.SourceNode = 源节点值;
		FinsTcp.ServiceId = 服务ID值;
		FinsTcp.AllowWrites = 假;
		操作状态.Foreground = "#FF145DA0";
		设置控件文本("操作状态", "参数已写入 FinsUdp / FinsTcp：" + 地址文本 + ":" + 端口值 + " · 超时 " + 超时值 + " ms · 节点 " + 目标节点值 + "/" + 源节点值 + " · SID " + 服务ID值);
		返回 真;
	} 捕获(异常 错误) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "参数应用失败：" + 错误.Message);
		返回 假;
	}
}

子程序 设置UDP参数() {
	FinsUdp.地址 = 控件文本("目标地址");
	FinsUdp.端口 = Convert.ToInt32(控件文本("端口"));
	FinsUdp.超时 = Convert.ToInt32(控件文本("超时毫秒"));
	' 直连 PLC 时目标节点 DA1 必须为 0（配合 ICF=0x80 直连位）；经网关访问其它网络节点才需要非 0 值。
	' 这里强制为 0，避免设计器残留值或误填导致 0x9005 请求格式错误。
	FinsUdp.DestinationNode = 0;
	FinsUdp.SourceNode = 1;
	FinsUdp.ServiceId = 0;
	FinsUdp.AllowWrites = 假;
}

子程序 设置TCP参数() {
	FinsTcp.地址 = 控件文本("目标地址");
	FinsTcp.端口 = Convert.ToInt32(控件文本("端口"));
	FinsTcp.超时 = Convert.ToInt32(控件文本("超时毫秒"));
	FinsTcp.DestinationNode = 0;
	FinsTcp.SourceNode = 1;
	FinsTcp.ServiceId = 0;
	FinsTcp.AllowWrites = 假;
}

子程序 连接设备() {
	文本 协议 = 控件文本("传输方式");
	如果 (应用参数() == 假) { 返回; }
	尝试 {
		如果 (协议 == "UDP") {
			设置UDP参数();
			FinsUdp.Connect();
			UDP已连接 = 真;
			UDP连接参数 = 当前连接参数();
			连接按钮.IsEnabled = 假;
			断开按钮.IsEnabled = 真;
			写入授权.IsEnabled = 真;
			写入按钮.IsEnabled = 真;
			操作状态.Foreground = "#FF147D64";
			设置控件文本("操作状态", "FINS/UDP 已配置 " + 控件文本("目标地址") + ":" + 控件文本("端口") + "；UDP 无握手，需收到有效响应确认设备可达。");
		} 否则 {
			设置TCP参数();
			FinsTcp.Connect();
			TCP已连接 = 真;
			TCP连接参数 = 当前连接参数();
			连接按钮.IsEnabled = 假;
			断开按钮.IsEnabled = 真;
			写入授权.IsEnabled = 真;
			写入按钮.IsEnabled = 真;
			操作状态.Foreground = "#FF147D64";
			设置控件文本("操作状态", "FINS/TCP " + 控件文本("目标地址") + ":" + 控件文本("端口") + " 握手成功。");
		}
	} 捕获(异常 错误) {
		如果 (协议 == "UDP") { UDP已连接 = 假; } 否则 { TCP已连接 = 假; }
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", 协议 + " 连接失败：" + 错误.Message);
		输出("FINS/" + 协议 + " 连接失败：" + 错误.Message);
	}
}

子程序 断开设备() {
	文本 协议 = 控件文本("传输方式");
	尝试 {
		如果 (协议 == "UDP") {
			FinsUdp.Disconnect();
			FinsUdp.AllowWrites = 假;
			UDP已连接 = 假;
			UDP连接参数 = "";
		} 否则 {
			FinsTcp.Disconnect();
			FinsTcp.AllowWrites = 假;
			TCP已连接 = 假;
			TCP连接参数 = "";
		}
		写入授权.IsChecked = 假;
		连接按钮.IsEnabled = 真;
		断开按钮.IsEnabled = 假;
		写入授权.IsEnabled = 假;
		写入按钮.IsEnabled = 假;
		操作状态.Foreground = "#FF8A4B18";
		设置控件文本("操作状态", "FINS/" + 协议 + " 已关闭；写入权限已锁定。");
	} 捕获(异常 错误) {
		操作状态.Foreground = "#FFB42318";
		设置控件文本("操作状态", "断开失败：" + 错误.Message);
		输出("FINS 断开失败：" + 错误.Message);
	}
}

子程序 读取UDP类型(地址, 类型, 数量) {
	如果 (类型 == "BOOL") { 返回 Convert.ToString(FinsUdp.ReadBoolean(地址)); }
	否则 如果 (类型 == "INT") { 返回 Convert.ToString(FinsUdp.ReadInt16(地址)); }
	否则 如果 (类型 == "UINT") { 返回 Convert.ToString(FinsUdp.ReadUInt16(地址)); }
	否则 如果 (类型 == "DINT") { 返回 Convert.ToString(FinsUdp.ReadInt32(地址)); }
	否则 如果 (类型 == "UDINT") { 返回 Convert.ToString(FinsUdp.ReadUInt32(地址)); }
	否则 如果 (类型 == "REAL") { 返回 Convert.ToString(FinsUdp.ReadSingle(地址)); }
	变量 值 = FinsUdp.ReadWords(地址, Convert.ToUInt16(数量));
	文本 结果 = "";
	整数 序号 = 0;
	遍历 (无符号短整数 字 in 值) {
		如果 (序号 > 0) { 结果 += ", "; }
		如果 (十六进制输出.IsChecked == 真) { 结果 += "0x" + 格式化字十六进制(字); }
		否则 { 结果 += 字; }
		序号 += 1;
	}
	返回 结果;
}

子程序 读取TCP类型(地址, 类型, 数量) {
	如果 (类型 == "BOOL") { 返回 Convert.ToString(FinsTcp.ReadBoolean(地址)); }
	否则 如果 (类型 == "INT") { 返回 Convert.ToString(FinsTcp.ReadInt16(地址)); }
	否则 如果 (类型 == "UINT") { 返回 Convert.ToString(FinsTcp.ReadUInt16(地址)); }
	否则 如果 (类型 == "DINT") { 返回 Convert.ToString(FinsTcp.ReadInt32(地址)); }
	否则 如果 (类型 == "UDINT") { 返回 Convert.ToString(FinsTcp.ReadUInt32(地址)); }
	否则 如果 (类型 == "REAL") { 返回 Convert.ToString(FinsTcp.ReadSingle(地址)); }
	变量 值 = FinsTcp.ReadWords(地址, Convert.ToUInt16(数量));
	文本 结果 = "";
	整数 序号 = 0;
	遍历 (无符号短整数 字 in 值) {
		如果 (序号 > 0) { 结果 += ", "; }
		如果 (十六进制输出.IsChecked == 真) { 结果 += "0x" + 格式化字十六进制(字); }
		否则 { 结果 += 字; }
		序号 += 1;
	}
	返回 结果;
}

子程序 读取设备() {
	文本 协议 = 控件文本("传输方式");
	文本 地址 = 控件文本("地址输入");
	文本 类型 = 控件文本("读取类型");
	尝试 {
		如果 (协议 == "UDP") {
			如果 (!UDP已连接) { 连接设备(); }
			如果 (!UDP已连接) { 返回; }
			如果 (UDP连接参数 != 当前连接参数()) {
				设置控件文本("操作状态", "连接参数已更改；为避免访问旧目标，请先点击“创建连接”重新连接。");
				返回;
			}
			文本 结果 = 读取UDP类型(地址, 类型, 控件文本("数量输入"));
			设置控件文本("读出结果", "FINS/UDP · " + 地址 + " · " + 类型 + "\n" + 结果);
			发布结果("read", 地址, 类型, 结果);
		} 否则 {
			如果 (!TCP已连接) { 连接设备(); }
			如果 (!TCP已连接) { 返回; }
			如果 (TCP连接参数 != 当前连接参数()) {
				设置控件文本("操作状态", "连接参数已更改；为避免访问旧目标，请先点击“创建连接”重新连接。");
				返回;
			}
			文本 结果 = 读取TCP类型(地址, 类型, 控件文本("数量输入"));
			设置控件文本("读出结果", "FINS/TCP · " + 地址 + " · " + 类型 + "\n" + 结果);
			发布结果("read", 地址, 类型, 结果);
		}
		设置控件文本("操作状态", "读取成功；已收到有效 FINS 响应。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "读取失败：" + 错误.Message);
		设置控件文本("读出结果", 错误.Message);
		输出("FINS/" + 协议 + " 读取失败：" + 错误.Message);
	}
}

子程序 写入UDP类型(地址, 类型, 值) {
	如果 (类型 == "BOOL") { FinsUdp.WriteBoolean(地址, 值); }
	否则 如果 (类型 == "INT") { FinsUdp.WriteInt16(地址, Convert.ToInt16(值)); }
	否则 如果 (类型 == "UINT") { FinsUdp.WriteUInt16(地址, Convert.ToUInt16(值)); }
	否则 如果 (类型 == "DINT") { FinsUdp.WriteInt32(地址, Convert.ToInt32(值)); }
	否则 如果 (类型 == "UDINT") { FinsUdp.WriteUInt32(地址, Convert.ToUInt32(值)); }
	否则 如果 (类型 == "REAL") { FinsUdp.WriteSingle(地址, Convert.ToSingle(值)); }
	否则 { FinsUdp.WriteUInt16(地址, Convert.ToUInt16(值)); }
}

子程序 写入TCP类型(地址, 类型, 值) {
	如果 (类型 == "BOOL") { FinsTcp.WriteBoolean(地址, 值); }
	否则 如果 (类型 == "INT") { FinsTcp.WriteInt16(地址, Convert.ToInt16(值)); }
	否则 如果 (类型 == "UINT") { FinsTcp.WriteUInt16(地址, Convert.ToUInt16(值)); }
	否则 如果 (类型 == "DINT") { FinsTcp.WriteInt32(地址, Convert.ToInt32(值)); }
	否则 如果 (类型 == "UDINT") { FinsTcp.WriteUInt32(地址, Convert.ToUInt32(值)); }
	否则 如果 (类型 == "REAL") { FinsTcp.WriteSingle(地址, Convert.ToSingle(值)); }
	否则 { FinsTcp.WriteUInt16(地址, Convert.ToUInt16(值)); }
}

子程序 BOOL标准值(值) {
	如果 (值 == "0" || 值 == "false" || 值 == "FALSE" || 值 == "False" || 值 == "否") { 返回 "False"; }
	返回 "True";
}

子程序 写入设备() {
	如果 (写入授权.IsChecked != 真) {
		写入结果.Foreground = "#FF8A4B18";
		设置控件文本("写入结果", "写入已阻止：请确认隔离测试环境后勾选一次性授权。");
		设置控件文本("操作状态", "写入未授权；未发送写入帧。");
		返回;
	}
	文本 协议 = 控件文本("传输方式");
	文本 地址 = 控件文本("写入地址");
	文本 类型 = 控件文本("写入类型");
	文本 值 = 控件文本("写入值");
	逻辑 写入已确认 = 假;
	尝试 {
		如果 (协议 == "UDP") {
			如果 (!UDP已连接) { 连接设备(); }
			如果 (!UDP已连接) { 返回; }
			如果 (UDP连接参数 != 当前连接参数()) {
				设置控件文本("写入结果", "连接参数已更改；未发送写入。请先重新连接并核对目标设备。");
				返回;
			}
			FinsUdp.AllowWrites = 真;
			写入UDP类型(地址, 类型, 值);
			写入已确认 = 真;
			FinsUdp.AllowWrites = 假;
		} 否则 {
			如果 (!TCP已连接) { 连接设备(); }
			如果 (!TCP已连接) { 返回; }
			如果 (TCP连接参数 != 当前连接参数()) {
				设置控件文本("写入结果", "连接参数已更改；未发送写入。请先重新连接并核对目标设备。");
				返回;
			}
			FinsTcp.AllowWrites = 真;
			写入TCP类型(地址, 类型, 值);
			写入已确认 = 真;
			FinsTcp.AllowWrites = 假;
		}
		文本 回读值 = "";
		如果 (协议 == "UDP") { 回读值 = 读取UDP类型(地址, 类型, "1"); }
		否则 { 回读值 = 读取TCP类型(地址, 类型, "1"); }
		如果 (类型 == "BOOL" && 回读值 != BOOL标准值(值)) {
			设置控件文本("写入结果", "写入应答已收到，但回读不匹配：" + 地址 + " · BOOL 目标=" + BOOL标准值(值) + "，设备回读=" + 回读值);
			设置控件文本("操作状态", "BOOL 写入校验失败；设备当前值与目标值不同，请检查地址、节点号、区域和 PLC 逻辑。");
			返回;
		}
		写入结果.Foreground = "#FF147D64";
		操作状态.Foreground = "#FF147D64";
		设置控件文本("写入结果", "FINS/" + 协议 + " " + 控件文本("目标地址") + ":" + 控件文本("端口") + " 写入应答成功：" + 地址 + " · " + 类型 + " = " + 值 + "；回读 = " + 回读值);
		设置控件文本("操作状态", "写入已确认并完成同类型回读；请核对回读值与设备现场状态。");
		发布结果("write", 地址, 类型, 值 + " (回读 " + 回读值 + ")");
		输出("FINS/" + 协议 + " 写入成功：" + 地址 + " · " + 类型 + " = " + 值);
	} 捕获(异常 错误) {
		如果 (写入已确认) {
			设置控件文本("写入结果", "PLC 已返回写入成功应答，但回读失败：" + 错误.Message);
			设置控件文本("操作状态", "写入已应答；回读校验失败，请勿重复写入前先检查设备当前值。");
		} 否则 {
			写入结果.Foreground = "#FFB42318";
			操作状态.Foreground = "#FFB42318";
			设置控件文本("写入结果", "写入失败：" + 错误.Message);
			设置控件文本("操作状态", "写入失败：" + 错误.Message);
		}
		输出("FINS/" + 协议 + " 写入/回读结果：" + 错误.Message);
	} 最后 {
		FinsUdp.AllowWrites = 假;
		FinsTcp.AllowWrites = 假;
		写入授权.IsChecked = 假;
	}
}

子程序 清空结果() {
	设置控件文本("读出结果", "");
	操作状态.Foreground = "#FF596579";
	设置控件文本("操作状态", "读取结果已清空。");
}

子程序 追加操作日志(消息) {
	日期时间 时刻 = 日期时间.当前;
	设置控件文本("操作日志", 控件文本("操作日志") + 时刻.ToString("HH:mm:ss") + "  " + 消息 + "\n");
}

子程序 更新统计() {
	设置控件文本("统计文本", "读取 " + 读取次数 + " · 写入 " + 写入次数 + " · 上云 " + 上云次数);
}

子程序 发布结果(操作, 地址, 类型, 结果) {
	' 把 FINS 读写结果以 JSON 发布到 MQTT；未启用或未连接时静默跳过，不影响 PLC 读写本身。
	如果 (MQTT启用发布.IsChecked != 真) { 返回; }
	如果 (MQTT云.IsConnected != 真) { 返回; }
	尝试 {
		文本 载荷 = "{\"op\":\"" + 操作 + "\",\"plc\":\"FINS\",\"addr\":\"" + 地址 + "\",\"type\":\"" + 类型 + "\",\"value\":\"" + 结果 + "\"}";
		MQTT云.Publish(控件文本("MQTT主题输入"), 载荷);
		上云次数++;
		更新统计();
		追加操作日志("MQTT PUB  " + 操作 + " " + 地址 + " = " + 结果);
	} 捕获(异常 错误) {
		追加操作日志("MQTT ERR  " + 错误.Message);
	}
}

子程序 MQTT连接() {
	文本 主机 = 控件文本("MQTT地址输入");
	文本 端口文本 = 控件文本("MQTT端口输入");
	整数 端口值 = 0;
	如果 (主机 == "") { 追加操作日志("MQTT ERR  Broker 地址不能为空"); 返回; }
	逻辑 端口成功 = 整数.TryParse(端口文本, 端口值);
	如果 (端口成功 == 假 || 端口值 < 1 || 端口值 > 65535) { 追加操作日志("MQTT ERR  端口必须是 1–65535"); 返回; }
	尝试 {
		如果 (MQTT云.IsConnected) { MQTT云.Close(); }
		MQTT云.地址 = 主机;
		MQTT云.端口 = 端口值;
		MQTT云.Open();
		MQTT状态.Foreground = "#FF147D64";
		设置控件文本("MQTT状态", "已连接");
		追加操作日志("MQTT CONNECT  " + 主机 + ":" + 端口值);
	} 捕获(异常 错误) {
		MQTT状态.Foreground = "#FFB42318";
		设置控件文本("MQTT状态", "连接失败");
		追加操作日志("MQTT ERR  " + 错误.Message);
	}
}

子程序 MQTT断开() {
	尝试 {
		MQTT云.Close();
		MQTT状态.Foreground = "#FF596579";
		设置控件文本("MQTT状态", "未连接");
		追加操作日志("MQTT DISCONNECT");
	} 捕获(异常 错误) {
		追加操作日志("MQTT ERR  " + 错误.Message);
	}
}

子程序 清空日志() {
	设置控件文本("操作日志", "");
	追加操作日志("LOG CLEARED");
}

子程序 批量读字() {
	文本 协议 = 控件文本("传输方式");
	文本 地址 = 控件文本("地址输入");
	尝试 {
		文本 结果 = "";
		如果 (协议 == "UDP") {
			如果 (!UDP已连接) { 连接设备(); }
			如果 (!UDP已连接) { 返回; }
			结果 = 读取UDP类型(地址, "UINT", "5");
		} 否则 {
			如果 (!TCP已连接) { 连接设备(); }
			如果 (!TCP已连接) { 返回; }
			结果 = 读取TCP类型(地址, "UINT", "5");
		}
		读取次数++;
		更新统计();
		发布结果("read", 地址, "UINT×5", 结果);
		追加操作日志("BATCH  FINS/" + 协议 + "  " + 地址 + " ×5  " + 结果);
		设置控件文本("读出结果", "批量读取 FINS/" + 协议 + " · " + 地址 + " 起 5 字（UINT）：\n" + 结果);
	} 捕获(异常 错误) {
		追加操作日志("BATCH FAIL  " + 错误.Message);
		设置控件文本("操作状态", "批量读取失败：" + 错误.Message);
	}
}

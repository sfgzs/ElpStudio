子程序 初始化() {
	设置控件文本("诊断结果", "输入主机名后可解析域名或 Ping；localhost 可离线测试。外网目标需要联网。");
	设置控件文本("Tcp状态", "目标默认为本机；先启动服务器，再连接并发送。");
	设置控件文本("Udp状态", "UDP 收发仅在点击按钮后执行。");
	设置控件文本("通讯日志", "");
}

子程序 追加通讯日志(内容) {
	文本 当前日志 = 控件文本("通讯日志");
	文本 新日志 = 当前日志 + 本地时间戳() + " | " + 内容 + "\n";
	如果 (新日志.Length > 30000) {
		新日志 = 新日志.Substring(新日志.Length - 30000);
	}
	设置控件文本("通讯日志", 新日志);
	输出(内容);
}

子程序 记录最近发送(传输) {
	调试记录文件.WriteText("last-transport.txt", "INVALID");
	调试记录文件.WriteText("last-address.txt", 控件文本(传输 == "TCP" ? "TCP目标地址" : "UDP目标地址"));
	调试记录文件.WriteText("last-port.txt", 控件文本(传输 == "TCP" ? "TCP目标端口" : "UDP目标端口"));
	调试记录文件.WriteText("last-timeout.txt", 控件文本(传输 == "TCP" ? "TCP超时毫秒" : "UDP超时毫秒"));
	调试记录文件.WriteText("last-format.txt", 控件文本("TCP数据格式"));
	调试记录文件.WriteText("last-payload.txt", 控件文本("TCP发送内容"));
	调试记录文件.WriteText("last-transport.txt", 传输);
}

子程序 解析域名() {
	尝试 {
		文本 主机 = 控件文本("主机名");
		文本 地址列表 = 域名解析(主机);
		设置控件文本("诊断结果", 主机 + " 解析结果：" + 地址列表);
		输出("DNS " + 主机 + " => " + 地址列表);
	} 捕获(异常 错误) {
		设置控件文本("诊断结果", "域名解析失败：" + 错误.Message);
		输出("DNS 错误：" + 错误.Message);
	}
}

子程序 Ping测试() {
	尝试 {
		文本 主机 = 控件文本("主机名");
		逻辑 可达 = 网络Ping(主机, 3000);
		如果 (可达) {
			设置控件文本("诊断结果", 主机 + " Ping 成功。注意：防火墙可能禁用 ICMP。");
		} 否则 {
			设置控件文本("诊断结果", 主机 + " 无 Ping 响应；目标可能离线，也可能屏蔽 ICMP。");
		}
		输出("Ping " + 主机 + " => " + 可达);
	} 捕获(异常 错误) {
		设置控件文本("诊断结果", "Ping 失败：" + 错误.Message);
		输出("Ping 错误：" + 错误.Message);
	}
}

子程序 查看本机IP() {
	尝试 {
		文本 地址 = 本机IP地址();
		文本 结果 = 地址 == "" ? "未发现非回环网卡地址。" : "本机 IP：" + 地址;
		设置控件文本("诊断结果", 结果);
		输出("本机 IP：" + 地址);
	} 捕获(异常 错误) {
		设置控件文本("诊断结果", "读取本机地址失败：" + 错误.Message);
		输出("本机 IP 查询失败：" + 错误.Message);
	}
}

子程序 发送GET() {
	尝试 {
		文本 地址 = 控件文本("请求网址");
		文本 响应 = HTTP获取(地址, 10000);
		设置控件文本("Http结果", 响应);
		输出("HTTP GET " + 地址 + "\n" + 响应);
	} 捕获(异常 错误) {
		设置控件文本("Http结果", "GET 失败：" + 错误.Message);
		输出("HTTP GET 失败：" + 错误.Message);
	}
}

子程序 发送POST() {
	尝试 {
		文本 地址 = 控件文本("请求网址");
		文本 请求体 = 控件文本("请求体");
		文本 响应 = HTTP提交(地址, 请求体, "application/json", 10000);
		设置控件文本("Http结果", 响应);
		输出("HTTP POST " + 地址 + "\n" + 响应);
	} 捕获(异常 错误) {
		设置控件文本("Http结果", "POST 失败：" + 错误.Message + "。请确认 URL 接受 POST。");
		输出("HTTP POST 失败：" + 错误.Message);
	}
}

子程序 发送自定义请求() {
	尝试 {
		文本 地址 = 控件文本("请求网址");
		文本 方法 = 控件文本("请求方法");
		文本 请求体 = 控件文本("请求体");
		文本 请求头 = 控件文本("请求头");
		文本 响应 = HTTP请求(方法, 地址, 请求体, 请求头, "application/json", 10000);
		设置控件文本("Http结果", 响应);
		输出("HTTP " + 方法 + " " + 地址 + "\n" + 响应);
	} 捕获(异常 错误) {
		设置控件文本("Http结果", "自定义 API 请求失败：" + 错误.Message);
		输出("HTTP 自定义请求失败：" + 错误.Message);
	}
}

子程序 下载文件() {
	尝试 {
		文本 地址 = 控件文本("请求网址");
		文本 目录 = 取特殊目录("本地应用数据") + "\\EplStudio\\NetworkDemo";
		文本 文件路径 = 目录 + "\\response.bin";
		文本 已保存路径 = HTTP下载文件(地址, 文件路径, 30000);
		设置控件文本("Http结果", "下载完成：" + 已保存路径);
		输出("HTTP 下载完成：" + 已保存路径);
	} 捕获(异常 错误) {
		设置控件文本("Http结果", "下载失败：" + 错误.Message);
		输出("HTTP 下载失败：" + 错误.Message);
	}
}

子程序 启动TCP服务器() {
	尝试 {
		TCP服务器.TimeoutMs = Convert.ToInt32(控件文本("TCP超时毫秒"));
		TCP服务器.Start();
		设置控件文本("Tcp状态", "TCP 服务器监听中：" + TCP服务器.LocalEndpoint);
		输出("TCP 服务器已启动：" + TCP服务器.LocalEndpoint);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "服务器启动失败：" + 错误.Message);
		输出("TCP 启动失败：" + 错误.Message);
	}
}

子程序 连接并发送TCP() {
	尝试 {
		如果 (!TCP服务器.IsRunning) {
			设置控件文本("Tcp状态", "请先启动服务器。");
			返回;
		}
		文本 发送内容 = 控件文本("TCP发送内容");
		TCP客户端.Connect();
		TCP客户端.SendLine(发送内容);
		设置控件文本("Tcp状态", "客户端已连接并发送文本；下一步点击服务器接收 / 回复。");
		输出("TCP 客户端发送：" + 发送内容);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 客户端连接/发送失败：" + 错误.Message);
		输出("TCP 客户端失败：" + 错误.Message);
	}
}

子程序 服务器收发TCP() {
	尝试 {
		逻辑 有客户端 = TCP服务器.WaitForClient();
		如果 (!有客户端) {
			设置控件文本("Tcp状态", "等待客户端超时；先点击“连接并发送”，再重试。");
			返回;
		}
		文本 收到内容 = TCP服务器.ReceiveLine();
		TCP服务器.SendLine("服务器已收到：" + 收到内容);
		设置控件文本("Tcp状态", "服务器收到：" + 收到内容 + "；已回复客户端。");
		输出("TCP 服务器收到：" + 收到内容);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "服务器收发失败：" + 错误.Message);
		输出("TCP 服务器收发失败：" + 错误.Message);
	}
}

子程序 客户端读取TCP() {
	尝试 {
		文本 回复 = TCP客户端.ReceiveLine();
		设置控件文本("Tcp状态", 回复);
		输出("TCP 客户端收到：" + 回复);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "读取服务器回复失败：" + 错误.Message);
		输出("TCP 客户端读取失败：" + 错误.Message);
	}
}

子程序 TCP一键回环() {
	尝试 {
		如果 (!TCP服务器.IsRunning) {
			TCP服务器.Start();
		}
		文本 发送内容 = 控件文本("TCP发送内容");
		TCP客户端.Connect();
		TCP客户端.SendLine(发送内容);
		逻辑 已接受客户端 = TCP服务器.WaitForClient();
		如果 (!已接受客户端) {
			设置控件文本("Tcp状态", "TCP 等待客户端超时；请重试或停止后重新启动。");
			返回;
		}
		文本 服务端收到 = TCP服务器.ReceiveLine();
		TCP服务器.SendLine("ACK: " + 服务端收到);
		文本 客户端收到 = TCP客户端.ReceiveLine();
		TCP服务器.DisconnectClient();
		TCP客户端.Disconnect();
		设置控件文本("Tcp状态", "回环完成 · 发送：" + 服务端收到 + " · 回复：" + 客户端收到);
		输出("TCP 回环完成：" + 服务端收到 + " => " + 客户端收到);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 回环失败：" + 错误.Message + "；可点击断开并停止清理连接。");
		输出("TCP 回环失败：" + 错误.Message);
	}
}

子程序 停止TCP() {
	尝试 {
		TCP客户端.Disconnect();
		TCP服务器.DisconnectClient();
		TCP服务器.Stop();
		设置控件文本("Tcp状态", "TCP 客户端已断开，服务器已停止。");
		输出("TCP 客户端与服务器均已停止。");
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 停止失败：" + 错误.Message);
		输出("TCP 停止失败：" + 错误.Message);
	}
}

子程序 发送UDP广播() {
	尝试 {
		UDP广播文本(19092, "EPL-DISCOVERY:hello");
		设置控件文本("Udp状态", "已向 IPv4 局域网广播端口 19092 发送发现数据报；请确认网络获准。");
		追加通讯日志("UDP BROADCAST 19092 · EPL-DISCOVERY:hello");
	} 捕获(异常 错误) {
		设置控件文本("Udp状态", "UDP 广播失败：" + 错误.Message);
		追加通讯日志("UDP BROADCAST ERROR " + 错误.Message);
	}
}

子程序 接收UDP广播() {
	尝试 {
		设置控件文本("诊断结果", "正在等待 UDP 数据报，最多 5 秒；此操作会暂时占用界面。");
		文本 消息 = UDP接收文本(19092, 5000);
		设置控件文本("诊断结果", "收到 UDP 数据报：" + 消息);
		输出("UDP 收到：" + 消息);
	} 捕获(异常 错误) {
		设置控件文本("诊断结果", "UDP 接收结束：" + 错误.Message);
		输出("UDP 接收结束：" + 错误.Message);
	}
}

子程序 发送TCP() {
	尝试 {
		TCP客户端.RemoteAddress = 控件文本("TCP目标地址");
		TCP客户端.Port = Convert.ToInt32(控件文本("TCP目标端口"));
		TCP客户端.TimeoutMs = Convert.ToInt32(控件文本("TCP超时毫秒"));
		文本 格式 = 控件文本("TCP数据格式");
		文本 内容 = 控件文本("TCP发送内容");
		如果 (格式 != "HEX" && 格式 != "TEXT") {
			设置控件文本("Tcp状态", "数据格式仅支持 TEXT 或 HEX。");
			返回;
		}
		如果 (格式 == "TEXT" && (内容.Contains("\n") || 内容.Contains("\r"))) {
			设置控件文本("Tcp状态", "TEXT 行协议不接受内嵌换行；请改用单行内容或 HEX 帧。");
			返回;
		}
		记录最近发送("TCP");
		TCP客户端.Connect();
		如果 (格式 == "HEX") {
			TCP客户端.SendHex(内容);
		} 否则 {
			TCP客户端.SendLine(内容);
		}
		设置控件文本("Tcp状态", "TCP 已连接 " + TCP客户端.RemoteEndpoint + " 并发送 " + 格式 + " 数据。");
		追加通讯日志("TCP SEND " + TCP客户端.RemoteEndpoint + " [" + 格式 + "] " + 内容);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 连接/发送失败：" + 错误.Message);
		追加通讯日志("TCP ERROR " + 错误.Message);
	}
}

子程序 服务器接收TCP调试帧() {
	尝试 {
		如果 (!TCP服务器.IsRunning) {
			设置控件文本("Tcp状态", "请先启动仅绑定 127.0.0.1 的本机服务器。");
			返回;
		}
		如果 (!TCP服务器.IsClientConnected && !TCP服务器.WaitForClient()) {
			设置控件文本("Tcp状态", "服务器等待客户端超时；先连接并发送，再重试。");
			返回;
		}
		文本 格式 = 控件文本("TCP数据格式");
		文本 收到内容 = "";
		如果 (格式 == "HEX") {
			整数 字节数 = Convert.ToInt32(控件文本("TCP接收字节数"));
			收到内容 = TCP服务器.ReceiveHex(字节数);
			TCP服务器.SendHex(收到内容);
		} 否则 如果 (格式 == "TEXT") {
			收到内容 = TCP服务器.ReceiveLine();
			TCP服务器.SendLine("ACK: " + 收到内容);
		} 否则 {
			设置控件文本("Tcp状态", "数据格式仅支持 TEXT 或 HEX。");
			返回;
		}
		设置控件文本("Tcp状态", "服务器收到 " + 格式 + " 帧并回送 ACK/原始帧：" + 收到内容);
		追加通讯日志("TCP SERVER RECEIVE [" + 格式 + "] " + 收到内容);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 服务端接收失败：" + 错误.Message);
		追加通讯日志("TCP SERVER ERROR " + 错误.Message);
	}
}

子程序 客户端接收TCP调试帧() {
	尝试 {
		文本 格式 = 控件文本("TCP数据格式");
		文本 回复 = "";
		如果 (格式 == "HEX") {
			回复 = TCP客户端.ReceiveHex(Convert.ToInt32(控件文本("TCP接收字节数")));
		} 否则 如果 (格式 == "TEXT") {
			回复 = TCP客户端.ReceiveLine();
		} 否则 {
			设置控件文本("Tcp状态", "数据格式仅支持 TEXT 或 HEX。");
			返回;
		}
		设置控件文本("Tcp状态", "客户端收到回复：" + 回复);
		追加通讯日志("TCP CLIENT RECEIVE [" + 格式 + "] " + 回复);
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 客户端接收失败：" + 错误.Message);
		追加通讯日志("TCP CLIENT ERROR " + 错误.Message);
	}
}

子程序 断开TCP调试连接() {
	尝试 {
		TCP客户端.Disconnect();
		TCP服务器.DisconnectClient();
		设置控件文本("Tcp状态", "TCP 客户端断开；本机服务器仍保持监听。");
		追加通讯日志("TCP DISCONNECT");
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 断开失败：" + 错误.Message);
		追加通讯日志("TCP DISCONNECT ERROR " + 错误.Message);
	}
}

子程序 发送UDP调试帧() {
	尝试 {
		文本 地址 = 控件文本("UDP目标地址");
		整数 端口 = Convert.ToInt32(控件文本("UDP目标端口"));
		文本 格式 = 控件文本("TCP数据格式");
		文本 内容 = 控件文本("TCP发送内容");
		如果 (格式 != "HEX" && 格式 != "TEXT") {
			设置控件文本("Udp状态", "数据格式仅支持 TEXT 或 HEX。");
			返回;
		}
		记录最近发送("UDP");
		如果 (格式 == "HEX") {
			UDP发送十六进制(地址, 端口, 内容);
		} 否则 {
			UDP发送文本(地址, 端口, 内容);
		}
		设置控件文本("Udp状态", "UDP 数据报已发送至 " + 地址 + ":" + 端口 + " [" + 格式 + "]。");
		追加通讯日志("UDP SEND " + 地址 + ":" + 端口 + " [" + 格式 + "] " + 内容);
	} 捕获(异常 错误) {
		设置控件文本("Udp状态", "UDP 发送失败：" + 错误.Message);
		追加通讯日志("UDP SEND ERROR " + 错误.Message);
	}
}

子程序 UDP本机回环() {
	尝试 {
		整数 端口 = Convert.ToInt32(控件文本("UDP目标端口"));
		整数 超时 = Convert.ToInt32(控件文本("UDP超时毫秒"));
		文本 格式 = 控件文本("TCP数据格式");
		文本 内容 = 控件文本("TCP发送内容");
		如果 (格式 == "HEX") {
			文本 回环 = UDP回环十六进制(端口, 内容, 超时);
			设置控件文本("Udp状态", "本机 UDP HEX 数据报回环成功：" + 回环);
			追加通讯日志("UDP LOOPBACK HEX " + 端口 + " [" + 回环 + "]");
		} 否则 如果 (格式 == "TEXT") {
			文本 回环 = UDP回环文本(端口, 内容, 超时);
			设置控件文本("Udp状态", "本机 UDP TEXT 数据报回环成功：" + 回环);
			追加通讯日志("UDP LOOPBACK TEXT " + 端口 + " [" + 回环 + "]");
		} 否则 {
			设置控件文本("Udp状态", "数据格式仅支持 TEXT 或 HEX。");
		}
	} 捕获(异常 错误) {
		设置控件文本("Udp状态", "本机 UDP 回环失败：" + 错误.Message);
		追加通讯日志("UDP LOOPBACK ERROR " + 错误.Message);
	}
}

子程序 接收UDP调试帧() {
	尝试 {
		文本 地址 = 控件文本("UDP绑定地址");
		如果 (地址 == "0.0.0.0" || 地址 == "") {
			设置控件文本("Udp状态", "拒绝通配/空地址绑定；请使用 127.0.0.1 或本机网卡地址。");
			返回;
		}
		整数 端口 = Convert.ToInt32(控件文本("UDP目标端口"));
		整数 超时 = Convert.ToInt32(控件文本("UDP超时毫秒"));
		文本 格式 = 控件文本("TCP数据格式");
		设置控件文本("Udp状态", "正在本机等待一个 UDP 数据报，最多 " + 超时 + " ms；界面同步等待。");
		文本 内容 = "";
		如果 (格式 == "HEX") {
			内容 = UDP接收十六进制(地址, 端口, 超时);
		} 否则 如果 (格式 == "TEXT") {
			内容 = UDP监听文本(地址, 端口, 超时);
		} 否则 {
			设置控件文本("Udp状态", "数据格式仅支持 TEXT 或 HEX。");
			返回;
		}
		设置控件文本("Udp状态", "收到 UDP 数据报 [" + 格式 + "]：" + 内容);
		追加通讯日志("UDP RECEIVE " + 地址 + ":" + 端口 + " [" + 格式 + "] " + 内容);
	} 捕获(异常 错误) {
		设置控件文本("Udp状态", "UDP 接收失败：" + 错误.Message);
		追加通讯日志("UDP RECEIVE ERROR " + 错误.Message);
	}
}

子程序 保存通讯日志() {
	尝试 {
		调试记录文件.WriteText("network-session.log", 控件文本("通讯日志"));
		设置控件文本("日志状态", "会话日志已保存至 NetworkDebugData\\network-session.log。");
	} 捕获(异常 错误) {
		设置控件文本("日志状态", "保存日志失败：" + 错误.Message);
		追加通讯日志("LOG SAVE ERROR " + 错误.Message);
	}
}

子程序 TCP发送沙箱原始字节(相对路径) {
	尝试 {
		TCP客户端.RemoteAddress = 控件文本("TCP目标地址");
		TCP客户端.Port = Convert.ToInt32(控件文本("TCP目标端口"));
		TCP客户端.TimeoutMs = Convert.ToInt32(控件文本("TCP超时毫秒"));
		变量 负载 = 调试记录文件.ReadBytes(相对路径);
		TCP客户端.Connect();
		TCP客户端.SendBytes(负载);
		追加通讯日志("TCP SEND RAW-BYTES " + TCP客户端.RemoteEndpoint + " · 文件字节已发送");
	} 捕获(异常 错误) {
		设置控件文本("Tcp状态", "TCP 原始字节文件发送失败：" + 错误.Message);
		追加通讯日志("TCP RAW-BYTES ERROR " + 错误.Message);
	}
}

子程序 UDP发送沙箱原始字节(目标地址, 目标端口, 相对路径) {
	尝试 {
		变量 负载 = 调试记录文件.ReadBytes(相对路径);
		UDP发送字节(目标地址, Convert.ToInt32(目标端口), 负载);
		追加通讯日志("UDP SEND RAW-BYTES " + 目标地址 + ":" + 目标端口 + " · 文件字节已发送");
	} 捕获(异常 错误) {
		设置控件文本("Udp状态", "UDP 原始字节文件发送失败：" + 错误.Message);
		追加通讯日志("UDP RAW-BYTES ERROR " + 错误.Message);
	}
}

子程序 重放上次发送() {
	尝试 {
		文本 传输 = 调试记录文件.ReadText("last-transport.txt");
		文本 地址 = 调试记录文件.ReadText("last-address.txt");
		文本 端口 = 调试记录文件.ReadText("last-port.txt");
		文本 超时 = 调试记录文件.ReadText("last-timeout.txt");
		文本 格式 = 调试记录文件.ReadText("last-format.txt");
		文本 内容 = 调试记录文件.ReadText("last-payload.txt");
		设置控件文本("TCP数据格式", 格式);
		设置控件文本("TCP发送内容", 内容);
		如果 (传输 == "TCP") {
			设置控件文本("TCP目标地址", 地址);
			设置控件文本("TCP目标端口", 端口);
			设置控件文本("TCP超时毫秒", 超时);
			发送TCP();
		} 否则 如果 (传输 == "UDP") {
			设置控件文本("UDP目标地址", 地址);
			设置控件文本("UDP目标端口", 端口);
			设置控件文本("UDP超时毫秒", 超时);
			发送UDP调试帧();
		} 否则 {
			设置控件文本("日志状态", "重放记录协议无效或尚未保存。");
		}
	} 捕获(异常 错误) {
		设置控件文本("日志状态", "读取/重放记录失败：" + 错误.Message);
		追加通讯日志("REPLAY ERROR " + 错误.Message);
	}
}

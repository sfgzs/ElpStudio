引用 main;
子程序 初始化() {
	尝试 {
		ModbusServer.SetCoil(100, 假);
		ModbusServer.SetDiscreteInput(100, 真);
		ModbusServer.SetHoldingRegister(100, 1234);
		ModbusServer.SetInputRegister(100, 5678);
		ModbusServer.Open();
		连接状态.Foreground = "#FF145DA0";
		禁用通讯操作();
		设置控件文本("连接状态", "仿真从站已就绪（127.0.0.1:1502）。真实服务器连接不会自动发起，请确认目标后点击“连接 / 重连”。");
		设置控件文本("通讯日志", "READY  ·  本机模拟器运行中；Client 尚未连接");
	} 捕获(异常 错误) {
		显示错误(错误.Message);
	}
}

子程序 读取数据() {
	尝试 {
		文本 地址 = 控件文本("读取地址");
		逻辑 线圈 = ModbusClient.ReadCoil(地址);
		逻辑 离散输入 = ModbusClient.ReadDiscreteInput(地址);
		无符号短整数 保持寄存器 = ModbusClient.ReadHoldingRegister(地址);
		无符号短整数 输入寄存器 = ModbusClient.ReadInputRegister(地址);
		设置控件文本("读取结果", "Coil[" + 地址 + "] = " + 线圈 + "   ·   Discrete Input = " + 离散输入 + "\nHolding Register = " + 保持寄存器 + "   ·   Input Register = " + 输入寄存器);
		设置控件文本("通讯日志", "READ ALL  ·  地址 " + 地址 + "  ·  FC01 / FC02 / FC03 / FC04 成功");
		输出("Modbus 读取完成：地址=" + 地址 + "，HR=" + 保持寄存器 + "，IR=" + 输入寄存器);
	} 捕获(异常 错误) {
		显示错误(错误.Message);
	}
}

子程序 读线圈() {
	尝试 {
		文本 地址 = 控件文本("读取地址");
		逻辑 值 = ModbusClient.ReadCoil(地址);
		设置控件文本("通讯日志", "FC01  READ COIL[" + 地址 + "] = " + 值);
	} 捕获(异常 错误) { 显示错误(错误.Message); }
}

子程序 读离散输入() {
	尝试 {
		文本 地址 = 控件文本("读取地址");
		逻辑 值 = ModbusClient.ReadDiscreteInput(地址);
		设置控件文本("通讯日志", "FC02  READ DISCRETE INPUT[" + 地址 + "] = " + 值);
	} 捕获(异常 错误) { 显示错误(错误.Message); }
}

子程序 读保持寄存器() {
	尝试 {
		文本 地址 = 控件文本("读取地址");
		无符号短整数 值 = ModbusClient.ReadHoldingRegister(地址);
		设置控件文本("通讯日志", "FC03  READ HOLDING REGISTER[" + 地址 + "] = " + 值);
	} 捕获(异常 错误) { 显示错误(错误.Message); }
}

子程序 读输入寄存器() {
	尝试 {
		文本 地址 = 控件文本("读取地址");
		无符号短整数 值 = ModbusClient.ReadInputRegister(地址);
		设置控件文本("通讯日志", "FC04  READ INPUT REGISTER[" + 地址 + "] = " + 值);
	} 捕获(异常 错误) { 显示错误(错误.Message); }
}

子程序 写保持寄存器() {
	如果 (写入授权.IsChecked) {
		尝试 {
			ModbusClient.AllowWrites = 真;
			ModbusClient.WriteSingleRegister(控件文本("写入地址"), 控件文本("写入值"));
			ModbusClient.AllowWrites = 假;
			写入授权.IsChecked = 假;
			设置控件文本("连接状态", "WRITE OK  ·  保持寄存器已写入；本次操作后写权限已重新锁定。");
			设置控件文本("通讯日志", "FC06  WRITE HOLDING REGISTER[" + 控件文本("写入地址") + "] = " + 控件文本("写入值"));
			读取数据();
		} 捕获(异常 错误) {
			ModbusClient.AllowWrites = 假;
			写入授权.IsChecked = 假;
			显示错误(错误.Message);
		}
	} 否则 {
		ModbusClient.AllowWrites = 假;
		写入授权.IsChecked = 假;
		设置控件文本("通讯日志", "WRITE BLOCKED  ·  写入已阻止。核对目标设备、地址和值后，方可勾选写入授权。");
	}
}

子程序 写线圈() {
	如果 (写入授权.IsChecked) {
		尝试 {
			ModbusClient.AllowWrites = 真;
			ModbusClient.WriteSingleCoil(控件文本("写入地址"), 控件文本("写入线圈值"));
			ModbusClient.AllowWrites = 假;
			写入授权.IsChecked = 假;
			设置控件文本("连接状态", "WRITE OK  ·  线圈已写入；本次操作后写权限已重新锁定。");
			设置控件文本("通讯日志", "FC05  WRITE COIL[" + 控件文本("写入地址") + "] = " + 控件文本("写入线圈值"));
			读取数据();
		} 捕获(异常 错误) {
			ModbusClient.AllowWrites = 假;
			写入授权.IsChecked = 假;
			显示错误(错误.Message);
		}
	} 否则 {
		ModbusClient.AllowWrites = 假;
		写入授权.IsChecked = 假;
		设置控件文本("通讯日志", "WRITE BLOCKED  ·  写入已阻止。核对目标设备、地址和值后，方可勾选写入授权。");
	}
}

子程序 更新仿真数据() {
	尝试 {
		ModbusServer.SetCoil(100, 真);
		ModbusServer.SetDiscreteInput(100, 假);
		ModbusServer.SetHoldingRegister(100, 4321);
		ModbusServer.SetInputRegister(100, 8765);
		设置控件文本("连接状态", "模拟点位已更新：Coil / Discrete Input / 两类寄存器均已变化。");
		读取数据();
	} 捕获(异常 错误) {
		显示错误(错误.Message);
	}
}

子程序 重连() {
	文本 传输方式 = 控件文本("传输方式输入");
	文本 目标地址 = 控件文本("目标地址输入");
	整数 端口值 = 0;
	整数 超时值 = 0;
	整数 单元值 = 0;
	逻辑 端口成功 = 整数.TryParse(控件文本("端口输入"), 端口值);
	逻辑 超时成功 = 整数.TryParse(控件文本("超时输入"), 超时值);
	逻辑 单元成功 = 整数.TryParse(控件文本("单元号输入"), 单元值);
	如果 (目标地址 == "") {
		显示错误("服务器 IP / 主机名不能为空");
		返回;
	}
	如果 (端口成功 == 假 || 端口值 < 1 || 端口值 > 65535) {
		显示错误("端口必须是 1–65535 之间的整数");
		返回;
	}
	如果 (超时成功 == 假 || 超时值 < 1 || 超时值 > 120000) {
		显示错误("接收超时必须是 1–120000 之间的整数（毫秒）");
		返回;
	}
	如果 (单元成功 == 假 || 单元值 < 0 || 单元值 > 247) {
		显示错误("Unit ID 必须是 0–247 之间的整数");
		返回;
	}
	尝试 {
		ModbusClient.Close();
		ModbusClient.TransportType = 传输方式;
		ModbusClient.地址 = 目标地址;
		ModbusClient.端口 = 端口值;
		ModbusClient.超时 = 超时值;
		ModbusClient.UnitId = 单元值;
		如果 (传输方式 == "RTU") {
			ModbusClient.SerialPortName = 控件文本("串口输入");
			ModbusClient.BaudRate = Convert.ToInt32(控件文本("波特率输入"));
			ModbusClient.DataBits = Convert.ToInt32(控件文本("数据位输入"));
			ModbusClient.Parity = 控件文本("校验输入");
			ModbusClient.StopBits = 控件文本("停止位输入");
		}
		ModbusClient.AllowWrites = 假;
		写入授权.IsChecked = 假;
		ModbusClient.Open();
		连接状态.Foreground = "#FF147D64";
		启用通讯操作();
		如果 (传输方式 == "RTU") {
			设置控件文本("连接状态", "ONLINE  ·  已连接 RTU 串口 " + 控件文本("串口输入") + " · " + 控件文本("波特率输入") + " bps · Unit ID " + 单元值 + "。写入保持锁定。");
			设置控件文本("通讯日志", "CONNECTED  ·  RTU " + 控件文本("串口输入") + " @ " + 控件文本("波特率输入") + " / Unit " + 单元值);
		} 否则 {
			设置控件文本("连接状态", "ONLINE  ·  已连接 " + 传输方式 + " 服务器 " + 目标地址 + ":" + 端口值 + "，Unit ID " + 单元值 + "。写入保持锁定。");
			设置控件文本("通讯日志", "CONNECTED  ·  " + 传输方式 + " " + 目标地址 + ":" + 端口值 + " / Unit " + 单元值);
		}
		读取数据();
	} 捕获(异常 错误) {
		连接状态.Foreground = "#FFB42318";
		显示错误(错误.Message);
	}
}

子程序 连接仿真从站() {
	设置控件文本("目标地址输入", "127.0.0.1");
	设置控件文本("端口输入", "1502");
	设置控件文本("传输方式输入", "TCP");
	设置控件文本("单元号输入", "1");
	重连();
}

子程序 停止连接() {
	尝试 {
		ModbusClient.Close();
		ModbusClient.AllowWrites = 假;
		写入授权.IsChecked = 假;
		连接状态.Foreground = "#FF8A4B18";
		禁用通讯操作();
		设置控件文本("连接状态", "OFFLINE  ·  Client 已关闭；本机模拟器仍运行，可重新连接真实服务器或本机仿真。");
		设置控件文本("通讯日志", "DISCONNECTED  ·  客户端网络连接已关闭");
	} 捕获(异常 错误) {
		显示错误(错误.Message);
	}
}

子程序 启用通讯操作() {
	读取全部按钮.IsEnabled = 真;
	读线圈按钮.IsEnabled = 真;
	读离散输入按钮.IsEnabled = 真;
	读保持寄存器按钮.IsEnabled = 真;
	读输入寄存器按钮.IsEnabled = 真;
	批量读按钮.IsEnabled = 真;
	写寄存器按钮.IsEnabled = 真;
	写线圈按钮.IsEnabled = 真;
	写入授权.IsEnabled = 真;
	自动轮询.IsEnabled = 真;
	关闭按钮.IsEnabled = 真;
	连接仿真按钮.IsEnabled = 假;
	重连按钮.IsEnabled = 真;
}

子程序 禁用通讯操作() {
	读取全部按钮.IsEnabled = 假;
	读线圈按钮.IsEnabled = 假;
	读离散输入按钮.IsEnabled = 假;
	读保持寄存器按钮.IsEnabled = 假;
	读输入寄存器按钮.IsEnabled = 假;
	批量读按钮.IsEnabled = 假;
	写寄存器按钮.IsEnabled = 假;
	写线圈按钮.IsEnabled = 假;
	写入授权.IsEnabled = 假;
	写入授权.IsChecked = 假;
	自动轮询.IsEnabled = 假;
	自动轮询.IsChecked = 假;
	轮询定时器.Stop();
	关闭按钮.IsEnabled = 假;
	连接仿真按钮.IsEnabled = 真;
	重连按钮.IsEnabled = 真;
}

子程序 显示错误(消息) {
	连接状态.Foreground = "#FFB42318";
	设置控件文本("连接状态", "ERROR  ·  Modbus 操作失败：" + 消息);
	设置控件文本("通讯日志", "FAILED  ·  " + 消息);
	输出("Modbus 操作失败：" + 消息);
}

子程序 追加日志(消息) {
	日期时间 时刻 = 日期时间.当前;
	设置控件文本("通讯日志", 控件文本("通讯日志") + 时刻.ToString("HH:mm:ss") + "  " + 消息 + "\n");
}

子程序 更新统计() {
	设置控件文本("统计文本", "读取 " + 读取次数 + " · 写入 " + 写入次数);
}

子程序 清零统计() {
	读取次数 = 0;
	写入次数 = 0;
	更新统计();
	追加日志("STATS RESET");
}

子程序 切换轮询() {
	如果 (自动轮询.IsChecked == 真) {
		轮询定时器.Start();
		追加日志("POLL ON  ·  每 1 秒自动读取全部寄存器");
	} 否则 {
		轮询定时器.Stop();
		追加日志("POLL OFF");
	}
}

子程序 轮询读取() {
	如果 (已连接) {
		读取数据();
	}
}

子程序 批量读保持寄存器() {
	尝试 {
		整数 基址 = 整数.Parse(控件文本("读取地址"));
		整数 末址 = 基址 + 4;
		文本 报告 = "批量 HR[" + 基址 + " .. " + 末址 + "]：";
		整数 序号 = 0;
		循环 (序号 < 5) {
			整数 当前址 = 基址 + 序号;
			无符号短整数 值 = ModbusClient.ReadHoldingRegister(当前址);
			报告 = 报告 + "\n  HR[" + 当前址 + "] = " + 值;
			序号++;
		}
		读取次数++;
		更新统计();
		追加日志(报告);
	} 捕获(异常 错误) {
		显示错误(错误.Message);
	}
}

引用 main;
子程序 更新统计() {
	设置控件文本("统计文本", "已发送 " + 发送次数 + " 次 · 已接收 " + 接收次数 + " 次");
}

子程序 初始化() {
	发送次数 = 0;
	接收次数 = 0;
	更新统计();
	设置控件文本("串口状态", "未打开；请先选择设备对应的串口参数。");
	串口状态.Foreground = "#FF8A4B18";
	打开串口按钮.IsEnabled = 真;
	关闭串口按钮.IsEnabled = 假;
	应用参数按钮.IsEnabled = 真;
	刷新可用端口();
}

子程序 刷新可用端口() {
	尝试 {
		如果 (串口1.IsOpen) {
			设置控件文本("串口状态", "串口已打开；请先关闭串口再刷新或更换端口。");
			返回;
		}
		文本 端口列表 = 串口1.AvailablePortNames;
		端口选择.ItemsSource = 串口1.AvailablePortNamesArray;
		如果 (端口列表 == "") {
			端口选择.SelectedIndex = -1;
			串口状态.Foreground = "#FF8A4B18";
			设置控件文本("串口状态", "未检测到串口；检查设备驱动或连接虚拟串口对。");
		} 否则 {
			端口选择.SelectedIndex = 0;
			串口状态.Foreground = "#FF145DA0";
			设置控件文本("串口状态", "检测到可用串口，请选择设备对应的端口。");
		}
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "枚举串口失败：" + 错误.Message);
	}
}

子程序 应用串口参数() {
	文本 读超时文本 = 控件文本("读超时输入");
	文本 写超时文本 = 控件文本("写超时输入");
	整数 读超时 = 0;
	整数 写超时 = 0;
	逻辑 读成功 = 整数.TryParse(读超时文本, 读超时);
	逻辑 写成功 = 整数.TryParse(写超时文本, 写超时);
	如果 (读成功 == 假 || 读超时 < 1 || 读超时 > 120000) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "读超时必须是 1–120000 之间的整数（毫秒）。");
		返回;
	}
	如果 (写成功 == 假 || 写超时 < 1 || 写超时 > 120000) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "写超时必须是 1–120000 之间的整数（毫秒）。");
		返回;
	}
	尝试 {
		如果 (串口1.IsOpen) {
			设置控件文本("串口状态", "串口已打开；请先关闭串口再修改参数。");
			返回;
		}
		串口1.PortName = Convert.ToString(端口选择.SelectedItem);
		串口1.BaudRate = Convert.ToInt32(控件文本("波特率选择"));
		串口1.DataBits = Convert.ToInt32(控件文本("数据位选择"));
		串口1.Parity = 控件文本("校验选择");
		串口1.StopBits = 控件文本("停止位选择");
		串口1.ReadTimeoutMs = 读超时;
		串口1.WriteTimeoutMs = 写超时;
		文本 编码 = 控件文本("编码选择");
		如果 (编码 == "") { 编码 = "UTF-8"; }
		串口1.EncodingName = 编码;
		文本 换行 = 控件文本("换行选择");
		如果 (换行 == "LF") {
			串口1.NewLine = "\n";
		} 否则 如果 (换行 == "CR") {
			串口1.NewLine = "\r";
		} 否则 {
			串口1.NewLine = "\r\n";
		}
		串口1.DtrEnable = 假;
		串口1.RtsEnable = 假;
		如果 (DTR流控.IsChecked == 真) { 串口1.DtrEnable = 真; }
		如果 (RTS流控.IsChecked == 真) { 串口1.RtsEnable = 真; }
		串口状态.Foreground = "#FF145DA0";
		设置控件文本("串口状态", "参数已写入组件：" + 串口1.PortName + " · " + 串口1.BaudRate + " bps · 数据位 " + 串口1.DataBits + " · 校验 " + 串口1.Parity + " · 停止位 " + 串口1.StopBits + " · 读写超时 " + 读超时 + "/" + 写超时 + " ms · 编码 " + 编码);
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "参数应用失败：" + 错误.Message);
	}
}

子程序 打开串口() {
	尝试 {
		文本 端口名 = Convert.ToString(端口选择.SelectedItem);
		如果 (端口名 == "") {
			串口状态.Foreground = "#FFB42318";
			设置控件文本("串口状态", "请先刷新并选择本机可用串口。");
			返回;
		}
		应用串口参数();
		串口1.PortName = 端口名;
		串口1.Open();
		端口选择.IsEnabled = false;
		波特率选择.IsEnabled = false;
		数据位选择.IsEnabled = false;
		校验选择.IsEnabled = false;
		停止位选择.IsEnabled = false;
		应用参数按钮.IsEnabled = false;
		读超时输入.IsEnabled = false;
		写超时输入.IsEnabled = false;
		编码选择.IsEnabled = false;
		换行选择.IsEnabled = false;
		DTR流控.IsEnabled = false;
		RTS流控.IsEnabled = false;
		打开串口按钮.IsEnabled = 假;
		关闭串口按钮.IsEnabled = 真;
		串口状态.Foreground = "#FF147D64";
		设置控件文本("串口状态", "已打开：" + 串口1.PortName + " · " + 串口1.BaudRate + " bps · 数据位 " + 串口1.DataBits + " · 校验 " + 串口1.Parity + " · 停止位 " + 串口1.StopBits);
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "打开失败：" + 错误.Message);
	}
}

子程序 关闭串口() {
	尝试 {
		串口1.Close();
		端口选择.IsEnabled = true;
		波特率选择.IsEnabled = true;
		数据位选择.IsEnabled = true;
		校验选择.IsEnabled = true;
		停止位选择.IsEnabled = true;
		应用参数按钮.IsEnabled = true;
		读超时输入.IsEnabled = true;
		写超时输入.IsEnabled = true;
		编码选择.IsEnabled = true;
		换行选择.IsEnabled = true;
		DTR流控.IsEnabled = true;
		RTS流控.IsEnabled = true;
		打开串口按钮.IsEnabled = 真;
		关闭串口按钮.IsEnabled = 假;
		串口状态.Foreground = "#FF8A4B18";
		设置控件文本("串口状态", "已关闭；可以选择其他端口。");
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "关闭失败：" + 错误.Message);
	}
}

子程序 追加接收(数据) {
	接收次数++;
	文本 行 = 数据;
	如果 (加时间戳.IsChecked == 真) {
		日期时间 时刻 = 日期时间.当前;
		行 = 时刻.ToString("HH:mm:ss") + "  " + 数据;
	}
	设置控件文本("接收日志", 控件文本("接收日志") + 行 + "\n");
	更新统计();
	串口状态.Foreground = "#FF147D64";
	设置控件文本("串口状态", "收到数据 · 当前待读字节：" + 串口1.BytesToRead);
}

子程序 发送文本行() {
	尝试 {
		如果 (!串口1.IsOpen) {
			串口状态.Foreground = "#FFB42318";
			设置控件文本("串口状态", "请先打开串口。");
			返回;
		}
		串口1.WriteLine(控件文本("发送内容"));
		发送次数++;
		更新统计();
		设置控件文本("串口状态", "文本已发送；等待设备回复。");
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "文本发送失败：" + 错误.Message);
	}
}

子程序 发送十六进制() {
	尝试 {
		如果 (!串口1.IsOpen) {
			串口状态.Foreground = "#FFB42318";
			设置控件文本("串口状态", "请先打开串口。");
			返回;
		}
		串口1.SendHex(控件文本("十六进制内容"));
		发送次数++;
		更新统计();
		设置控件文本("串口状态", "十六进制字节已发送。");
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "十六进制发送失败：" + 错误.Message);
	}
}

子程序 清空接收日志() {
	设置控件文本("接收日志", "");
	设置控件文本("串口状态", "接收日志已清空（统计计数保留）。");
}

子程序 收到数据() {
	尝试 {
		如果 (显示十六进制.IsChecked == 真) {
			文本 新数据 = 串口1.ReceiveHex();
			如果 (新数据 != "") {
				追加接收("HEX  " + 新数据);
			}
		} 否则 {
			文本 新数据 = 串口1.ReadExistingText();
			如果 (新数据 != "") {
				追加接收(新数据);
			}
		}
	} 捕获(异常 错误) {
		串口状态.Foreground = "#FFB42318";
		设置控件文本("串口状态", "接收失败：" + 错误.Message);
	}
}
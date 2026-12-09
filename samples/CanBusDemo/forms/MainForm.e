引用 main;
子程序 更新统计() {
	设置控件文本("统计文本", "已收 " + 接收帧数 + " 帧 · 已显示 " + 显示帧数 + " · 已发送 " + 发送帧数);
}

子程序 追加帧日志(行) {
	日期时间 时刻 = 日期时间.当前;
	设置控件文本("帧日志", 控件文本("帧日志") + 时刻.ToString("HH:mm:ss") + "  " + 行 + "\n");
}

子程序 初始化() {
	接收帧数 = 0;
	显示帧数 = 0;
	发送帧数 = 0;
	已打开 = 假;
	打开按钮.IsEnabled = 真;
	停止按钮.IsEnabled = 假;
	应用参数按钮.IsEnabled = 真;
	更新统计();
	状态.Foreground = "#FF8A4B18";
	设置控件文本("状态", "通道未打开；参数由代码写入 CAN1，选择通道与波特率后点击“打开接收”。发送为教学演示，需先打开接收。");
}

子程序 应用参数() {
	如果 (已打开) {
		状态.Foreground = "#FF8A4B18";
		设置控件文本("状态", "接收进行中不能改参数；请先点击“停止接收”。");
		返回 假;
	}
	文本 超时文本 = 控件文本("接收超时输入");
	整数 超时值 = 0;
	逻辑 超时成功 = 整数.TryParse(超时文本, 超时值);
	如果 (超时成功 == 假 || 超时值 < 1 || 超时值 > 120000) {
		状态.Foreground = "#FFB42318";
		设置控件文本("状态", "接收超时必须是 1–120000 之间的整数（毫秒）。");
		返回 假;
	}
	尝试 {
		CAN1.Channel = 控件文本("通道选择");
		CAN1.BitrateKbps = Convert.ToInt32(控件文本("波特率选择"));
		CAN1.ReadTimeoutMs = 超时值;
		状态.Foreground = "#FF145DA0";
		设置控件文本("状态", "参数已写入组件：" + CAN1.Channel + " · " + CAN1.BitrateKbps + " kbit/s · 接收超时 " + 超时值 + " ms；点击“打开接收”生效。");
		返回 真;
	} 捕获(异常 错误) {
		状态.Foreground = "#FFB42318";
		设置控件文本("状态", "参数应用失败：" + 错误.Message);
		返回 假;
	}
}

子程序 打开接收() {
	如果 (应用参数() == 假) { 返回; }
	尝试 {
		CAN1.Open();
		已打开 = 真;
		打开按钮.IsEnabled = 假;
		停止按钮.IsEnabled = 真;
		应用参数按钮.IsEnabled = 假;
		接收超时输入.IsEnabled = 假;
		轮询定时器.Start();
		状态.Foreground = "#FF147D64";
		设置控件文本("状态", "已打开 " + CAN1.Channel + " · " + CAN1.BitrateKbps + " kbit/s；正在只读轮询。");
		追加帧日志("OPEN   " + CAN1.Channel + " @ " + CAN1.BitrateKbps + " kbit/s");
	} 捕获(异常 错误) {
		状态.Foreground = "#FFB42318";
		设置控件文本("状态", "打开 CAN 失败：" + 错误.Message);
	}
}

子程序 停止接收() {
	尝试 {
		轮询定时器.Stop();
		CAN1.Close();
		已打开 = 假;
		打开按钮.IsEnabled = 真;
		停止按钮.IsEnabled = 假;
		应用参数按钮.IsEnabled = 真;
		接收超时输入.IsEnabled = 真;
		状态.Foreground = "#FF8A4B18";
		设置控件文本("状态", "接收已停止，CAN 通道已关闭。");
		追加帧日志("CLOSE");
	} 捕获(异常 错误) {
		状态.Foreground = "#FFB42318";
		设置控件文本("状态", "关闭 CAN 失败：" + 错误.Message);
	}
}

子程序 发送一帧() {
	尝试 {
		如果 (!已打开) {
			状态.Foreground = "#FFB42318";
			设置控件文本("状态", "请先打开接收，再演示发送。");
			返回;
		}
		CAN1.AllowTransmit = 真;
		如果 (控件文本("发送类型选择") == "扩展帧") {
			CAN1.SendExtendedFrame(控件文本("发送ID输入"), 控件文本("发送数据输入"));
		} 否则 {
			CAN1.SendFrame(控件文本("发送ID输入"), 控件文本("发送数据输入"));
		}
		CAN1.AllowTransmit = 假;
		发送帧数++;
		更新统计();
		追加帧日志("TX     ID=" + 控件文本("发送ID输入") + " · " + 控件文本("发送类型选择") + " · " + 控件文本("发送数据输入"));
		状态.Foreground = "#FF147D64";
		设置控件文本("状态", "发送完成（教学演示；已恢复只读）。");
	} 捕获(异常 错误) {
		CAN1.AllowTransmit = 假;
		状态.Foreground = "#FFB42318";
		设置控件文本("状态", "发送失败：" + 错误.Message);
	}
}

子程序 轮询帧() {
	尝试 {
		如果 (CAN1.TryReceive()) {
			接收帧数++;
			文本 帧类型 = "标准帧";
			如果 (CAN1.LastIsExtended) {
				帧类型 = "扩展帧";
			}
			文本 帧ID = Convert.ToString(CAN1.LastId);
			文本 过滤 = 控件文本("过滤ID输入");
			如果 (过滤 == "" || 帧ID == 过滤) {
				显示帧数++;
				设置控件文本("最近帧", 帧类型 + " · ID=" + 帧ID + " · " + CAN1.LastLength + " 字节 · " + CAN1.LastDataHex);
				追加帧日志("RX     " + 帧类型 + " · ID=" + 帧ID + " · DLC=" + CAN1.LastLength + " · " + CAN1.LastDataHex);
				状态.Foreground = "#FF147D64";
				设置控件文本("状态", "正在接收 · " + CAN1.Channel + " · " + CAN1.BitrateKbps + " kbit/s");
			}
			更新统计();
		}
	} 捕获(异常 错误) {
		轮询定时器.Stop();
		已打开 = 假;
		打开按钮.IsEnabled = 真;
		停止按钮.IsEnabled = 假;
		应用参数按钮.IsEnabled = 真;
		状态.Foreground = "#FFB42318";
		设置控件文本("状态", "接收停止：" + 错误.Message);
	}
}

子程序 清零统计() {
	接收帧数 = 0;
	显示帧数 = 0;
	发送帧数 = 0;
	更新统计();
	追加帧日志("STATS RESET");
}
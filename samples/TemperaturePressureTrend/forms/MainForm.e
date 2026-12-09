引用 main;

子程序 初始化() {
	TemperatureTrend.ClearPoints = 真;
	PressureTrend.ClearPoints = 真;
	TemperatureTrend.SeriesName = "过程温度";
	TemperatureTrend.SetSeriesStyle = ["设定温度", "#FF0072B2", "dash"];
	TemperatureTrend.SetSeriesStyle = ["室温参考", "#FF00866A", "dot"];
	经典主题();
	刷新读数();
	设置控件文本("运行状态", "离线仿真就绪。温度图包含过程值、设定值和室温参考三条同步曲线；点击右上角彩色图例可显隐曲线。");
	趋势看板提示条.可见性 = "Collapsed";
	追加日志("看板初始化：双趋势图就绪，等待开始采样。");
}

子程序 开始模拟() {
	如果 (模拟运行中 == 假) {
		模拟运行中 = 真;
		过程采样器.Start();
		设置控件文本("运行状态", "仿真运行中 · 每 0.5 秒采样一次 · 仅在本机生成模拟数据");
		趋势看板状态灯.填充 = "#FF1B7F3A";
		设置控件文本("趋势看板状态灯文本", "运行中 · 采样");
		趋势看板提示条.可见性 = "Collapsed";
		追加日志("开始模拟：每 0.5 秒采样一次。");
	}
}

子程序 暂停模拟() {
	模拟运行中 = 假;
	过程采样器.Stop();
	设置控件文本("运行状态", "仿真已暂停。可调整设定值、单步采样或继续运行。");
	趋势看板状态灯.填充 = "#FFB54708";
	设置控件文本("趋势看板状态灯文本", "已暂停 · 保留曲线");
	如果 (采样数 > 0) {
		趋势看板提示条.可见性 = "Visible";
	}
	追加日志("暂停模拟：曲线保留，可继续或单步采样。");
}

子程序 单步采样() {
	推进一个采样点();
	设置控件文本("运行状态", "单步采样完成。点击开始继续自动采样。");
	追加日志("单步采样：样本数 " + 采样数 + "。");
}

子程序 经典主题() {
	TemperatureTrend.LineColor = "#FFDA5A36";
	PressureTrend.LineColor = "#FF257C72";
	TemperatureTrend.StrokeThickness = 3;
	PressureTrend.StrokeThickness = 3;
	TemperatureTrend.StrokeDashArray = "solid";
	PressureTrend.StrokeDashArray = "solid";
	TemperatureTrend.SetSeriesStyle = ["过程温度", "#FFDA5A36", "solid"];
	TemperatureTrend.SetSeriesStyle = ["设定温度", "#FF0072B2", "dash"];
	TemperatureTrend.SetSeriesStyle = ["室温参考", "#FF00866A", "dot"];
	TemperatureTrend.SurfaceColor = "#FFFFFFFF";
	PressureTrend.SurfaceColor = "#FFFFFFFF";
	TemperatureTrend.PlotBackground = "#FFFBFCFE";
	PressureTrend.PlotBackground = "#FFFBFCFE";
	TemperatureTrend.GridColor = "#FFE7ECF2";
	PressureTrend.GridColor = "#FFE7ECF2";
	TemperatureTrend.AxisColor = "#FF667085";
	PressureTrend.AxisColor = "#FF667085";
	TemperatureTrend.BorderColor = "#FFE0E7EF";
	PressureTrend.BorderColor = "#FFE0E7EF";
	经典主题按钮.IsEnabled = 假;
	色盲主题按钮.IsEnabled = 真;
	高对比主题按钮.IsEnabled = 真;
	设置控件文本("运行状态", "经典主题：温度图显示橙色过程温度、蓝色设定值虚线、绿色室温点线；压力图显示青绿色。");
}

子程序 色盲友好主题() {
	TemperatureTrend.LineColor = "#FF0072B2";
	PressureTrend.LineColor = "#FFE69F00";
	TemperatureTrend.StrokeThickness = 3.5;
	PressureTrend.StrokeThickness = 3.5;
	TemperatureTrend.StrokeDashArray = "dash";
	PressureTrend.StrokeDashArray = "dot";
	TemperatureTrend.SetSeriesStyle = ["过程温度", "#FF0072B2", "dash"];
	TemperatureTrend.SetSeriesStyle = ["设定温度", "#FFE69F00", "solid"];
	TemperatureTrend.SetSeriesStyle = ["室温参考", "#FF009E73", "dot"];
	TemperatureTrend.SurfaceColor = "#FFFFFFFF";
	PressureTrend.SurfaceColor = "#FFFFFFFF";
	TemperatureTrend.PlotBackground = "#FFFBFCFE";
	PressureTrend.PlotBackground = "#FFFBFCFE";
	TemperatureTrend.GridColor = "#FFE7ECF2";
	PressureTrend.GridColor = "#FFE7ECF2";
	TemperatureTrend.AxisColor = "#FF667085";
	PressureTrend.AxisColor = "#FF667085";
	TemperatureTrend.BorderColor = "#FFE0E7EF";
	PressureTrend.BorderColor = "#FFE0E7EF";
	经典主题按钮.IsEnabled = 真;
	色盲主题按钮.IsEnabled = 假;
	高对比主题按钮.IsEnabled = 真;
	设置控件文本("运行状态", "色盲友好主题：温度三条曲线使用蓝、橙、绿并搭配虚线/实线/点线；颜色和线型双重区分。");
	追加日志("切换曲线主题：色盲友好（颜色 + 线型双重区分）。");
}

子程序 高对比主题() {
	TemperatureTrend.LineColor = "#FF111827";
	PressureTrend.LineColor = "#FFB42318";
	TemperatureTrend.StrokeThickness = 4;
	PressureTrend.StrokeThickness = 4;
	TemperatureTrend.StrokeDashArray = "solid";
	PressureTrend.StrokeDashArray = "dash";
	TemperatureTrend.SetSeriesStyle = ["过程温度", "#FF111827", "solid"];
	TemperatureTrend.SetSeriesStyle = ["设定温度", "#FFB42318", "dash"];
	TemperatureTrend.SetSeriesStyle = ["室温参考", "#FF475467", "dot"];
	TemperatureTrend.SurfaceColor = "#FFF8FAFC";
	PressureTrend.SurfaceColor = "#FFF8FAFC";
	TemperatureTrend.PlotBackground = "#FFEEF2F6";
	PressureTrend.PlotBackground = "#FFEEF2F6";
	TemperatureTrend.GridColor = "#FFCBD5E1";
	PressureTrend.GridColor = "#FFCBD5E1";
	TemperatureTrend.AxisColor = "#FF111827";
	PressureTrend.AxisColor = "#FF111827";
	TemperatureTrend.BorderColor = "#FF64748B";
	PressureTrend.BorderColor = "#FF64748B";
	经典主题按钮.IsEnabled = 真;
	色盲主题按钮.IsEnabled = 真;
	高对比主题按钮.IsEnabled = 假;
	设置控件文本("运行状态", "高对比主题：温度曲线使用黑色实线、红色虚线和灰色点线，方便区分多变量。");
	追加日志("切换曲线主题：高对比（黑色实线 + 红色虚线）。");
}

子程序 重置实验() {
	过程采样器.Stop();
	模拟运行中 = 假;
	温度 = 22.0;
	压力 = 1.5;
	采样数 = 0;
	设定温度.Value = -10;
	阀门控制.Value = 45;
	TemperatureTrend.ClearPoints = 真;
	PressureTrend.ClearPoints = 真;
	刷新读数();
	设置控件文本("运行状态", "实验已重置。调整设定值后重新开始。");
	趋势看板状态灯.填充 = "#FFB54708";
	设置控件文本("趋势看板状态灯文本", "待机 · 等待采样");
	趋势看板提示条.可见性 = "Collapsed";
	追加日志("重置实验：温度 22.0 °C、压力 1.5 bar(g)、目标 -10 °C、阀门 45%。");
}

子程序 推进一个采样点() {
	采样数 = 采样数 + 1;
	小数 目标温度 = 设定温度.Value;
	小数 阀门开度 = 阀门控制.Value;
	温度 = 温度 + (目标温度 - 温度) * 0.08;
	小数 目标压力 = -0.8 + 阀门开度 * 0.055 + 温度 * 0.015;
	压力 = 压力 + (目标压力 - 压力) * 0.22;
	TemperatureTrend.AddSeriesPoints = [["过程温度", 温度], ["设定温度", 目标温度], ["室温参考", 22.0]];
	PressureTrend.AddPoint = 压力;
	刷新读数();
}

子程序 刷新读数() {
	设置控件文本("设定温度读数", "目标温度：" + 设定温度.Value + " °C");
	设置控件文本("阀门开度读数", "阀门开度：" + 阀门控制.Value + " %");
	设置控件文本("采样时间", "样本数：" + 采样数 + " · 实际时间：" + TemperatureTrend.ElapsedSeconds + " 秒");
	小数 温度读数 = Convert.ToDouble(Convert.ToInt32(温度 * 10)) / 10;
	小数 压力读数 = Convert.ToDouble(Convert.ToInt32(压力 * 100)) / 100;
	设置控件文本("趋势看板温度值", 温度读数 + " °C");
	趋势看板温度值.字号 = 30;
	趋势看板温度值.前景 = "#FFDA5A36";
	设置控件文本("趋势看板压力值", 压力读数 + " bar(g)");
	趋势看板压力值.字号 = 30;
	趋势看板压力值.前景 = "#FF257C72";
	设置控件文本("趋势看板样本值", 采样数);
	趋势看板样本值.字号 = 30;
	趋势看板样本值.前景 = "#FF145DA0";
	设置控件文本("趋势看板时长值", TemperatureTrend.ElapsedSeconds + " 秒");
	趋势看板时长值.字号 = 30;
	趋势看板时长值.前景 = "#FF6941C6";
	趋势看板阀门进度.值 = 阀门控制.Value;
	列表<文本> 采样摘要 = new 列表<文本>();
	采样摘要.添加("过程温度：" + 温度读数 + " °C");
	采样摘要.添加("当前压力：" + 压力读数 + " bar(g)");
	采样摘要.添加("目标温度：" + 设定温度.Value + " °C · 阀门 " + 阀门控制.Value + " %");
	采样摘要.添加("样本数：" + 采样数 + " · 实际时间：" + TemperatureTrend.ElapsedSeconds + " 秒");
	趋势看板采样列表.数据源 = 采样摘要;
	如果 (模拟运行中) {
		设置控件文本("运行状态", "仿真运行中 · 温度趋近设定值，压力随阀门开度与温度变化");
	}
}

子程序 追加日志(行) {
	设置控件文本("趋势看板日志", 控件文本("趋势看板日志") + "\n" + 行);
}

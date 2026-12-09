引用 main;
引用 InspectionForm;
引用 MainForm;

子程序 相机区初始化() {
	设置控件文本("CameraStatus", "就绪 · 仿真相机未启动 · 无物理相机通信");
	设置控件文本("当前后端", "帧源：未启动");
}

子程序 相机启动仿真() {
	尝试 {
		CameraSource.StartSimulation(控件文本("帧宽"), 控件文本("帧高"));
		设置控件文本("当前后端", "帧源：" + CameraSource.ProviderName + " · " + 控件文本("帧宽") + " × " + 控件文本("帧高"));
		设置控件文本("CameraStatus", "仿真相机已启动 · 不访问物理设备");
	} 捕获(异常 错误) { 相机显示错误(错误.Message); }
}

子程序 相机采集发送() {
	尝试 {
		文本 保存位置 = 保存文件对话框("PNG 图像|*.png|JPEG 图像|*.jpg;*.jpeg|BMP 图像|*.bmp|TIFF 图像|*.tif;*.tiff", "保存采集帧并送往检测", "VS01_CameraFrame.png");
		如果 (保存位置 == "") { 设置控件文本("CameraStatus", "已取消采集/保存"); 返回; }
		文本 帧路径 = CameraSource.CaptureStillToTemp();
		InspectionForm.窗口打开;
		InspectionForm.OpenCVInspect.Load(帧路径);
		文本 预览路径 = InspectionForm.OpenCVInspect.SavePreview();
		文本 结果路径 = InspectionForm.OpenCVInspect.Save(保存位置);
		设置控件文本("InspectionForm.图像预览", 预览路径);
		设置控件文本("InspectionForm.预览提示", "相机采集帧 · " + InspectionForm.OpenCVInspect.Width + " × " + InspectionForm.OpenCVInspect.Height);
		设置控件文本("InspectionForm.检测结果", "WAITING · 相机帧已载入");
		设置控件文本("InspectionStatus", "已从仿真相机载入并保存 · " + 结果路径);
		设置控件文本("CameraStatus", "采集成功 · 已发送至单件检测窗口并保存图像");
	} 捕获(异常 错误) { 相机显示错误(错误.Message); }
}

子程序 相机停止() {
	尝试 {
		CameraSource.Stop();
		设置控件文本("当前后端", "帧源：已停止");
		设置控件文本("CameraStatus", "仿真相机已停止 · 已采集图像不受影响");
	} 捕获(异常 错误) { 相机显示错误(错误.Message); }
}

子程序 相机打开检测() { InspectionForm.窗口打开; }
子程序 相机返回总览() { MainForm.窗口打开; }

子程序 相机显示错误(消息) {
	设置控件文本("CameraStatus", "操作失败 · " + 消息);
	输出("相机工作区错误：" + 消息);
}

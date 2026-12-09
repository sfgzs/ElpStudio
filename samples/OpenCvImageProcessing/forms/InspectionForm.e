引用 main;
引用 DatasetForm;
引用 CameraForm;

子程序 检测区初始化() {
	设置控件文本("InspectionStatus", "就绪 · 载入图片或生成仿真图后执行检测 · 物理相机和 PLC 离线");
	设置控件文本("检测结果", "WAITING · 等待图像");
}

子程序 检测载入图片() {
	尝试 {
		文本 路径 = 打开文件对话框("图像文件|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|所有文件|*.*", "载入待检图像", "");
		如果 (路径 == "") { 设置控件文本("InspectionStatus", "已取消载入 · 当前图像未更改"); 返回; }
		OpenCVInspect.Load(路径);
		检测刷新预览();
		检测显示待检状态();
		设置控件文本("InspectionStatus", "已载入图像 · " + 路径);
	} 捕获(异常 错误) { 检测显示错误(错误.Message); }
}

子程序 检测生成仿真图() {
	尝试 {
		OpenCVInspect.CreateDemoImage();
		检测刷新预览();
		检测显示待检状态();
		设置控件文本("InspectionStatus", "已生成含模拟暗缺陷的图像 · 等待执行规则检测");
	} 捕获(异常 错误) { 检测显示错误(错误.Message); }
}

子程序 检测执行() {
	尝试 {
		OpenCVInspect.ConfigureInspection(控件文本("检测阈值"), 控件文本("最小缺陷面积"));
		逻辑 合格 = OpenCVInspect.InspectSurface();
		检测刷新预览();
		如果 (合格) { 设置控件文本("检测结果", "PASS · 合格"); }
		否则 { 设置控件文本("检测结果", "FAIL · 检出 " + OpenCVInspect.DefectCount + " 处缺陷"); }
		设置控件文本("图像信息", "缺陷 " + OpenCVInspect.DefectCount + " · 总面积 " + OpenCVInspect.TotalDefectArea + " px² · 最大 " + OpenCVInspect.LargestDefectArea + " px² · " + OpenCVInspect.InspectionCycleTimeMs + " ms");
		检测刷新统计();
		设置控件文本("InspectionStatus", "检测完成 · " + OpenCVInspect.LastOperation + " · " + OpenCVInspect.InspectionCycleTimeMs + " ms");
		输出("VS-01 检测完成：" + OpenCVInspect.LastOperation);
	} 捕获(异常 错误) { 检测显示错误(错误.Message); }
}

子程序 检测还原图像() {
	尝试 {
		OpenCVInspect.Reset();
		检测刷新预览();
		检测显示待检状态();
		设置控件文本("InspectionStatus", "已还原当前工件原图 · 统计保留");
	} 捕获(异常 错误) { 检测显示错误(错误.Message); }
}

子程序 检测重置统计() {
	尝试 {
		OpenCVInspect.ResetInspectionCounters();
		检测刷新统计();
		设置控件文本("InspectionStatus", "本实例内存统计已重置 · 图像与结果文件不受影响");
	} 捕获(异常 错误) { 检测显示错误(错误.Message); }
}

子程序 检测保存结果() {
	尝试 {
		文本 路径 = 保存文件对话框("PNG 图像|*.png|JPEG 图像|*.jpg;*.jpeg|BMP 图像|*.bmp|TIFF 图像|*.tif;*.tiff", "保存检测结果图", "VS01_Inspection.png");
		如果 (路径 == "") { 设置控件文本("InspectionStatus", "已取消保存"); 返回; }
		文本 已保存路径 = OpenCVInspect.Save(路径);
		设置控件文本("InspectionStatus", "结果图已保存 · " + 已保存路径);
		输出("检测结果图已保存：" + 已保存路径);
	} 捕获(异常 错误) { 检测显示错误(错误.Message); }
}

子程序 检测打开标注() { DatasetForm.窗口打开; }
子程序 检测打开相机() { CameraForm.窗口打开; }

子程序 检测刷新预览() {
	文本 路径 = OpenCVInspect.SavePreview();
	设置控件文本("图像预览", 路径);
	设置控件文本("预览提示", "VS-01 · " + OpenCVInspect.Width + " × " + OpenCVInspect.Height + " · 红色轮廓/框为规则算法标记");
}

子程序 检测显示待检状态() {
	设置控件文本("检测结果", "WAITING · 工件已就绪");
	设置控件文本("图像信息", "图像 " + OpenCVInspect.Width + " × " + OpenCVInspect.Height + " · 等待执行检测");
}

子程序 检测刷新统计() {
	设置控件文本("检测统计", "检测 " + OpenCVInspect.TotalInspections + "   PASS " + OpenCVInspect.PassedInspections + "   FAIL " + OpenCVInspect.FailedInspections);
}

子程序 检测显示错误(消息) {
	设置控件文本("InspectionStatus", "操作失败 · " + 消息);
	输出("检测工作区错误：" + 消息);
}

引用 main;
引用 InspectionForm;
引用 MainForm;

子程序 标注区初始化() {
	设置控件文本("DatasetStatus", "就绪 · 先载入图像或生成仿真图，再设置并确认 ROI");
}

子程序 标注载入图片() {
	尝试 {
		文本 路径 = 打开文件对话框("图像文件|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|所有文件|*.*", "载入标注图像", "");
		如果 (路径 == "") { 设置控件文本("DatasetStatus", "已取消载入 · 当前图像未更改"); 返回; }
		OpenCVDataset.Load(路径);
		标注刷新预览();
		设置控件文本("标注图像信息", "图像 " + OpenCVDataset.Width + " × " + OpenCVDataset.Height + " · " + 路径);
		设置控件文本("DatasetStatus", "已载入标注图像 · 请设置 ROI");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注从检测窗载入() {
	尝试 {
		InspectionForm.窗口打开;
		文本 路径 = InspectionForm.OpenCVInspect.SavePreview();
		OpenCVDataset.Load(路径);
		标注刷新预览();
		设置控件文本("标注图像信息", "已从单件检测窗口载入图像 " + OpenCVDataset.Width + " × " + OpenCVDataset.Height);
		设置控件文本("DatasetStatus", "已复用单件检测窗口的当前图像 · 请确认 ROI 并保存标签");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注生成仿真图() {
	尝试 {
		OpenCVDataset.CreateDemoImage();
		标注刷新预览();
		设置控件文本("标注图像信息", "仿真图像 " + OpenCVDataset.Width + " × " + OpenCVDataset.Height + " · ROI 坐标需按原图调整");
		设置控件文本("DatasetStatus", "已生成仿真图 · 请检查并设置 ROI 后标注");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注预览ROI() {
	尝试 {
		OpenCVDataset.SetRoi(控件文本("ROIX"), 控件文本("ROIY"), 控件文本("ROIW"), 控件文本("ROIH"));
		文本 颜色 = OpenCVDataset.MeasureRoiColor();
		文本 路径 = OpenCVDataset.SaveRoiPreview();
		设置控件文本("标注图像预览", 路径);
		设置控件文本("ROI颜色", "平均 RGB / HEX：" + 颜色);
		设置控件文本("DatasetStatus", "ROI 有效 · 已预览并读取平均颜色");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注清除ROI() {
	尝试 {
		OpenCVDataset.ClearRoi();
		设置控件文本("标注图像预览", OpenCVDataset.SavePreview());
		设置控件文本("ROI颜色", "平均 RGB / HEX：尚未读取");
		设置控件文本("DatasetStatus", "ROI 已清除 · 样本数据未更改");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注保存OK() {
	尝试 {
		文本 编号 = OpenCVDataset.SaveTrainingSample(控件文本("数据集目录"), "OK");
		设置控件文本("DatasetStatus", "OK 样本已保存 · " + 编号 + " · 分类裁剪图和检测空标签已写入");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注保存NG() {
	尝试 {
		文本 编号 = OpenCVDataset.SaveTrainingSample(控件文本("数据集目录"), "NG");
		设置控件文本("DatasetStatus", "NG 样本已保存 · " + 编号 + " · 已按 ROI 生成检测框标签");
	} 捕获(异常 错误) { 标注显示错误(错误.Message); }
}

子程序 标注打开检测() { InspectionForm.窗口打开; }
子程序 标注返回总览() { MainForm.窗口打开; }

子程序 标注刷新预览() {
	设置控件文本("标注图像预览", OpenCVDataset.SavePreview());
}

子程序 标注显示错误(消息) {
	设置控件文本("DatasetStatus", "操作失败 · " + 消息);
	输出("数据标注工作区错误：" + 消息);
}

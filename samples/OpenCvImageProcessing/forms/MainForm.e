引用 main;
引用 InspectionForm;
引用 DatasetForm;
引用 CameraForm;

子程序 初始化总览() {
	设置控件文本("MainStatus", "就绪 · 离线仿真 · 可同时打开检测、数据标注与相机工作区");
}

子程序 打开检测工作区() { InspectionForm.窗口打开; }
子程序 打开数据标注工作区() { DatasetForm.窗口打开; }
子程序 打开相机工作区() { CameraForm.窗口打开; }

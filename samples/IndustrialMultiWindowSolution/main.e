' 工业制造执行综合案例：多窗口共享 SQLite 数据与窗体状态。
引用 MainForm;
引用 Production;
引用 Quality;
引用 Maintenance;
引用 Traceability;

静态变量 数据库路径 = "";
静态变量 当前批次 = "";
静态变量 模拟产线运行中 = 假;

输出("工业制造执行综合实训已启动 · 完全离线 · 不连接现场设备");

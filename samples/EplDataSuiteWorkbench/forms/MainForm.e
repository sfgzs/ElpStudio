引用 main;
引用 MainForm;
引用 CsvLab;
引用 SqliteReadLab;
引用 SqliteCrudLab;
引用 DbSelectionLab;
引用 RemoteCheckLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) CsvDataGridDemo\n2) DatabaseTableViewerDemo\n3) SqliteAssetLedger\n4) DatabaseSelectionWorkbench\n5) RemoteDatabaseConnectivityLab\n6) AdminPortalWorkbench");
    设置控件文本("总状态", "已加载 5 个子窗口、6 个已并入案例；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "CsvLab"; CsvLab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "SqliteReadLab"; SqliteReadLab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "SqliteCrudLab"; SqliteCrudLab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "DbSelectionLab"; DbSelectionLab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "RemoteCheckLab"; RemoteCheckLab.窗口打开; }


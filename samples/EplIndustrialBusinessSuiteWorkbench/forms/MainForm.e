引用 main;
引用 MainForm;
引用 OeeLab;
引用 QualityLab;
引用 EnergyLab;
引用 TrendLab;
引用 TraceLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) IndustrialOperatorConsole\n2) IndustrialMimicPanel\n3) IndustrialAlarmEventDemo\n4) IndustrialMaintenanceWorkOrderDemo\n5) IndustrialOeeAndonDemo\n6) IndustrialEnergyMonitoringDemo\n7) TemperaturePressureTrend\n8) IndustrialHistorianDemo\n9) IndustrialSpcQualityDemo\n10) IndustrialRecipeBatchTraceDemo\n11) IndustrialWorkOrderQualityLab\n12) InspectionPlannerDemo\n13) IndustrialMultiWindowSolution");
    设置控件文本("总状态", "已加载 5 个子窗口、13 个已并入案例；全部离线运行。");
    设置控件文本("总读数0", "5");
    设置控件文本("总读数1", "13");
    设置控件文本("总读数2", "5");
    设置控件文本("总读数3", "总览");
    总状态灯.填充 = "#FF1B7F3A";
    总灯文本.前景 = "#FF1B7F3A";
    设置控件文本("总灯文本", "看板在线");
    总进度.值 = 100;
    设置控件文本("总进度值", "5 个模块 / 13 个案例已接入工业看板；点击模块卡片进入子看板。");
    设置控件文本("总状态", "已加载 5 个导航模块与 13 个已并入案例；状态灯、KPI 卡与进度条由代码驱动。");
}

子程序 总打开一() {
    总当前子窗 = "OeeLab";
    总读数3.文本 = "OEE";
    总进度.值 = 100;
    设置控件文本("总灯文本", "打开 OEE 看板");
    OeeLab.窗口打开;
}

子程序 总打开二() {
    总当前子窗 = "QualityLab";
    总读数3.文本 = "SPC";
    总进度.值 = 100;
    设置控件文本("总灯文本", "打开 SPC 看板");
    QualityLab.窗口打开;
}

子程序 总打开三() {
    总当前子窗 = "EnergyLab";
    总读数3.文本 = "能耗";
    总进度.值 = 100;
    设置控件文本("总灯文本", "打开能耗看板");
    EnergyLab.窗口打开;
}

子程序 总打开四() {
    总当前子窗 = "TrendLab";
    总读数3.文本 = "趋势";
    总进度.值 = 100;
    设置控件文本("总灯文本", "打开趋势看板");
    TrendLab.窗口打开;
}

子程序 总打开五() {
    总当前子窗 = "TraceLab";
    总读数3.文本 = "追溯";
    总进度.值 = 100;
    设置控件文本("总灯文本", "打开追溯看板");
    TraceLab.窗口打开;
}

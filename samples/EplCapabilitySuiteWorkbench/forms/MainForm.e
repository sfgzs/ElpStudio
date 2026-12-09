引用 main;
引用 MainForm;
引用 SyntaxLab;
引用 TypesLab;
引用 DiagnosticsLab;
引用 ReportLab;
引用 PropertyLab;
引用 BoundaryLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) EplSyntaxLessons\n2) EplOopTypesLab\n3) EplExceptionHandlingLab\n4) EplThreadingLab\n5) EplRegexLab\n6) EplReportPrintLab\n7) EplDesignerPropertyWorkbench\n8) EplWindowRuntimeLab\n9) EplUnsafeInteropLab\n10) EplCaseSelfTestLab\n11) EplCapabilityBoundaryLab\n12) EplCompileErrorClinic");
    设置控件文本("总状态", "已加载 6 个子窗口、12 个已并入案例；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "SyntaxLab"; SyntaxLab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "TypesLab"; TypesLab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "DiagnosticsLab"; DiagnosticsLab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "ReportLab"; ReportLab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "PropertyLab"; PropertyLab.窗口打开; }
子程序 总打开六() { 总当前子窗 = "BoundaryLab"; BoundaryLab.窗口打开; }


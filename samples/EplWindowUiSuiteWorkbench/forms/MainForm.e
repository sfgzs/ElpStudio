引用 main;
引用 MainForm;
引用 LayoutLab;
引用 InputLab;
引用 NavigationLab;
引用 LifecycleLab;
引用 CommandsLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) ContainerLayoutLab\n2) FrameViewboxLab\n3) BorderlessWindowDemo\n4) KeyboardNavigationDemo\n5) WizardDemo\n6) CloseConfirmationDemo\n7) InputValidationDemo\n8) ToolboxCommandBarsDemo\n9) ConfigDebugPanel\n10) 窗口互相跳转示例\n11) TrayLifecycleDemo");
    设置控件文本("总状态", "已加载 5 个子窗口、11 个已并入案例；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "LayoutLab"; LayoutLab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "InputLab"; InputLab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "NavigationLab"; NavigationLab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "LifecycleLab"; LifecycleLab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "CommandsLab"; CommandsLab.窗口打开; }


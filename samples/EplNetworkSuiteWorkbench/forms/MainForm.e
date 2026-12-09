引用 main;
引用 MainForm;
引用 FrameLab;
引用 RetryLab;
引用 WsLab;
引用 HttpLab;
引用 TransferLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) NetworkBasicsDemo\n2) NetworkReliabilityLab\n3) WebSocketClientDemo\n4) WebSocketPersistentClientDemo\n5) WebSocketServerDemo\n6) HttpProxyDemo\n7) HttpResumeDownloadDemo\n8) FtpClientDemo\n9) MailClientDemo");
    设置控件文本("总状态", "已加载 5 个子窗口、9 个已并入案例；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "FrameLab"; FrameLab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "RetryLab"; RetryLab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "WsLab"; WsLab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "HttpLab"; HttpLab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "TransferLab"; TransferLab.窗口打开; }


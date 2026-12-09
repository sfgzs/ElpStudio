引用 main;
引用 MainForm;
引用 SerialModbusLab;
引用 MqttLab;
引用 OpcFinsLab;
引用 EthernetCanLab;
引用 DeviceParamLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) SerialPortDemo\n2) ModbusTestBench\n3) ModbusCrcWorkbench\n4) MqttTestBench\n5) SiemensOpcUa\n6) OmronFinsDemo\n7) EtherNetIPLoopback\n8) CanBusDemo\n9) DeviceParameterAssistant");
    设置控件文本("总状态", "已加载 5 个子窗口、9 个已并入案例；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "SerialModbusLab"; SerialModbusLab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "MqttLab"; MqttLab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "OpcFinsLab"; OpcFinsLab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "EthernetCanLab"; EthernetCanLab.窗口打开; }
子程序 总打开五() { 总当前子窗 = "DeviceParamLab"; DeviceParamLab.窗口打开; }


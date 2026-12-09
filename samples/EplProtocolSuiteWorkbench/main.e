' EPL 工业协议与设备参数多窗口实训
' 多窗口综合工作台：把 9 个同类单窗体案例整合到同一工程。
引用 MainForm;
引用 SerialModbusLab;
引用 MqttLab;
引用 OpcFinsLab;
引用 EthernetCanLab;
引用 DeviceParamLab;

静态变量 总当前子窗 = "MainForm";

输出("EPL 工业协议与设备参数多窗口实训 已启动 · 完全离线 · 不连接公网/设备/数据库");

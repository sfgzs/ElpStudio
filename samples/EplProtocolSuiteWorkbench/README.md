# EPL 工业协议与设备参数多窗口实训

## 学习目标

把串口、Modbus、MQTT、OPC UA、FINS、EtherNet/IP、CAN 与设备参数八个分散案例整合为五个子窗口；补齐 OmronFinsDemo 明确标注「字符串、批量历史表和实时性能统计仍未实现」的部分，以及 ModbusCrcWorkbench 只有控制台版本的缺口。

**本工程是多窗口综合工作台**：原先分散的 9 个同类单窗体案例已按主题整合到本工程的不同子窗口，用一个总览窗体导航。所有子窗口共享 `main.e` 中的静态变量，通过 `Xxx.窗口打开;` 互相跳转，`MainForm.窗口打开;` 返回总览。

## 子窗口

| 窗体 | 标题 | 功能 |
|---|---|---|
| `SerialModbusLab` | 串口参数与 Modbus 帧解析 | 校验串口/波特率/从站地址，逐字段拆解 Modbus RTU/TCP 请求帧，并走一遍校验流程；把原来分散的串口、Modbus 与离线 CRC 三案例合并。 |
| `MqttLab` | MQTT 主题、QoS 与 RPC 分发 | 拆分主题层级、生成 QoS 对照、计算发布订阅扇出与 RPC 请求/响应主题配对；合并原 MQTT 工作台的发布、订阅、RPC 与文件传输四种流程。 |
| `OpcFinsLab` | OPC UA 节点与 FINS 帧（含未实现项补齐） | 校验 OPC UA 节点 ID、拆解 FINS 命令帧，并补齐原 OmronFinsDemo 明确标注未实现的字符串读写计划、批量历史表与实时性能统计表。 |
| `EthernetCanLab` | EtherNet/IP 会话与 CAN 帧解析 | 演示 EtherNet/IP 会话注册/注销与 Unconnected Send 生命周期、CIP 标签路径校验、CAN 扩展帧 ID 拆解；合并两个外部仿真案例。 |
| `DeviceParamLab` | 设备参数模板与差异比对 | 把参数模板、当前值与基准值按分号拆分，逐项计算差值并按阈值判定偏离；整合原设备参数助手的离线组织与比对流程。 |

## 已并入的原案例

- `SerialPortDemo`
- `ModbusTestBench`
- `ModbusCrcWorkbench`
- `MqttTestBench`
- `SiemensOpcUa`
- `OmronFinsDemo`
- `EtherNetIPLoopback`
- `CanBusDemo`
- `DeviceParameterAssistant`

这些目录仍然保留在 `samples/` 下，作为**单知识点速查版**；本工作台是**整合实训版**。教学菜单的「EPL 多窗口综合实训」分组优先推荐本工作台。

## 关键知识点

- 串口参数与从站地址需与设备手册一致。
- Modbus RTU/TCP 的帧头与校验位置不同。
- MQTT 通配符只能用于订阅，QoS 1 需业务去重。
- FINS 字符串按 LEN+DATA 布局，编码必须与设备一致。
- 参数比对只是离线辅助，写操作必须现场授权。

1. 多窗体工程的 `project.json` 必须列出 `FormNames` 与 `MainFormName`。
2. 所有 `forms/*.e` 会合并成同一个 EPL 程序，因此**子程序名与控件名必须全局唯一**；本工程用纯中文前缀区分。
3. `引用 main;` 引入入口文件的静态变量；`引用 <窗体名>;` 后可用 `<窗体名>.窗口打开;`。
4. `设置控件文本` / `控件文本` 按控件名查找，名字重复会串到别的窗体。

## 边界

- 全部离线运行：不访问公网、不连接真实 PLC/设备、不写用户目录，也不打开数据库服务。
- 网络/协议子窗口演示的是**帧格式、状态机、配置校验与计划生成**，需要连接真实端点时请改用对应的单知识点案例并按其 README 获得授权。
- 本工作台不替代生产网络客户端；TLS 证书校验、凭据保护与超时/取消策略请按各原案例说明处理。

## 自动验证

`EplMultiWindowSuiteTests` 断言：工程清单与 `FormNames` 齐全、每个子窗口控件数达标、控件名与 `ClickHandler` 全局唯一且都有对应子程序、README 列出全部已并入案例。`verification-temp/verify_epl_suites.py` 用真实编译宿主逐个构建，要求 `Ok=true` 且 0 错误 0 警告。

# C# 分层架构规范实训

按大纲最后一节「编码规范 / 项目结构规范」落地的可运行模板：View / ViewModel / Core / Infrastructure 四层，依赖单向（上层依赖下层，Core 零依赖）。

`--all` 运行四课自检：四层职责、依赖方向、接口隔离与 DI、命名规范（`I` 开头 / `Service` 结尾）。

- **View**：只显示，转发操作，不写业务。
- **ViewModel**：界面状态 + 调用服务，不直接操作控件。
- **Core**：纯业务规则，不依赖界面或服务实现。
- **Infrastructure**：实现 `IDeviceService` 等外部接口；本例用 `SimulatedDeviceService` 离线模拟，真实项目换成串口/TCP/PLC。

原则：小模块、单一职责、接口隔离、不提前过度设计、保持简单。避免界面直接读写数据库/PLC、业务写在按钮事件、硬编码地址与路径。

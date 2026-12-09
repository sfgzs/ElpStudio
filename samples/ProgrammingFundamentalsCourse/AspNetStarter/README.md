# ASP.NET Core：本机 REST API

此 .NET 8 Web API 示例默认只绑定 `http://127.0.0.1:5080`，所有数据仅保存在进程内存中；不访问公网、不连接数据库，也不接受任意外部目标。请勿把本机演示配置直接当作生产部署方案。

## 在 EplStudio 中启动与本机自测

从“文件 → 教学案例 → C# 与 .NET → ASP.NET Core 本机 REST API”打开原生 `project.json` 工程，按 F5 启动本机服务。程序仅绑定 loopback；IDE 输出会显示实际地址。服务运行时可用本机浏览器访问路由；从 EplStudio 的“停止调试”或停止按钮关闭服务。无需 Visual Studio 工程或公网 API。自动化测试由仓库测试工程覆盖课程 GET、有效/损坏 JSON、未知资源和未知路由。

## 路由与状态码

| 方法与路径 | 行为 |
|---|---|
| `GET /` | 返回课程说明页 |
| `GET /api/course` | 返回课程 JSON |
| `GET /api/work-orders` | 返回本次进程创建的工单列表 |
| `GET /api/work-orders/{id}` | 返回工单；不存在时 404 |
| `POST /api/work-orders` | 校验 JSON，创建成功返回 201 和 `Location` |

创建工单时发送 `application/json`：

```json
{
  "deviceId": "P-101",
  "description": "更换轴承"
}
```

PowerShell 客户端示例（目标明确是本机回环地址）：

```powershell
$body = @{ deviceId = "P-101"; description = "更换轴承" } | ConvertTo-Json
Invoke-RestMethod -Uri http://127.0.0.1:5080/api/work-orders -Method Post -ContentType application/json -Body $body
Invoke-RestMethod -Uri http://127.0.0.1:5080/api/work-orders -Method Get
```

缺少设备编号或描述、字段超长时返回 400 validation problem；无法解析的 JSON 返回 400 `invalid_json`；非 JSON 内容类型返回 415；未知路由或工单返回 404。请求体大小上限为 16 KiB，避免示例服务无界读取请求。HTTP 仅用于本机教学，不应向局域网或公网开放。

## 阅读代码

- `CourseApi.cs`：路由、HTTP 方法、内存状态、JSON 解析与字段校验。
- `AspNetStarterSelfTest.cs`：无需公网服务的本机客户端流程。
- `Program.cs`：正常启动服务或选择 `--self-test`。

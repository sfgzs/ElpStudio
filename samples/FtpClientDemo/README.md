# FTP 文件传输支持库实训

> **已并入综合工作台**：本案例已并入 [`EplNetworkSuiteWorkbench`](../EplNetworkSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

## 操作步骤

1. 打开“教学案例 → FTP 文件传输支持库实训”。案例加载时不会联网，也不执行任何服务器操作。
2. 填写自己管理或明确获准访问的 FTP 主机、端口、用户名和密码。默认端口为 21；FTPS 服务常见端口也可能不同，以服务器配置为准。
3. 优先勾选“启用显式 FTPS (AUTH TLS)”。如果服务器只支持明文 FTP，取消勾选前请确认网络隔离且获准使用；普通 FTP 会以明文传输凭据和数据。
4. 填写远程目录并点击“列出目录”；再填本地完整文件路径和远程文件路径，按需要执行下载、上传、删除或创建目录。
5. 这些按钮会向真实服务器发出相应 FTP 命令。删除、上传覆盖和创建目录会修改远程状态，请先确认路径；案例不会自动执行任何写操作。

## 命令接口

```epl
文本 清单 = FTP列出目录("ftp.example.local", 21, 用户名, 密码, "/reports", 真, 15000);
文本 已下载路径 = FTP下载文件("ftp.example.local", 21, 用户名, 密码, "/reports/a.csv", "downloads/a.csv", 真, 30000);
文本 续传路径 = FTP断点续传下载("ftp.example.local", 21, 用户名, 密码, "/reports/large.csv", "downloads/large.csv", 真, 30000);
逻辑 上传成功 = FTP上传文件("ftp.example.local", 21, 用户名, 密码, "outgoing/result.csv", "/incoming/result.csv", 真, 30000);
逻辑 续传上传成功 = FTP断点续传上传("ftp.example.local", 21, 用户名, 密码, "outgoing/large.bin", "/incoming/large.bin", 真, 30000);
逻辑 删除成功 = FTP删除文件("ftp.example.local", 21, 用户名, 密码, "/incoming/old.csv", 真, 15000);
逻辑 目录成功 = FTP创建目录("ftp.example.local", 21, 用户名, 密码, "/incoming/new", 真, 15000);
```

函数参数：

- 列目录：`FTP列出目录(host, port, username, password[, remoteDirectory, useTls, timeoutMs])`。
- 下载：`FTP下载文件(host, port, username, password, remotePath, localPath[, useTls, timeoutMs])`，成功返回本地完整路径。先下载到同目录临时文件，完成后替换目标；限制 100 MiB。
- 断点续传：`FTP断点续传下载(host, port, username, password, remotePath, localPath[, useTls, timeoutMs])`，成功返回本地完整路径；服务器必须支持 `SIZE`、`MDTM` 和 `REST`。未完成数据保留在 `localPath.partial`，元数据保存在 `.partial.json`；重试前会验证远端大小和修改时间，远端文件改变时丢弃旧部分文件并重新下载。完成后替换目标文件；限制 100 MiB。
- 上传：`FTP上传文件(host, port, username, password, localPath, remotePath[, useTls, timeoutMs])`，返回服务端是否确认完成；限制 100 MiB。
- 断点续传上传：`FTP断点续传上传(host, port, username, password, localPath, remotePath[, useTls, timeoutMs])`，上传至同目录唯一远端临时文件，使用 `REST` 从已上传长度继续；成功后校验远端大小并以 `RNFR/RNTO` 改为目标名。源文件摘要、账号/目标的单向摘要及临时远端路径保存在 `localPath.ftp-upload.json`，不保存密码；中断后需使用相同源文件、账号和目标重试。限制 100 MiB。
- 删除：`FTP删除文件(host, port, username, password, remotePath[, useTls, timeoutMs])`。
- 建目录：`FTP创建目录(host, port, username, password, remotePath[, useTls, timeoutMs])`。
- TLS 参数默认 `假`，超时默认 30000 ms（范围 100–120000）。全部使用被动模式和二进制传输。

## 限制和安全

- 当前实现是同步 FTP/显式 FTPS 客户端，支持常见的 `LIST`、`RETR`、`STOR`、`DELE`、`MKD` 命令；不是 SFTP，也不支持隐式 FTPS、FTP 代理或主动模式。下载续传需要服务器正确支持 `SIZE`、`MDTM`、`REST`；上传续传需要 `SIZE`、`REST`、`RNFR/RNTO`。不支持时会报错，不会静默拼接。
- 显式 FTPS 会使用系统 TLS 证书验证；不关闭、不绕过服务器证书检查。服务端证书不受信任时应修复服务器证书配置。
- 上传/普通下载的单文件限制为 100 MiB；普通下载完成才替换目标，失败会清理临时文件。续传下载失败会保留 `.partial` 和 `.partial.json`；续传上传失败会保留唯一远端 `.eplstudio-<随机值>.partial` 文件及本地 `.ftp-upload.json`，以供重试。成功后通过 FTP 改名完成发布；目标已存在时是否覆盖由服务器策略决定。若要放弃上传，先在服务器确认并删除对应远端临时文件，再删除本地 `.ftp-upload.json`；不可直接改动源文件或目标后继续续传。
- FTP 账号密码以字符串传入运行时，示例界面使用密码框但不提供安全凭据存储。正式应用应使用受保护的凭据存储/用户输入，避免明文写入源码、工程配置、日志或共享仓库。
- 错误会抛出给调用者；界面案例将错误显示并写入控制台。不要在捕获处理里输出密码或包含密码的连接 URI。

SMTP/POP3 邮件、WebSocket、HTTP 正向代理以及 HTTP 断点续传均有独立网络实训案例；从“教学案例 → 网络与通讯”可直接打开。

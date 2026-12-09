# 邮件收发支持库实训（SMTP / POP3）

> **已并入综合工作台**：本案例已并入 [`EplNetworkSuiteWorkbench`](../EplNetworkSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

## 操作步骤

1. 在 EplStudio 的“文件 → 教学案例”中打开“邮件收发支持库实训（SMTP / POP3）”。加载工程不会连接邮件服务器。
2. 填写自己管理或明确获准访问的邮箱账号、应用专用密码，以及 SMTP/POP3 主机和端口。不同服务商配置不同，请以其文档为准。
3. 推荐按端口选择加密模式：SMTP 587 常用 `StartTls`，SMTP 465 常用 `SslOnConnect`；POP3 995 常用 `SslOnConnect`，POP3 110 可能使用 `StartTls`。客户端验证服务器证书，不提供跳过证书验证选项。
4. 手动编辑发件人、收件人（多个地址使用分号分隔）、主题和正文，然后点击“发送邮件”。附件路径可留空；多个附件以分号分隔，总大小不超过 20 MiB。
5. 填妥 POP3 设置后点击“读取收件箱”，只读取最近指定数量（1–50）的邮件摘要和纯文本预览，不会删除服务器邮件。每封邮件限制 10 MiB。
6. 结果会显示在页面和 IDE 输出窗口。不要把密码粘贴到 EPL 源码、工程文件、截图或共享日志中；操作异常文字可能包含服务器响应，分享前请检查并遮蔽账号等信息。

## EPL 命令

```epl
文本 状态 = 邮件SMTP发送("smtp.example.com", 587, 用户名, 密码,
	"sender@example.com", "recipient@example.com", "EPL 实训", "测试正文",
	"StartTls", 30000, "report.csv;chart.png");

文本 邮件JSON = 邮件POP3收取("pop.example.com", 995, 用户名, 密码,
	10, "SslOnConnect", 30000);
```

- `邮件SMTP发送(host, port, username, password, from, to, subject, body[, securityMode, timeoutMs, attachmentPaths])`：返回邮件服务器的接受状态；收件人多个地址以 `;` 分隔。支持 `StartTls`、`StartTlsWhenAvailable`、`SslOnConnect`、`None`。`None` 不加密，不建议在不可信网络使用。
- `邮件POP3收取(host, port, username, password[, maximumMessages, securityMode, timeoutMs])`：返回 JSON 数组，含序号、UID、发件人、主题、日期和正文预览；只读且不删除邮件。
- 超时默认 30000 ms，允许 100–120000 ms；邮件 I/O 为同步操作，会阻塞当前调用线程。正式界面应用应放在后台任务执行，避免阻塞 UI。
- 运行时通过 MailKit/MimeKit 提供 SMTP/POP3 和 MIME 能力。连接及认证异常会抛出给调用者；凭据不会由邮件运行时写入日志。

## 本地离线检查

```epl
文本 邮件JSON = 邮件POP3收取("localhost", 0, "user", "secret");
```

端口校验会在建立网络连接前失败，可用于验证错误处理路径。案例和自动化测试不会连接公网；需要端到端收发时，请使用自己的测试邮箱或本地邮件服务器，并使用专门的测试账号。

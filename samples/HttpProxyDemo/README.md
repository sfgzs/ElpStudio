# HTTP / HTTPS 代理请求实训

> **已并入综合工作台**：本案例已并入 [`EplNetworkSuiteWorkbench`](../EplNetworkSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

该案例演示如何显式通过 HTTP 正向代理发起 HTTP/HTTPS 请求和下载。样例默认代理 `http://127.0.0.1:8888/` 只是占位地址；案例不会启动代理服务，也不会尝试公网代理。

## 使用步骤

1. 在代理地址框输入组织或服务管理员提供的正向代理 URL（`http://` 或 `https://`）。
2. 填写目标 `http://` 或 `https://` URL，选择代理 GET、代理 POST JSON 或代理下载。
3. 请求错误会显示在结果框与控制台；网络超时为同步等待，最长由参数控制。

必须提供可用的正向 HTTP 代理服务。不要随意使用公开代理，代理运营方可能读取未加密 HTTP 内容、目标地址和流量元数据。HTTPS 的内容由 TLS 保护，但代理仍能看到连接目标；证书错误不能通过关闭系统 TLS 校验规避。本次实现不接受在代理 URL 中嵌入用户名/密码，也不将代理凭据放入 EPL 源码；需要认证的代理应使用组织批准的安全凭据管理方案。

## EPL API

```epl
文本 响应 = HTTP代理请求("GET", "https://example.com/api", "http://127.0.0.1:8888/", "", "", "application/json", 15000);
文本 已提交 = HTTP代理请求("POST", "https://example.com/api", "http://127.0.0.1:8888/", "{\"ok\":true}", "X-Request-Id: demo-1", "application/json", 15000);
文本 文件路径 = HTTP代理下载文件("https://example.com/archive.zip", "downloads/archive.zip", "http://127.0.0.1:8888/", 30000);
```

`HTTP代理请求(method, url, proxyUrl[, body, headers, contentType, timeoutMs])` 支持 HTTP 方法、自定义头和 UTF-8 请求体；`HTTP代理下载文件(url, destinationPath, proxyUrl[, timeoutMs])` 以临时文件完整下载成功后再替换目标文件，最大 100 MiB。代理 URL 仅支持 HTTP/HTTPS 且不能包含 userinfo。原有 `HTTP获取`、`HTTP提交`、`HTTP请求` 和 `HTTP下载文件` 仍保持直连，不会因为此功能自动改变路由。

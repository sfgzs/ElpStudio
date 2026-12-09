# HTTP 断点续传下载实训

> **已并入综合工作台**：本案例已并入 [`EplNetworkSuiteWorkbench`](../EplNetworkSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

演示通过 HTTP `Range` / `If-Range` 恢复已中断的下载，包含直连（遵循系统 HTTP 网络配置）和显式 HTTP/HTTPS 正向代理两种模式。默认目标 URL 和代理 URL 都是占位配置，不会由测试访问公网。

## 使用步骤

1. 输入获授权且可下载的 HTTP/HTTPS 文件 URL；大文件建议先选较小测试文件。
2. 点击“断点续传（直连）”，或配置可用的正向代理后点击“断点续传（代理）”。
3. 若请求超时/网络中断，部分内容保留在目标文件旁的 `.partial` 和 `.partial.json` 文件；用相同 URL、相同目标路径再次调用会尝试继续。
4. 服务器不支持 Range、资源标识变化或没有强 ETag/Last-Modified 时，组件会从头开始，或在无法确认数据一致性时明确失败，不会静默拼接不同版本的数据。

## EPL API

```epl
文本 完整路径 = HTTP断点续传下载("https://example.com/archive.zip", "downloads/archive.zip", 30000);
文本 代理路径 = HTTP代理断点续传下载("https://example.com/archive.zip", "downloads/archive.zip", "http://127.0.0.1:8888/", 30000);
```

HTTP 断点续传下载最大 100 MiB。成功后才替换目标文件并清理续传元数据。调用失败时保留部分文件以供重试；当 URL 改变时自动丢弃旧部分文件。不要在未核实 URL 来源和文件签名前执行下载内容。代理 URL 不得嵌入用户名或密码。下载同步执行并阻塞当前线程直到完成或超时。

# EplStudio 软件自更新

EplStudio 内置「帮助 → 检查更新」，**直接读取 GitHub Releases，无需自建服务器、无需手写 appcast、无需签名密钥**。
发布新版本只需打一个 `v` 开头的 git tag，GitHub Actions 会自动构建、打包、计算 SHA256 并创建 Release。

## 一、工作原理

```
打 tag v1.2.3  →  GitHub Actions 构建 win-x64 自包含包  →  打包 zip + SHA256
                                                            │
                                                      上传到 GitHub Release
                                                            │
客户端「检查更新」→ GET /repos/{owner}/{repo}/releases/latest → 比版本 → 下载 zip
                                                            → 校验 SHA256 → 退出后解压覆盖 → 重启
```

- 检查：调用 GitHub Releases API（未认证请求每小时 60 次，检查更新是低频操作，够用）。
- 版本：tag（如 `v1.2.3`）与程序集版本比较，仅当 Release 更新才提示。
- 校验：优先用 Release 资源自带的 `digest`（`sha256:...`）；无 digest 时跳过校验（仍走 HTTPS）。
- 安装：下载到 `%LOCALAPPDATA%\EplStudio\Updates`，生成脚本等待 IDE 退出后解压覆盖并重启，避开 DLL 文件占用。

若将来要切换到自建服务器，把 `updateSource` 改成 `custom` 并给一个与 GitHub Releases API 同格式的 JSON 地址即可，不改代码。

## 二、配置文件 update.json

位于 `src/EplStudio.App/update.json`，随程序输出（也在 `bin/Debug/net8.0-windows/` 有一份）。

| 字段 | 说明 |
|---|---|
| `updateSource` | `github`（默认，读 Releases）或 `custom`（读自定义 JSON） |
| `checkOnStartup` | 启动时后台静默检查（不弹窗，仅写 Trace） |
| `allowManualCheck` | 是否允许菜单手动检查 |
| `askBeforeClosing` | 保留字段，安装前提示保存工作 |
| `github.owner` | **发布前必填**：GitHub 用户名或组织名 |
| `github.repo` | 仓库名，默认 `EplStudio` |
| `github.assetPrefix` | 多附件时据此前缀定位更新包，默认 `EplStudio` |
| `github.includePrerelease` | 是否包含预发布版本，默认 `false` |
| `custom.latestJsonUrl` | `updateSource=custom` 时的 JSON 地址 |

> `owner` 目前是占位值 `your-github-name`。不填真实值的话，菜单点「检查更新」会提示“owner/repo 尚未配置”，属于预期行为。

## 三、发布新版本

### 3.1 一键发布工具（推荐，不需要会 GitHub）

双击 `tools\自动发布工具\一键发布.bat`，界面里只有三步：

1. 点「打开 GitHub 令牌申请页」，勾选 `repo` 和 `workflow`，生成后把令牌粘贴进输入框（可勾选记住，令牌加密保存在本机）。
2. 点「用令牌自动填用户名」，仓库名填 `ElpStudio`（当前账号 `sfgzs` 下已存在这个仓库；换成别的账号时，仓库不存在会自动创建）。
3. 填版本号和更新说明：
   - **第一次使用**：点「① 首次设置：创建仓库并上传代码」，工具会自动初始化 Git、提交全部源码并推送到 GitHub。
   - **以后每次发布**：只需点「② 一键发布新版本」。工具会自动改版本号、写好更新说明、打 `v` 标签、推送，并等待 GitHub Actions 生成 Release。成功后自动打开 Release 网页。

工具会自动检测 Git；若本机未安装且 WorkBuddy 内置 PortableGit 也不可用，界面里有 Git 下载链接，安装后重开工具即可。软件里的「帮助 → 检查更新」会自动发现新版本。

> 更新说明会写入 `tools/release-notes-next.md`，GitHub Actions 打包时会把它放进 Release 正文。

### 3.2 手动发布（熟悉 git 时可用）

1. 在 `src/EplStudio.App/update.json` 把 `github.owner` 改成真实仓库所有者。
2. 更新 `src/EplStudio.App/EplStudio.App.csproj` 的 `<Version>`（如 `1.2.3`）。
3. 打 tag 并推送：
   ```bash
   git tag v1.2.3
   git push origin v1.2.3
   ```
4. `.github/workflows/release.yml` 自动执行：
   - `dotnet test` 全量测试；
   - `dotnet publish` 自包含 win-x64 IDE 与编译器宿主；
   - `scripts/prepare-release.ps1` 打包并做干净配置目录的启动冒烟测试；
   - 压缩为 `EplStudio-1.2.3-win-x64.zip`，计算 SHA256；
   - 用 `softprops/action-gh-release` 创建 Release 并上传 zip。
5. 客户端点「帮助 → 检查更新」即可看到新版本并一键安装。

也可以到 Actions 页面手动触发 `workflow_dispatch`（此时用 `github.ref_name` 作为 tag）。

> 当前 `sfgzs/ElpStudio` 仓库使用 **SHA-256 对象格式**，两个工作流都已改用 `git clone` 兼容拉取；GitHub 托管 runner 禁止绑定 UDP 端口，发布与 CI 门禁排除了 `NetworkFunctionsTests`、`EipLoopbackSimulatorTests` 及一个 EtherNet/IP 环境敏感用例，其余测试照常全量执行。

## 四、切换到自建服务器（可选）

把更新包和一个与 GitHub Releases API 同形状的 JSON 放到你的服务器，然后改 `update.json`：

```json
{
  "updateSource": "custom",
  "custom": { "latestJsonUrl": "https://your-server.com/releases/latest" }
}
```

JSON 至少要包含 `tag_name`、`published_at`、`assets[]`（`name` / `browser_download_url` / `size` / `digest`），与 `/releases/latest` 返回结构一致。重启软件即生效。

## 五、安全说明

- 下载全程走 HTTPS；Release 资源若带 `digest: sha256:...`，客户端下载后会校验，不匹配则拒绝安装。
- 建议给仓库开启 2FA，并限制谁可以打 tag / 创建 Release。
- 若需更强防篡改，可在 Release 中附 Ed25519 签名并在客户端扩展校验（当前版本未启用）。

## 六、版本号注意

`.NET 8` 默认把 git commit hash 拼进程序集版本（如 `1.0.0+abc1234`）。已在 csproj 关闭：

```xml
<IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>
```

版本号必须是三段数字（如 `1.2.3`），tag 用 `v` 前缀。发布时同步更新 csproj 的 `<Version>`。

## 七、相关文件

| 文件 | 作用 |
|---|---|
| `src/EplStudio.Update/` | 更新核心库：URL 解析、JSON 解析、版本比较、下载校验、安装脚本 |
| `src/EplStudio.App/Update/UpdateService.cs` | 应用侧封装：读配置 → 检查 → 下载 → 安装 |
| `src/EplStudio.App/Update/UpdateWindow.xaml(.cs)` | 检查更新窗口（版本、说明、进度、安装按钮） |
| `src/EplStudio.App/update.json` | 更新源配置 |
| `src/EplStudio.App/MainWindow.xaml` | 「帮助 → 检查更新」菜单入口 |
| `.github/workflows/release.yml` | 打 tag 自动发布到 GitHub Releases |
| `src/EplStudio.Tests/GitHubUpdateTests.cs` | 更新链路单元测试与本地 HTTP 端到端测试 |
| `appcast.xml` | 历史遗留文件，程序已不再读取 |

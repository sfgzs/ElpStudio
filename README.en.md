# EplStudio

**A visual desktop development tool with a Chinese-first scripting language** — write scripts in Chinese, drag controls to build the UI, and compile to a Windows app in one click.

[![Latest release](https://img.shields.io/github/v/release/sfgzs/ElpStudio?label=latest&color=%232563eb)](https://github.com/sfgzs/ElpStudio/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4)](https://github.com/sfgzs/ElpStudio/releases/latest)
[![UI languages](https://img.shields.io/badge/UI%20languages-%E4%B8%AD%E6%96%87%20%C2%B7%20English%20%C2%B7%20Bahasa-16a34a)](#ui-languages)
[![License](https://img.shields.io/badge/license-free%20for%20personal%20%26%20commercial-eab308)](#license)

<p align="center">
  <img src="docs/images/ui-en.png" alt="EplStudio main window in English" width="920">
</p>

> This repository publishes **runnable update packages and installers only** — no source code.
>
> [中文](README.md) · [Bahasa Indonesia](README.id.md)

---

## What it is

EplStudio is an IDE for **industrial automation and desktop tooling**. Its design choices are deliberate:

- **Chinese keywords, no framework knowledge required** — the EPL language uses Chinese identifiers, the UI is drag-and-drop, and build/package is one click.
- **Talks to real devices** — Modbus, Siemens S7, OPC UA, MQTT, EtherNet/IP, serial, CAN and more ship as components; configure them in the property grid.
- **Real Windows binaries** — EPL is transpiled to C# and compiled by Roslyn, producing EXE/DLL output that can be distributed, installed and auto-updated.

It is **not** a browser-based low-code tool: designer, debugger and compiler host all run locally and work offline.

## Quick start

| Option | Steps |
| --- | --- |
| **Installer (recommended)** | Download `EplStudio-Setup-x.y.z.exe` → run → accept license → choose folder → finish. No admin rights; desktop shortcut and uninstall entry are created |
| **Portable** | Download `EplStudio-x.y.z-win-x64.zip` → **extract the whole archive** → run `EplStudio.App.exe` |
| **Auto-update** | In the app: Help → Check for updates → Download and install; it replaces files after exit and restarts |
| **Requirements** | Windows 10 / 11 (x64); the .NET runtime is bundled |

Default install folder: `%LOCALAPPDATA%\Programs\EplStudio`.

## UI languages

Switch at **Help → Language** between **简体中文 / English / Bahasa Indonesia** — instantly, no restart:

<p align="center">
  <img src="docs/images/ui-zh.png" alt="中文界面" width="440">
  <img src="docs/images/ui-id.png" alt="Antarmuka Bahasa Indonesia" width="440">
</p>

- Titles, menus, toolbars, panels, buttons and tooltips are re-translated on the fly; the choice is persisted.
- Translations live in `Localization/ui-texts.tsv` (Chinese source / English / Indonesian, one line per string). Unmatched text stays in Chinese — never blank, never garbled.
- Project names and control captions are user content and are not translated.

## Capabilities

| Area | Details |
| --- | --- |
| **Three languages, one project** | EPL (Chinese script), C# and C++ side by side; EPL is transpiled to C# and compiled |
| **Visual designer** | Multi-form, drag-and-drop, property grid, object tree, live preview, align/distribute |
| **Business controls** | Grid, tree, charts, trend curves, alarms, recipes, timers, file watcher, DB table/view |
| **Industrial comms** | Modbus TCP/RTU/UDP, Siemens S7, OPC UA, MQTT, EtherNet/IP (CIP), serial, TCP/UDP, WebSocket, CAN, FTP, HTTP proxy |
| **Debugging** | Breakpoints, step over/into/out, call stack, watches, run log, diagnostics with fix hints |
| **Packaging** | One-click EXE / DLL / console / ASP.NET Core web app; built-in self-update |
| **AI assistance** | AI code assistant and AI form designer: DeepSeek, Tongyi, Zhipu, Kimi, OpenRouter, local Ollama or any OpenAI-compatible API. Keys are DPAPI-encrypted locally and never shipped with projects |
| **Learning samples** | **112** sample projects, from language basics to industrial dashboards, multi-form apps and protocol labs |

Communication parameters can also be driven from code (code wins over the property grid):

```epl
PLC.地址 = "127.0.0.1";
PLC.端口 = 44818;
PLC.超时 = 3000;

如果 PLC.连接() 则
    输出("已连接：" + PLC.读取("D100"))
结束如果
```

## Architecture

EPL is compiled, not interpreted: source → lexer/parser → AST → C# → Roslyn → .NET binary. The compiler runs in a **separate host process**, so broken user code cannot take the IDE down.

| Module | Responsibility |
| --- | --- |
| `EplStudio.App` | IDE shell: designer, editor, debugger, property grid, update window (WPF) |
| `EplStudio.Language` | EPL lexer, parser, AST, C# transpiler, diagnostics |
| `EplStudio.Runtime` | Runtime library: protocol stacks, database, charts, file and OS helpers |
| `EplStudio.CompilerHost` | Isolated compiler host process (net11) |
| `EplStudio.Update` | Self-update: release parsing, SemVer comparison, download verification, install script |
| `EplStudio.Setup` | Installer: payload packing, extraction, shortcuts, uninstall |
| `EplStudio.Cli` | Command-line build/diagnostics entry point |
| `EplStudio.Tests` | Unit and end-to-end tests |

## Build & publish

```bash
dotnet build src/EplStudio.App/EplStudio.App.csproj -c Release
dotnet publish src/EplStudio.App/EplStudio.App.csproj -c Release -r win-x64 --self-contained true -o out
tools/自动发布工具/Publish.ps1 -PublishVersion 0.1.11
```

`src/Version.props` is the single source of version truth (SemVer 2.0): assembly version, file version, installer version and release tag all follow it.

## Updating

- Latest version is chosen by **SemVer**, not by publish date: the client fetches the release list and picks the highest stable version.
- Downloads are verified against the release asset's `sha256:` digest.
- Releases are created as drafts, assets are uploaded, then the release is published — users never see a release without packages.

## License

Free for personal and commercial use; **the software you build is yours**. Reverse engineering, resale of the tool, or removing copyright notices is not allowed. Provided "as is", without warranty.

- Full text: `LICENSE.txt`
- Third-party notices: `THIRD-PARTY-NOTICES.txt` (AvalonEdit, NetSparkleUpdater, WebView2, NModbus, OPC UA, OpenCvSharp and others)

## Feedback

Open an [issue](https://github.com/sfgzs/ElpStudio/issues) with **version, steps, what happened, screenshot/log**. “Help → Create diagnostics bundle” exports redacted logs.

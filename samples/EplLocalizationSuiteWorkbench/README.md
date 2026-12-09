# EPL 多语言与本地化多窗口实训台

EPL 语言版多语言实训台：1 个主窗 + 3 个子窗（资源与回退 / 格式与占位符 / 发布校验与优化），完全离线。所有译文映射、回退链与校验逻辑都在 `main.e` 中定义一次，各代码页通过 `引用 main;` 共享，避免重名。

## 子窗口

- **资源与回退Lab**：选择 Key 与语言查译文，对照 zh-CN / en-US / id-ID 三语；观察 id-ID 缺失 `Term_PLC` 时回退默认语言、`Unknown_Key` 返回 Key 本身。
- **格式与占位符Lab**：整数记录数填入后，用 `文本.格式化` 生成三语「就绪」文本；数值 `F2`/`N2` 与日期 `yyyy-MM-dd`/`MMMM` 区域格式演示（EPL 只观察 `CurrentCulture`，不切换）。
- **校验与优化Lab**：Key × 语言发布校验（缺失/回退/占位符不一致），以及稳定 Key 命名与术语库原则。

## 结构说明

`project.json` 声明 4 个窗体，`forms/*.json` 为设计器布局，`forms/*.e` 为事件与业务逻辑，`main.e` 声明共享静态变量 `总当前子窗` 与 `取译文` 子程序。子窗通过 `<窗体名>.窗口打开;` 切换，主窗按钮 `总打开一/二/三` 导航。

真实构建验证：`verification-temp/verify_epl_new_samples.py EplLocalizationSuiteWorkbench`。

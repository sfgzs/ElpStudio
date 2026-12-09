
' EPL 边界与门诊多窗口实训台（阶段 40，完全离线）
' 能力对照 / 常见坑速查 / 编译错误门诊 / 自测范式；数据全部内置在 main.e。
' 数据来源：docs/ELP完善计划书.md 附 A（33 条）/ 附 B（24 条）/ EplCompileErrorClinic（6 个病例）。

引用 MainForm;
引用 能力对照Lab;
引用 常见坑速查Lab;
引用 编译错误门诊Lab;
引用 自测范式Lab;

静态变量 总当前子窗 = "MainForm";

输出("EPL 边界与门诊多窗口实训台 已启动 · 全部离线，数据内置");

子程序 对照数据() {
    文本[] 表 = {
        "T01|A + B|基础数据类型与数值转换|类型别名 / 运算符 / Parse / TryParse / Convert 已支持；数学.* 与 转换.* 中文别名已补|探针断言 + 案例",
        "T02|A|条件判断 if / else / switch / 三元|EplSyntaxLessons 第 1-3 课、EplCapabilitySuiteWorkbench 已覆盖|既有回归",
        "T03|A|循环 for / while / do-while / foreach|EplSyntaxLessons 第 3-5 课已覆盖|既有回归",
        "T04|B|数组|数组创建 / 索引 / Length 已支持；数组.排序/反转/查找位置/查找/存在 已补|探针断言 + 案例",
        "T05|B|List 列表|列表<> 类型与方法透传已支持；中文别名已补|探针断言 + 案例",
        "T06|B|其他集合 Dictionary / HashSet / Queue / Stack|字典<> / 集合<> / 队列<> / 堆栈<> 与集合实例中文方法已支持|探针断言 + 案例",
        "T07|A + C|方法 / 参数 / 返回值 / 重载 / 递归|子程序 / 返回值 / 递归已支持；out、ref、in、可选参数、命名参数、重载不支持，写入边界|复核 + 边界说明",
        "T08|C|类与面向对象|EplOopTypesLab 覆盖类 / 结构体 / 枚举 / 接口 / 自动属性 / 索引器；构造函数 / 继承重写 / 多态为边界|既有案例",
        "T09|A|异常处理|EplExceptionHandlingLab 覆盖 typed catch 白名单、最后、日志定位|既有回归",
        "T10|A|文件与目录 IO|文件 / 目录 / 路径 静态映射与中文别名；多窗口工作台覆盖|既有回归",
        "T11|D|委托 delegate / Action / Func|EPL 不支持自定义委托类型，走 C# 路径|边界清单",
        "T12|C|事件 event|EPL 走窗体设计器事件契约（code-behind），非 C# event|既有案例",
        "T13|D|LINQ|规范明确不支持；EplCapabilityBoundaryLab 已说明|边界清单",
        "T14|C|泛型|支持使用 列表<> / 字典<> / 集合<>；不支持泛型定义与约束 → C#|边界清单",
        "T15|A + C|多线程与并发|EplThreadingLab 覆盖 Thread / Timer；Task / lock / 并发集合走 C#|既有回归",
        "T16|D|async / await|规范明确不支持；边界案例已有|边界清单",
        "T17|C|XAML / WPF / MVVM|EPL 用窗体设计器 JSON，不是 XAML；C# 设计器案例覆盖 MVVM|既有案例",
        "T18|D|配置 / DI / 主机 / 日志|C# 专属（ASP.NET Core Host / DI）|边界清单",
        "T19|D|EF Core|C# 专属；OrmComparison、EfCoreMigrationsLab 已有|边界清单",
        "T20|D|HTTP 客户端与 Web API|C# 专属；Web / SignalR 案例已有|边界清单",
        "T21|D|JWT 认证授权|C# 专属；SecurityByDesignLab 已有|边界清单",
        "T22|D|日志|C# 专属；DiagnosticsAndPerformanceLab 已有|边界清单",
        "T23|D|全局异常|C# 专属中间件|边界清单",
        "T24|D|Swagger|C# 专属|边界清单",
        "T25|D / C|单元测试|xUnit 属 C#；EPL 侧有 EplCaseSelfTestLab 的 [通过] / --all 约定|既有案例",
        "T26|D / C|设计模式与 SOLID|DesignPatternsLab 已有；EPL 侧在能力边界案例说明|既有案例",
        "T27|D|构建 / 发布 / 部署 / 容器|PackagingAndCiLab 已有|边界清单",
        "T28|D|性能优化|DiagnosticsAndPerformanceLab 已有|边界清单",
        "T29|D|安全|SecurityByDesignLab 已有|边界清单",
        "T30|C|调试与排查|EplCompileErrorClinic 覆盖真实编译错误；VS 调试走 C#|既有案例",
        "T31|D|项目结构与分层|工程实践，非语言能力|边界清单",
        "T32|D|Git 版本管理|工程实践，非语言能力；不实现|边界清单",
        "T33|C|常见坑与核心准则|EplCompileErrorClinic + 边界案例已覆盖|对照表"
    };
    返回 表;
}

子程序 常见坑数据() {
    文本[] 表 = {
        "K01|空引用与空判断|运行期抛空引用异常，界面直接中断|对象可能为空，却没有先判空|文本.判空 / 判空白、??、?.；强类型 文本 初始化器保证非 null",
        "K02|强转报错与 TryParse 优先|直接强转或 Parse 抛格式异常|用户输入不一定符合目标格式|整数.TryParse / 小数.TryParse / 转换.*；Parse 只在格式确定时使用",
        "K03|下标越界|取数组下标时抛越界异常|长度不是最大下标，忘记先判长度|数组 Length / [i]；先判长度再取下标（数组工具Lab）",
        "K04|遍历中删除集合|遍历时删除元素抛异常或漏元素|迭代器与集合修改冲突|按位置移除(下标)；遍历适合只读，删除先记下标或倒序",
        "K05|字符串频繁拼接|大量拼接后界面变慢|文本不可变，每次拼接都产生新字符串|插值 $ 字符串 / 文本.拼接 / 文本.连接；EPL 不暴露 StringBuilder",
        "K06|First 无数据|空集合取首项抛异常|没先判断集合是否为空|EPL 无 LINQ；先判 表.数量，再取 [0]",
        "K07|装箱与值/引用类型|值类型装进 object 后比较或性能异常|泛型集合使用不当|列表<整数> 等泛型集合减少装箱；支持泛型使用，不支持泛型定义",
        "K08|LINQ 延迟执行|查询多次枚举或结果与预期不符|EPL 不支持 LINQ|需要 LINQ 时切到 C# 路径",
        "K09|N+1 查询|列表页发起大量重复查询|ORM 导航属性逐条加载|EF Core 属 C# 路径，EPL 不实现",
        "K10|Include 与 AsNoTracking|查询慢、跟踪开销大|未按需 Include，也未关闭跟踪|EF Core 优化属 C# 路径",
        "K11|.Result / .Wait() 死锁|界面卡死，异步调用不返回|在 UI 线程同步等待异步任务|EPL 线程用 t.启动() / t.等待() / 线程休眠；async-await 不支持，走 C#",
        "K12|锁 / 死锁 / 竞态|线程相互等待或数据错乱|共享状态缺少同步|EplThreadingLab 讲边界；并发集合 / lock 走 C#",
        "K13|静态变量共享|多窗体读写同一静态变量结果互相覆盖|静态变量跨窗共享且没有同步|静态变量用于只读配置或单窗计数；并发写走 C#",
        "K14|时区与本地/UTC|显示时间和服务器时间差 8 小时|混用本地时间与 UTC|带时区时间 / 转本地时间 / 转UTC时间 / ToString 格式化",
        "K15|路径 / 权限 / 占用 / 编码 / 大文件|文件读写抛异常或内容乱码|手拼路径、默认编码不对、大文件全读|路径.合并 / 编码.UTF8 / 文件.*；大文件用流式，案例明确标注",
        "K16|空 catch 与日志|错误被吞掉，事后无法定位|catch 后什么都不做，或不记录上下文|EplExceptionHandlingLab：typed catch 白名单、最后、日志目录",
        "K17|SQL 拼接与注入|查询结果异常或数据泄露|把用户输入拼进 SQL|参数化查询（数据库案例）；EPL 不实现 EF Core",
        "K18|事务遗漏|部分写入成功、数据不一致|多条写操作没有放进事务|SQLite 执行事务 / 执行迁移，原子提交",
        "K19|HTTP 客户端与超时|频繁建客户端导致端口耗尽，请求卡住|没有复用客户端，也没有超时与失败处理|网络工作台讲退避与超时；HttpClient 工厂走 C#",
        "K20|JWT 与 401/403|未登录也能访问，或权限判断写在前端|令牌存储与校验不当|C# 路径（SecurityByDesignLab）",
        "K21|提交 bin/obj 与密钥|仓库膨胀、密钥泄露|没有忽略构建产物与敏感文件|Git 属工程实践，EPL 不实现；写入语言规范第 7 节归档",
        "K22|改写公共历史|团队分支冲突、他人工作丢失|对已推送历史做强制改写|Git 属工程实践，EPL 不实现",
        "K23|敏感信息与堆栈暴露|密码出现在日志或界面|直接打印敏感字段与异常堆栈|C# 路径（安全案例）；EPL 日志不写凭据",
        "K24|过早优化与过度设计|代码复杂却收益很小|没测量就优化，或堆叠设计模式|C# 路径（性能 / 设计模式案例）与 EplCapabilityBoundaryLab"
    };
    返回 表;
}

子程序 病例数据() {
    文本[] 表 = {
        "C1|CS1061|中文标识符被替换 / 悬空事件|生成代码报 CS1061：MainForm 未包含 EplStudio______Click 的定义|子程序 EplStudio______Click() { }|生成事件名时把中文控件名用正则全替换成下划线，并生成静态空方法；生成器却按实例方法绑定|保留中文标识符、生成 partial 实例方法存根；生成器只绑定 code-behind 中确实声明的方法",
        "C2|无错误码|按钮点击没反应|程序能启动，按钮点击后没有任何输出|Button 的 ClickHandler 写成 MouseLeftButtonUp|Button 事件绑在 MouseLeftButtonUp，被 ButtonBase 类处理器标记 Handled 后实例处理器收不到|Button 改绑 Click；Label 保留 MouseLeftButtonUp",
        "C3|ArgumentException|24 不是属性 Left 的有效值|窗体加载即抛参数异常|画布坐标写 24（整数）|Canvas.LeftProperty / TopProperty 只接受 double，生成器输出了整数字面量|生成器输出 24.0 这样的 double 字面量",
        "C4|CS0501|索引器 get 必须声明主体|含索引器的类编译失败|索引器 文本 项(整数 索引) { 读取; }|EPL 自动索引器只生成声明骨架，C# 没有自动实现索引器|不要在 EPL 里实例化含索引器的类；切到 C# 补齐实现",
        "C5|CS0246|未能找到类型 格式异常|typed catch 写法编译失败|尝试 { } 捕获(格式异常 错误) { }|EPL typed catch 只映射 异常 / IO异常 / 参数异常|改用 捕获(异常 错误) 并读 错误.Message，或切到 C# 精确捕获 FormatException",
        "C6|CS8632|可空注解上下文错误|C# 工程里出现 CS8632 警告|文本 可为空名称 = 空值;|无 .csproj 的 project.json 工程回退到注解上下文禁用|编译宿主默认 NullableContextOptions.Annotations；源码顶部补 #nullable enable annotations"
    };
    返回 表;
}

子程序 取字段(记录, 索引) {
    文本 文 = 记录;
    整数 位 = 索引;
    文本[] 段 = 文.Split("|");
    逻辑 越界 = 位 < 0 || 位 >= 段.Length;
    如果 (越界) { 返回 ""; }
    文本 值 = 段[位];
    返回 值;
}

子程序 包含关键词(记录, 关键词) {
    文本 行 = 记录;
    文本 词 = 关键词;
    行 = 行.ToUpper();
    词 = 词.ToUpper();
    如果 (词 == "") { 返回 真; }
    如果 (行.Contains(词)) { 返回 真; }
    返回 假;
}

子程序 匹配记录(记录, 分类, 关键词) {
    文本 行 = 记录;
    文本 类码 = 分类;
    文本 词 = 关键词;
    类码 = 类码.Trim();
    词 = 词.Trim();
    如果 (类码 != "" && 类码 != "全部") {
        文本 处置 = 取字段(行, 1);
        如果 (!处置.Contains(类码)) { 返回 假; }
    }
    如果 (词 != "") {
        逻辑 命中 = 包含关键词(行, 词);
        如果 (!命中) { 返回 假; }
    }
    返回 真;
}

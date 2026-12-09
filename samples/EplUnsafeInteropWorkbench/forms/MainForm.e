引用 main;
引用 MainForm;
引用 sizeof与typeofLab;
引用 API调用Lab;
引用 指针与固定边界Lab;

子程序 MainForm_InitializeWindow() {
    互当前子窗 = "MainForm";
    设置控件文本("互总清单", "1）sizeof 与 typeof：内置基元类型的字节数与运行时类型名（只对内置类型）\n2）API调用：kernel32.dll 只读查询函数白名单，参数按「类型, 值」成对提供\n3）指针与固定边界：整数* 指针与 固定 块的只读声明演示 + ABI 安全边界\n[安全声明] 不加载第三方 DLL、不做任意地址读写、不写文件、不联网。");
    设置控件文本("互总状态", "已加载 3 个子窗口；只读演示，全部离线。");
}

子程序 互开一() { 互当前子窗 = "sizeof与typeofLab"; sizeof与typeofLab.窗口打开; }
子程序 互开二() { 互当前子窗 = "API调用Lab"; API调用Lab.窗口打开; }
子程序 互开三() { 互当前子窗 = "指针与固定边界Lab"; 指针与固定边界Lab.窗口打开; }

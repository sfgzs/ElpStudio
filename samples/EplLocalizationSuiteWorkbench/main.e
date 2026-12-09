' EPL 多语言与本地化多窗口实训台
' 1 主窗 + 3 子窗；完全离线，资源字典与校验逻辑全部用 EPL 子集实现。
引用 MainForm;
引用 资源与回退Lab;
引用 格式与占位符Lab;
引用 校验与优化Lab;

静态变量 总当前子窗 = "MainForm";

子程序 取译文(键, 语言) {
    如果 (语言 == "en-US") {
        如果 (键 == "Common_Save") { 返回 "Save"; }
        如果 (键 == "Common_Cancel") { 返回 "Cancel"; }
        如果 (键 == "Title_Main") { 返回 "Device Workbench"; }
        如果 (键 == "Status_Ready") { 返回 "Ready: {0} records"; }
    }
    如果 (语言 == "id-ID") {
        如果 (键 == "Common_Save") { 返回 "Simpan"; }
        如果 (键 == "Common_Cancel") { 返回 "Batal"; }
        如果 (键 == "Title_Main") { 返回 "Meja Kerja Perangkat"; }
        如果 (键 == "Status_Ready") { 返回 "Siap: {0} rekaman"; }
    }
    如果 (键 == "Common_Save") { 返回 "保存"; }
    如果 (键 == "Common_Cancel") { 返回 "取消"; }
    如果 (键 == "Title_Main") { 返回 "设备工作台"; }
    如果 (键 == "Status_Ready") { 返回 "就绪：已加载 {0} 条记录"; }
    如果 (键 == "Term_PLC") { 返回 "PLC"; }
    返回 键;
}

输出("EPL 多语言与本地化多窗口实训台 已启动 · 完全离线");

' Windows 开机自启教学：下列自启功能由 EPL 子程序组合通用注册表和快捷方式 API 实现。

子程序 示例_运行受控进程演示() {
    文本[] 参数 = ["/d", "/c", "echo EPL process diagnostic OK"];
    返回 运行受控进程("cmd.exe", 参数, 3000, 4096);
}

子程序 示例_运行进程超时演示() {
    文本[] 参数 = ["/d", "/c", "ping 127.0.0.1 -n 6 -w 1000 >nul"];
    返回 运行受控进程("cmd.exe", 参数, 300, 4096);
}

子程序 示例_设置当前用户自启() {
    返回 注册表写入文本("HKCU", "Software\\Microsoft\\Windows\\CurrentVersion\\Run", "WindowsStartupDemo", "\"" + 取执行文件名() + "\"");
}

子程序 示例_设置全部用户自启() {
    返回 注册表写入文本("HKLM", "Software\\Microsoft\\Windows\\CurrentVersion\\Run", "WindowsStartupDemo", "\"" + 取执行文件名() + "\"");
}

子程序 示例_设置启动文件夹自启() {
    文本 快捷方式路径 = 取特殊目录("启动") + "\\WindowsStartupDemo.lnk";
    返回 创建快捷方式(快捷方式路径, 取执行文件名(), "", "", "Windows 开机自启教学案例");
}

子程序 示例_取消当前用户自启() {
    逻辑 注册表已移除 = 注册表删除值("HKCU", "Software\\Microsoft\\Windows\\CurrentVersion\\Run", "WindowsStartupDemo");
    逻辑 快捷方式已移除 = 删除快捷方式(取特殊目录("启动") + "\\WindowsStartupDemo.lnk");
    返回 注册表已移除 && 快捷方式已移除;
}

子程序 示例_取消全部用户自启() {
    返回 注册表删除值("HKLM", "Software\\Microsoft\\Windows\\CurrentVersion\\Run", "WindowsStartupDemo");
}

子程序 加载配置() {
	尝试 {
		如果 (!本地配置.FileExists("app-settings.json")) {
			本地配置.WriteJsonValue("app-settings.json", "theme", "深色");
			本地配置.WriteJsonValue("app-settings.json", "host", "127.0.0.1");
			本地配置.WriteJsonValue("app-settings.json", "port", "8080");
			本地配置.WriteJsonValue("app-settings.json", "timeoutMs", "3000");
		}
		设置控件文本("主题输入", 本地配置.ReadJsonValue("app-settings.json", "theme", "深色"));
		设置控件文本("服务地址输入", 本地配置.ReadJsonValue("app-settings.json", "host", "127.0.0.1"));
		设置控件文本("服务端口输入", 本地配置.ReadJsonValue("app-settings.json", "port", "8080"));
		设置控件文本("超时输入", 本地配置.ReadJsonValue("app-settings.json", "timeoutMs", "3000"));
		设置控件文本("状态信息", "已从 ConfigPanelData/app-settings.json 加载配置。字段以字符串保存，供调试面板检查和编辑。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "配置加载失败：" + 错误.Message);
	}
}

子程序 保存配置() {
	尝试 {
		本地配置.WriteJsonValue("app-settings.json", "theme", 控件文本("主题输入"));
		本地配置.WriteJsonValue("app-settings.json", "host", 控件文本("服务地址输入"));
		本地配置.WriteJsonValue("app-settings.json", "port", 控件文本("服务端口输入"));
		本地配置.WriteJsonValue("app-settings.json", "timeoutMs", 控件文本("超时输入"));
		设置控件文本("状态信息", "配置已保存到沙箱 app-settings.json；再次加载可核对持久化结果。");
	} 捕获(异常 错误) {
		设置控件文本("状态信息", "配置保存失败：" + 错误.Message);
	}
}

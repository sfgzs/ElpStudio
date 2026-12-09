' 演示 EPL 代码连续调用 NuGet 包提供的 .NET API。
' 包引用在 project.json 的 NuGetPackages 中配置；这里使用类型的完整命名空间。
文本 原始文本 = "你好，NuGet！";
文本 JSON文本 = Newtonsoft.Json.JsonConvert.SerializeObject(原始文本);
文本 还原文本 = Newtonsoft.Json.JsonConvert.DeserializeObject<文本>(JSON文本);
逻辑 JSON结构一致 = Newtonsoft.Json.Linq.JToken.DeepEquals(
	Newtonsoft.Json.Linq.JToken.Parse(JSON文本),
	Newtonsoft.Json.Linq.JToken.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(还原文本)));

输出("Newtonsoft.Json 序列化结果：");
输出(JSON文本);
输出("反序列化结果：" + 还原文本);

如果 (还原文本 == 原始文本 && JSON结构一致) {
	输出("验证成功：NuGet 包的多个 API 调用均正常。");
} 否则 {
	输出("验证失败：序列化往返内容不一致。");
}

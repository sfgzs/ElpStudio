using System.Text.Json;
using EplStudio.Language.Compiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class MqttSampleTests
{
    [Fact]
    public void MqttSampleHasOfflineBrokerAndEndToEndScenarios()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "MqttTestBench");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("2.0.2", manifest.RootElement.GetProperty("Version").GetString());

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("MQTT 工业消息工作台 · 连接中枢", form.Title);
        Assert.Equal(3, form.Controls.Count(control => control.Type == "Mqtt"));
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "打开Rpc");
        Assert.Contains(form.Controls, control => control.Type == "Button" && control.ClickHandler == "打开文件");

        string formSource = File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        Assert.Contains("MqttBroker.Open()", formSource);
        Assert.Contains("MqttClient.RequestRpc", formSource);
        Assert.Contains("MqttRpcServer.ReplyRpc", formSource);
        Assert.Contains("MqttClient.PublishFile", formSource);
        Assert.Contains("MqttClient.SaveLastFile", formSource);
    }

    [Fact]
    public void PublishSubscribeFormKeepsLastTopicTextBoxInsideCard()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "MqttTestBench");
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "发布订阅窗.json")))!;

        DesignerControlDefinition card = form.Controls.Single(control => control.Name == "发布卡片");
        DesignerControlDefinition label = form.Controls.Single(control => control.Name == "最近主题标签");
        DesignerControlDefinition textBox = form.Controls.Single(control => control.Name == "最近主题");

        Assert.Equal("发布卡片", label.ParentName);
        Assert.Equal("发布卡片", textBox.ParentName);
        Assert.True(label.Y + label.Height <= textBox.Y, "最近主题标签不应与编辑框重叠。");
        Assert.True(textBox.Y + textBox.Height + 20 <= card.Height,
            "最近主题编辑框必须完整落在发布卡片内容区内（需为 GroupBox 标题预留空间）。");
        Assert.True(textBox.X + textBox.Width <= card.Width, "最近主题编辑框不应超出卡片宽度。");
    }
}

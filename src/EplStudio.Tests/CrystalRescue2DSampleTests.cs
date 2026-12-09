using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class CrystalRescue2DSampleTests
{
    [Fact]
    public void 键鼠迷宫样例包含目标图形和完整输入转译()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "CrystalRescue2D");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);
        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        Assert.Equal("星晶救援 · 2D 键鼠迷宫", form.Title);
        Assert.Contains(form.Controls, control => control.Type == "Canvas" && control.Name == "游戏画布");
        Assert.Equal(9, form.Controls.Count(control => control.Type == "Rectangle" && control.Name.StartsWith("墙", StringComparison.Ordinal)));
        Assert.Equal(3, form.Controls.Count(control => control.Type == "Ellipse" && control.Name.StartsWith("星晶", StringComparison.Ordinal)));
        Assert.Contains(form.Controls, control => control.Name == "墙01" && control.X == 162 && control.Y == 72);
        Assert.Contains(form.Controls, control => control.Name == "星晶2" && control.X == 348 && control.Y == 126);
        Assert.Contains(form.Controls, control => control.Name == "星晶3" && control.X == 304 && control.Y == 302);
        Assert.Contains(form.Controls, control => control.Type == "Timer" && control.IntervalMs == 1000 && control.TickHandler == "倒计时");
        Assert.All(form.Controls.Where(control => control.Type == "Button"), control =>
        {
            Assert.False(string.IsNullOrWhiteSpace(control.ClickHandler));
            Assert.Equal("KeyDown", control.CustomEventName);
            Assert.Equal("键盘操作", control.CustomEventHandler);
        });

        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        TranspileResult result = new CSharpTranspiler().Transpile(program, form);

        Assert.Contains("Keyboard.IsKeyDown(Epl_ParseKey(\"Left\"))", result.CSharp);
        Assert.Contains("Epl_SetControlPosition(Convert.ToString(\"救援机器人\", CultureInfo.CurrentCulture) ?? string.Empty", result.CSharp);
        Assert.Contains("eplControl", result.CSharp);
        Assert.Contains("Epl_倒计时", result.CSharp);
        Assert.Contains("Epl_检查星晶", result.CSharp);
        Assert.Contains("Epl_GetTimer(\"游戏时钟\").Start();", result.CSharp);
        Assert.Contains("Epl_GetTimer(\"游戏时钟\").Stop();", result.CSharp);
        Assert.Contains("Click += (_, _) => Epl_向左移动();", result.CSharp);
        Assert.Contains("KeyDown += (_, _) => Epl_键盘操作();", result.CSharp);
        Assert.Contains("新X == 3 && (新Y == 1 || 新Y == 2)", source);
        Assert.Contains("90 秒", File.ReadAllText(Path.Combine(sampleDirectory, "README.md")));
    }
}

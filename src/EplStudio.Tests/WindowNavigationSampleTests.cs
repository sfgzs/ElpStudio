using System.Text.Json;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using Xunit;

namespace EplStudio.Tests;

public sealed class WindowNavigationSampleTests
{
    [Fact]
    public void 窗体点语法支持角色别名跨窗体控件和当前窗体简写()
    {
        ProgramNode mainProgram = new Parser(new Lexer(
            "主窗口.窗口打开; 主窗口.销毁; 子窗口.销毁; Settings.按钮1.内容 = \"来自主窗体\"; 变量 主窗体按钮内容 = 按钮1.内容;").Tokenize()).ParseProgram();
        ProgramNode childProgram = new Parser(new Lexer(
            "子程序 更新控件() { 按钮1.内容 = \"来自子窗体\"; 变量 子窗体按钮内容 = Settings.按钮1.内容; }").Tokenize()).ParseProgram();
        var program = new ProgramNode(mainProgram.TopLevel, childProgram.Funcs, 1, 1);
        var forms = new[]
        {
            new FormDefinition { Name = "MainForm", Controls = new List<DesignerControlDefinition> { new() { Name = "按钮1", Type = "Button" } } },
            new FormDefinition { Name = "Settings", Controls = new List<DesignerControlDefinition> { new() { Name = "按钮1", Type = "Button" } } },
        };
        var functionSources = new Dictionary<string, string> { ["更新控件"] = Path.Combine("forms", "Settings.e") };

        string generated = new CSharpTranspiler().Transpile(program, forms, "MainForm", "main.e", functionSources).CSharp;

        Assert.Contains("Epl_ShowForm(\"MainForm\");", generated);
        Assert.Contains("Epl_CloseForm(\"MainForm\");", generated);
        Assert.Contains("Epl_CloseForm(\"Settings\");", generated);
        Assert.Contains("Epl_SetControlProperty(\"Settings.按钮1\", \"Text\", \"来自主窗体\");", generated);
        Assert.Contains("Epl_GetControlProperty(\"MainForm.按钮1\", \"Text\")", generated);
        Assert.Contains("Epl_SetControlProperty(\"Settings.按钮1\", \"Text\", \"来自子窗体\");", generated);
        Assert.Contains("Epl_GetControlProperty(\"Settings.按钮1\", \"Text\")", generated);

        ProgramNode ambiguousAliasProgram = new Parser(new Lexer("子窗口.销毁;").Tokenize()).ParseProgram();
        TranspileException ambiguity = Assert.Throws<TranspileException>(() =>
            new CSharpTranspiler().Transpile(ambiguousAliasProgram,
                forms.Concat(new[] { new FormDefinition { Name = "Help" } }).ToArray(), "MainForm"));
        Assert.Contains("多个子窗体", ambiguity.Message);
        Assert.Equal(1, ambiguity.Line);
        Assert.True(ambiguity.Column > 0);
    }

    [Fact]
    public void 跨代码页访问窗体或子程序时必须显式引用()
    {
        string mainFormPath = Path.Combine("forms", "MainForm.e");
        string settingsPath = Path.Combine("forms", "Settings.e");
        var forms = new[]
        {
            new FormDefinition { Name = "MainForm", Controls = new List<DesignerControlDefinition> { new() { Name = "导航状态", Type = "TextBlock" } } },
            new FormDefinition { Name = "Settings" },
        };
        ProgramNode noImportProgram = new Parser(new Lexer("MainForm.导航状态.SetText(\"123\");").Tokenize()).ParseProgram();
        var noImports = new Dictionary<string, string[]> { [settingsPath] = Array.Empty<string>() };
        var formSourcePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["MainForm"] = mainFormPath,
            ["Settings"] = settingsPath,
        };

        TranspileException missingFormImport = Assert.Throws<TranspileException>(() =>
            new CSharpTranspiler().Transpile(noImportProgram, forms, "MainForm", settingsPath, null,
                sourceImportsByPath: noImports, formSourcePaths: formSourcePaths));
        Assert.Contains("引用 MainForm;", missingFormImport.Message);
        Assert.Equal(settingsPath, missingFormImport.FilePath);
        Assert.True(missingFormImport.Line > 0);
        Assert.True(missingFormImport.Column > 0);

        ProgramNode importedProgram = new Parser(new Lexer("引用 MainForm; MainForm.导航状态.SetText(\"123\");").Tokenize()).ParseProgram();
        var imports = new Dictionary<string, string[]> { [settingsPath] = importedProgram.UsingDirectives!.ToArray() };
        TranspileResult result = new CSharpTranspiler().Transpile(importedProgram, forms, "MainForm", settingsPath, null,
            sourceImportsByPath: imports, formSourcePaths: formSourcePaths);
        Assert.Contains("Epl_SetControlText(\"MainForm.导航状态\", \"123\")", result.CSharp);

        ProgramNode mainProgram = new Parser(new Lexer("子程序 主窗体操作() { }").Tokenize()).ParseProgram();
        ProgramNode settingsProgram = new Parser(new Lexer("子程序 设置页操作() { 主窗体操作(); }").Tokenize()).ParseProgram();
        ProgramNode combinedProgram = new(
            new List<AstNode>(),
            mainProgram.Funcs.Concat(settingsProgram.Funcs).ToList(),
            1,
            1);
        var functionSources = new Dictionary<string, string>
        {
            ["主窗体操作"] = mainFormPath,
            ["设置页操作"] = settingsPath,
        };
        Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            combinedProgram, forms, "MainForm", settingsPath, functionSources,
            sourceImportsByPath: noImports, formSourcePaths: formSourcePaths));

        settingsProgram = new Parser(new Lexer("引用 MainForm; 子程序 设置页操作() { 主窗体操作(); }").Tokenize()).ParseProgram();
        combinedProgram = new ProgramNode(new List<AstNode>(), mainProgram.Funcs.Concat(settingsProgram.Funcs).ToList(), 1, 1);
        imports[settingsPath] = settingsProgram.UsingDirectives!.ToArray();
        result = new CSharpTranspiler().Transpile(combinedProgram, forms, "MainForm", settingsPath, functionSources,
            sourceImportsByPath: imports, formSourcePaths: formSourcePaths);
        Assert.Contains("Epl_主窗体操作()", result.CSharp);

        ProgramNode entryProgram = new Parser(new Lexer("静态变量 共享状态 = 1;").Tokenize()).ParseProgram();
        ProgramNode readerProgram = new Parser(new Lexer("子程序 读取状态() { 输出(共享状态); }").Tokenize()).ParseProgram();
        ProgramNode sharedStateProgram = new(entryProgram.TopLevel, readerProgram.Funcs, 1, 1);
        var sourceImports = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["main.e"] = Array.Empty<string>(),
            [settingsPath] = Array.Empty<string>(),
        };
        var globalVariableSources = new Dictionary<string, string> { ["共享状态"] = "main.e" };
        var readerSources = new Dictionary<string, string> { ["读取状态"] = settingsPath };
        TranspileException missingGlobalImport = Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            sharedStateProgram, forms, "MainForm", "main.e", readerSources,
            sourceImportsByPath: sourceImports, formSourcePaths: formSourcePaths,
            globalVariableSourcePaths: globalVariableSources));
        Assert.Contains("引用 main;", missingGlobalImport.Message);

        readerProgram = new Parser(new Lexer("引用 main; 子程序 读取状态() { 输出(共享状态); }").Tokenize()).ParseProgram();
        sharedStateProgram = new ProgramNode(entryProgram.TopLevel, readerProgram.Funcs, 1, 1);
        sourceImports[settingsPath] = readerProgram.UsingDirectives!.ToArray();
        result = new CSharpTranspiler().Transpile(sharedStateProgram, forms, "MainForm", "main.e", readerSources,
            sourceImportsByPath: sourceImports, formSourcePaths: formSourcePaths,
            globalVariableSourcePaths: globalVariableSources);
        Assert.Contains("Epl_StaticValue0", result.CSharp);
    }

    [Fact]
    public void 多窗体案例展示共享状态草稿管理和窗体生命周期()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "窗口互相跳转示例");
        string formsDirectory = Path.Combine(sampleDirectory, "forms");
        using JsonDocument project = JsonDocument.Parse(File.ReadAllText(Path.Combine(sampleDirectory, "project.json")));
        Assert.Equal("1.1.1", project.RootElement.GetProperty("Version").GetString());
        string[] formNames = project.RootElement.GetProperty("FormNames").EnumerateArray()
            .Select(element => element.GetString()!)
            .ToArray();
        Assert.Equal(new[] { "MainForm", "Settings", "Help" }, formNames);

        List<FormDefinition> forms = formNames.Select(name => JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(formsDirectory, name + ".json")))!).ToList();
        FormDefinition mainForm = Assert.Single(forms, form => form.Name == "MainForm");
        FormDefinition settingsForm = Assert.Single(forms, form => form.Name == "Settings");
        FormDefinition helpForm = Assert.Single(forms, form => form.Name == "Help");
        Assert.Equal("CenterOwner", settingsForm.WindowStartupLocation);
        Assert.False(settingsForm.ShowInTaskbar);
        Assert.Equal("设置窗体关闭", settingsForm.ClosedHandler);
        Assert.Contains(settingsForm.Controls, control => control.ClickHandler == "保存设置");
        Assert.Contains(settingsForm.Controls, control => control.ClickHandler == "暂存并返回");
        Assert.Contains(settingsForm.Controls, control => control.ClickHandler == "取消设置");
        Assert.Contains(settingsForm.Controls, control => control.ClickHandler == "预览草稿");
        Assert.Contains(helpForm.Controls, control => control.ClickHandler == "关闭说明");
        Assert.Contains(helpForm.Controls, control => control.ClickHandler == "演示多值返回");
        Assert.Contains("窗体.窗口打开", Assert.Single(helpForm.Controls, control => control.Name == "说明内容").Text);
        Assert.Contains(mainForm.Controls, control => control.ClickHandler == "打开设置");

        string entryPath = Path.Combine(sampleDirectory, "main.e");
        string[] sourcePaths = new[] { entryPath }.Concat(Directory.GetFiles(formsDirectory, "*.e")).ToArray();
        var parsedPrograms = sourcePaths.Select(path => (Path: path, Program: new Parser(
            new Lexer(File.ReadAllText(path)).Tokenize()).ParseProgram())).ToArray();
        var expectedImportsByPath = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [entryPath] = ["MainForm", "Settings", "Help"],
            [Path.Combine(formsDirectory, "MainForm.e")] = ["Settings", "Help", "main"],
            [Path.Combine(formsDirectory, "Settings.e")] = ["MainForm", "Help", "main"],
            [Path.Combine(formsDirectory, "Help.e")] = ["MainForm", "Settings", "main"],
        };
        foreach ((string path, ProgramNode parsedProgram) in parsedPrograms)
            Assert.All(expectedImportsByPath[path], required => Assert.Contains(required, parsedProgram.UsingDirectives!));

        ProgramNode program = new(
            parsedPrograms.SelectMany(item => item.Program.TopLevel).ToList(),
            parsedPrograms.SelectMany(item => item.Program.Funcs).ToList(),
            1,
            1);
        var functionSourcePaths = parsedPrograms
            .SelectMany(item => item.Program.Funcs.Select(function => (function.Name, item.Path)))
            .ToDictionary(item => item.Name, item => item.Path, StringComparer.Ordinal);

        var sourceImportsByPath = parsedPrograms.ToDictionary(
            item => item.Path,
            item => item.Program.UsingDirectives?.ToArray() ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
        var formSourcePaths = forms.ToDictionary(
            form => form.Name,
            form => sourcePaths.Single(path => Path.GetFileNameWithoutExtension(path).Equals(form.Name, StringComparison.OrdinalIgnoreCase)),
            StringComparer.OrdinalIgnoreCase);
        TranspileResult result = new CSharpTranspiler().Transpile(
            program, forms, "MainForm", entryPath, functionSourcePaths,
            sourceImportsByPath: sourceImportsByPath, formSourcePaths: formSourcePaths);

        var importsWithoutMainForm = new Dictionary<string, string[]>(sourceImportsByPath, StringComparer.OrdinalIgnoreCase)
        {
            [entryPath] = Array.Empty<string>(),
        };
        TranspileException missingMainFormImport = Assert.Throws<TranspileException>(() => new CSharpTranspiler().Transpile(
            program, forms, "MainForm", entryPath, functionSourcePaths,
            sourceImportsByPath: importsWithoutMainForm, formSourcePaths: formSourcePaths));
        Assert.Contains("引用 MainForm;", missingMainFormImport.Message);
        Assert.Equal(entryPath, missingMainFormImport.FilePath);
        Assert.Equal(17, missingMainFormImport.Line);

        Assert.Contains("Epl_ShowForm(\"Settings\");", result.CSharp);
        Assert.Contains("Epl_HideForm(\"Settings\");", result.CSharp);
        Assert.Contains("Epl_CloseForm(\"Settings\");", result.CSharp);
        Assert.Contains("Epl_ShowForm(\"Help\");", result.CSharp);
        Assert.Contains("Settings.昵称输入", result.CSharp);
        Assert.Contains("Epl_SetControlText(\"MainForm.导航状态\", \"设置已保存并同步到主窗体。\")", result.CSharp);
        Assert.Contains("Epl_FormClosed(\"Settings\")", result.CSharp);
        Assert.Contains("设置草稿预览（尚未保存）", result.CSharp);
        Assert.Contains("return new dynamic[] { 整数部分, 小数部分 };", result.CSharp);
        Assert.Contains("RuntimeLib.Print(结果文本);", result.CSharp);
        Assert.Contains("Epl_SetControlText(\"Help.说明内容\", 结果文本);", result.CSharp);
        Assert.Contains("Settings.昵称输入.SetText(编辑草稿)", File.ReadAllText(Path.Combine(formsDirectory, "MainForm.e")));
        int crossWindowCallLine = Array.FindIndex(result.CSharp.Split('\n'), line => line.Contains("Epl_SetControlText(\"MainForm.导航状态\", \"设置已保存并同步到主窗体。\")", StringComparison.Ordinal)) + 1;
        Assert.True(crossWindowCallLine > 0);
        Assert.Equal(Path.Combine(formsDirectory, "Settings.e"), result.SourceFilePathByGeneratedLine[crossWindowCallLine - 1]);
        Assert.Equal(14, result.SourceLineByGeneratedLine[crossWindowCallLine - 1]);
        Assert.True(result.SourceColumnByGeneratedLine[crossWindowCallLine - 1] > 0);
        string settingsSource = File.ReadAllText(Path.Combine(formsDirectory, "Settings.e"));
        Assert.Contains("引用 MainForm;", settingsSource);
        Assert.Contains("控件文本(\"Settings.昵称输入\")", settingsSource);
        Assert.Contains("设置控件文本(\"MainForm.当前昵称\"", settingsSource);
        Assert.Contains("设置控件文本(\"MainForm.导航状态\"", settingsSource);
        string helpSource = File.ReadAllText(Path.Combine(formsDirectory, "Help.e"));
        Assert.Contains("导航来源 == \"Settings\"", helpSource);
        Assert.Contains("Settings.窗口打开", helpSource);
        Assert.Contains("Help.销毁", helpSource);
        Assert.Contains("拆分数值(1234.56789)", helpSource);
        Assert.Contains("拆分结果[0]", helpSource);
        Assert.Contains("拆分结果[1]", helpSource);
        Assert.Contains("输出(结果文本)", helpSource);
        Assert.Contains("设置控件文本(\"Help.说明内容\", 结果文本)", helpSource);
        Assert.Contains("引用 MainForm;", File.ReadAllText(entryPath));
        Assert.Contains("引用 Settings;", File.ReadAllText(entryPath));
        Assert.Contains("引用 Help;", File.ReadAllText(entryPath));
        Assert.Contains("返回 [整数部分, 小数部分]", File.ReadAllText(entryPath));
        Assert.Contains("主窗口.窗口打开", File.ReadAllText(Path.Combine(formsDirectory, "Settings.e")));
        Assert.Contains("昵称输入.内容", File.ReadAllText(Path.Combine(formsDirectory, "Settings.e")));
        Assert.Contains("设置窗体已打开", File.ReadAllText(Path.Combine(formsDirectory, "MainForm.e")));
        Assert.Contains("当前昵称", File.ReadAllText(entryPath));
        Assert.Contains("ShowInTaskbar = false", result.CSharp);
    }
}

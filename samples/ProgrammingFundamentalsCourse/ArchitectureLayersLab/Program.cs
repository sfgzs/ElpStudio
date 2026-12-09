#nullable enable annotations
using System;
using System.Text;
using ArchitectureLayersLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 分层架构规范：View / ViewModel / Core / Infrastructure");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine("输入课程序号 1-4，0 全部，q 退出。");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line?.Trim())
    {
        case "1": Lesson1(); break;
        case "2": Lesson2(); break;
        case "3": Lesson3(); break;
        case "4": Lesson4(); break;
        case "0": RunAll(); break;
        default: Console.WriteLine("[输入错误] 未知课号。"); break;
    }
}

static void RunAll() { Lesson1(); Lesson2(); Lesson3(); Lesson4(); Console.WriteLine("[完成] 四课全部运行完毕。"); }

static void Lesson1()
{
    Console.WriteLine("--- 第 1 课：四层职责 ---");
    Console.WriteLine(LayerRules.Describe());
    bool ok = LayerRules.Layers.Length == 4 && LayerRules.Layers[0] == "View";
    Console.WriteLine(ok ? "[通过] 四层齐备" : "[失败] 四层齐备");
}

static void Lesson2()
{
    Console.WriteLine("--- 第 2 课：依赖方向 ---");
    Console.WriteLine("View → ViewModel：" + LayerRules.IsAllowedDependency("View", "ViewModel"));
    Console.WriteLine("ViewModel → Core：" + LayerRules.IsAllowedDependency("ViewModel", "Core"));
    Console.WriteLine("Core → ViewModel：" + LayerRules.IsAllowedDependency("Core", "ViewModel"));
    bool ok = LayerRules.IsAllowedDependency("View", "ViewModel")
              && LayerRules.IsAllowedDependency("ViewModel", "Core")
              && !LayerRules.IsAllowedDependency("Core", "ViewModel");
    Console.WriteLine(ok ? "[通过] 依赖单向" : "[失败] 依赖单向");
}

static void Lesson3()
{
    Console.WriteLine("--- 第 3 课：接口隔离与 DI ---");
    IDeviceService device = new SimulatedDeviceService();
    var vm = new WorkOrderViewModel(device) { HasPermission = true };
    bool ok = vm.Start() && vm.Status == "进行中" && vm.Message.Contains("SimulatedDevice");
    Console.WriteLine("状态：" + vm.Status + "，消息：" + vm.Message);
    Console.WriteLine(ok ? "[通过] ViewModel 只依赖接口" : "[失败] ViewModel 只依赖接口");
}

static void Lesson4()
{
    Console.WriteLine("--- 第 4 课：命名与边界 ---");
    bool ok = LayerRules.IsInterfaceName("IDeviceService") && !LayerRules.IsInterfaceName("Device")
              && LayerRules.IsServiceName("SimulatedDeviceService");
    Console.WriteLine("接口 I 开头、服务 Service 结尾：" + ok);
    Console.WriteLine("[说明] 业务写在按钮事件、硬编码地址/路径会降低可测试性与可维护性");
    Console.WriteLine(ok ? "[通过] 命名规范" : "[失败] 命名规范");
}

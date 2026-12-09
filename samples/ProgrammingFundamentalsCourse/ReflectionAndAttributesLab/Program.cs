#nullable enable annotations
using System;
using System.Text;
using System.Reflection;
using ReflectionAndAttributesLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 特性、反射校验与插件发现");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 特性 + 反射校验");
    Console.WriteLine("2 插件发现");
    Console.WriteLine("3 类型元数据");
    Console.WriteLine("4 代价与边界");
    Console.WriteLine("0 运行全部");
    Console.Write("> ");
    string? line = Console.ReadLine();
    if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
    switch (line.Trim())
    {
        case "1": Lesson1(); break;
        case "2": Lesson2(); break;
        case "3": Lesson3(); break;
        case "4": Lesson4(); break;
        case "0": RunAll(); break;
        default: Console.WriteLine("[输入错误] 未知课程序号。"); break;
    }
}

static void RunAll()
{
    Lesson1();
    Lesson2();
    Lesson3();
    Lesson4();
}

static void Lesson1()
{
    var bad = new DeviceRecord { DeviceId = "", Description = "更换轴承" };
    var good = new DeviceRecord { DeviceId = "P-101", Description = "更换轴承", Priority = 1 };
    var errors = ReflectionRules.Validate(bad);
    Console.WriteLine("空记录错误：" + string.Join("；", errors));
    Console.WriteLine("合法记录错误数：" + ReflectionRules.Validate(good).Count);
    Console.WriteLine(errors.Count == 1 && ReflectionRules.Validate(good).Count == 0 ? "[通过] 特性校验" : "[失败] 特性校验");
}

static void Lesson2()
{
    var plugins = ReflectionRules.DiscoverValidatorTypes(typeof(DeviceValidator).Assembly);
    Console.WriteLine("发现插件类型：" + string.Join(", ", plugins));
    Console.WriteLine(plugins.Contains("DeviceValidator") ? "[通过] 插件发现" : "[失败] 插件发现");
}

static void Lesson3()
{
    Console.WriteLine(ReflectionRules.Describe(typeof(DeviceRecord)));
    Console.WriteLine("RequiredField 可作用于属性：" + typeof(RequiredFieldAttribute).GetCustomAttribute<AttributeUsageAttribute>()!.ValidOn);
    Console.WriteLine("[说明] 特性只是元数据，行为由读取它的代码（本例 Validate）决定。");
}

static void Lesson4()
{
    Console.WriteLine("[说明] 反射按名称查找、绕过编译期检查，且每次 GetProperties/GetValue 有开销；生产代码通常缓存 PropertyInfo 或改用源生成器。");
    Console.WriteLine("[说明] EplStudio 的 ToolboxPluginDemo 是工具箱插件清单；本案例演示的是程序集内类型发现的最小模型，不是完整插件加载机制。");
}

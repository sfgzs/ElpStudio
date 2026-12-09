#nullable enable annotations
using System;
using System.Text;
using MemoryAndDisposalLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 资源释放、值类型与分配观测");
if (Array.Exists(args, a => a == "--all")) { RunAll(); return; }
while (true)
{
    Console.WriteLine();
    Console.WriteLine("输入课程序号，0 运行全部，q 退出。");
    Console.WriteLine("1 IDisposable 与 using");
    Console.WriteLine("2 值类型 vs 引用类型");
    Console.WriteLine("3 Span 与 stackalloc");
    Console.WriteLine("4 分配观测与装箱");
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
    bool disposed = MemoryRules.UsingDisposes(r => Console.WriteLine("作用域内：" + r.Name + "，已释放 = " + r.IsDisposed));
    Console.WriteLine("离开 using 后已释放 = " + disposed);
    Console.WriteLine(disposed ? "[通过] using 自动释放" : "[失败] using 自动释放");
}

static void Lesson2()
{
    Console.WriteLine(MemoryRules.ValueTypeCopy());
    Console.WriteLine(MemoryRules.ReferenceTypeCopy());
    Console.WriteLine(MemoryRules.ValueTypeCopy().Contains("仍是 1") && MemoryRules.ReferenceTypeCopy().Contains("也变成 99") ? "[通过] 复制语义" : "[失败] 复制语义");
}

static void Lesson3()
{
    int sum = MemoryRules.SumStack(10);
    Console.WriteLine("SumStack(10) = " + sum + "（1..10 累加，应为 55）");
    try { MemoryRules.SumStack(0); Console.WriteLine("[失败] 未校验边界"); }
    catch (ArgumentOutOfRangeException) { Console.WriteLine("[通过] 边界校验生效"); }
    Console.WriteLine(sum == 55 ? "[通过] 栈上求和" : "[失败] 栈上求和");
}

static void Lesson4()
{
    long listBytes = MemoryRules.MeasureAllocation(1000);
    long boxBytes = MemoryRules.BoxingBytes(1000);
    Console.WriteLine($"List<int> 1000 项分配约 {listBytes} 字节；1000 次装箱分配约 {boxBytes} 字节");
    Console.WriteLine(listBytes > 0 && boxBytes > 0 ? "[通过] 分配可观测（数值仅作示意）" : "[失败] 分配观测");
}

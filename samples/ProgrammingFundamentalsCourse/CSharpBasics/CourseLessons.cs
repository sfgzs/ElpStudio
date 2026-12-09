#nullable enable annotations
using System.Globalization;

internal static class CSharpBasicsCourse
{
    private static readonly string[] LessonNames =
    {
        "输入输出与顶级语句",
        "变量、类型与常量",
        "运算、除法与零值边界",
        "条件分支与成绩范围",
        "循环、break 与 continue",
        "数组、List 与空集合",
        "字符串与空值",
        "方法、返回值与重载",
        "类、接口与多态",
        "TryParse 与用户输入校验",
        "LINQ 筛选与空结果",
        "设备工单：组合、泛型与多态",
        "本地文件、System.Text.Json 与配置校验"
    };

    public static void ShowMenu()
    {
        Console.WriteLine("C# 基础分课练习");
        Console.WriteLine("输入课程序号运行单课；输入 0 运行全部课程；输入 q 退出。");
        for (int index = 0; index < LessonNames.Length; index++)
            Console.WriteLine($"{index + 1}. {LessonNames[index]}");
        Console.Write("请选择：");

        string? choice = Console.ReadLine();
        if (string.Equals(choice?.Trim(), "q", StringComparison.OrdinalIgnoreCase))
            return;

        if (!int.TryParse(choice, NumberStyles.None, CultureInfo.InvariantCulture, out int lesson) || lesson < 0 || lesson > LessonNames.Length)
        {
            Console.Error.WriteLine($"请输入 0 到 {LessonNames.Length} 之间的课程编号，或输入 q 退出。");
            Environment.ExitCode = 2;
            return;
        }

        if (lesson == 0)
        {
            for (int index = 1; index <= LessonNames.Length; index++)
                RunLesson(index);
            return;
        }

        RunLesson(lesson);
    }

    public static bool RunLesson(int lesson)
    {
        if (lesson < 1 || lesson > LessonNames.Length)
        {
            Console.Error.WriteLine($"课程编号无效：{lesson}。有效范围为 1 到 {LessonNames.Length}。");
            return false;
        }

        Console.WriteLine();
        Console.WriteLine($"第 {lesson} 课：{LessonNames[lesson - 1]}");
        switch (lesson)
        {
            case 1: InputOutput(); break;
            case 2: VariablesAndTypes(); break;
            case 3: ArithmeticAndBoundaries(); break;
            case 4: Branching(); break;
            case 5: Loops(); break;
            case 6: Collections(); break;
            case 7: StringsAndNulls(); break;
            case 8: Methods(); break;
            case 9: ObjectOrientedProgramming(); break;
            case 10: InputValidation(); break;
            case 11: Linq(); break;
            case 12: WorkOrders(); break;
            case 13: FileJsonAndConfiguration(); break;
        }

        return true;
    }

    private static void InputOutput()
    {
        Console.Write("请输入姓名（留空使用默认值）：");
        string name = (Console.ReadLine() ?? string.Empty).Trim();
        string greetingName = string.IsNullOrWhiteSpace(name) ? "同学" : name;
        Console.WriteLine($"你好，{greetingName}！");
        if (string.IsNullOrWhiteSpace(name))
            Check(greetingName == "同学", "空白姓名使用默认称呼");
        else
            Check(greetingName == name, "姓名已去除首尾空白");
    }

    private static void VariablesAndTypes()
    {
        int quantity = 3;
        double price = 9.9;
        bool available = true;
        string productName = "万隆";
        const double TaxRate = 0.06;
        Console.WriteLine($"{productName}：数量 {quantity}，单价 {price:F2}，可用 {available}，税率 {TaxRate:P0}");
        Check(quantity > 0 && price > 0 && available && TaxRate == 0.06, "变量、类型和常量符合预期");
    }

    private static void ArithmeticAndBoundaries()
    {
        int left = 10;
        int right = 3;
        Console.WriteLine($"加法 {left + right}；减法 {left - right}；乘法 {left * right}");
        Console.WriteLine($"整数除法 {left / right}；余数 {left % right}；小数除法 {(double)left / right:F2}");
        Console.WriteLine($"比较与逻辑判断：{left > 5 && right < 5}");
        int counter = 5;
        Console.WriteLine($"后缀 counter++ 返回 {counter++}，执行后为 {counter}");
        Console.WriteLine($"前缀 ++counter 返回 {++counter}，执行后为 {counter}");
        Console.WriteLine($"后缀 counter-- 返回 {counter--}，执行后为 {counter}");
        Console.WriteLine($"前缀 --counter 返回 {--counter}，执行后为 {counter}");

        int zeroDivisor = 0;
        Console.WriteLine(CSharpBasicsRules.DescribeDivision(left, zeroDivisor));
        Check(left / right == 3 && left % right == 1 && CSharpBasicsRules.DescribeDivision(left, zeroDivisor).Contains("拒绝", StringComparison.Ordinal),
            "整数除法、余数与除零保护验证通过");
    }

    private static void Branching()
    {
        foreach (int score in new[] { 0, 59, 60, 89, 90, 100 })
            Console.WriteLine($"分数 {score}：{CSharpBasicsRules.GradeFor(score)}");

        Check(CSharpBasicsRules.GradeFor(59) == "待加强" && CSharpBasicsRules.GradeFor(60) == "合格" && CSharpBasicsRules.GradeFor(90) == "优秀",
            "59/60/90 分界值验证通过");
        Check(CSharpBasicsRules.GradeFor(0) == "待加强" && CSharpBasicsRules.GradeFor(100) == "优秀", "0 和 100 的边界验证通过");

        string day = "Mon";
        switch (day)
        {
            case "Mon": Console.WriteLine("switch 语句：星期一"); break;
            default: Console.WriteLine("switch 语句：其他日期"); break;
        }
    }

    private static void Loops()
    {
        for (int number = 1; number <= 5; number++)
        {
            if (number == 2)
                continue;
            if (number == 5)
                break;
            Console.WriteLine($"for: {number}");
        }

        int count = 0;
        while (count < 2)
        {
            Console.WriteLine($"while: {count}");
            count++;
        }

        bool runOnce = false;
        do
        {
            Console.WriteLine("do-while 至少执行一次");
        } while (runOnce);

        Check(count == 2 && !runOnce, "while 和 do-while 循环按预期终止");
    }

    private static void Collections()
    {
        int[] scores = { 68, 82, 95 };
        List<string> labels = new() { "数组", "集合" };
        labels.Add("遍历");
        Console.WriteLine(scores.Length == 0 ? "数组为空" : $"数组第一个分数：{scores[0]}");
        foreach (string label in labels)
            Console.WriteLine($"主题：{label}");

        int[] emptyScores = Array.Empty<int>();
        string emptyMessage = emptyScores.Length == 0 ? "没有分数可读取" : emptyScores[0].ToString(CultureInfo.InvariantCulture);
        Console.WriteLine(emptyMessage);
        Check(scores.Length == 3 && labels.Count == 3 && emptyScores.Length == 0, "数组、List 增加项目与空集合保护验证通过");
    }

    private static void StringsAndNulls()
    {
        string? source = " Hello C# ";
        string cleaned = source?.Trim() ?? string.Empty;
        Console.WriteLine($"修剪后：{cleaned}；长度 {cleaned.Length}；包含 C#：{cleaned.Contains("C#", StringComparison.Ordinal)}");
        Console.WriteLine(cleaned.Replace("Hello", "你好", StringComparison.Ordinal).ToUpperInvariant());

        string? missing = null;
        string safeMissing = missing?.Trim() ?? "（无内容）";
        Console.WriteLine($"空值安全处理：{safeMissing}");
        Check(cleaned == "Hello C#" && safeMissing == "（无内容）", "字符串修剪与 null 安全处理验证通过");
    }

    private static void Methods()
    {
        Console.WriteLine($"整数加法：{MathExamples.Add(3, 5)}；小数加法：{MathExamples.Add(1.5, 2.5):F1}");
        Check(MathExamples.Add(3, 5) == 8 && MathExamples.Add(1.5, 2.5) == 4, "方法返回值与重载验证通过");
    }

    private static void ObjectOrientedProgramming()
    {
        Person person = new Student("小林", 20);
        person.Speak();
        ((IGreeter)person).Greet();
        Check(person is Student && person.Age == 20, "继承、多态和接口实现验证通过");
    }

    private static void InputValidation()
    {
        Console.Write("请输入 0 到 100 的整数（留空测试无效输入）：");
        string? input = Console.ReadLine();
        if (CSharpBasicsRules.TryReadScore(input, out int score))
            Console.WriteLine($"校验通过：{score} 分");
        else
            Console.WriteLine("校验失败：请输入 0 到 100 之间的整数。");

        Check(!CSharpBasicsRules.TryReadScore(null, out _) && !CSharpBasicsRules.TryReadScore("", out _) && !CSharpBasicsRules.TryReadScore("abc", out _),
            "空值和非数字输入正确拒绝");
        Check(!CSharpBasicsRules.TryReadScore("2147483648", out _) && !CSharpBasicsRules.TryReadScore("-1", out _) && !CSharpBasicsRules.TryReadScore("101", out _),
            "整数溢出及范围外分数正确拒绝");
        Check(CSharpBasicsRules.TryReadScore("0", out int minimum) && minimum == 0 && CSharpBasicsRules.TryReadScore("100", out int maximum) && maximum == 100,
            "0 和 100 的有效分数边界验证通过");
    }

    private static void Linq()
    {
        int[] scores = { 58, 76, 91, 84, 49 };
        List<string> passingScores = scores
            .Where(score => score >= 60)
            .Select(score => $"{score} 分")
            .ToList();
        int[] noScores = Array.Empty<int>();
        string[] emptyResult = noScores.Where(score => score >= 60).Select(score => $"{score} 分").ToArray();

        Console.WriteLine($"及格结果：{string.Join("、", passingScores)}");
        Console.WriteLine($"空集合筛选结果数：{emptyResult.Length}");
        Check(passingScores.SequenceEqual(new[] { "76 分", "91 分", "84 分" }), "LINQ 筛选及投影结果验证通过");
        Check(emptyResult.Length == 0, "空集合 LINQ 查询返回空结果而非异常");
    }

    private static void WorkOrders()
    {
        IWorkOrderRepository<MaintenanceOrder> repository = new InMemoryWorkOrderRepository<MaintenanceOrder>();
        Device pump = new("P-101", "循环泵");
        Device conveyor = new("C-204", "输送机");
        repository.Add(new RepairOrder(pump, "轴承温度偏高"));
        repository.Add(new InspectionOrder(conveyor, "班前安全点检"));

        foreach (MaintenanceOrder order in repository.GetOpenOrders())
            Console.WriteLine($"{order.OrderType}工单：{order.Device.Id} {order.Device.Name} - {order.Description} [{order.Status}]");

        MaintenanceOrder firstOrder = repository.GetAll()[0];
        firstOrder.Complete();
        IReadOnlyList<MaintenanceOrder> openOrders = repository.GetOpenOrders();
        Check(repository.GetAll().Count == 2 && firstOrder.Status == MaintenanceStatus.Completed, "工单完成状态可追踪");
        Check(openOrders.Count == 1 && openOrders[0] is InspectionOrder, "泛型仓储筛出未完成工单并保留多态类型");
    }

    private static void FileJsonAndConfiguration()
    {
        const string exampleJson = """
            {
              "application": "设备工单练习",
              "retryCount": 3,
              "features": ["本地保存", "状态查询"]
            }
            """;
        string filePath = Path.Combine(Path.GetTempPath(), $"epl-csharp-settings-{Guid.NewGuid():N}.json");

        try
        {
            File.WriteAllText(filePath, exampleJson, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            string loadedJson = File.ReadAllText(filePath, System.Text.Encoding.UTF8);
            if (!CSharpBasicsRules.TryParseSettings(loadedJson, out CourseSettings? settings) || settings is null)
                throw new InvalidDataException("本地 JSON 配置缺少必需字段或字段值无效。");

            Console.WriteLine($"本地配置：{settings.Application}，重试 {settings.RetryCount} 次，功能：{string.Join("、", settings.Features)}");
            Check(settings.Application == "设备工单练习" && settings.RetryCount == 3 &&
                settings.Features.SequenceEqual(new[] { "本地保存", "状态查询" }), "本地 UTF-8 文件读写与 JSON 字段往返通过");
            const string invalidSettings = """
                { "application": "课程", "retryCount": 99, "features": [] }
                """;
            Check(!CSharpBasicsRules.TryParseSettings("{ malformed", out _) &&
                !CSharpBasicsRules.TryParseSettings(invalidSettings, out _), "格式错误及越界配置安全拒绝");
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"课程自测失败：{message}");
        Console.WriteLine($"[通过] {message}");
    }
}

internal static class MathExamples
{
    public static int Add(int left, int right) => left + right;
    public static double Add(double left, double right) => left + right;
}

internal interface IGreeter
{
    void Greet();
}

internal class Person(string name, int age)
{
    private string Name { get; } = name;
    public int Age { get; } = age;

    public virtual void Speak() => Console.WriteLine($"我是 {Name}，{Age} 岁。");
}

internal sealed class Student(string name, int age) : Person(name, age), IGreeter
{
    public override void Speak() => Console.WriteLine($"学生：{Age} 岁，正在学习 C#。");
    public void Greet() => Console.WriteLine("接口方法：你好！");
}

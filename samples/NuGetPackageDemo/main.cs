#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal static class Program
{
    private static readonly JsonSerializerOptions SystemJsonOptions = new() { WriteIndented = true };

    private static void Main()
    {
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        var student = new Student
        {
            Name = "小明",
            Grade = "三年级",
            Scores = new List<int> { 92, 85, 98 },
        };

        string systemJson = System.Text.Json.JsonSerializer.Serialize(student, SystemJsonOptions);
        Student systemRestored = System.Text.Json.JsonSerializer.Deserialize<Student>(systemJson)
            ?? throw new InvalidOperationException("System.Text.Json 反序列化没有返回学生对象。");
        Console.WriteLine("使用 .NET 内置 System.Text.Json：");
        Console.WriteLine(systemJson);
        ValidateRoundTrip("System.Text.Json", student, systemRestored);

        string newtonsoftJson = JsonConvert.SerializeObject(student, Formatting.Indented);
        Student newtonsoftRestored = JsonConvert.DeserializeObject<Student>(newtonsoftJson)
            ?? throw new InvalidOperationException("Newtonsoft.Json 反序列化没有返回学生对象。");
        Console.WriteLine();
        Console.WriteLine("使用 NuGet 包 Newtonsoft.Json：");
        Console.WriteLine(newtonsoftJson);
        ValidateRoundTrip("Newtonsoft.Json", student, newtonsoftRestored);

        JObject settings = JObject.Parse("""
            {
              "application": "EplStudio 示例",
              "retryCount": 3,
              "features": ["保存", "导出"]
            }
            """);
        string? application = settings["application"]?.Value<string>();
        int? retryCount = settings["retryCount"]?.Value<int>();
        List<string>? features = settings["features"]?.ToObject<List<string>>();
        if (string.IsNullOrWhiteSpace(application) || retryCount is < 0 or > 10 || features is null || features.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("示例配置字段缺失或不符合范围。");
        Console.WriteLine();
        Console.WriteLine($"动态读取配置：{application}，重试次数 {retryCount}");
        Console.WriteLine($"功能列表：{string.Join("、", features)}");

        try
        {
            JObject.Parse("{ malformed");
            throw new InvalidOperationException("损坏配置测试意外解析成功。");
        }
        catch (JsonReaderException)
        {
            Console.WriteLine("配置格式错误：已拒绝损坏 JSON；请修正语法后重试。");
        }

        Console.WriteLine();
        Console.WriteLine("完成：系统 JSON 与 NuGet JSON 都通过字段级往返校验。");
    }

    private static void ValidateRoundTrip(string serializer, Student expected, Student actual)
    {
        bool fieldsMatch = actual.Name == expected.Name &&
            actual.Grade == expected.Grade &&
            actual.Scores.SequenceEqual(expected.Scores) &&
            actual.AverageScore == expected.AverageScore;
        if (!fieldsMatch)
            throw new InvalidOperationException($"{serializer} 序列化字段往返校验失败。");

        Console.WriteLine($"[通过] {serializer}：姓名、年级、分数列表和平均分均一致。");
        Console.WriteLine($"反序列化结果：{actual.Name}，{actual.Grade}，平均分 {actual.AverageScore:F1}");
    }
}

internal sealed class Student
{
    public string Name { get; set; } = "";
    public string Grade { get; set; } = "";
    public List<int> Scores { get; set; } = new();
    public double AverageScore => Scores.Count == 0 ? 0 : (double)Scores.Sum() / Scores.Count;
}

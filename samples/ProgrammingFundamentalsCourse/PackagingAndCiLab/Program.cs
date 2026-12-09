using System;
using System.IO;
using System.Linq;
using System.Text;
using PackagingAndCiLab;

Console.OutputEncoding = new UTF8Encoding(false);
Console.WriteLine("C# 发布与 CI 门禁：清单校验演练");
string directory = Directory.GetCurrentDirectory();
string[] files = Directory.GetFiles(directory).Select(Path.GetFileName).Where(n => n is not null).Select(n => n!).ToArray();
string projectText = File.Exists(Path.Combine(directory, "project.json"))
    ? File.ReadAllText(Path.Combine(directory, "project.json"))
    : "";
var items = ReleaseChecklistRules.Evaluate(files, projectText);
foreach (ChecklistItem item in items)
    Console.WriteLine((item.Passed ? "[通过] " : "[失败] ") + item.Name + " — " + item.Detail);
Console.WriteLine();
Console.WriteLine("合计：" + items.Count(i => i.Passed) + " / " + items.Count + " 项通过");
Console.WriteLine();
Console.WriteLine(ReleaseChecklistRules.DescribePublish());
Console.WriteLine(ReleaseChecklistRules.DescribeGate());

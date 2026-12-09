using System.Text;

/* 传统入口写法：class Program { static void Main() { Console.WriteLine("你好 C#"); } }
   本示例使用 C# 9 之后的顶级语句，省略 Program 和 Main。 */
Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

if (args.Length == 2 && args[0] == "--lesson")
{
    if (!int.TryParse(args[1], out int lesson) || !CSharpBasicsCourse.RunLesson(lesson))
        Environment.ExitCode = 2;
}
else if (args.Length == 1 && args[0] == "--all")
{
    for (int lesson = 1; lesson <= 13; lesson++)
        CSharpBasicsCourse.RunLesson(lesson);
}
else if (args.Length == 0)
{
    CSharpBasicsCourse.ShowMenu();
}
else
{
    Console.Error.WriteLine("用法：CSharpBasics [--lesson 1-13 | --all]");
    Environment.ExitCode = 2;
}

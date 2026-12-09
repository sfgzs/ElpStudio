using System;
using System.Linq;
using System.Windows;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var application = new Application();
        // 默认启动 MVVM 版；带 --codebehind 参数或在 IDE 里改这一行即可对照另一版。
        bool useCodeBehind = args.Any(a => string.Equals(a, "--codebehind", StringComparison.OrdinalIgnoreCase));
        Window startup = useCodeBehind ? new CodeBehindForm() : new MvvmForm();
        application.Run(startup);
    }
}

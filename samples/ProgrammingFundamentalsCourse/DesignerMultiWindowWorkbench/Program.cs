using System;
using System.Windows;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application();
        application.Run(new LoginForm());
    }
}

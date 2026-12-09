using System.Text;
using IndustrialWebWorkbench;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

if (args.Contains("--self-test", StringComparer.Ordinal))
{
    await IndustrialWebSelfTest.RunAsync();
    return;
}

await IndustrialWebApi.Create(args).RunAsync();

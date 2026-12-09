using System.Text;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

if (args.Contains("--self-test", StringComparer.Ordinal))
{
    await AspNetStarterSelfTest.RunAsync();
    return;
}

await CourseApi.Create(args).RunAsync();

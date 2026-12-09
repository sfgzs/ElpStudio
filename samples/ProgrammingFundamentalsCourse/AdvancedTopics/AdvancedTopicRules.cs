using System.Text;

namespace AdvancedTopics;

public abstract class Animal
{
    protected Animal(string name) => Name = name;

    public string Name { get; }
    public abstract string Describe();
}

public sealed class Inspector(string name) : Animal(name)
{
    public override string Describe() => $"质检员 {Name}：抽样检查产品。";
}

public sealed class Technician(string name) : Animal(name)
{
    public override string Describe() => $"维修员 {Name}：维护生产设备。";
}

/// <summary>把进阶语法中的可观察行为抽成规则，便于独立测试。</summary>
public static class AdvancedTopicRules
{
    public static string[] FormatPassingScores(IEnumerable<int> scores, int threshold = 60) =>
        scores.Where(score => score >= threshold)
            .Select(score => $"{score} 分：{(score >= 90 ? "优秀" : "合格")}")
            .ToArray();

    public static T Echo<T>(T value) => value;

    public static string[] DescribeWorkers(IEnumerable<Animal> workers) =>
        workers.Select(worker => worker.Describe()).ToArray();

    public static async Task<int> RoundTripTempFileAsync(string content, CancellationToken cancellationToken)
    {
        string path = Path.Combine(Path.GetTempPath(), $"epl-advanced-{Guid.NewGuid():N}.txt");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await File.WriteAllTextAsync(path, content, Encoding.UTF8, cancellationToken);
            string loaded = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken);
            return loaded.Split(Environment.NewLine).Length;
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}

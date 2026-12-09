#nullable enable annotations
using System.Globalization;
using System.Text.Json;

public static class CSharpBasicsRules
{
    public static string GradeFor(int score)
    {
        if (score is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(score), "分数必须在 0 到 100 之间。");

        return score switch
        {
            >= 90 => "优秀",
            >= 60 => "合格",
            _ => "待加强"
        };
    }

    public static bool TryReadScore(string? input, out int score) =>
        int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out score) && score is >= 0 and <= 100;

    public static string DescribeDivision(int dividend, int divisor) =>
        divisor == 0
            ? "除数为零，拒绝执行除法"
            : $"商：{dividend / divisor}，余数：{dividend % divisor}";

    public static bool TryParseSettings(string? json, out CourseSettings? settings)
    {
        settings = null;
        if (string.IsNullOrWhiteSpace(json))
            return false;

        try
        {
            CourseSettings? candidate = JsonSerializer.Deserialize<CourseSettings>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (candidate is null || string.IsNullOrWhiteSpace(candidate.Application) ||
                candidate.RetryCount is < 0 or > 10 || candidate.Features is null ||
                candidate.Features.Any(string.IsNullOrWhiteSpace))
                return false;

            candidate.Application = candidate.Application.Trim();
            settings = candidate;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

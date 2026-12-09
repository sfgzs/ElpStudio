using System.Globalization;
using System.Runtime.InteropServices;

namespace EplStudio.Runtime;

public sealed class DesktopAutomation
{
    public const int MaximumSteps = 100;

    private readonly object _sync = new();
    private readonly HashSet<string> _allowedTargets = new(StringComparer.OrdinalIgnoreCase);
    private bool _cancelled;
    private bool _authorized;

    public bool IsAuthorized { get { lock (_sync) return _authorized; } }
    public bool IsCancelled { get { lock (_sync) return _cancelled; } }

    public void Authorize(params string[] visibleLocalTargetNames)
    {
        ArgumentNullException.ThrowIfNull(visibleLocalTargetNames);
        lock (_sync)
        {
            _allowedTargets.Clear();
            foreach (string targetName in visibleLocalTargetNames)
            {
                if (string.IsNullOrWhiteSpace(targetName))
                    throw new ArgumentException("自动化目标名称不能为空。");
                if (targetName.Length > 128)
                    throw new ArgumentException("自动化目标名称不能超过 128 个字符。");
                _allowedTargets.Add(targetName.Trim());
            }
            _authorized = _allowedTargets.Count > 0;
            _cancelled = false;
        }
    }

    public void Cancel() { lock (_sync) _cancelled = true; }

    public IReadOnlyList<string> RunVisibleLocalSteps(IEnumerable<VisibleAutomationStep> steps, int delayMs = 100)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (delayMs is < 0 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(delayMs), "步骤间隔必须在 0 到 10000 毫秒之间。");

        bool authorized;
        lock (_sync)
        {
            authorized = _authorized;
        }
        if (!authorized)
            throw new InvalidOperationException("桌面自动化尚未通过本地可见目标授权。");

        var results = new List<string>();
        int stepCount = 0;
        foreach (VisibleAutomationStep step in steps)
        {
            if (stepCount++ >= MaximumSteps)
                throw new InvalidOperationException("桌面自动化最多执行 100 个步骤。");

            lock (_sync)
            {
                if (_cancelled)
                    throw new OperationCanceledException("桌面自动化已由用户取消。");
            }

            if (string.IsNullOrWhiteSpace(step.TargetName) || !IsAllowedTarget(step.TargetName))
                throw new InvalidOperationException($"桌面自动化拒绝未授权目标：{step.TargetName}");
            if (step.Value.Length > 4096)
                throw new ArgumentOutOfRangeException(nameof(step.Value), "自动化文本不能超过 4096 个字符。");

            results.Add($"已准备：{step.Action}|{step.TargetName}|{step.Value}");
            if (delayMs > 0)
                Thread.Sleep(delayMs);

            lock (_sync)
            {
                if (_cancelled)
                    throw new OperationCanceledException("桌面自动化已由用户取消。");
            }
        }
        return results;
    }

    private bool IsAllowedTarget(string targetName)
    {
        lock (_sync)
        {
            return _allowedTargets.Contains(targetName.Trim());
        }
    }

    public sealed record VisibleAutomationStep(string Action, string TargetName, string Value);
}

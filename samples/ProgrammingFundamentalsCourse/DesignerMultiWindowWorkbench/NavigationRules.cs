#nullable enable annotations
using System;

namespace DesignerMultiWindowWorkbench;

public static class NavigationRules
{
    public static bool TryLogin(string? user, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(user)) { error = "用户名不能为空"; return false; }
        string trimmed = user.Trim();
        if (trimmed.Length is < 1 or > 20) { error = "用户名长度须在 1 到 20 之间"; return false; }
        return true;
    }

    public static string Welcome(string user) => $"欢迎，{user}！当前会话只在本机内存中，未连接任何服务。";

    public static string FormatDetail(string? item)
        => string.IsNullOrWhiteSpace(item) ? "尚未选择工单。" : $"工单详情：{item}\n来源：主窗口 ListBox 的选中项，通过构造函数参数传入。";

    public static bool ShouldWarnBeforeClose(bool hasInput, bool alreadyWarned)
        => hasInput && !alreadyWarned;
}

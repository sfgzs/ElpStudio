#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Linq;

namespace DesignerDataGridWorkbench;

public sealed class WorkOrderRow
{
    public string 设备编号 { get; set; } = "";
    public string 描述 { get; set; } = "";
    public string 状态 { get; set; } = "待处理";
}

public static class WorkOrderGridRules
{
    public const string Pending = "待处理";
    public const string Done = "已完成";

    public static bool TryValidate(string? deviceId, string? description, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(deviceId)) { error = "设备编号不能为空"; return false; }
        if (string.IsNullOrWhiteSpace(description)) { error = "工单描述不能为空"; return false; }
        if (deviceId.Trim().Length > 32) { error = "设备编号最多 32 个字符"; return false; }
        if (description.Trim().Length > 200) { error = "描述最多 200 个字符"; return false; }
        return true;
    }

    public static void Complete(WorkOrderRow row)
    {
        if (row is null) throw new ArgumentNullException(nameof(row));
        row.状态 = Done;
    }

    public static List<WorkOrderRow> Filter(IEnumerable<WorkOrderRow> rows, string? status, bool onlyOpen)
    {
        if (rows is null) throw new ArgumentNullException(nameof(rows));
        IEnumerable<WorkOrderRow> query = rows;
        if (status == Pending || status == Done) query = query.Where(r => r.状态 == status);
        if (onlyOpen) query = query.Where(r => r.状态 != Done);
        return query.ToList();
    }
}

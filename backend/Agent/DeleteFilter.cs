using System.Globalization;
using System.Text.RegularExpressions;

sealed record DeleteSelection(string? Code, InsuranceReceiptFilter? Insurance)
{
    public string Table => Insurance is null ? "InventoryLine" : "BV_PhieuThuBHYT";
    public string Label => Code is not null ? $"phiếu {Code}" : $"bảng {Table}";
    public string Description => Insurance?.Description ?? $"Code = {Code}";
}

sealed record InsuranceReceiptFilter(string? Gender, DateOnly? Since, DateOnly? Before)
{
    public string Description => string.Join(" và ", new[]
    {
        Gender is null ? null : $"GioiTinh = N'{Gender}'",
        Since is null ? null : $"Ngay >= '{Since:d/M/yyyy}'",
        Before is null ? null : $"Ngay <= '{Before.Value.AddDays(-1):d/M/yyyy}' (hết ngày)",
    }.OfType<string>());
}

static class DeleteFilter
{
    public static DeleteSelection FromPlan(ReadPlan plan)
    {
        if (plan.Table.Equals("dbo.InventoryLine", StringComparison.OrdinalIgnoreCase) &&
            plan.Filters is [{ Column: var column, Op: "eq", Value: var code }] &&
            column.Equals("Code", StringComparison.OrdinalIgnoreCase) &&
            Regex.IsMatch(code, @"\APN[0-9]{3,8}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return new DeleteSelection(code.ToUpperInvariant(), null);

        if (!plan.Table.Equals("dbo.BV_PhieuThuBHYT", StringComparison.OrdinalIgnoreCase) || plan.Filters.Length == 0)
            throw new WorkflowException(422, "Cần điều kiện xóa rõ ràng trên bảng được phép.");

        string? gender = null;
        DateOnly? since = null;
        DateOnly? before = null;
        foreach (var condition in plan.Filters)
        {
            if (condition.Column.Equals("GioiTinh", StringComparison.OrdinalIgnoreCase) && condition.Op == "eq" &&
                gender is null && condition.Value is "Nữ" or "Nam" or "Khác")
            {
                gender = condition.Value;
                continue;
            }
            if (!condition.Column.Equals("Ngay", StringComparison.OrdinalIgnoreCase) ||
                !DateOnly.TryParseExact(condition.Value, ["yyyy-MM-dd", "d/M/yyyy"], CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date) || date.Year is < 1900 or >= 9999)
                throw new WorkflowException(422, "Điều kiện xóa hỗ trợ GioiTinh và Ngay của bảng BHYT.");

            switch (condition.Op)
            {
                case "gte" when since is null: since = date; break;
                case "gt" when since is null: since = date.AddDays(1); break;
                case "lt" when before is null: before = date; break;
                case "lte" when before is null: before = date.AddDays(1); break;
                case "eq" when since is null && before is null:
                    since = date;
                    before = date.AddDays(1);
                    break;
                default: throw new WorkflowException(422, "Điều kiện ngày chưa được hỗ trợ hoặc bị lặp.");
            }
        }
        if (since >= before)
            throw new WorkflowException(422, "Khoảng ngày không hợp lệ.");
        return new DeleteSelection(null, new InsuranceReceiptFilter(gender, since, before));
    }
}

using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

sealed record ReadColumn(string Name, string Type, byte KeyOrder);
sealed record ReadTable(string Name, ReadColumn[] Columns);
sealed record ReadCondition(string Column, string Op, string Value);
sealed record ReadPlan(string Action, string Table, ReadCondition[] Filters);
sealed record ReadResult(string Table, string[] Columns, string?[][] Rows, string[] Filters, int Page, bool HasMore,
    string? TotalCount = null);

sealed partial class InventoryStore
{
    private const int ReadPageSize = 50;

    public async Task<ReadTable[]> ReadSchemaAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var tables = new List<ReadTable>();
        foreach (var name in readableTables)
        {
            await using var command = AgentSql.Procedure(connection, "dbo.AgentReadSchema");
            command.Parameters.Add("@name", SqlDbType.NVarChar, 257).Value = name;
            var columns = new List<ReadColumn>();
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                columns.Add(new ReadColumn(reader.GetString(0), reader.GetString(1), reader.GetByte(2)));
            if (columns.Any(column => column.KeyOrder != 0))
                tables.Add(new ReadTable(name, columns.ToArray()));
        }
        return tables.ToArray();
    }

    public async Task<ReadResult> QueryAsync(ReadPlan plan, int page, CancellationToken ct)
    {
        var table = (await ReadSchemaAsync(ct)).SingleOrDefault(item =>
            item.Name.Equals(plan.Table, StringComparison.OrdinalIgnoreCase));
        if (table is null || plan.Action is not ("read" or "count") || plan.Filters is null || plan.Filters.Length > 8)
            throw new WorkflowException(422, "Bảng hoặc bộ lọc không được hỗ trợ cho tra cứu.");

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = AgentSql.Procedure(connection, "dbo.AgentReadPage");
        command.CommandTimeout = 12;
        using var filters = new DataTable();
        filters.Columns.Add("Ordinal", typeof(int));
        filters.Columns.Add("ColumnName", typeof(string));
        filters.Columns.Add("Op", typeof(string));
        filters.Columns.Add("Value", typeof(string));
        filters.Columns.Add("EndValue", typeof(string));
        filters.Columns.Add("Scale", typeof(byte));
        var labels = new List<string>();
        foreach (var filter in plan.Filters)
        {
            var column = table.Columns.SingleOrDefault(column => column.Name.Equals(filter.Column, StringComparison.OrdinalIgnoreCase));
            if (column is null || filter.Value is null || filter.Value.Length > 256)
                throw new WorkflowException(422, "Bộ lọc chứa cột hoặc giá trị không hợp lệ.");
            var comparison = filter.Op switch
            {
                "eq" => "=", "neq" => "<>", "gte" => ">=", "lte" => "<=", "gt" => ">", "lt" => "<",
                "contains" => "LIKE", "isnull" => "IS NULL", "notnull" => "IS NOT NULL",
                _ => throw new WorkflowException(422, "Phép so sánh chưa được hỗ trợ."),
            };
            var (op, value, endValue, scale) = Normalize(column, filter);
            filters.Rows.Add(filters.Rows.Count, column.Name, op, value, endValue, scale);
            labels.Add($"{column.Name} {comparison}{(filter.Op is "isnull" or "notnull" ? "" : " " + filter.Value)}");
        }

        var names = table.Columns.Select(column => column.Name).ToArray();
        command.Parameters.Add("@name", SqlDbType.NVarChar, 257).Value = table.Name;
        command.Parameters.AddTable("@filters", "dbo.AgentReadFilters", filters);
        command.Parameters.Add("@skip", SqlDbType.BigInt).Value = ((long)page - 1) * ReadPageSize;
        command.Parameters.Add("@take", SqlDbType.Int).Value = ReadPageSize + 1;
        if (plan.Action == "count")
        {
            command.Parameters.Add("@countOnly", SqlDbType.Bit).Value = true;
            var total = (long)(await command.ExecuteScalarAsync(ct))!;
            return new ReadResult(table.Name, [], [], labels.ToArray(), 1, false, total.ToString(CultureInfo.InvariantCulture));
        }
        var rows = new List<string?[]>();
        await using var result = await command.ExecuteReaderAsync(ct);
        while (await result.ReadAsync(ct))
            rows.Add(table.Columns.Select((column, index) => result.IsDBNull(index) ? null :
                column.Type is "numeric" or "decimal" ? result.GetSqlDecimal(index).ToString() :
                FormatCell(result.GetValue(index))).ToArray());
        return new ReadResult(table.Name, names, rows.Take(ReadPageSize).ToArray(), labels.ToArray(), page, rows.Count > ReadPageSize);
    }

    private static (string Op, string? Value, string? EndValue, byte Scale) Normalize(ReadColumn column, ReadCondition filter)
    {
        var op = filter.Op;
        var value = filter.Value;
        if (op is "isnull" or "notnull") return (op, null, null, 0);

        if (column.Type is "varchar" or "nvarchar" or "char" or "nchar" or "text" or "ntext")
            return (op, op == "contains"
                ? "%" + value.Replace("~", "~~").Replace("%", "~%").Replace("_", "~_").Replace("[", "~[") + "%"
                : value, null, 0);

        if (op != "contains" && column.Type is "date" or "datetime" or "datetime2" or "smalldatetime"
            && DateOnly.TryParseExact(value, ["yyyy-MM-dd", "d/M/yyyy"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var day) && day.Year is >= 1900 and < 9999)
        {
            var start = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var end = day.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return op switch
            {
                "eq" => ("range", start, end, 0),
                "neq" => ("outside", start, end, 0),
                "lte" => ("lt", end, null, 0),
                "gt" => ("gte", end, null, 0),
                _ => (op, start, null, 0),
            };
        }

        if (op != "contains" && column.Type is "tinyint" or "smallint" or "int" or "bigint" or "decimal"
            or "numeric" or "money" or "smallmoney" or "float" or "real"
            && decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var number))
        {
            var normalized = number.ToString(CultureInfo.InvariantCulture);
            return (op, normalized, null, (byte)number.Scale);
        }

        if (op is "eq" or "neq" && column.Type == "bit" && value is "0" or "1" or "true" or "false")
            return (op, value is "1" or "true" ? "1" : "0", null, 0);
        if (op is "eq" or "neq" && column.Type == "uniqueidentifier" && Guid.TryParse(value, out var guid))
            return (op, guid.ToString(), null, 0);

        throw new WorkflowException(422, $"Kiểu giá trị chưa được hỗ trợ cho cột {column.Name}.");
    }

    private static string? FormatCell(object value) => value switch
    {
        DBNull => null,
        DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
        byte[] bytes => Convert.ToHexString(bytes),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };
}

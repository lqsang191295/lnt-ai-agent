using Microsoft.Data.SqlClient;

sealed class InventorySources
{
    private readonly Dictionary<string, (SqlConnectionStringBuilder Connection, InventoryStore Store)> sources =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly string[] readableTables;

    public InventorySources(IConfiguration configuration, AgentSqlConnections connections, string actor)
    {
        readableTables = (configuration["AgentReadTables"] ?? "dbo.InventoryLine,dbo.BV_PhieuThuBHYT")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (readableTables.Length == 0 || readableTables.Any(table =>
            !System.Text.RegularExpressions.Regex.IsMatch(table, @"\A[A-Za-z_][A-Za-z0-9_]{0,127}\.[A-Za-z_][A-Za-z0-9_]{0,127}\z")))
            throw new InvalidOperationException("AgentReadTables cần danh sách bảng test theo dạng schema.TenBang.");
        Add("default", connections.Get("Mvp"), actor);
        foreach (var source in connections.TestSources)
            Add(source.Key, source.Value, actor);
    }

    public object Options => sources.Select(source => new { id = source.Key,
        server = source.Value.Connection.DataSource, database = source.Value.Connection.InitialCatalog }).ToArray();

    public bool Contains(string? id) => sources.ContainsKey(id ?? "default");

    public InventoryStore Open(string? id) => sources.TryGetValue(id ?? "default", out var source)
        ? source.Store : throw new WorkflowException(400, "Nguồn SQL Server test không còn trong cấu hình backend.");

    private void Add(string id, string connectionString, string actor)
    {
        var connection = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(connection.InitialCatalog, "LntAgentMvp", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Nguồn SQL test phải trỏ đến cơ sở dữ liệu mẫu LntAgentMvp.");
        sources.Add(id, (connection, new InventoryStore(connection.ConnectionString, actor, readableTables)));
    }
}

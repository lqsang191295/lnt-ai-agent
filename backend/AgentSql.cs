using System.Data;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

static class AgentSql
{
    public static SqlCommand Procedure(SqlConnection connection, string name) =>
        new(name, connection) { CommandType = CommandType.StoredProcedure };

    public static void AddTable(this SqlParameterCollection parameters, string name, string type, DataTable rows)
    {
        var parameter = parameters.Add(name, SqlDbType.Structured);
        parameter.TypeName = type;
        parameter.Value = rows;
    }
}

sealed class AgentSqlConnections
{
    private readonly Dictionary<string, string> entries = new(StringComparer.OrdinalIgnoreCase);

    public AgentSqlConnections(IConfiguration config, string contentRoot)
    {
        ReadFile(contentRoot, "Web.config", optional: false);
        ReadFile(contentRoot, "Web.Local.config", optional: true);
        foreach (var entry in config.GetSection("ConnectionStrings").GetChildren())
            if (!string.IsNullOrWhiteSpace(entry.Value)) entries[entry.Key] = entry.Value;
        foreach (var entry in config.GetSection("SqlTestSources").GetChildren())
            if (!string.IsNullOrWhiteSpace(entry.Value)) entries["SqlTestSources:" + entry.Key] = entry.Value;
    }

    public string Get(string name) => entries.TryGetValue(name, out var value)
        ? value : throw new InvalidOperationException($"Thiếu kết nối SQL {name} trong Web.config.");

    public IEnumerable<KeyValuePair<string, string>> TestSources => entries
        .Where(entry => entry.Key.StartsWith("SqlTestSources:", StringComparison.OrdinalIgnoreCase))
        .Select(entry => new KeyValuePair<string, string>(entry.Key["SqlTestSources:".Length..], entry.Value));

    private void ReadFile(string contentRoot, string fileName, bool optional)
    {
        var path = Path.Combine(contentRoot, fileName);
        if (!File.Exists(path)) path = Path.Combine(AppContext.BaseDirectory, fileName);
        if (optional && !File.Exists(path)) return;
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var connections = XDocument.Load(reader).Element("configuration")?.Element("connectionStrings");
        foreach (var entry in connections?.Elements("add") ?? [])
        {
            var name = (string?)entry.Attribute("name");
            var value = (string?)entry.Attribute("connectionString");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"Mục connectionStrings trong {fileName} thiếu name hoặc connectionString.");
            entries[name] = value;
        }
    }
}

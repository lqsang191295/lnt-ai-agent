using System.Data;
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

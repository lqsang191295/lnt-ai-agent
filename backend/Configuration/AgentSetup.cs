using System.Text.Json;
using System.Text.RegularExpressions;
using System.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;

sealed record KnowledgeNote(string Name, string Text);
sealed record SetupInput(string? Provider, string? Model, string? LocalUrl, string? ApiKey,
    bool CloudConsent, string? Prompt, KnowledgeNote[]? Documents, bool ReviewConfirmed, Guid? Revision,
    string? SqlSource, int? MaxTokens = null, AgentTeam? Team = null);
sealed record ModelProfile(string Provider, string Model, string LocalUrl, string? ApiKey)
{
    public string Id => $"{Provider}|{Model}";
}
sealed record AgentSettings(string Provider, string Model, string LocalUrl, string? ApiKey,
    bool CloudConsent, string Prompt, KnowledgeNote[] Documents, Guid? Revision, string? SqlSource = null,
    ModelProfile[]? SavedModels = null, int MaxTokens = 1024, AgentTeam? Team = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public AgentProfile? AssignedAgent { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public AgentProfile Worker => AssignedAgent ?? throw new WorkflowException(403, "Chưa chọn Agent xử lý.");
    [System.Text.Json.Serialization.JsonIgnore]
    public ModelProfile ActiveModel => new(Provider, Model, LocalUrl, ApiKey);
    [System.Text.Json.Serialization.JsonIgnore]
    public ModelProfile[] Models => [ActiveModel, .. (SavedModels ?? []).Where(model => model.Id != ActiveModel.Id)];

    public AgentSettings WithModel(string? id)
    {
        if (string.IsNullOrEmpty(id)) return this;
        var parts = id.Split('|');
        if (parts.Length != 2 || parts[0] is not ("local" or "openai" or "gemini" or "anthropic") ||
            !IsModelName(parts[1]))
            throw new WorkflowException(422, "Tên model không hợp lệ.");

        var provider = parts[0];
        var profile = Models.FirstOrDefault(profile => profile.Id == id)
            ?? Models.FirstOrDefault(profile => profile.Provider == provider);
        if (provider == "local")
            return this with { Provider = provider, Model = parts[1], LocalUrl = LocalEndpoint(profile?.LocalUrl ?? LocalUrl), ApiKey = null };
        if (profile?.ApiKey is null)
            throw new WorkflowException(422, "Nhà cung cấp này chưa được kết nối API trong Cấu hình.");
        return this with { Provider = provider, Model = parts[1], ApiKey = profile.ApiKey };
    }

    public static bool IsModelName(string model) => Regex.IsMatch(model, @"\A[A-Za-z0-9][A-Za-z0-9._:/-]{0,149}\z");

    public static string LocalEndpoint(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) ||
            endpoint.Host is not ("127.0.0.1" or "localhost" or "[::1]") ||
            endpoint.Scheme is not ("http" or "https") || endpoint.AbsolutePath != "/" ||
            endpoint.Query.Length != 0 || endpoint.UserInfo.Length != 0 || endpoint.Fragment.Length != 0)
            throw new WorkflowException(400, "Nhập địa chỉ gốc của model trên máy này, ví dụ http://127.0.0.1:8091/.");
        return endpoint.AbsoluteUri;
    }
}

sealed class AgentSetup
{
    private readonly object gate = new();
    private static readonly JsonSerializerOptions SettingsJson = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private readonly string connectionString;
    private AgentSettings current;

    public AgentSetup(IConfiguration config, AgentSqlConnections connections, string directory)
    {
        connectionString = connections.Get("Knowledge");
        var value = ReadStored();
        var legacyPath = Path.Combine(directory, "agent-settings");
        var legacy = value ?? (File.Exists(legacyPath) ? File.ReadAllText(legacyPath) : null);
        if (legacy is not null && (value is null || !IsJson(value)))
        {
            var previous = Decode(IsJson(legacy) ? legacy : UnprotectLegacy(legacy, directory));
            if (previous.Revision.HasValue)
                WriteStored(previous, value is null ? null : previous.Revision);
            value = ReadStored();
        }
        current = value is not null ? Decode(value) : new AgentSettings("local", config["Llm:Model"] ?? "lnt-qwen",
                config["Llm:BaseUrl"] ?? "http://127.0.0.1:8091/", null, false,
                "Dùng thuật ngữ nghiệp vụ tiếng Việt. Chỉ đề xuất xóa khi mục tiêu và điều kiện đã rõ.",
                [], null);
        if (current.Team is null)
        {
            current = current with { Team = AgentTeam.Default() };
            if (current.Revision.HasValue) Save(current, current.Revision);
        }
    }

    public AgentSettings Current => Volatile.Read(ref current);

    public AgentSettings RequireReady() => Current is { Revision: not null } settings ? settings
        : throw new WorkflowException(409, "Hoàn tất cấu hình agent trước khi thao tác.");

    public AgentSettings Validate(SetupInput input, bool final)
    {
        var provider = input.Provider;
        var model = input.Model?.Trim();
        if (provider is not ("local" or "openai" or "gemini" or "anthropic") ||
            model is null || !AgentSettings.IsModelName(model) || (provider == "gemini" && model.Contains('/')))
            throw new WorkflowException(400, "Chọn nhà cung cấp và nhập tên model hợp lệ.");

        var previous = Current;
        var maxTokens = input.MaxTokens ?? previous.MaxTokens;
        if (maxTokens is < 64 or > 2048)
            throw new WorkflowException(400, "Max Tokens phải nằm trong khoảng 64 đến 2048.");
        var url = input.LocalUrl?.Trim() ?? previous.LocalUrl;
        if (provider == "local")
            url = AgentSettings.LocalEndpoint(url);
        else
        {
            url = previous.LocalUrl;
        }

        var key = provider == "local" ? null : input.ApiKey?.Trim();
        if (provider != "local")
        {
            if (string.IsNullOrEmpty(key))
                key = previous.Models.FirstOrDefault(saved => saved.Provider == provider && saved.Model == model)?.ApiKey
                    ?? previous.Models.FirstOrDefault(saved => saved.Provider == provider)?.ApiKey;
            if (!input.CloudConsent || key is null || key.Length is < 8 or > 500 ||
                key.Any(c => c is <= ' ' or >= '\u007f'))
                throw new WorkflowException(400, "Nhập API key và xác nhận cho phép gửi nội dung mẫu tới nhà cung cấp.");
        }

        var prompt = input.Prompt ?? "";
        var documents = input.Documents ?? [];
        if (final && string.IsNullOrWhiteSpace(prompt))
            throw new WorkflowException(400, "System prompt không được để trống.");
        if (final && !previous.Revision.HasValue && !input.ReviewConfirmed)
            throw new WorkflowException(400, "Hãy xác nhận quy trình ở bước cuối khi thiết lập lần đầu.");
        if (final && documents.Length > 5)
            throw new WorkflowException(400, "Chỉ được thêm tối đa 5 ghi chú nghiệp vụ.");
        if (final && documents.Any(d => d is null || string.IsNullOrWhiteSpace(d.Name) ||
                d.Name.Length > 120 || string.IsNullOrWhiteSpace(d.Text)))
            throw new WorkflowException(400, "Mỗi ghi chú cần có nội dung và tên dài từ 1 đến 120 ký tự.");
        if (final && documents.Sum(d => d.Text.Length) > 3000)
            throw new WorkflowException(400, "Tổng nội dung ghi chú nghiệp vụ vượt quá 3.000 ký tự.");

        var team = input.Team ?? previous.Team ?? AgentTeam.Default();
        var settings = new AgentSettings(provider, model, url, key, input.CloudConsent, prompt, documents,
            previous.Revision, input.SqlSource ?? "default", previous.Revision.HasValue ? previous.Models : [], maxTokens, team);
        if (final) team.Validate(settings);
        return settings;
    }

    public void Save(AgentSettings settings, Guid? expectedRevision)
    {
        lock (gate)
        {
            if (Current.Revision != expectedRevision)
                throw new WorkflowException(409, "Cấu hình vừa thay đổi. Hãy tải lại trang.");
            settings = settings with { Revision = Guid.NewGuid() };
            if (!WriteStored(settings, expectedRevision))
            {
                if (ReadStored() is { } stored) Volatile.Write(ref current, Decode(stored));
                throw new WorkflowException(409, "Cấu hình vừa thay đổi. Hãy tải lại trang.");
            }
            Volatile.Write(ref current, settings);
        }
    }

    private static bool IsJson(string value) => value.TrimStart().StartsWith('{');

    private static AgentSettings Decode(string value) =>
        JsonSerializer.Deserialize<AgentSettings>(value) ?? throw new JsonException("Cấu hình agent trống.");

    private static string UnprotectLegacy(string value, string directory)
    {
        var keys = new DirectoryInfo(Path.Combine(directory, "keys"));
        var provider = DataProtectionProvider.Create(keys, options => options.SetApplicationName("LntAgentMvp"));
        return provider.CreateProtector("LntAgent.Settings.v1").Unprotect(value);
    }

    private string? ReadStored()
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = AgentSql.Procedure(connection, "dbo.AgentConfigurationGet");
        return command.ExecuteScalar() as string;
    }

    private bool WriteStored(AgentSettings settings, Guid? expected)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = AgentSql.Procedure(connection, "dbo.AgentConfigurationSave");
        command.Parameters.Add("@expected", SqlDbType.UniqueIdentifier).Value = (object?)expected ?? DBNull.Value;
        command.Parameters.Add("@revision", SqlDbType.UniqueIdentifier).Value = settings.Revision!.Value;
        command.Parameters.Add("@settingsJson", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(settings, SettingsJson);
        return command.ExecuteScalar() is 1;
    }
}

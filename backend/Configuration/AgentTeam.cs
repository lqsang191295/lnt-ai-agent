using System.Text.RegularExpressions;

sealed record AgentProfile(string Id, string Name, string Description, string Prompt, string? ModelId,
    bool Enabled, string[] Tools, string Rag, Guid[] DocumentIds)
{
    public void RequireTool(string tool)
    {
        if (!Enabled || !Tools.Contains(tool))
            throw new WorkflowException(403, $"Agent {Name} không được phép dùng công cụ này.");
    }
}

sealed record AgentTeam(string RouterPrompt, string? RouterModelId, AgentProfile[] Agents, bool AllowCloud = false)
{
    public static readonly string[] SupportedTools = ["read_test_table", "count_rows", "preview_inventory_receipt"];

    public static AgentTeam Default() => new(
        "Chọn một trợ lý phù hợp nhất theo mục đích câu hỏi và mô tả nhiệm vụ. Phân biệt hỏi quy định với yêu cầu thao tác thực tế. Nếu yêu cầu mơ hồ hoặc không có trợ lý phù hợp, chọn clarify.",
        null,
        [
            new("chat", "Chat", "Trò chuyện, giới thiệu bản thân, giải thích và trả lời câu hỏi chung.",
                "", null, true, [], "none", []),
            new("policy", "Quy trình", "Hỏi tài liệu, quy định, thủ tục, điều kiện và hướng dẫn nghiệp vụ nội bộ bệnh viện.",
                "Căn cứ vào quy trình được cung cấp và trích dẫn nguồn.", null, true, [], "all", []),
            new("data", "Dữ liệu", "Yêu cầu tra cứu, liệt kê, đếm hoặc đề xuất xóa dữ liệu thực tế trên SQL Server, bao gồm tra mã phiếu.",
                "Đối chiếu quy trình trước khi chọn công cụ dữ liệu.", null, true, [.. SupportedTools], "all", [])
        ]);

    public void Validate(AgentSettings settings)
    {
        if (string.IsNullOrWhiteSpace(RouterPrompt) || Agents is not { Length: > 0 } ||
            Agents.Any(a => a is null) || !Agents.Any(a => a.Enabled))
            throw new WorkflowException(400, "Nhập prompt cho Router và bật ít nhất một Agent.");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "clarify" };
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "clarify" };
        CheckModel(settings, RouterModelId);
        foreach (var a in Agents)
        {
            if (a.Id is null || !Regex.IsMatch(a.Id, @"\A[a-zA-Z0-9_-]{1,64}\z") || !ids.Add(a.Id) ||
                string.IsNullOrWhiteSpace(a.Name) || !names.Add(a.Name.Trim()) || string.IsNullOrWhiteSpace(a.Description) || a.Prompt is null)
                throw new WorkflowException(400, "Mỗi Agent cần có tên riêng, mã riêng và mô tả nhiệm vụ.");
            if (a.Tools is null || a.Tools.Except(SupportedTools).Any() || a.DocumentIds is null ||
                a.Rag is not ("none" or "all" or "selected") || (a.Rag == "selected" && a.DocumentIds.Length == 0))
                throw new WorkflowException(400, $"Kiểm tra công cụ và tài liệu đã chọn cho {a.Name}.");
            if (a.Tools.Length > 0 && a.Rag == "none")
                throw new WorkflowException(400, $"Agent {a.Name} dùng SQL phải có nguồn quy trình để đối chiếu.");
            if (!a.Enabled) continue;
            CheckModel(settings, a.ModelId);
            if (a.Tools.Length == 0 && a.Rag != "none" && !string.IsNullOrEmpty(a.ModelId) &&
                !a.ModelId.StartsWith("local|", StringComparison.Ordinal))
                throw new WorkflowException(400, $"Agent {a.Name} chuyên tra tài liệu nội bộ cần model Local.");
        }
    }

    private void CheckModel(AgentSettings settings, string? id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (settings.WithModel(id).Provider != "local" && !AllowCloud)
            throw new WorkflowException(400, "Hãy xác nhận việc tự động gửi yêu cầu tới model online đã chỉ định.");
    }

    public AgentSettings SelectModel(AgentSettings settings, string? pinned, string? selected)
    {
        CheckModel(settings, pinned);
        return settings.WithModel(string.IsNullOrEmpty(pinned) ? selected : pinned);
    }

    public AgentSettings ForAgent(AgentSettings settings, AgentProfile agent, string? selected)
    {
        var model = SelectModel(settings, agent.ModelId, selected);
        return model with
        {
            Prompt = string.IsNullOrWhiteSpace(agent.Prompt) ? settings.Prompt : $"{settings.Prompt}\n\n{agent.Prompt}",
            AssignedAgent = agent,
        };
    }
}

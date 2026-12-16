sealed record ActivityEntry(DateTimeOffset At, string Text, string Status);

sealed class AgentActivity
{
    private readonly Queue<ActivityEntry> entries = new();

    public void Add(string text, string status = "running")
    {
        lock (entries)
        {
            if (entries.Count == 30)
                entries.Dequeue();
            entries.Enqueue(new ActivityEntry(DateTimeOffset.UtcNow, text, status));
        }
    }

    public ActivityEntry[] Recent()
    {
        lock (entries)
            return entries.Reverse().ToArray();
    }
}

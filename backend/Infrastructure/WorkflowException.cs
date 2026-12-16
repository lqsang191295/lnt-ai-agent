sealed class WorkflowException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

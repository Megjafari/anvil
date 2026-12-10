namespace Anvil.Api.Sessions;

public sealed record PushRequest(string? Message)
{
    public const int MessageMaxLength = 2000;

    public bool IsValid => !string.IsNullOrWhiteSpace(Message) && Message.Length <= MessageMaxLength;
}

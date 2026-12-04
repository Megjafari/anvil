using System.Diagnostics.CodeAnalysis;

namespace Anvil.Runner.Sessions;

public readonly record struct SessionId
{
    private SessionId(Guid value) => Value = value;

    public Guid Value { get; }

    public static SessionId From(Guid value) =>
        value == Guid.Empty
            ? throw new ArgumentException("A session id cannot be empty.", nameof(value))
            : new SessionId(value);

    public static bool TryParse(string? text, [NotNullWhen(true)] out SessionId sessionId)
    {
        if (Guid.TryParse(text, out var value) && value != Guid.Empty)
        {
            sessionId = new SessionId(value);
            return true;
        }

        sessionId = default;
        return false;
    }

    public override string ToString() => Value.ToString("N");
}

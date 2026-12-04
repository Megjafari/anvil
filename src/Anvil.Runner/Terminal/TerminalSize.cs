namespace Anvil.Runner.Terminal;

public readonly record struct TerminalSize
{
    public const int MaximumDimension = 1000;

    private TerminalSize(int columns, int rows)
    {
        Columns = columns;
        Rows = rows;
    }

    public int Columns { get; }

    public int Rows { get; }

    public static bool TryCreate(int columns, int rows, out TerminalSize size)
    {
        if (IsValidDimension(columns) && IsValidDimension(rows))
        {
            size = new TerminalSize(columns, rows);
            return true;
        }

        size = default;
        return false;
    }

    private static bool IsValidDimension(int value) => value is > 0 and <= MaximumDimension;
}

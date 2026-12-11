namespace Anvil.Runner.Ports;

internal static class PortCommand
{
    public const int Lowest = 1;
    public const int Highest = 65535;

    // Every agent image has Node. "localhost" lets Node try IPv4 and IPv6, since dev servers bind either.
    private const string Script =
        "const s=require('net').connect(+process.argv[1],'localhost');"
        + "s.on('error',()=>process.exit(1));"
        + "s.on('close',()=>process.exit(0));"
        + "process.stdin.on('end',()=>s.destroy());"
        + "process.stdin.pipe(s);"
        + "s.pipe(process.stdout);";

    public static bool IsValid(int port) => port is >= Lowest and <= Highest;

    public static List<string> For(int port) =>
        ["node", "-e", Script, port.ToString(System.Globalization.CultureInfo.InvariantCulture)];
}

using System.Diagnostics;

namespace Anvil.Runner.Tests.Sessions;

// A git repository on this machine that runs the agent image's anvil-checkpoint, so the script and the runner's reading
// of its output are tested together without a container.
internal sealed class ScriptWorkspace : IDisposable
{
    private readonly string _bin = Directory.CreateTempSubdirectory("anvil-bin-").FullName;

    public ScriptWorkspace()
    {
        File.CreateSymbolicLink(Path.Combine(_bin, "anvil-checkpoint"), Path.Combine(RepositoryRoot(), "agent", "checkpoint.sh"));
        Git("init", "-q", "-b", "main");
        Write(".gitignore", "node_modules\n");
        Write("a.txt", "a\n");
        Git("add", "-A");
        Git("commit", "-q", "-m", "base");
    }

    public string Root { get; } = Directory.CreateTempSubdirectory("anvil-workspace-").FullName;

    public void Write(string path, string text)
    {
        var full = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    public string? Read(string path)
    {
        var full = Path.Combine(Root, path);
        return File.Exists(full) ? File.ReadAllText(full) : null;
    }

    public string Git(params string[] arguments) => Run(["git", .. arguments]);

    // Runs a command the way a session would, with anvil-checkpoint on the path.
    public string Run(IList<string> command, string? input = null)
    {
        var start = new ProcessStartInfo(command[0])
        {
            WorkingDirectory = Root,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in command.Skip(1))
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["ANVIL_WORKSPACE"] = Root;
        start.Environment["PATH"] = $"{_bin}:{Environment.GetEnvironmentVariable("PATH")}";
        foreach (var variable in new[] { "AUTHOR", "COMMITTER" })
        {
            start.Environment[$"GIT_{variable}_NAME"] = "Test";
            start.Environment[$"GIT_{variable}_EMAIL"] = "test@example.com";
        }

        using var process = Process.Start(start)!;
        process.StandardInput.Write(input ?? string.Empty);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : throw new InvalidOperationException($"{string.Join(' ', command)} failed: {error}");
    }

    public void Dispose()
    {
        Directory.Delete(Root, recursive: true);
        Directory.Delete(_bin, recursive: true);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Anvil.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}

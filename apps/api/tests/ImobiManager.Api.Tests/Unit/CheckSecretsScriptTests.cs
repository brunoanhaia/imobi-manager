using System.Diagnostics;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class CheckSecretsScriptTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "scripts", "check-secrets.sh")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    private static (int ExitCode, string Stdout, string Stderr) Run(string content)
    {
        var root = RepoRoot();
        var temp = Path.Combine(Path.GetTempPath(), $"check-secrets-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(temp, "scripts"));
        File.Copy(Path.Combine(root, "scripts", "check-secrets.sh"), Path.Combine(temp, "scripts", "check-secrets.sh"));
        File.WriteAllText(Path.Combine(temp, "sample.json"), content);
        try
        {
            RunProcess("git", temp, "init", "-q");
            RunProcess("git", temp, "add", "sample.json", "scripts/check-secrets.sh");
            var result = RunProcess("bash", temp, "scripts/check-secrets.sh");
            return result;
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static (int ExitCode, string Stdout, string Stderr) RunProcess(string file, string cwd, params string[] args)
    {
        var psi = new ProcessStartInfo(file)
        {
            WorkingDirectory = cwd,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, stdout, stderr);
    }

    [Fact]
    public void Reports_real_password_even_when_another_field_has_a_placeholder()
    {
        var pwd = string.Concat("Pass", "word", "=", "sup3r-secret");
        var result = Run(
            "{\"Database\":\"Host=db;" + pwd + ";Username=demo\",\"Other\":\"Password=***\"}");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("sample.json", result.Stderr);
    }

    [Fact]
    public void Exempts_placeholder_password_values()
    {
        var result = Run("{\"Database\":\"Host=db;" + string.Concat("Pass", "word", "=", "***") + ";Username=demo\"}");

        Assert.Equal(0, result.ExitCode);
    }
}

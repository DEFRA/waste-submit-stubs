using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WasteSubmitStubs.Test;

public class StartupTests
{
    [Theory]
    [InlineData("--AzureAdB2c:TokenTimeoutMs=not-a-number", "TokenTimeoutMs")]
    [InlineData("--urls=nonsense://x", "nonsense://x")]
    public async Task AStubThatCannotStart_SaysWhyAndExitsWithCode1(string argument, string problem)
    {
        // A real process, as the crash handler doesn't run under WebApplicationFactory. An unhandled crash exits with
        // another code here, and in a container never exits.
        var dotnet = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", "dotnet");
        var start = new ProcessStartInfo(dotnet) { RedirectStandardError = true, RedirectStandardOutput = true, WorkingDirectory = AppContext.BaseDirectory };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "WasteSubmitStubs.dll"));
        start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = await process.StandardError.ReadToEndAsync(timeout.Token);
            await output;
            await process.WaitForExitAsync(timeout.Token);

            Assert.Contains(problem, error);
            Assert.Equal(1, process.ExitCode);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }
    }
}

using System.Reflection;
using Xunit.Runners;

namespace LowAgeTests;

/// <summary>
/// Lets this test assembly run inside a live Godot process (needed by tests that touch Godot native APIs, e.g.
/// instantiating nodes or calling <c>GD.Print</c>). Invoked by <c>RiderTestRunner/NetCoreRunner</c> through
/// <c>AppDomain.ExecuteAssembly</c>; see <c>docs/claude/testing.md</c> for the command line.
/// Tests run sequentially because Godot APIs are not safe to call from many threads at once.
/// Arguments: optional substrings; only tests whose display name contains one of them are run.
/// </summary>
public static class GodotTestEntryPoint
{
    public static int Main(string[] args)
    {
        var assemblyPath = Assembly.GetExecutingAssembly().Location;
        var filters = args.Where(a => string.IsNullOrWhiteSpace(a) is false).ToArray();
        var gate = new object();
        var finished = new ManualResetEventSlim(false);
        int passed = 0, failed = 0, skipped = 0;

        using var runner = AssemblyRunner.WithoutAppDomain(assemblyPath);

        if (filters.Length > 0)
            runner.TestCaseFilter = testCase => filters.Any(f => testCase.DisplayName.Contains(f));

        runner.OnTestPassed = _ => Interlocked.Increment(ref passed);
        runner.OnTestSkipped = info =>
        {
            Interlocked.Increment(ref skipped);
            lock (gate) Console.WriteLine($"[SKIP] {info.TestDisplayName}: {info.SkipReason}");
        };
        runner.OnTestFailed = info =>
        {
            Interlocked.Increment(ref failed);
            lock (gate)
            {
                Console.WriteLine($"[FAIL] {info.TestDisplayName}");
                Console.WriteLine($"       {info.ExceptionType}: {info.ExceptionMessage}");
                Console.WriteLine(info.ExceptionStackTrace);
            }
        };
        runner.OnErrorMessage = info =>
        {
            Interlocked.Increment(ref failed);
            lock (gate) Console.WriteLine($"[ERROR] {info.ExceptionType}: {info.ExceptionMessage}");
        };
        runner.OnExecutionComplete = _ => finished.Set();

        runner.Start(parallel: false, maxParallelThreads: 1);
        finished.Wait();

        while (runner.Status != AssemblyRunnerStatus.Idle)
            Thread.Sleep(50);

        Console.WriteLine($"GODOT TEST RESULT: passed {passed}, failed {failed}, skipped {skipped}");
        return failed == 0 ? 0 : 1;
    }
}

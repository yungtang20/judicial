using System.Diagnostics;
using System.Text.Json;

namespace Judicial3.UiHarness;

internal static class NetworkMonitorSelfTest
{
    public static int Run()
    {
        using var monitor = new ExternalNetworkMonitor(Process.GetCurrentProcess().Id);
        Thread.Sleep(2500);
        ExternalNetworkObservation observation = monitor.StopAsync().GetAwaiter().GetResult();
        Console.WriteLine(JsonSerializer.Serialize(observation));
        return observation.SampleCount > 0 && observation.SampleErrors == 0 ? 0 : 1;
    }
}

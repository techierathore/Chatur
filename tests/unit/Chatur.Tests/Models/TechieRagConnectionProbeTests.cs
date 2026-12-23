using System.Net;
using System.Net.Sockets;
using Chatur.Core.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Chatur.Tests.Models;

/// <summary>Tests for <see cref="TechieRagConnectionProbe"/> against a loopback server.</summary>
public sealed class TechieRagConnectionProbeTests
{
    /// <summary>
    /// When a local server is tested, then it has answered if it lists its models, whatever those are, and no
    /// prompt is sent to a model name Chatur assumed (REQ-UI-019, REQ-FN-015).
    /// </summary>
    [Fact]
    public async Task ALocalServerAnswersWithItsModelList()
    {
        var vPort = FreePort();
        using var vListener = new HttpListener();
        vListener.Prefixes.Add($"http://127.0.0.1:{vPort}/");
        vListener.Start();
        var vServed = Task.Run(async () =>
        {
            var vContext = await vListener.GetContextAsync();
            var vBytes = """{"data":[{"id":"qwen3-30b"}]}"""u8.ToArray();
            vContext.Response.ContentType = "application/json";
            await vContext.Response.OutputStream.WriteAsync(vBytes);
            vContext.Response.Close();
            return vContext.Request.HttpMethod + " " + vContext.Request.Url!.AbsolutePath;
        });

        var vResult = await new TechieRagConnectionProbe(NullLogger<TechieRagConnectionProbe>.Instance)
            .ProbeAsync("Ollama", $"http://127.0.0.1:{vPort}", null);

        Assert.True(vResult.Succeeded, vResult.Message);
        Assert.Equal(new[] { "qwen3-30b" }, vResult.Models);
        Assert.Equal("GET /v1/models", await vServed);
    }

    /// <summary>When nothing listens at a local server's address, then the test fails with a message (REQ-UI-019).</summary>
    [Fact]
    public async Task ADeadLocalServerFailsWithAMessage()
    {
        var vResult = await new TechieRagConnectionProbe(NullLogger<TechieRagConnectionProbe>.Instance)
            .ProbeAsync("Ollama", $"http://127.0.0.1:{FreePort()}", null);

        Assert.False(vResult.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(vResult.Message));
    }

    private static int FreePort()
    {
        var vProbe = new TcpListener(IPAddress.Loopback, 0);
        vProbe.Start();
        var vPort = ((IPEndPoint)vProbe.LocalEndpoint).Port;
        vProbe.Stop();
        return vPort;
    }
}

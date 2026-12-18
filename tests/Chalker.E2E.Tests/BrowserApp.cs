using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Chalker.E2E.Tests;

/// <summary>
/// The application of the integration tests, listening on a real loopback port so that a browser can
/// reach it. It serves HTTPS with a throwaway certificate, as the application requires for its cookies; the
/// browser is started to accept it.
/// </summary>
public sealed class BrowserApp : ChalkerFactory
{
    public BrowserApp(PostgresServer postgres)
        : base(postgres)
    {
        Port = FreePort();
        Settings["Chalker:PublicUrl"] = Url.ToString();
        UseKestrel();
    }

    public int Port { get; }

    public Uri Url => new($"https://localhost:{Port}");

    /// <summary>When true, every connection is cut before an answer, as when the server cannot be reached.</summary>
    public bool Unreachable { get; set; }

    /// <summary>Every request waits for it before it is handled.</summary>
    public Task Answering { get; set; } = Task.CompletedTask;

    /// <summary>When true, a post is handled and its answer lost on the way back.</summary>
    public bool LosingAnswers { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            // Program.cs listens on the fixed ports of the container. Drop that, keep Kestrel's own set-up.
            foreach (var fixedPorts in services
                .Where(d => d.ServiceType == typeof(IConfigureOptions<KestrelServerOptions>) && d.ImplementationInstance is not null)
                .ToList())
            {
                services.Remove(fixedPorts);
            }

            services.Configure<KestrelServerOptions>(o => o.ListenLocalhost(Port, listen => listen.UseHttps(Certificate())));
            services.AddSingleton<IStartupFilter>(new CutFilter(this));
        });
    }

    private static X509Certificate2 Certificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class CutFilter(BrowserApp app) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => pipeline =>
        {
            pipeline.Use(async (context, nextMiddleware) =>
            {
                if (app.Unreachable)
                {
                    context.Abort();
                    return;
                }

                await app.Answering;
                await nextMiddleware(context);
                if (app.LosingAnswers && HttpMethods.IsPost(context.Request.Method))
                {
                    context.Abort();
                }
            });
            next(pipeline);
        };
    }
}

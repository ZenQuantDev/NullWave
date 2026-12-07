using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.DevControl;
using NullWave.Services.Security;
using Xunit;

namespace NullWave.Tests;

/// <summary>Phase 2 (D7): one proxy setting for app HTTP and yt-dlp.</summary>
[Collection("ProxyCredentials")] // ProxyCredentials.SetLookup is static
public class ProxyTests : IDisposable
{
    private const string FakePass = "fakepass";
    private static readonly Uri Remote = new("https://api.example.com/x");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nw-proxy-" + Guid.NewGuid().ToString("N"));

    public ProxyTests() => Directory.CreateDirectory(_dir);
    public void Dispose()
    {
        ProxyCredentials.SetLookup(null);
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static AppProxy For(Preferences p, IWebProxy? system = null) => new(() => p, system ?? new WebProxy());

    [Fact]
    public void Off_is_direct_even_when_the_system_has_a_proxy()
    {
        var proxy = For(new Preferences { ProxyMode = "Off" }, new WebProxy("http://10.9.9.9:3128"));
        Assert.Null(proxy.GetProxy(Remote));
        Assert.True(proxy.IsBypassed(Remote));
        Assert.Null(proxy.Credentials);
    }

    [Fact]
    public void System_follows_the_os_proxy_and_its_bypass()
    {
        var system = new WebProxy("http://10.9.9.9:3128", false, ["internal\\.example\\.com"]);
        var proxy = For(new Preferences(), system); // default mode is System
        Assert.Equal(ProxyMode.System, AppProxy.ModeOf(new Preferences()));
        Assert.Equal(new Uri("http://10.9.9.9:3128"), proxy.GetProxy(Remote));
        Assert.Null(proxy.GetProxy(new Uri("https://internal.example.com/")));
        Assert.Null(For(new Preferences()).GetProxy(Remote)); // no system proxy: direct
    }

    [Fact]
    public void Custom_applies_address_credentials_and_bypass_and_never_proxies_loopback()
    {
        ProxyCredentials.SetLookup(name => name == "Proxy:ProxyUrl" ? FakePass : null);
        var p = new Preferences { ProxyMode = "Custom", ProxyUrl = "socks5h://bob@10.0.0.2:1080", ProxyBypass = "localhost;127.0.0.1;::1, *.lan.example ;music.example" };
        var proxy = For(p);

        Assert.Equal("socks5h://10.0.0.2:1080", proxy.GetProxy(Remote)!.GetLeftPart(UriPartial.Authority));
        var cred = proxy.Credentials!.GetCredential(Remote, "Basic")!;
        Assert.Equal(("bob", FakePass), (cred.UserName, cred.Password));
        Assert.Null(proxy.GetProxy(new Uri("http://nas.lan.example/")));
        Assert.Null(proxy.GetProxy(new Uri("https://cdn.music.example/")));
        Assert.Null(proxy.GetProxy(new Uri("http://127.0.0.1:11434/api")));
        Assert.Null(proxy.GetProxy(new Uri("http://[::1]:1234/v1")));

        p.ProxyBypass = string.Empty; // loopback stays direct without a list
        Assert.Null(proxy.GetProxy(new Uri("http://localhost:11434/")));
        Assert.NotNull(proxy.GetProxy(new Uri("https://cdn.music.example/")));
    }

    [Theory]
    [InlineData("http://h:8080", true)]
    [InlineData("https://h:443", true)]
    [InlineData("socks4://h:1080", true)]
    [InlineData("socks4a://h:1080", true)]
    [InlineData("socks5://user@h:1080", true)]
    [InlineData("socks5h://h:1080", true)]
    [InlineData("", true)]
    [InlineData("ftp://h:21", false)]
    [InlineData("socks5://h", false)]
    [InlineData("http://h:8080/path", false)]
    [InlineData("h:8080", false)]
    public void Validate_accepts_only_schemes_dotnet_and_ytdlp_both_support(string url, bool ok)
    {
        Assert.Equal(ok, AppProxy.Validate(url) == null);
        if (url.StartsWith("ftp")) Assert.Contains("not supported", AppProxy.Validate(url));
    }

    [Fact]
    public void Unsupported_custom_url_is_never_used()
    {
        var p = new Preferences { ProxyMode = "Custom", ProxyUrl = "ftp://h:21" };
        Assert.Null(For(p).GetProxy(Remote));
        Assert.Equal(string.Empty, AppProxy.ForYtDlp(p)); // yt-dlp goes direct too, not to the OS proxy
    }

    // ---- migration ----

    private KeyStoreService SecureStore()
    {
        var key = new byte[32];
        return new(Path.Combine(_dir, "keys.enc"), key, new AesGcmProtector(2, "os", key));
    }

    [Fact]
    public void Legacy_ytdlp_proxy_becomes_the_custom_proxy_with_its_keystore_password()
    {
        var prefsPath = Path.Combine(_dir, "prefs.json");
        File.WriteAllText(prefsPath, JsonSerializer.Serialize(new Preferences { YtDlpProxy = "http://user@10.0.0.2:8080", YtDlpGeoProxy = "http://geo:1" }));
        var keys = SecureStore();
        keys.SaveKey("Proxy:YtDlpProxy", FakePass);
        using var prefs = new PreferencesService(prefsPath);

        Assert.Equal(ProxyMode.Custom, AppProxy.ModeOf(prefs.Current));
        Assert.Equal("http://user@10.0.0.2:8080", prefs.Current.ProxyUrl);
        Assert.Equal(string.Empty, prefs.Current.YtDlpProxy);
        Assert.Equal("http://geo:1", prefs.Current.YtDlpGeoProxy); // geo proxy stays its own field

        ProxyCredentials.Initialize(keys, prefs);
        Assert.Equal(FakePass, keys.GetKey("Proxy:ProxyUrl"));
        Assert.Null(keys.GetKey("Proxy:YtDlpProxy"));
        Assert.Equal("http://user:" + FakePass + "@10.0.0.2:8080", AppProxy.ForYtDlp(prefs.Current));
        Assert.DoesNotContain(FakePass, File.ReadAllText(prefsPath));
    }

    [Fact]
    public void Migration_keeps_an_existing_unified_proxy_and_adds_http_to_a_bare_host()
    {
        var kept = new Preferences { ProxyMode = "Off", ProxyUrl = "http://a:1", YtDlpProxy = "http://b:2" };
        PreferencesService.MigrateLegacyProxy(kept);
        Assert.Equal(("Off", "http://a:1", ""), (kept.ProxyMode, kept.ProxyUrl, kept.YtDlpProxy));

        var bare = new Preferences { YtDlpProxy = "proxy.lan:3128" };
        PreferencesService.MigrateLegacyProxy(bare);
        Assert.Equal(("Custom", "http://proxy.lan:3128"), (bare.ProxyMode, bare.ProxyUrl));
    }

    // ---- yt-dlp ----

    private static List<string> YtDlp(Preferences p, out Dictionary<string, string>? env)
    {
        var args = new List<string>();
        env = YtDlpArgs.AppendNetworkArgs(args, p);
        return args;
    }

    [Fact]
    public void Ytdlp_gets_an_empty_proxy_when_off_so_env_proxies_are_ignored_too()
    {
        var args = YtDlp(new Preferences { ProxyMode = "Off" }, out var env);
        Assert.Null(env);
        Assert.Equal(string.Empty, args[args.IndexOf("--proxy") + 1]);
    }

    [Fact]
    public void Ytdlp_gets_the_custom_proxy_on_the_command_line_or_in_env_when_it_has_a_password()
    {
        var args = YtDlp(new Preferences { ProxyMode = "Custom", ProxyUrl = "socks5h://10.0.0.2:1080" }, out var env);
        Assert.Null(env);
        Assert.Equal("socks5h://10.0.0.2:1080", args[args.IndexOf("--proxy") + 1]);

        ProxyCredentials.SetLookup(name => name == "Proxy:ProxyUrl" ? FakePass : null);
        args = YtDlp(new Preferences { ProxyMode = "Custom", ProxyUrl = "http://u@10.0.0.2:8080" }, out env);
        Assert.DoesNotContain("--proxy", args);
        Assert.DoesNotContain(args, a => a.Contains(FakePass));
        Assert.Equal("http://u:" + FakePass + "@10.0.0.2:8080", env!["HTTPS_PROXY"]);
    }

    [Fact]
    public void Ytdlp_in_system_mode_gets_the_detected_system_proxy_on_windows_only()
    {
        var p = new Preferences { ProxyMode = "System" };
        Assert.Null(AppProxy.ForYtDlp(p, new WebProxy())); // no system proxy: yt-dlp keeps its own defaults
        var detected = AppProxy.ForYtDlp(p, new WebProxy("http://10.9.9.9:3128"));
        Assert.Equal(OperatingSystem.IsWindows() ? "http://10.9.9.9:3128" : null, detected);
    }

    [Fact]
    public void Ytdlp_self_update_uses_the_proxy()
    {
        var args = DependencyUpdateService.SelfUpdateArgs(new Preferences { ProxyMode = "Off" }, out var env);
        Assert.Equal("-U", args[0]);
        Assert.Equal(string.Empty, args[Array.IndexOf(args, "--proxy") + 1]);
        Assert.Null(env);

        args = DependencyUpdateService.SelfUpdateArgs(new Preferences { ProxyMode = "Custom", ProxyUrl = "http://10.0.0.2:8080" }, out _);
        Assert.Equal("http://10.0.0.2:8080", args[Array.IndexOf(args, "--proxy") + 1]);
    }

    // ---- live handler ----

    /// <summary>One HttpClient made before the change follows Custom -> Off; the fake proxy sees the credentials after a 407.</summary>
    [Fact]
    public async Task An_existing_handler_follows_a_settings_change()
    {
        ProxyCredentials.SetLookup(name => name == "Proxy:ProxyUrl" ? FakePass : null);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var p = new Preferences { ProxyMode = "Custom", ProxyUrl = $"http://bob@127.0.0.1:{port}" };
            using var http = new HttpClient(new SocketsHttpHandler { Proxy = For(p), UseProxy = true }) { Timeout = TimeSpan.FromSeconds(10) };

            var send = http.GetAsync("http://nullwave-test.invalid/ping");
            var first = await ServeOnce(listener, "407 Proxy Authentication Required", "Proxy-Authenticate: Basic realm=\"t\"\r\n");
            var second = await ServeOnce(listener, "200 OK", "");
            var response = await send;

            Assert.StartsWith("GET http://nullwave-test.invalid/ping", first);
            Assert.Contains("Proxy-Authorization: Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("bob:" + FakePass)), second);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            p.ProxyMode = "Off";
            await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("http://nullwave-test.invalid/ping"));
            Assert.False(listener.Pending());
        }
        finally
        {
            listener.Stop();
        }
    }

    private static async Task<string> ServeOnce(TcpListener listener, string status, string headers)
    {
        using var client = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var stream = client.GetStream();
        var buffer = new byte[8192];
        var text = new StringBuilder();
        while (!text.ToString().Contains("\r\n\r\n"))
        {
            var n = await stream.ReadAsync(buffer).AsTask().WaitAsync(TimeSpan.FromSeconds(10));
            if (n == 0) break;
            text.Append(Encoding.ASCII.GetString(buffer, 0, n));
        }
        var reply = $"HTTP/1.1 {status}\r\n{headers}Content-Length: 0\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(reply));
        return text.ToString();
    }

    // ---- redaction ----

    [Fact]
    public void Proxy_url_and_password_stay_secret_but_the_mode_is_visible()
    {
        Assert.True(DevControlCommands.IsSecretSetting("ProxyUrl"));
        Assert.True(DevControlCommands.IsSecretSetting("ProxyPassword"));
        Assert.True(DevControlCommands.IsSecretSetting("ProxyBypass"));
        Assert.False(DevControlCommands.IsSecretSetting("ProxyMode"));
        var json = NullWave.Helpers.Diagnostics.DiagnosticsRedactor.RedactPreferencesJson(
            "{\"ProxyMode\":\"Custom\",\"ProxyUrl\":\"http://u:" + FakePass + "@h:1\"}");
        Assert.DoesNotContain(FakePass, json);
        Assert.Contains("Custom", json);
    }
}

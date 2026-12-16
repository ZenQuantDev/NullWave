using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

public class UrlGuardTests
{
    [Theory]
    [InlineData("https://i.ytimg.com/vi/x/hq.jpg")]
    [InlineData("http://example.com/a.png")]
    [InlineData("https://8.8.8.8/a")]
    [InlineData("https://172.15.0.1/a")]   // just below 172.16/12
    [InlineData("https://172.32.0.1/a")]   // just above
    [InlineData("https://100.63.0.1/a")]   // just below carrier-grade NAT
    [InlineData("https://[2606:4700::1111]/a")]
    public void Public_addresses_pass(string url) => Assert.True(UrlGuard.IsPublicHttp(url));

    [Theory]
    [InlineData("http://localhost/a")]
    [InlineData("http://LOCALHOST:8080/a")]
    [InlineData("http://printer.local/a")]
    [InlineData("http://127.0.0.1/a")]
    [InlineData("http://127.1/a")]
    [InlineData("http://0.0.0.0/a")]
    [InlineData("http://10.1.2.3/a")]
    [InlineData("http://172.16.0.1/a")]
    [InlineData("http://172.31.255.255/a")]
    [InlineData("http://192.168.0.1/a")]
    [InlineData("http://169.254.169.254/latest/meta-data")] // cloud metadata
    [InlineData("http://100.64.0.1/a")]
    [InlineData("http://[::1]/a")]
    [InlineData("http://[fe80::1]/a")]
    [InlineData("http://[fd00::1]/a")]
    [InlineData("http://[::ffff:192.168.1.1]/a")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("ftp://example.com/a")]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    [InlineData("")]
    [InlineData(null)]
    public void Private_odd_or_non_http_addresses_are_refused(string? url) => Assert.False(UrlGuard.IsPublicHttp(url));
}

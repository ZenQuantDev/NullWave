using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class NotificationRouterTests
{
    [Theory]
    [InlineData(ToastType.Error, false, false, true, true, false)]   // errors ignore the switch
    [InlineData(ToastType.Error, false, true, false, true, true)]    // and also reach the OS when unseen
    [InlineData(ToastType.Info, false, true, false, false, false)]   // a switched-off type shows nowhere
    [InlineData(ToastType.Info, true, true, true, true, false)]      // in focus: in-app only
    [InlineData(ToastType.Success, true, true, false, false, true)]  // not in focus, native on: native only
    [InlineData(ToastType.Warning, true, false, false, true, false)] // not in focus, native off: in-app (waits for the person)
    public void Route_follows_the_rules(ToastType type, bool enabled, bool native, bool focused, bool inApp, bool os)
        => Assert.Equal(new NotificationRoute(inApp, os), NotificationRouter.Decide(type, enabled, native, focused));
}

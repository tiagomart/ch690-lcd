using Ch690.App;
using Ch690.Protocol;
using Ch690.Simulator;
using Xunit;

namespace Ch690.Tests;

public sealed class DisplaySessionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly FakeConnector _connector = new();
    private readonly FastTimeProvider _time = new();
    private readonly DisplaySession _session;

    public DisplaySessionTests()
    {
        _session = new DisplaySession(_connector, _time);
        _session.Show(EncodedFrame.Create(TestImages.CreateFrame()));
    }

    [Fact]
    public async Task SendsInitializationThenAFrameThenTheSavedBrightness()
    {
        _session.SetBrightness(new Brightness(48));
        _session.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 3);
        await _session.StopAsync();

        Assert.Equal(["05", "frame", "04", "frame"], _connector.Sent.Take(4));
        Assert.Single(_connector.Sent, "04");
        Assert.Equal(48, _connector.Display.Brightness);
        Assert.Equal(DisplayStatus.Stopped, _session.Status);
        Assert.True(_connector.IsDisposed);
    }

    [Fact]
    public async Task BrightnessChangesWhileShowing()
    {
        _session.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 2);
        _session.SetBrightness(new Brightness(30));
        await WaitUntil(() => _connector.Display.Brightness == 30);
        await _session.StopAsync();
        Assert.Equal(DisplayStatus.Stopped, _session.Status);
    }

    [Fact]
    public async Task AFailureEndsTheSessionWithoutRetrying()
    {
        _connector.FailAfter = 100;
        _session.Start();
        await WaitUntil(() => _session.Status == DisplayStatus.Failed);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.IsType<IOException>(_session.Error);
        Assert.Equal(1, _connector.OpenCount);
        Assert.Equal(101, _connector.Attempts);
    }

    [Fact]
    public async Task NothingIsOpenedWhileTheDisplayIsMissing()
    {
        _connector.Connected = false;
        _session.Start();
        await WaitUntil(() => _session.Status == DisplayStatus.WaitingForDisplay);
        await _session.StopAsync();
        Assert.Equal(0, _connector.OpenCount);
    }

    [Fact]
    public async Task CanStartAgainRightAfterStopping()
    {
        _session.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 1);
        _ = _session.StopAsync();
        _session.Start();
        await WaitUntil(() => _connector.OpenCount == 2 && _connector.Display.FrameCount >= 1);
        await _session.StopAsync();
        Assert.Null(_session.Error);
    }

    [Fact]
    public async Task ResumesAfterBeingUnpluggedAndPluggedBackIn()
    {
        _session.SetBrightness(new Brightness(35));
        await ShowFor(TimeSpan.FromMinutes(2));
        _connector.Connected = false;
        await WaitUntil(() => _session.Status == DisplayStatus.WaitingForDisplay);
        Assert.Equal(1, _connector.OpenCount);

        _connector.Connected = true;
        await WaitUntil(() => _connector.OpenCount == 2 && _connector.Display.Brightness == 35);
        await _session.StopAsync();
        Assert.Equal(DisplayStatus.Stopped, _session.Status);
    }

    [Fact]
    public async Task DoesNotResumeWhileTheDisplayStaysConnected()
    {
        await ShowFor(TimeSpan.FromMinutes(2));
        _connector.FailAfter = 0;
        await WaitUntil(() => _session.Status == DisplayStatus.Failed);
        int attempts = _connector.Attempts;
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        Assert.Equal((1, attempts, DisplayStatus.Failed), (_connector.OpenCount, _connector.Attempts, _session.Status));

        // Asking for it still works while the session waits for the display to be unplugged.
        _connector.FailAfter = int.MaxValue;
        _session.Start();
        await WaitUntil(() => _connector.OpenCount == 2 && _session.Status == DisplayStatus.Showing);
        await _session.StopAsync();
    }

    [Fact]
    public async Task DoesNotResumeADisplayThatFailsSoon()
    {
        await ShowFor(TimeSpan.FromSeconds(30));
        _connector.Connected = false;
        await WaitUntil(() => _session.Status == DisplayStatus.Failed);
        _connector.Connected = true;
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        Assert.Equal((1, DisplayStatus.Failed), (_connector.OpenCount, _session.Status));
    }

    [Fact]
    public async Task StoppingAfterAFailureKeepsItVisible()
    {
        await ShowFor(TimeSpan.FromMinutes(2));
        _connector.FailAfter = 0;
        await WaitUntil(() => _session.Status == DisplayStatus.Failed);
        await _session.StopAsync();
        Assert.Equal(DisplayStatus.Failed, _session.Status);
    }

    [Fact]
    public async Task WaitsForTheLogoBeforeSendingAnything()
    {
        long start = _time.GetTimestamp();
        _session.Start();
        await WaitUntil(() => _connector.OpenCount == 1);
        Assert.InRange(_time.GetElapsedTime(start), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(25));
        await _session.StopAsync();
    }

    [Fact]
    public async Task NothingIsSentWhileTheOfficialSoftwareIsOpen()
    {
        _connector.OfficialSoftwareOpen = true;
        _session.Start();
        await WaitUntil(() => _session.Status == DisplayStatus.OfficialSoftwareOpen);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal((0, 0), (_connector.OpenCount, _connector.Attempts));

        long closed = _time.GetTimestamp();
        _connector.OfficialSoftwareOpen = false;
        await WaitUntil(() => _connector.OpenCount == 1);
        Assert.True(_time.GetElapsedTime(closed) >= TimeSpan.FromSeconds(15));
        await _session.StopAsync();
    }

    [Fact]
    public async Task LeavesTheDisplayWhenTheOfficialSoftwareOpens()
    {
        // Even right after starting: it is not a failure.
        await ShowFor(TimeSpan.Zero);
        _connector.OfficialSoftwareOpen = true;
        await WaitUntil(() => _session.Status == DisplayStatus.OfficialSoftwareOpen);
        Assert.True(_connector.IsDisposed);
        Assert.Equal("frame", _connector.Sent[^1]);
        int attempts = _connector.Attempts;
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(attempts, _connector.Attempts);

        _connector.OfficialSoftwareOpen = false;
        await WaitUntil(() => _connector.OpenCount == 2 && _session.Status == DisplayStatus.Showing);
        await _session.StopAsync();
        Assert.Equal(DisplayStatus.Stopped, _session.Status);
    }

    private async Task ShowFor(TimeSpan time)
    {
        _session.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 2);
        _time.Advance(time);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }
}

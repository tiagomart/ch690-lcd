using Ch690.App;
using Ch690.Audio;
using Ch690.Imaging;
using Xunit;

namespace Ch690.Tests;

public sealed class WorkspaceTests : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly FakeConnector _connector = new();
    private readonly DisplaySession _session;
    private readonly LayoutPlayer _player;

    public WorkspaceTests()
    {
        _session = new DisplaySession(_connector, new FastTimeProvider());
        _player = new LayoutPlayer(_session, new SensorClient(TimeProvider.System), new MusicMonitor(), new SoundMonitor(), TimeProvider.System);

        // Without sensors, whose reader would ask for permission.
        CreateStore().Save(new Layout { Name = "A" });
        CreateStore().Save(new Layout { Name = "B" });
    }

    public async ValueTask DisposeAsync()
    {
        await _player.StopAsync();
        await _session.StopAsync();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void ChangesAreRestoredWhenOpenedAgain()
    {
        Workspace workspace = Open();
        workspace.Select(workspace.Layouts[1].Id);
        workspace.Update(workspace.Current with
        {
            Name = "Jogos",
            Orientation = LayoutOrientation.Vertical,
            Background = new LayoutBackground { Path = @"C:\praia.png", Fit = BackgroundFit.Contain, Zoom = 1.5f },
            Elements = [new() { Kind = ElementKind.Text, Text = "Olá", Alignment = ElementAlignment.Right }],
        });
        workspace.SetFlipped(true);
        workspace.SaveChanges();

        Workspace reopened = Open();
        Assert.True(reopened.Preferences.IsFlipped);
        Assert.Equivalent(workspace.Current, reopened.Current, strict: true);
    }

    [Fact]
    public void MetricElementsAreRestored()
    {
        // Only the file: showing them would start the sensor reader.
        var layout = new Layout
        {
            Name = "Métricas",
            Elements =
            [
                new()
                {
                    Kind = ElementKind.Ring,
                    Metric = Metric.GpuPower,
                    Maximum = 250,
                    ColorSteps = [new(200, "#FF0000")],
                    IsGradual = true,
                },
            ],
        };
        CreateStore().Save(layout);
        Assert.Equivalent(layout, CreateStore().LoadAll().Single(saved => saved.Id == layout.Id), strict: true);
    }

    [Fact]
    public void LayoutsMadeFromThemesGetDifferentNames()
    {
        // Without elements, because metrics would start the sensor reader.
        Workspace workspace = Open();
        Layout blank = workspace.Themes.All.First(theme => theme.Elements.Count == 0);
        workspace.Create(blank);
        workspace.Create(blank);
        Assert.Equal(workspace.Layouts.Count, workspace.Layouts.DistinctBy(layout => layout.Name).Count());
        Assert.Equal(workspace.Layouts.Count, workspace.Layouts.DistinctBy(layout => layout.Id).Count());
    }

    [Fact]
    public void SwitchingSavesWhatWasEdited()
    {
        Workspace workspace = Open();
        workspace.Update(workspace.Current with { Name = "Editado" });
        workspace.Select(workspace.Layouts[1].Id);
        Assert.Contains(CreateStore().LoadAll(), layout => layout.Name == "Editado");
    }

    [Fact]
    public void TheLastLayoutIsNeverDeleted()
    {
        Workspace workspace = Open();
        workspace.DuplicateCurrent();
        Assert.Equal("A (cópia)", workspace.Current.Name);
        for (int i = 0; i < 5; i++)
            workspace.Delete(workspace.Current.Id);
        Assert.Equal(Assert.Single(workspace.Layouts), workspace.Current);
        Assert.Equal(workspace.Current.Id, Assert.Single(CreateStore().LoadAll()).Id);
    }

    [Fact]
    public void DeletingALayoutKeepsTheOneTheUserChose()
    {
        Workspace workspace = Open();
        workspace.DuplicateCurrent();
        (Guid chosen, Guid program, Guid other) = (workspace.Layouts[0].Id, workspace.Layouts[1].Id, workspace.Layouts[2].Id);
        workspace.Select(chosen);
        workspace.ShowForProgram(program);
        workspace.Delete(other);
        Assert.Equal(program, workspace.Current.Id);
        workspace.Delete(program);
        Assert.Equal(chosen, workspace.Current.Id);
        Assert.Equal(chosen, Assert.Single(CreateStore().LoadAll()).Id);
    }

    [Fact]
    public void ChangesWaitWhileTheFilesAreInUse()
    {
        Workspace workspace = Open();
        (Guid first, Guid second) = (workspace.Layouts[0].Id, workspace.Layouts[1].Id);
        workspace.Select(second);
        workspace.Select(first);
        string[] files = Directory.GetFiles(_directory, "*.json", SearchOption.AllDirectories);
        FileStream[] inUse = [.. files.Select(file => new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))];
        workspace.Update(workspace.Current with { Name = "Editado" });
        workspace.Select(second);
        workspace.Update(workspace.Current with { Name = "Editado também" });
        workspace.SaveChanges();
        Assert.NotNull(workspace.SaveError);

        foreach (FileStream file in inUse)
            file.Dispose();
        workspace.SaveChanges();
        Assert.Null(workspace.SaveError);
        Assert.Equal(["Editado", "Editado também"], CreateStore().LoadAll().Select(layout => layout.Name));
        Assert.Equal(second, Open().Current.Id);
    }

    [Fact]
    public void ClosingAProgramBringsTheChosenLayoutBack()
    {
        Workspace workspace = Open();
        (Guid first, Guid second) = (workspace.Layouts[0].Id, workspace.Layouts[1].Id);
        workspace.ShowForProgram(second);
        Assert.Equal(second, workspace.Current.Id);
        Assert.Equal(first, Open().Current.Id);
        workspace.ShowForProgram(null);
        Assert.Equal(first, workspace.Current.Id);

        workspace.ShowForProgram(second);
        workspace.Select(second);
        workspace.ShowForProgram(null);
        Assert.Equal(second, workspace.Current.Id);
    }

    [Fact]
    public void LockingShowsItsLayoutUntilUnlocked()
    {
        Workspace workspace = Open();
        (Guid first, Guid second) = (workspace.Layouts[0].Id, workspace.Layouts[1].Id);
        workspace.SetLocked(true);
        Assert.Equal(first, workspace.Current.Id);
        workspace.SetLocked(false);

        workspace.SetLockedLayout(second);
        workspace.SetLocked(true);
        Assert.Equal(second, workspace.Current.Id);
        Assert.Equal(first, Open().Current.Id);
        workspace.SetLocked(false);
        Assert.Equal(first, workspace.Current.Id);
    }

    [Fact]
    public void ProgramsOpenedOrClosedWhileLockedOnlyCountAfterwards()
    {
        Workspace workspace = Open();
        workspace.DuplicateCurrent();
        (Guid locked, Guid program, Guid chosen) = (workspace.Layouts[0].Id, workspace.Layouts[1].Id, workspace.Layouts[2].Id);
        workspace.SetLockedLayout(locked);

        workspace.SetLocked(true);
        workspace.ShowForProgram(program);
        Assert.Equal(locked, workspace.Current.Id);
        workspace.SetLocked(false);
        Assert.Equal(program, workspace.Current.Id);

        workspace.SetLocked(true);
        workspace.ShowForProgram(null);
        workspace.SetLocked(false);
        Assert.Equal(chosen, workspace.Current.Id);
    }

    [Fact]
    public async Task TheVolumeIsShownForAMoment()
    {
        Open();
        _player.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 2);
        byte[] before = _player.Frame!.Jpeg.Data.ToArray();
        _player.ShowVolume(new VolumeLevel(0.5f, IsMuted: false));
        await WaitUntil(() => !_player.Frame!.Jpeg.Data.Span.SequenceEqual(before));
        await WaitUntil(() => _player.Frame!.Jpeg.Data.Span.SequenceEqual(before));
    }

    [Fact]
    public void DeletingALayoutRemovesItsRules()
    {
        Workspace workspace = Open();
        workspace.SetLockedLayout(workspace.Layouts[0].Id);
        workspace.SetProgramRules([new("a", workspace.Layouts[0].Id), new("b", workspace.Layouts[1].Id)]);
        workspace.Delete(workspace.Current.Id);
        Assert.Equal("b", Assert.Single(workspace.Preferences.ProgramRules).Program);
        Assert.Null(workspace.Preferences.LockedLayoutId);
    }

    [Fact]
    public void DamagedFilesAreIgnoredAndKept()
    {
        string damaged = Path.Combine(_directory, "layouts", "damaged.json");
        foreach (string content in new[] { "{ broken", "{}", "null", "{ \"Name\": null }", "{ \"Name\": \"x\", \"Orientation\": 7 }" })
        {
            File.WriteAllText(damaged, content);
            Assert.Equal(2, Open().Layouts.Count);
            Assert.True(File.Exists(damaged));
        }
    }

    [Fact]
    public void EmptyElementsAreDropped()
    {
        File.WriteAllText(
            Path.Combine(_directory, "layouts", "edited.json"), "{ \"Name\": \"C\", \"Elements\": [null, { \"Kind\": \"Time\" }] }");
        Assert.Single(Open().Layouts[2].Elements);
    }

    [Fact]
    public async Task EditsReachTheDisplay()
    {
        Workspace workspace = Open();
        _player.IsPreviewOpen = true;
        _player.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 2);
        ShownFrame? before = _player.Frame;

        workspace.Update(workspace.Current with { Background = new LayoutBackground { Color = "#FF0000" } });
        await WaitUntil(() => _player.Frame != before);
        long count = _connector.Display.FrameCount;
        await WaitUntil(() => _connector.Display.FrameCount >= count + 2);
        Assert.Equal(DisplayStatus.Showing, _session.Status);
    }

    [Fact]
    public async Task AMissingBackgroundDoesNotStopTheDisplay()
    {
        Workspace workspace = Open();
        workspace.Update(workspace.Current with { Background = new LayoutBackground { Path = Path.Combine(_directory, "x.png") } });
        _player.Start();
        await WaitUntil(() => _connector.Display.FrameCount >= 2);
        Assert.IsType<FileNotFoundException>(_player.PictureError);
        workspace.Update(workspace.Current with { Background = new LayoutBackground() });
        await WaitUntil(() => _player.PictureError is null);
    }

    private LayoutStore CreateStore() => new(Path.Combine(_directory, "layouts"));

    private Workspace Open()
    {
        var media = new MediaStore(Path.Combine(_directory, "media"));
        var workspace = new Workspace(
            new PreferencesStore(Path.Combine(_directory, "preferences.json")), CreateStore(),
            new ThemeLibrary(TestImages.ThemesDirectory, media), media, _session, _player);
        workspace.Load();
        return workspace;
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }
}

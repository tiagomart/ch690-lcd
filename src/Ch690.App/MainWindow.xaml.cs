using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Ch690.Imaging;
using Microsoft.Win32;
using SkiaSharp;

namespace Ch690.App;

/// <summary>The layout editor. Closing it only frees the window; the program stays in the tray.</summary>
public partial class MainWindow : Window
{
    private static readonly string[] Fonts = [.. SKFontManager.Default.FontFamilies.Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>In the order of the list in the window.</summary>
    private static readonly TextWeight[] Weights = Enum.GetValues<TextWeight>();

    private const string NewStepColor = "#FF5C5C";

    private readonly Workspace _workspace;
    private readonly LayoutPlayer _player;
    private readonly DisplaySession _session;
    private readonly SensorClient _sensors;
    private readonly StartupEntry _startup = new();

    /// <summary>Waits for the slider to settle, so dragging it sends one command instead of dozens.</summary>
    private readonly DispatcherTimer _brightnessTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>Another one when the layout changes, which may happen even with a dialog open: a game started, for example.</summary>
    private LayoutEditor _editor = null!;

    /// <summary>True while the controls are being filled, when their events are not changes made by the user.</summary>
    private bool _isRefreshing = true;

    public MainWindow(Workspace workspace, LayoutPlayer player, DisplaySession session, SensorClient sensors)
    {
        _workspace = workspace;
        _player = player;
        _session = session;
        _sensors = sensors;
        InitializeComponent();

        FontBox.ItemsSource = Fonts;
        MetricBox.ItemsSource = ElementNames.Metrics.Select(item => item.Name).ToArray();
        SoundStyleBox.ItemsSource = ElementNames.SoundStyles.Select(item => item.Name).ToArray();
        MinimumBox.ValueEntered += value => _editor.ChangeSelected(element => element with { Minimum = value });
        MaximumBox.ValueEntered += value => _editor.ChangeSelected(element => element with { Maximum = value });
        StepList.Changed += steps => _editor.ChangeSelected(element => element with { ColorSteps = steps });
        AddButton.ContextMenu = CreateAddMenu();
        BrightnessSlider.Value = workspace.Preferences.Brightness;
        BrightnessText.Text = $"{workspace.Preferences.Brightness}%";
        FlippedCheck.IsChecked = workspace.Preferences.IsFlipped;
        VolumeCheck.IsChecked = workspace.Preferences.ShowsVolume;
        StartupCheck.IsChecked = _startup.IsEnabled;
        _isRefreshing = false;
        _brightnessTimer.Tick += (_, _) => ApplyBrightness();
        _saveTimer.Tick += (_, _) => Save();

        workspace.LayoutsChanged += OnLayoutsChanged;
        workspace.SaveErrorChanged += OnSaveErrorChanged;
        session.StatusChanged += OnStatusChanged;
        sensors.StatusChanged += OnStatusChanged;
        player.PictureErrorChanged += OnStatusChanged;
        player.FrameChanged += OnFrameChanged;
        StateChanged += (_, _) => player.IsPreviewOpen = WindowState != WindowState.Minimized;
        Closed += OnClosed;

        player.IsPreviewOpen = true;
        OnLayoutsChanged();
        ShowPreview();
        ShowStatus();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _workspace.LayoutsChanged -= OnLayoutsChanged;
        _workspace.SaveErrorChanged -= OnSaveErrorChanged;
        _session.StatusChanged -= OnStatusChanged;
        _sensors.StatusChanged -= OnStatusChanged;
        _player.PictureErrorChanged -= OnStatusChanged;
        _player.FrameChanged -= OnFrameChanged;
        _player.IsPreviewOpen = false;
        ApplyBrightness();
        Save();
    }

    // Layouts

    private void OnLayoutsChanged()
    {
        if (_editor?.Layout.Id != _workspace.Current.Id)
        {
            _editor = new LayoutEditor(_workspace.Current, TimeProvider.System);
            _editor.Changed += OnLayoutEdited;
            _editor.SelectionChanged += Refresh;
            Surface.Edit(_editor, element => ElementContent.Create(element, DateTime.Now, _sensors.History).Text);
        }

        _isRefreshing = true;

        // Only when it changes, because new items lose the scroll position and the keyboard focus.
        ListItem[] items = [.. _workspace.Layouts.Select(layout => new ListItem(layout.Id, layout.Name))];
        if (LayoutList.ItemsSource is not ListItem[] shown || !shown.SequenceEqual(items))
            LayoutList.ItemsSource = items;
        LayoutList.SelectedItem = items.First(item => item.Id == _workspace.Current.Id);
        LayoutList.ScrollIntoView(LayoutList.SelectedItem);
        DeleteLayoutButton.IsEnabled = _workspace.Layouts.Count > 1;
        _isRefreshing = false;
        Refresh();
    }

    private void OnLayoutEdited()
    {
        _workspace.Update(_editor.Layout);
        _saveTimer.Stop();
        _saveTimer.Start();
        Refresh();
    }

    private void OnLayoutSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_isRefreshing && LayoutList.SelectedItem is ListItem { Id: { } id })
            _workspace.Select(id);
    }

    private void OnNewLayoutClicked(object sender, RoutedEventArgs e)
    {
        var gallery = new ThemeWindow(_workspace.Themes, _workspace.Current.Orientation) { Owner = this };
        if (gallery.ShowDialog() == true)
            TryUseFiles(() => _workspace.Create(gallery.Chosen!));
    }

    private void OnDuplicateLayoutClicked(object sender, RoutedEventArgs e) => _workspace.DuplicateCurrent();

    private void OnDeleteLayoutClicked(object sender, RoutedEventArgs e)
    {
        // A program that opens meanwhile may show another layout, which must not be the one deleted.
        Imaging.Layout layout = _workspace.Current;
        MessageBoxResult answer = MessageBox.Show(
            this, $"Excluir o layout \"{layout.Name}\"? Isso não pode ser desfeito.", Title,
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes)
            TryUseFiles(() => _workspace.Delete(layout.Id));
    }

    private void Save()
    {
        _saveTimer.Stop();
        _workspace.SaveChanges();
        if (_workspace.SaveError is not null)
            _saveTimer.Start();
    }

    private void OnSaveErrorChanged()
    {
        if (_workspace.SaveError is not null)
            _saveTimer.Start();
        ShowStatus();
    }

    private void TryUseFiles(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(this, Messages.DescribeFileError(exception), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // Editing

    private ContextMenu CreateAddMenu()
    {
        var menu = new ContextMenu { PlacementTarget = AddButton };
        foreach ((ElementKind kind, string name) in ElementNames.Kinds)
        {
            var item = new MenuItem { Header = name };
            LayoutElement element = CreateElement(kind);
            if (element.HasMetric)
            {
                foreach ((Metric metric, string metricName) in ElementNames.Metrics)
                    AddItem(item, metricName, WithMetric(element, metric));
            }
            else if (kind == ElementKind.Sound)
            {
                foreach ((SoundStyle style, string styleName) in ElementNames.SoundStyles)
                    AddItem(item, styleName, element with { SoundStyle = style });
            }
            else if (kind == ElementKind.Image)
            {
                item.Click += (_, _) => ChooseImage();
            }
            else
            {
                item.Click += (_, _) => AddElement(element);
            }

            menu.Items.Add(item);
        }

        return menu;

        void AddItem(MenuItem parent, string name, LayoutElement element)
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => AddElement(element);
            parent.Items.Add(item);
        }
    }

    private static LayoutElement CreateElement(ElementKind kind)
    {
        var element = new LayoutElement { Kind = kind, Alignment = ElementAlignment.Center };
        return kind switch
        {
            ElementKind.Text => element with { Text = "Texto" },
            ElementKind.Bar => element with { Width = 300, Size = 24 },
            ElementKind.Ring => element with { Size = 180 },
            ElementKind.Graph => element with { Width = 360, Size = 140 },
            ElementKind.MusicTitle or ElementKind.MusicArtist => element with { Width = 500 },
            ElementKind.MusicCover => element with { Size = 220, CornerRadius = 16 },
            ElementKind.Sound => element with { Width = 520, Size = 260, Color = "#22D3EE", EndColor = "#E879F9" },
            _ => element,
        };
    }

    /// <summary>Limits and colors only make sense in the unit they were chosen for.</summary>
    private static LayoutElement WithMetric(LayoutElement element, Metric metric)
    {
        MetricInfo info = MetricInfo.Get(metric);
        LayoutElement changed = element with { Metric = metric };
        return info.Unit == MetricInfo.Get(element.Metric).Unit
            ? changed
            : changed with { Minimum = 0, Maximum = info.Maximum, ColorSteps = [] };
    }

    private void OnAddClicked(object sender, RoutedEventArgs e) => AddButton.ContextMenu!.IsOpen = true;

    private void AddElement(LayoutElement element)
    {
        SKSizeI canvas = Imaging.Layout.GetSize(_editor.Layout.Orientation);
        _editor.Add(element with { Id = Guid.NewGuid(), X = canvas.Width / 2f, Y = canvas.Height / 2f });
        Surface.Focus();
    }

    private void ChooseImage()
    {
        var stickers = new StickerWindow { Owner = this };
        LayoutEditor editor = _editor;
        if (stickers.ShowDialog() == true && editor == _editor)
            AddImage(() => _workspace.Media.Import(stickers.Chosen!), Path.GetFileNameWithoutExtension(stickers.Chosen!));
    }

    private void OnImagesDropped(object sender, DragEventArgs e) => AddImages(() => e.Data, e.GetPosition(Surface));

    private void OnDragOverPreview(object sender, DragEventArgs e)
    {
        e.Effects = TransferredImages.HasAny(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void PasteImages() => AddImages(Clipboard.GetDataObject);

    private void AddImages(Func<IDataObject?> getData, Point? center = null)
    {
        IReadOnlyList<string> files;
        byte[]? png = null;
        try
        {
            if (getData() is not { } data)
                return;

            files = TransferredImages.GetFiles(data);
            if (files.Count == 0)
                png = TransferredImages.ReadPng(data);
        }
        catch (ExternalException)
        {
            // The program the image comes from is busy at this moment; trying again works.
            return;
        }

        foreach (string file in files)
            AddImage(() => _workspace.Media.Import(file), Path.GetFileNameWithoutExtension(file), center);

        if (png is not null)
            AddImage(() => _workspace.Media.Import("colada", ".png", png), "Colada", center);
    }

    /// <param name="import">Copies the image to the files of the program.</param>
    /// <param name="center">Null to put it in the middle.</param>
    private void AddImage(Func<string> import, string name, Point? center = null)
    {
        const float initialSide = 260;
        TryUseFiles(() =>
        {
            string path = import();
            SKSizeI canvas = Imaging.Layout.GetSize(_editor.Layout.Orientation);
            using IPicture picture = PictureFile.Load(path, canvas);
            SKSizeI size = picture.Bitmap.Info.Size;
            var element = new LayoutElement { Kind = ElementKind.Image, Path = path, Text = name, Width = size.Width, Size = size.Height };
            element = element.Scale(initialSide / Math.Max(size.Width, size.Height));
            _editor.Add(element with
            {
                X = (float)(center?.X ?? canvas.Width / 2f) - element.Width / 2,
                Y = (float)(center?.Y ?? canvas.Height / 2f) - element.Size / 2,
            });
            Surface.Focus();
        });
    }

    private void OnUndoClicked(object sender, RoutedEventArgs e) => _editor.Undo();

    private void OnRedoClicked(object sender, RoutedEventArgs e) => _editor.Redo();

    private void OnToFrontClicked(object sender, RoutedEventArgs e) => _editor.MoveSelected(toFront: true);

    private void OnToBackClicked(object sender, RoutedEventArgs e) => _editor.MoveSelected(toFront: false);

    private void OnDuplicateElementClicked(object sender, RoutedEventArgs e) => _editor.DuplicateSelected();

    private void OnRemoveElementClicked(object sender, RoutedEventArgs e) => _editor.RemoveSelected();

    private void OnShortcut(object sender, KeyEventArgs e)
    {
        // Text boxes have their own undo.
        if (Keyboard.Modifiers != ModifierKeys.Control || Keyboard.FocusedElement is TextBox)
            return;

        switch (e.Key)
        {
            case Key.Z:
                _editor.Undo();
                break;
            case Key.Y:
                _editor.Redo();
                break;
            case Key.D:
                _editor.DuplicateSelected();
                break;
            case Key.V:
                PasteImages();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnSelectionChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_isRefreshing && SelectionBox.SelectedItem is ListItem item)
            _editor.Select(item.Id);
    }

    private void OnElementPropertyChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshing)
            return;

        _editor.ChangeSelected(
            element =>
            {
                float size = (float)SizeSlider.Value;
                LayoutElement resized = sender == SizeSlider
                    ? element.Kind == ElementKind.Image ? element.Scale(size / element.Size) : element with { Size = size }
                    : sender == WidthSlider ? element with { Width = (float)WidthSlider.Value } : element;
                return resized with
                {
                    Text = TextBox.Text,
                    Font = FontBox.SelectedItem as string ?? element.Font,
                    Weight = Weights[WeightBox.SelectedIndex],
                    Thickness = (float)ThicknessSlider.Value,
                    CornerRadius = (float)CornerSlider.Value,
                    Rotation = (float)RotationSlider.Value,
                    IsGradual = GradualCheck.IsChecked == true,
                    Opacity = (float)(OpacitySlider.Value / 100),
                };
            },
            ((FrameworkElement)sender).Name);
    }

    private void OnMetricChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_isRefreshing)
            _editor.ChangeSelected(element => WithMetric(element, ElementNames.Metrics[MetricBox.SelectedIndex].Metric));
    }

    private void OnSoundStyleChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_isRefreshing)
            _editor.ChangeSelected(element => element with { SoundStyle = ElementNames.SoundStyles[SoundStyleBox.SelectedIndex].Style });
    }

    private void OnAddColorStepClicked(object sender, RoutedEventArgs e) => _editor.ChangeSelected(element =>
    {
        // Halfway between the last step and the maximum is always a useful place to start from.
        float last = element.ColorSteps is [.., var step] ? step.From : element.Minimum;
        float from = MetricInfo.Get(element.Metric).Round((last + Math.Max(last, element.Maximum)) / 2);
        return element with { ColorSteps = [.. element.ColorSteps, new ColorStep(from, NewStepColor)] };
    });

    /// <summary>Keeps the element where it is, although its position is now counted from another side.</summary>
    private void OnAlignmentChosen(object sender, SelectionChangedEventArgs e)
    {
        if (_isRefreshing)
            return;

        var alignment = (ElementAlignment)AlignmentBox.SelectedIndex;
        _editor.ChangeSelected(element => element with { Alignment = alignment, X = Surface.GetAnchor(element, alignment) });
    }

    private void OnPlaceClicked(object sender, RoutedEventArgs e)
    {
        // The buttons are in order: start, middle and end.
        var button = (Button)sender;
        var row = (Panel)button.Parent;
        float place = row.Children.IndexOf(button) / 2f;
        _editor.ChangeSelected(element => row == HorizontalPlaces
            ? Surface.Place(element, horizontal: place)
            : Surface.Place(element, vertical: place));
    }

    private void OnElementColorClicked(object sender, RoutedEventArgs e) =>
        ChooseElementColor(element => element.Color, (element, color) => element with { Color = color });

    private void OnElementEndColorClicked(object sender, RoutedEventArgs e) =>
        ChooseElementColor(element => element.EndColor, (element, color) => element with { EndColor = color });

    private void ChooseElementColor(Func<LayoutElement, string> get, Func<LayoutElement, string, LayoutElement> set)
    {
        LayoutEditor editor = _editor;
        if (editor.Selected is { } selected && ColorPicker.Pick(get(selected)) is { } color && editor == _editor)
            editor.ChangeSelected(element => set(element, color));
    }

    private void OnBackgroundPropertyChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshing)
            return;

        string name = string.IsNullOrWhiteSpace(NameBox.Text) ? _editor.Layout.Name : NameBox.Text;
        ChangeBackground(
            background => background with
            {
                Fit = (BackgroundFit)FitBox.SelectedIndex,
                Zoom = (float)ZoomSlider.Value,
                Darkness = (float)(DarknessSlider.Value / 100),
            },
            ((FrameworkElement)sender).Name, name);
    }

    /// <summary>An empty name is not accepted, so the last one comes back.</summary>
    private void OnNameLeft(object sender, KeyboardFocusChangedEventArgs e) => SetText(NameBox, _editor.Layout.Name);

    private void OnBackgroundColorClicked(object sender, RoutedEventArgs e)
    {
        LayoutEditor editor = _editor;
        if (ColorPicker.Pick(editor.Layout.Background.Color) is { } color && editor == _editor)
            ChangeBackground(background => background with { Color = color });
    }

    private void OnChooseBackgroundClicked(object sender, RoutedEventArgs e)
    {
        string images = PictureFile.GetPattern(PictureFile.ImageExtensions);
        string videos = PictureFile.GetPattern(PictureFile.VideoExtensions);
        var dialog = new OpenFileDialog
        {
            Title = "Escolher fundo",
            Filter = $"Imagens e vídeos|{images};{videos}|Imagens e GIFs|{images}|Vídeos|{videos}",
        };
        LayoutEditor editor = _editor;
        if (dialog.ShowDialog(this) == true && editor == _editor)
            ChangeBackground(background => background with { Path = dialog.FileName, Zoom = 1, OffsetX = 0, OffsetY = 0 });
    }

    private void OnRemoveBackgroundClicked(object sender, RoutedEventArgs e) =>
        ChangeBackground(background => background with { Path = null });

    private void ChangeBackground(
        Func<LayoutBackground, LayoutBackground> change, string? mergeKey = null, string? layoutName = null)
    {
        Imaging.Layout changed = _editor.Layout with
        {
            Name = layoutName ?? _editor.Layout.Name,
            Background = change(_editor.Layout.Background),
        };
        if (changed != _editor.Layout)
            _editor.Change(changed, mergeKey);
    }

    /// <summary>Shows the current state of the layout in the controls.</summary>
    private void Refresh()
    {
        _isRefreshing = true;
        Imaging.Layout layout = _editor.Layout;
        ListItem[] items =
        [
            new(null, "Layout e fundo"),
            .. layout.Elements.Reverse().Select(element => new ListItem(element.Id, ElementNames.Describe(element))),
        ];
        SelectionBox.ItemsSource = items;
        SelectionBox.SelectedItem = items.First(item => item.Id == _editor.SelectedId);

        if (_editor.Selected is { } selected)
            RefreshElement(selected);
        else
            RefreshBackground(layout);
        ElementPanel.Visibility = VisibleWhen(_editor.Selected is not null);
        BackgroundPanel.Visibility = VisibleWhen(_editor.Selected is null);
        UndoButton.IsEnabled = _editor.CanUndo;
        RedoButton.IsEnabled = _editor.CanRedo;
        Surface.InvalidateVisual();
        _isRefreshing = false;
    }

    private void RefreshElement(LayoutElement element)
    {
        TextPanel.Visibility = VisibleWhen(element.Kind == ElementKind.Text);
        FontPanel.Visibility = VisibleWhen(element.HasText);
        AlignmentPanel.Visibility = VisibleWhen(element.HasText);
        bool isImage = element.Kind == ElementKind.Image;
        WidthPanel.Visibility = VisibleWhen(element.HasWidth && !isImage);
        RotationPanel.Visibility = VisibleWhen(isImage);
        RotationSlider.Value = element.Rotation;
        RotationText.Text = $"Girar: {element.Rotation:0}°";
        ColorButton.Visibility = VisibleWhen(!isImage);
        bool isSound = element.Kind == ElementKind.Sound;
        SoundPanel.Visibility = VisibleWhen(isSound);
        SoundStyleBox.SelectedIndex = ElementNames.SoundStyles.TakeWhile(item => item.Style != element.SoundStyle).Count();
        EndColorButton.Visibility = VisibleWhen(isSound);
        ColorPicker.Show(EndColorButton, "Segunda cor", element.EndColor);
        ThicknessPanel.Visibility = VisibleWhen(element.Kind == ElementKind.Ring);
        MetricPanel.Visibility = VisibleWhen(element.HasMetric);
        ColorStepPanel.Visibility = VisibleWhen(element.HasMetric);
        RangePanel.Visibility = VisibleWhen(element.Kind != ElementKind.Value || element.IsGradual);
        GradualCheck.Visibility = VisibleWhen(element.ColorSteps.Count > 0);
        MetricBox.SelectedIndex = ElementNames.Metrics.TakeWhile(item => item.Metric != element.Metric).Count();
        string unit = MetricInfo.Get(element.Metric).Unit.Trim();
        MinimumText.Text = $"Mínimo ({unit})";
        MaximumText.Text = $"Máximo ({unit})";
        StepsText.Text = $"Cor a partir de ({unit})";
        MinimumBox.Value = element.Minimum;
        MaximumBox.Value = element.Maximum;
        StepList.Show(element.ColorSteps);
        GradualCheck.IsChecked = element.IsGradual;
        CornerPanel.Visibility = VisibleWhen(element.HasCorners);
        CornerSlider.Value = element.CornerRadius;
        CornerText.Text = $"Cantos arredondados: {element.CornerRadius:0}";
        ThicknessSlider.Value = element.Thickness;
        ThicknessText.Text = $"Espessura: {element.Thickness:0}";
        SetText(TextBox, element.Text);
        FontBox.SelectedItem = Fonts.FirstOrDefault(font => font == element.Font);
        WeightBox.SelectedIndex = Array.IndexOf(Weights, element.Weight);
        SizeSlider.Value = element.Size;
        SizeText.Text = $"{(element.HasWidth && !isImage && !element.HasText ? "Altura" : "Tamanho")}: {element.Size:0}";
        WidthSlider.Value = element.Width;
        WidthText.Text = $"Largura: {element.Width:0}";
        ColorPicker.Show(ColorButton, "Cor", element.Color);
        OpacitySlider.Value = element.Opacity * 100;
        OpacityText.Text = $"Opacidade: {element.Opacity * 100:0}%";
        AlignmentBox.SelectedIndex = (int)element.Alignment;
    }

    private void RefreshBackground(Imaging.Layout layout)
    {
        LayoutBackground background = layout.Background;
        if (NameBox.Text.Length > 0 || !NameBox.IsKeyboardFocused)
            SetText(NameBox, layout.Name);
        BackgroundName.Text = background.Path is { } path ? Path.GetFileName(path) : "Só a cor";
        RemoveBackgroundButton.IsEnabled = background.Path is not null;
        PicturePanel.Visibility = VisibleWhen(background.Path is not null);
        FitBox.SelectedIndex = (int)background.Fit;
        ZoomSlider.Value = background.Zoom;
        ZoomText.Text = $"Zoom: {background.Zoom * 100:0}%";
        DarknessSlider.Value = background.Darkness * 100;
        DarknessText.Text = $"Escurecer: {background.Darkness * 100:0}%";
        ColorPicker.Show(BackgroundColorButton, "Cor do fundo", background.Color);
    }

    /// <summary>Setting the same text again would move the cursor to the start while typing.</summary>
    private static void SetText(TextBox box, string text)
    {
        if (box.Text != text)
            box.Text = text;
    }

    private static Visibility VisibleWhen(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    // Display

    private void OnBrightnessChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isRefreshing)
            return;

        BrightnessText.Text = $"{(int)e.NewValue}%";
        _brightnessTimer.Stop();
        _brightnessTimer.Start();
    }

    private void ApplyBrightness()
    {
        _brightnessTimer.Stop();
        _workspace.SetBrightness((int)BrightnessSlider.Value);
    }

    private void OnFlippedClicked(object sender, RoutedEventArgs e) => _workspace.SetFlipped(FlippedCheck.IsChecked == true);

    private void OnShowsVolumeClicked(object sender, RoutedEventArgs e) =>
        _workspace.SetShowsVolume(VolumeCheck.IsChecked == true);

    private void OnStartupClicked(object sender, RoutedEventArgs e) => _startup.IsEnabled = StartupCheck.IsChecked == true;

    private void OnProgramRulesClicked(object sender, RoutedEventArgs e) =>
        new ProgramRulesWindow(_workspace) { Owner = this }.ShowDialog();

    private void OnReconnectClicked(object sender, RoutedEventArgs e) => _session.Start();

    private void OnStatusChanged() => Dispatcher.BeginInvoke(ShowStatus);

    private void OnFrameChanged() => Dispatcher.BeginInvoke(ShowPreview, DispatcherPriority.Render);

    private void ShowStatus()
    {
        string[] messages =
        [
            Messages.Describe(_session),
            Messages.Describe(_sensors),
            _player.PictureError is { } error ? Messages.DescribeFileError(error) : "",
            _workspace.SaveError is { } saveError ? $"As mudanças ainda não foram salvas. Detalhe: {saveError.Message}" : "",
        ];
        Status.Text = string.Join("   |   ", messages.Where(message => message.Length > 0));
        OfficialSoftwareWarning.Visibility = VisibleWhen(_session.Status == DisplayStatus.OfficialSoftwareOpen);
        ReconnectButton.Visibility = VisibleWhen(_session.Status == DisplayStatus.Failed);
    }

    /// <summary>Shows exactly what was sent to the display, turned back to the reading position.</summary>
    private void ShowPreview()
    {
        if (_player.Frame is not { } frame)
            return;

        Preview.Source = FrameImage.Create(frame);
        Surface.PictureSize = frame.PictureSize;
    }

    private sealed record ListItem(Guid? Id, string Name);
}

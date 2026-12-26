using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Ch690.Imaging;
using Microsoft.Win32;
using SkiaSharp;

namespace Ch690.App;

/// <summary>Chooses an image to add: one that comes with the program or a file of the user.</summary>
public partial class StickerWindow : Window
{
    private const int PictureSide = 96;

    /// <summary>The name of each file is what the user sees.</summary>
    private static readonly string StickersDirectory = Path.Combine(AppContext.BaseDirectory, "stickers");

    public StickerWindow()
    {
        InitializeComponent();
        foreach (string path in Directory.EnumerateFiles(StickersDirectory).Order(StringComparer.CurrentCultureIgnoreCase))
            Items.Children.Add(CreateItem(path));
    }

    /// <summary>Set when the dialog is accepted.</summary>
    public string? Chosen { get; private set; }

    private Button CreateItem(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        var content = new StackPanel();
        content.Children.Add(new Image { Source = Draw(path), Width = PictureSide, Height = PictureSide });
        content.Children.Add(new TextBlock { Text = name, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
        var button = new Button { Content = content, Width = 124, Padding = new Thickness(8), Margin = new Thickness(0, 0, 8, 8) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => Accept(path);
        return button;
    }

    private static BitmapImage Draw(string path)
    {
        using IPicture picture = PictureFile.Load(path, new SKSizeI(2 * PictureSide, 2 * PictureSide));
        using SKData png = picture.Bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(png.ToArray());
        image.EndInit();
        return image;
    }

    private void OnChooseFileClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Escolher imagem",
            Filter = $"Imagens e GIFs|{PictureFile.GetPattern(PictureFile.ImageExtensions)}",
        };
        if (dialog.ShowDialog(this) == true)
            Accept(dialog.FileName);
    }

    private void Accept(string path)
    {
        Chosen = path;
        DialogResult = true;
    }
}

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Ch690.Programs;
using Microsoft.Win32;

namespace Ch690.App;

public partial class ProgramRulesWindow : Window
{
    private readonly Workspace _workspace;

    public ProgramRulesWindow(Workspace workspace)
    {
        _workspace = workspace;
        InitializeComponent();
        ShowRules();

        LockedLayoutItem[] layouts =
            [new(null, "O mesmo layout"), .. workspace.Layouts.Select(layout => new LockedLayoutItem(layout.Id, layout.Name))];
        LockedLayoutBox.ItemsSource = layouts;
        LockedLayoutBox.SelectedItem = layouts.First(item => item.Id == workspace.Preferences.LockedLayoutId);
    }

    private IReadOnlyList<ProgramRule> Rules => _workspace.Preferences.ProgramRules;

    private void OnLockedLayoutChosen(object sender, SelectionChangedEventArgs e) =>
        _workspace.SetLockedLayout(((LockedLayoutItem)LockedLayoutBox.SelectedItem).Id);

    private void OnAddOpenClicked(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = AddOpenButton };
        foreach ((string name, string title) in OpenPrograms.ReadWindows())
        {
            // Text blocks, because menu headers turn underscores into keyboard shortcuts.
            var item = new MenuItem { Header = new TextBlock { Text = $"{name}  ({title})", MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis } };
            item.Click += (_, _) => Add(name);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void OnAddFileClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Escolher jogo ou programa", Filter = "Programas|*.exe" };
        if (dialog.ShowDialog(this) == true)
            Add(Path.GetFileNameWithoutExtension(dialog.FileName));
    }

    private void Add(string program)
    {
        if (!Rules.Any(rule => rule.IsFor(program)))
            Apply([.. Rules, new ProgramRule(program, _workspace.Current.Id)]);
    }

    private void Apply(IReadOnlyList<ProgramRule> rules)
    {
        _workspace.SetProgramRules(rules);
        ShowRules();
    }

    private void ShowRules()
    {
        Rows.Children.Clear();
        foreach (ProgramRule rule in Rules)
            Rows.Children.Add(CreateRow(rule));
        EmptyText.Visibility = Rules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private DockPanel CreateRow(ProgramRule rule)
    {
        var layouts = new ComboBox
        {
            Width = 240,
            DisplayMemberPath = nameof(Imaging.Layout.Name),
            ItemsSource = _workspace.Layouts,
            SelectedItem = _workspace.Layouts.First(layout => layout.Id == rule.LayoutId),
        };
        AutomationProperties.SetName(layouts, $"Layout para {rule.Program}");
        layouts.SelectionChanged += (_, _) =>
        {
            Guid layoutId = ((Imaging.Layout)layouts.SelectedItem).Id;
            _workspace.SetProgramRules([.. Rules.Select(other => other.IsFor(rule.Program) ? other with { LayoutId = layoutId } : other)]);
        };

        var remove = new Button { Content = "✕", ToolTip = "Remover", Margin = new Thickness(6, 0, 0, 0) };
        AutomationProperties.SetName(remove, $"Remover {rule.Program}");
        remove.Click += (_, _) => Apply([.. Rules.Where(other => !other.IsFor(rule.Program))]);

        var name = new TextBlock
        {
            Text = rule.Program,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(remove, Dock.Right);
        DockPanel.SetDock(layouts, Dock.Right);
        row.Children.Add(remove);
        row.Children.Add(layouts);
        row.Children.Add(name);
        return row;
    }

    private sealed record LockedLayoutItem(Guid? Id, string Name);
}

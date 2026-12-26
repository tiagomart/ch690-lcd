using System.Windows;
using Forms = System.Windows.Forms;

namespace Ch690.App;

internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;

    public TrayIcon(Workspace workspace, Action open, Action exit)
    {
        var layouts = new Forms.ToolStripMenuItem("Layouts");
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Abrir editor", null, (_, _) => open());
        menu.Items.Add(layouts);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => exit());
        menu.Opening += (_, _) => ListLayouts(layouts, workspace);

        using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/icon.ico")).Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize),
            Text = "CH690 LCD",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                open();
        };
    }

    public void ShowError(string message) =>
        _icon.ShowBalloonTip(0, "CH690 LCD", message, Forms.ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }

    private static void ListLayouts(Forms.ToolStripMenuItem parent, Workspace workspace)
    {
        parent.DropDownItems.Clear();
        foreach (Imaging.Layout layout in workspace.Layouts)
        {
            // Ampersands would become keyboard shortcuts.
            var item = new Forms.ToolStripMenuItem(layout.Name.Replace("&", "&&")) { Checked = layout.Id == workspace.Current.Id };
            item.Click += (_, _) => workspace.Select(layout.Id);
            parent.DropDownItems.Add(item);
        }
    }
}

namespace ZollAusfuhr.Desktop.Tests;

internal static class ControlTree
{
    public static IEnumerable<Control> All(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var descendant in All(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>Shows a form without anyone seeing it: a control reports <c>Visible</c> only while its form is shown.</summary>
    public static T ShowInvisibly<T>(T form)
        where T : Form
    {
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        form.Show();
        return form;
    }

    public static T Find<T>(Control root, string name)
        where T : Control => All(root).OfType<T>().Single(c => c.Name == name);

    /// <summary>Finds a button or menu entry of the toolbars and menus of a window; those are no controls of their own.</summary>
    public static ToolStripItem? FindItem(Control root, string name) =>
        All(root).OfType<ToolStrip>().SelectMany(strip => Items(strip.Items)).FirstOrDefault(item => item.Name == name);

    private static IEnumerable<ToolStripItem> Items(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items)
        {
            yield return item;
            if (item is ToolStripDropDownItem dropDown)
            {
                foreach (var inner in Items(dropDown.DropDownItems))
                {
                    yield return inner;
                }
            }
        }
    }
}

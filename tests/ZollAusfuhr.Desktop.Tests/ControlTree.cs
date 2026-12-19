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
}

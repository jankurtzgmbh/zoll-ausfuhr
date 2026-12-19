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

    public static T Find<T>(Control root, string name)
        where T : Control => All(root).OfType<T>().Single(c => c.Name == name);
}

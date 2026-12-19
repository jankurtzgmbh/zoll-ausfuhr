namespace ZollAusfuhr.Composition;

/// <summary>Anchor type that identifies the composition assembly for tests and tooling.</summary>
public static class AssemblyReference
{
    /// <summary>Gets the assembly that contains this project.</summary>
    public static System.Reflection.Assembly Assembly => typeof(AssemblyReference).Assembly;
}

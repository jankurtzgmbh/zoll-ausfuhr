namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>A tenant logo that passed the check: the file content and the size in pixels read from its header.</summary>
/// <param name="Content">The PNG or JPEG file.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
public sealed record LogoView(ReadOnlyMemory<byte> Content, int Width, int Height);

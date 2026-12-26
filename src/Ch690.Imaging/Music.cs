namespace Ch690.Imaging;

/// <summary>The song being played by any program.</summary>
/// <param name="Cover">An encoded image, or null when the program does not offer one.</param>
public sealed record Music(string Title, string Artist, byte[]? Cover);

namespace CLarp.Studio;

public sealed record StudioCommandRequest(
    StudioCommandKind Kind,
    string Argument = "",
    string OriginalText = "");


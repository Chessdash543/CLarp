namespace CLarp.Cli;

public sealed record CommandResult(
    int ExitCode,
    string StandardOutput = "",
    string StandardError = "",
    bool WriteStreamsVerbatim = false);

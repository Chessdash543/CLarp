namespace CLarp.Compiler.Execution;

public sealed record NativeExecutionResult(
    NativeExecutionFailure Failure,
    NativeBuildResult? Build = null,
    int? ExitCode = null,
    string StandardOutput = "",
    string StandardError = "",
    string ErrorMessage = "",
    int? NativeErrorCode = null,
    string TemporaryDirectory = "",
    string CleanupWarning = "")
{
    public bool Success =>
        Failure == NativeExecutionFailure.None
        && ExitCode is not null;

    public bool PolicyBlocked =>
        Failure == NativeExecutionFailure.ProcessStart
        && NativeErrorCode is 4551 or 1260;
}


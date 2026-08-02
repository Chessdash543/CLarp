namespace CLarp.Compiler.Execution;

public enum NativeExecutionFailure
{
    None,
    BuildRejected,
    UnsupportedHost,
    TemporaryStorage,
    ProcessStart,
    Timeout,
    OutputLimit,
    StreamCapture,
}

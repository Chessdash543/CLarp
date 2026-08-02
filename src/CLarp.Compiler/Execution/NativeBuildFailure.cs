namespace CLarp.Compiler.Execution;

public enum NativeBuildFailure
{
    None,
    InvalidInputPath,
    InvalidInputExtension,
    InputSymbolicLink,
    InvalidOutputPath,
    InvalidOutputExtension,
    InputOutputCollision,
    SourceEncoding,
    SourceRead,
    FrontendRejected,
    BackendRejected,
    OutputDirectoryMissing,
    OutputWrite,
}

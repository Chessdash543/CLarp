namespace CLarp.Studio;

public sealed record StudioOperationResult(
    bool Completed,
    string StandardOutput = "",
    string StandardError = "",
    bool IsProgramExecution = false,
    int? ProgramExitCode = null,
    string ArtifactPath = "")
{
    public bool Succeeded =>
        Completed
        && (!IsProgramExecution || ProgramExitCode == 0);
}

namespace CLarp.Compiler.Execution;

/// <summary>
/// Native targets that the bootstrap compiler can emit for the current host.
/// </summary>
public enum NativeTarget
{
    Unsupported,
    WindowsX64,
    LinuxX64,
}

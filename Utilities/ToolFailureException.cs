namespace Sage.Utilities
{
    /// <summary>
    /// An expected failure of an external tool or the environment (native toolchain, process start, linker)
    /// that is not a language diagnostic. Reported as <see cref="DiagnosticCatalog.ToolFailureCode"/>, unlike
    /// unexpected exceptions, which are internal compiler errors.
    /// </summary>
    public sealed class ToolFailureException(string message, Exception? inner = null) : Exception(message, inner);
}

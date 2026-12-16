namespace Vgc;

/// <summary>
/// The vgc entry point.
///
/// vgc is a command-line video generator for agents. Every command prints a
/// JSON envelope to stdout, errors go to stderr as JSON, and the exit code
/// carries the failure class. Run <c>vgc &lt;command&gt; --help</c> for the
/// full documentation of any command.
/// </summary>
public static class Program
{
    public static Task<int> Main(string[] args) => Cli.AppBuilder.RunAsync(args);
}

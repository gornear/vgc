namespace Vgc.Core;

/// <summary>
/// Exit codes shared by every command. Agents branch on these instead of
/// parsing error text, so the mapping is part of the public contract.
/// </summary>
public static class ExitCode
{
    public const int Success = 0;
    public const int General = 1;
    public const int Usage = 2;
    public const int Config = 3;
    public const int Api = 4;
    public const int Timeout = 5;
    public const int TaskFailed = 6;
    public const int Network = 7;
}

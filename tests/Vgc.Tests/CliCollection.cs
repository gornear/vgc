using Xunit;

namespace Vgc.Tests;

/// <summary>
/// Tests that swap the process-wide output writers must not run in parallel
/// with each other.
/// </summary>
[CollectionDefinition("cli", DisableParallelization = true)]
public sealed class CliCollection { }

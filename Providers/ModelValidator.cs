using Vgc.Core;

namespace Vgc.Providers;

/// <summary>
/// Parameter checks shared by every provider. The rules come from the model
/// capability table, so a bad value is rejected before a paid request is sent.
/// </summary>
public static class ModelValidator
{
    public static void ValidateDuration(int duration, ModelInfo model)
    {
        if (duration == -1)
        {
            return;
        }
        if (duration < model.DurationMin || duration > model.DurationMax)
        {
            throw VgcException.Usage(
                $"Duration {duration}s is out of range for {model.Key} "
                + $"({model.DurationMin}-{model.DurationMax}s, or -1 to let the model decide).");
        }
    }

    /// <summary>
    /// Return the model's canonical spelling of a resolution, or throw when the
    /// model does not support it.
    ///
    /// The comparison ignores case so a caller may write 480P or 480p, but the
    /// value sent to the API is always the model's own spelling: Ark wants
    /// lowercase and Bailian wants uppercase, and sending the wrong one is
    /// rejected.
    /// </summary>
    public static string ValidateResolution(string resolution, ModelInfo model)
    {
        var canonical = model.Resolutions.FirstOrDefault(
            r => string.Equals(r, resolution, StringComparison.OrdinalIgnoreCase));
        if (canonical is null)
        {
            throw VgcException.Usage(
                $"Resolution '{resolution}' is not supported by {model.Key}. "
                + $"Available: {string.Join(", ", model.Resolutions)}.");
        }
        return canonical;
    }

    public static string ValidateRatio(string ratio, ModelInfo model)
    {
        var canonical = model.Ratios.FirstOrDefault(
            r => string.Equals(r, ratio, StringComparison.OrdinalIgnoreCase));
        if (canonical is null)
        {
            throw VgcException.Usage(
                $"Ratio '{ratio}' is not supported by {model.Key}. "
                + $"Available: {string.Join(", ", model.Ratios)}.");
        }
        return canonical;
    }
}

namespace TodoApi.Observability;

/// <summary>
/// Fault injection settings ("Chaos" section, or Chaos__ErrorRate / Chaos__SlowRate / Chaos__SlowDelayMs).
/// Both rates default to 0, so chaos is off unless it is switched on explicitly.
/// </summary>
public sealed class ChaosOptions
{
    public const string SectionName = "Chaos";

    /// <summary>Probability (0..1) that an /api request fails with HTTP 500.</summary>
    public double ErrorRate { get; set; }

    /// <summary>Probability (0..1) that an /api request is delayed by <see cref="SlowDelayMs"/>.</summary>
    public double SlowRate { get; set; }

    public int SlowDelayMs { get; set; } = 1500;
}

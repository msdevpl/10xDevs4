using System.ComponentModel.DataAnnotations;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence;

// Bound from the "ConnectionStrings" configuration section. Exists only to fail the API at
// startup (ValidateOnStart) when ConnectionStrings:Default is missing or empty; the DbContext
// registration reads the raw value itself, so the design-time tools need no connection string.
public sealed class DatabaseOptions
{
    public const string SectionName = "ConnectionStrings";

    // [Required] also rejects an empty string (AllowEmptyStrings is false by default).
    [Required]
    public string Default { get; init; } = string.Empty;
}

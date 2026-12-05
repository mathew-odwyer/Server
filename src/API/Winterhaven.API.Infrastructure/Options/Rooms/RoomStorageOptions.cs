using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Winterhaven.API.Infrastructure.Options.Rooms;

[ExcludeFromCodeCoverage]
public sealed class RoomStorageOptions
{
    [Required(AllowEmptyStrings = false)]
    public required string BasePath { get; set; }

    [Required(AllowEmptyStrings = false)]
    public string ManifestFileName { get; set; }
}

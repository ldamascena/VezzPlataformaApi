using System.ComponentModel.DataAnnotations;

namespace Vezz.Infrastructure.Security;

public class JwtOptions
{
    [Required] public string Issuer { get; set; } = "";
    [Required] public string Audience { get; set; } = "";

    // HMAC-SHA256 exige pelo menos 256 bits.
    [Required, MinLength(32)] public string Key { get; set; } = "";

    [Range(1, 1440)] public int ExpiraEmMinutos { get; set; } = 60;
}

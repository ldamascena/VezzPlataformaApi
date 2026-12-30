using System.ComponentModel.DataAnnotations;

namespace Vezz.Infrastructure.Security;

public class JwtOptions
{
    [Required] public string Issuer { get; set; } = "";
    [Required] public string Audience { get; set; } = "";

    // HMAC-SHA256 exige pelo menos 256 bits.
    [Required, MinLength(32)] public string Key { get; set; } = "";

    [Range(1, 1440)] public int ExpiraEmMinutos { get; set; } = 60;

    /// <summary>Vida do refresh token (a sessão no app). Renova a cada uso.</summary>
    [Range(1, 365)] public int RefreshExpiraEmDias { get; set; } = 30;
}

namespace Message_Backend.Domain.Models.RSA;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string PublicKeyLocation { get; set; } = "";
    public string PrivateKeyLocation { get; set; } = "";
    public int MinutesBeforeExpiry { get; set; } = 60;
}

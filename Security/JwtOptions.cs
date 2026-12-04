namespace Car.Api.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "CarMvp";
    public string Audience { get; set; } = "CarMvp.Client";
    public string SigningKey { get; set; } = "ChangeThisDevelopmentOnlySigningKey1234567890";
    public int ExpiryMinutes { get; set; } = 120;
}

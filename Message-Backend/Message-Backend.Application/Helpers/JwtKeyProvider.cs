using System.Security.Cryptography;
using Message_Backend.Domain.Models.RSA;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Message_Backend.Application.Helpers;

/// <summary>
/// Loads the RSA key pair used to sign and validate JWTs. Paths come from configuration
/// (so they can be overridden with environment variables or Docker secrets) and relative
/// paths are resolved against the application's content root, not the current directory.
/// </summary>
public sealed class JwtKeyProvider
{
    public JwtOptions Options { get; }
    public RsaSecurityKey SigningKey { get; }
    public RsaSecurityKey ValidationKey { get; }

    public JwtKeyProvider(IOptions<JwtOptions> options, IHostEnvironment environment)
    {
        Options = options.Value;
        SigningKey = new RsaSecurityKey(Load(Options.PrivateKeyLocation, environment));
        ValidationKey = new RsaSecurityKey(Load(Options.PublicKeyLocation, environment));
    }

    private static RSA Load(string location, IHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(location))
            throw new InvalidOperationException("JWT key location is not configured (Jwt:PrivateKeyLocation / Jwt:PublicKeyLocation)");
        var path = Path.IsPathRooted(location) ? location : Path.Combine(environment.ContentRootPath, location);
        if (!File.Exists(path))
            throw new FileNotFoundException("RSA key not found", path);
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(path));
        return rsa;
    }
}

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Cbo.Core.Accounts;
using Cbo.Core.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Cbo.Api.Authentication;

public class JwtTokenService(IOptions<JwtOptions> options) : IJwtTokenService
{
    public const string SecurityStampClaimType = "stamp";

    private readonly JwtOptions _options = options.Value;

    public string CreateToken(ApplicationUser user)
    {
        string userName = user.UserName ?? throw new InvalidOperationException($"User {user.Id} has no username.");
        string securityStamp = user.SecurityStamp ?? throw new InvalidOperationException($"User {user.Id} has no security stamp.");

        long issuedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        List<Claim> claims = new()
        {
            // Standard JWT claims
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, issuedAt.ToString(), ClaimValueTypes.Integer64),

            // OIDC standard claims
            new(JwtRegisteredClaimNames.Name, user.FullName ?? string.Empty),
            new("preferred_username", userName),

            // Checked on every request, so rotating the stamp revokes the user's tokens
            new(SecurityStampClaimType, securityStamp)
        };

        // Email is optional, so an account without one gets no email claims
        if (user.Email is not null)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Email, user.Email));
            claims.Add(new Claim("email_verified", user.EmailConfirmed.ToString().ToLower()));
        }

        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(_options.Key));
        SigningCredentials credentials = new(key, SecurityAlgorithms.HmacSha256);

        JwtSecurityToken token = new(
            _options.Issuer,
            _options.Audience,
            claims,
            expires: DateTime.UtcNow.AddDays(_options.LifetimeDays),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

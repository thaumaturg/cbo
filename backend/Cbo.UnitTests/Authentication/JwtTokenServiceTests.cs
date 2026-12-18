using System;
using Cbo.Api.Authentication;
using Cbo.Core.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Cbo.UnitTests.Authentication;

public class JwtTokenServiceTests
{
    private const int LifetimeDays = 3;
    private const string AliceStamp = "STAMP-1";

    private static readonly Guid s_aliceId = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");
    private static readonly TimeSpan s_clockTolerance = TimeSpan.FromSeconds(5);

    private static readonly IOptions<JwtOptions> s_tokenOptions = Options.Create(new JwtOptions
    {
        Key = "test-signing-key-that-is-long-enough-for-hmac-sha256",
        Issuer = "https://cbo.test",
        Audience = "https://cbo.test",
        LifetimeDays = LifetimeDays,
    });

    private static ApplicationUser CreateAlice() => new()
    {
        Id = s_aliceId,
        UserName = "alice",
        Email = "alice@example.com",
        SecurityStamp = AliceStamp,
    };

    [Fact]
    public void An_issued_token_carries_the_users_id_and_security_stamp()
    {
        string token = new JwtTokenService(s_tokenOptions).CreateToken(CreateAlice());

        JsonWebToken jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        Assert.Equal(s_aliceId.ToString(), jwt.Subject);
        Assert.Equal(AliceStamp, jwt.GetClaim(JwtTokenService.SecurityStampClaimType).Value);
    }

    [Fact]
    public void An_issued_token_carries_the_users_email()
    {
        string token = new JwtTokenService(s_tokenOptions).CreateToken(CreateAlice());

        JsonWebToken jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        Assert.Equal("alice@example.com", jwt.GetClaim(JwtRegisteredClaimNames.Email).Value);
    }

    [Fact]
    public void A_token_for_a_user_without_an_email_has_no_email_claims()
    {
        ApplicationUser alice = CreateAlice();
        alice.Email = null;

        string token = new JwtTokenService(s_tokenOptions).CreateToken(alice);

        JsonWebToken jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        Assert.False(jwt.TryGetClaim(JwtRegisteredClaimNames.Email, out _));
        Assert.False(jwt.TryGetClaim("email_verified", out _));
    }

    [Fact]
    public void An_issued_token_expires_after_the_configured_lifetime()
    {
        string token = new JwtTokenService(s_tokenOptions).CreateToken(CreateAlice());

        JsonWebToken jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        TimeSpan expected = TimeSpan.FromDays(LifetimeDays);
        Assert.InRange(jwt.ValidTo - jwt.IssuedAt, expected - s_clockTolerance, expected + s_clockTolerance);
    }
}

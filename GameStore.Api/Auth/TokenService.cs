using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
namespace GameStore.Api.Auth
{
    // create signed JWTs for users who logged in
    public class TokenService(IOptions<JwtOptions> options) : ITokenService
    {
        public string CreateToken(string username)
        {
            var jwt = options.Value;

            // same key as validation in program.cs, so the server can verify the signature
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key));

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = jwt.Issuer,
                Audience = jwt.Audience,
                Subject = new ClaimsIdentity(
                    [
                    new Claim(JwtRegisteredClaimNames.Sub, username), // who the token is about
                    new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()), // unique id for this token
                    ]),
                Expires = DateTime.UtcNow.AddMinutes(jwt.ExpiryMinutes),
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256Signature)
            };
            return new JsonWebTokenHandler().CreateToken(descriptor);
        }
    }
}

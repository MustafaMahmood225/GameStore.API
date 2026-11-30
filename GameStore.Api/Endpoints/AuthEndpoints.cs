using GameStore.Api.Auth;
using GameStore.Api.Dtos;

namespace GameStore.Api.Endpoints
{
    public static class AuthEndpoints
    {

        public static void MapAuthEndpoints(this WebApplication app)
        {

            var group = app.MapGroup("/auth");


            group.MapPost("/login", (LoginRequestDTO request, ITokenService tokenService, IConfiguration config) =>
            {
                var username = config["DemoUser:Username"];
                var password = config["DemoUser:Password"];

                if (request.Username != username || request.Password != password)
                {
                    return Results.Unauthorized();
                }

                var token = tokenService.CreateToken(request.Username);
                return Results.Ok(new LoginResponseDTO(token));
            });
        }
    }
}

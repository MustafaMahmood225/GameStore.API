using GameStore.Api.Auth;
using GameStore.Api.Data;
using GameStore.Api.Dtos;
using GameStore.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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

            // this request will be async since it contains DB access
            group.MapPost("/register", async (RegisterRequestDTO request, GameStoreContext dbContext,IPasswordHasher<User> hasher ) =>
            {
                // check if username already exists
                if (await dbContext.Users.AnyAsync(user => user.Username == request.Username))
                {
                    return Results.Conflict("user already exists");
                }

                // create the user then hash the password
                var user = new User { Username = request.Username, PasswordHash = string.Empty };
                user.PasswordHash = hasher.HashPassword(user, request.Password);

                // save to DB
                dbContext.Users.Add(user); // this add wont touch the DB so ok if not async
                await dbContext.SaveChangesAsync();

                // 201 with no body: never send the User back, it contains the password hash
                return Results.Created();
            });

               
        }
    }
}

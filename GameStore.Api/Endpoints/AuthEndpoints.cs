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


            group.MapPost("/login", async (LoginRequestDTO request, ITokenService tokenService, GameStoreContext dbContext, IPasswordHasher<User> hasher) =>
            {
                var user = await dbContext.Users.FirstOrDefaultAsync(user => user.Username == request.Username); // first or default checks for first match  and returns user, returns null if no match found

                if (user is null)
                {
                    return Results.Unauthorized();
                }

                var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

                if (result == PasswordVerificationResult.Failed)
                {
                    return Results.Unauthorized();
                }

                var token = tokenService.CreateToken(request.Username, user.Role);
                return Results.Ok(new LoginResponseDTO(token));
            });

            // this request will be async since it contains DB access
            group.MapPost("/register", async (RegisterRequestDTO request, GameStoreContext dbContext,IPasswordHasher<User> hasher ) =>
            {
                // check if username already exists
                if (await dbContext.Users.AnyAsync(user => user.Username == request.Username)) // any checks for atleast one match and returns bool
                {
                    return Results.Conflict("user already exists");
                }

                // create the user then hash the password
                var user = new User { Username = request.Username, PasswordHash = string.Empty, Role = Roles.User };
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

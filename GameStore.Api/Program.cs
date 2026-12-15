using GameStore.Api.Data;
using GameStore.Api.Endpoints;
using Scalar.AspNetCore;
using Serilog;
using GameStore.Api.Services;
using GameStore.Api.ExceptionHandlers;
using GameStore.Api.Auth;
using Microsoft.IdentityModel.Tokens; // TokenValidationParameters, SymmetricSecurityKey
using System.Text; // Encoding.UTF8
using Microsoft.AspNetCore.Identity;
using GameStore.Api.Models; 

// The builder object is used to configure services for the program.
var builder = WebApplication.CreateBuilder(args);

// WHY: UseSerilog replaces the built-in logging system with Serilog. Everything that
// already calls ILogger (your endpoints, EF Core, ASP.NET itself) now flows through it.
// ReadFrom.Configuration lets us configure levels and destinations in appsettings.json
// instead of hard-coding them, so you can change logging without recompiling.
// ReadFrom.Services lets Serilog use anything registered in dependency injection.
builder.Host.UseSerilog((context,services,configuration) => 
configuration.ReadFrom.Configuration(context.Configuration)
.ReadFrom.Services(services));

builder.Services.AddOpenApi();
// WHY: AddValidation() registers the validation services that power your [Required],
// [Range], and [StringLength] attributes on DTOs.
builder.Services.AddValidation();

// WHY: AddProblemDetails() tells ASP.NET to format unhandled errors as structured JSON
// (RFC 7807 "Problem Details") instead of a raw HTML error page.
// This makes errors easy for clients (mobile apps, React, etc.) to parse and display.
builder.Services.AddProblemDetails();


// WHY: Registers the handler with dependency injection. UseExceptionHandler()
//  finds every registered IExceptionHandler and calls them in order.
// Without this line the class exists but nothing ever calls it.
builder.Services.AddExceptionHandler<BadHttpRequestExceptionHandler>();


// this will add the capability to cache data in memory, which is useful for caching frequently accessed data like genre lists,
builder.Services.AddMemoryCache();

builder.AddGameStoreDb();


// Tells dependency injection "when something asks for IGamesService, create a
// GamesService". AddScoped means one instance per HTTP request, which is required
// because GamesService depends on the scoped GameStoreContext.

// Dependency Injection (DI) is a design pattern where a class receives its required tools (dependencies)
// from an external container (service container) rather than creating them itself.
// This approach decouples your code, making it easier to swap out dependencies,
// manage configurations centrally in Program.cs, and safely mock external services during testing.

// The container also needs to know how long each tool should live:
// - Transient:  A brand new instance is created every time a class asks for it.
// - Scoped:     A new instance is created once per HTTP request, shared within that request.
// - Singleton:  A single instance is created once and shared by everyone for the app's lifetime.
builder.Services.AddScoped<IGamesService, GamesService>();

builder.Services.AddScoped<IOrdersService, OrdersService>();

builder.Services.AddSingleton<ITokenService, TokenService>();

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// Authentication: who is the caller?
// Read the Jwt settings (Key comes from user-secrets). Stop at startup if they're missing.
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("Missing JWT settings");

// HS256 needs a key of at least 32 bytes.
if (string.IsNullOrWhiteSpace(jwtOptions.Key) || Encoding.UTF8.GetBytes(jwtOptions.Key).Length < 32)
{
    throw new InvalidOperationException("JWT key must be set and be at least 32 bytes long");
}

// this will let other classes ask for JwtOptions in their constructor and get the values from appsettings.json using dependency injection
builder.Services.Configure<JwtOptions>
    (builder.Configuration.GetSection(JwtOptions.SectionName));


builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwtOptions.Issuer,
        ValidAudience = jwtOptions.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key))
    };
});

// Authorization: is the caller allowed? Policies are named rules endpoints can require.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.Admin));


var app = builder.Build();


// WHY: By default ASP.NET writes several log lines per request. This middleware replaces
// them with a single summary line, such as "HTTP GET /games responded 200 in 12.3 ms".
// It goes before UseExceptionHandler so it wraps it: the exception handler turns an
// exception into a response first, and this middleware then logs the final status.
// A bad request is logged as 400, and a real crash is still logged as 500.
app.UseSerilogRequestLogging();


// WHY: UseExceptionHandler() is middleware — it sits between the client and your endpoints
// and catches any unhandled exception, returning a clean JSON error response instead of crashing.
// WHY: UseStatusCodePages() converts bare HTTP errors (like a plain 404) into the same
// structured JSON format, so error responses are consistent throughout your API.
app.UseExceptionHandler();
app.UseStatusCodePages();

// First find out who is calling, then check what they may do. Both before the endpoints.
app.UseAuthentication();
app.UseAuthorization();


if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}


app.MapGamesEndpoints();
app.MapGenresEndpoints();
app.MapAuthEndpoints();
app.MapOrdersEndpoints();

app.MigrateDb();

app.Run();

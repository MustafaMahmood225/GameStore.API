using System.Security.Claims;

namespace GameStore.Api.Auth
{
    // WHY: Adds GetUserId() to ClaimsPrincipal (the logged-in user), so every endpoint
    // reads the Id from the token the same way instead of copying the parsing code.
    public static class ClaimsPrincipalExtensions
    {
        // the logged-in user's Id from the token, or null if it's missing or not a number
        public static int? GetUserId(this ClaimsPrincipal user)
        {
           var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
            
            return int.TryParse(value, out var id) ? id : null;
        }
    }
}

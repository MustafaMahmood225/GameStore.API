using System.ComponentModel.DataAnnotations;

namespace GameStore.Api.Dtos
{
    public record RegisterRequestDTO
    (
        [Required][StringLength(50)]string Username,
        [Required][StringLength(100, MinimumLength = 10, ErrorMessage = "Password must be between 10 and 100 characters")]string Password
    );
    
}

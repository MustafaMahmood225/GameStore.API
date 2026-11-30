using System.ComponentModel.DataAnnotations;

namespace GameStore.Api.Dtos
{
    public record LoginRequestDTO(
       [Required] string Username,
       [Required] string Password
    );


}

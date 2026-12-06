using System.ComponentModel.DataAnnotations;

namespace ZgloszeniaWspolnoty.Contracts.Auth;

// A class with settable properties, not a positional record: the client binds it two-way in an
// EditForm (@bind-Value doesn't compile against init-only properties), and both Blazor's
// DataAnnotationsValidator and MVC model validation read the attributes from the properties.
public sealed class LoginRequest
{
    [Required(ErrorMessage = "Podaj adres e-mail.")]
    [EmailAddress(ErrorMessage = "Podaj poprawny adres e-mail.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Podaj hasło.")]
    public string Password { get; set; } = string.Empty;
}

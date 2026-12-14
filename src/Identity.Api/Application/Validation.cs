using Identity.Api.Domain;

namespace Identity.Api.Application;

public static class Validation
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;

    /// <summary>Field errors in the shape of ASP.NET Core's ValidationProblem, empty when valid.</summary>
    public static Dictionary<string, string[]> Check(RegisterRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var email = request.Email?.Trim() ?? "";
        if (email.Length == 0 || email.Length > User.EmailMaxLength || !email.Contains('@') || email.StartsWith('@') || email.EndsWith('@'))
            errors["email"] = ["Enter a valid email address."];

        var password = request.Password ?? "";
        if (password.Length < PasswordMinLength)
            errors["password"] = [$"Use at least {PasswordMinLength} characters."];
        else if (password.Length > PasswordMaxLength)
            errors["password"] = [$"Use at most {PasswordMaxLength} characters."];

        var name = request.DisplayName?.Trim() ?? "";
        if (name.Length == 0)
            errors["displayName"] = ["Enter your name."];
        else if (name.Length > User.DisplayNameMaxLength)
            errors["displayName"] = [$"Use at most {User.DisplayNameMaxLength} characters."];

        return errors;
    }
}

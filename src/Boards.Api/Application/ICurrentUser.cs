namespace Boards.Api.Application;

/// <summary>The signed-in user making the request (from the access token).</summary>
public interface ICurrentUser
{
    Guid Id { get; }
    string DisplayName { get; }
    string Email { get; }
}

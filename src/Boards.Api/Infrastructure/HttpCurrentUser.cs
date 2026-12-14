using Boards.Api.Application;
using BuildingBlocks.Auth;

namespace Boards.Api.Infrastructure;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("No request in progress.");

    public Guid Id => Context.User.GetUserId();
    public string DisplayName => Context.User.GetDisplayName();
    public string Email => Context.User.GetEmail();
}

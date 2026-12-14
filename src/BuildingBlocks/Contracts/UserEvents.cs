namespace BuildingBlocks.Contracts;

/// <summary>A new account, published by Identity.Api to <c>identity.events</c>.</summary>
public sealed record UserRegistered : IntegrationEvent
{
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string DisplayName { get; init; }
}

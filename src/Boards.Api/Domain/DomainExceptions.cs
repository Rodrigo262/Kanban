namespace Boards.Api.Domain;

/// <summary>A business rule was violated (invalid input or operation).</summary>
public class DomainException(string message) : Exception(message);

/// <summary>A referenced entity does not exist.</summary>
public sealed class NotFoundException(string entity, Guid id)
    : DomainException($"{entity} '{id}' was not found.")
{
    public string Entity { get; } = entity;
    public Guid Id { get; } = id;
}

/// <summary>The client acted on an outdated version of an entity.</summary>
public sealed class ConcurrencyConflictException(string entity, Guid id, int expectedVersion, int actualVersion)
    : DomainException($"{entity} '{id}' was modified by someone else (expected version {expectedVersion}, current version {actualVersion}).")
{
    public int ExpectedVersion { get; } = expectedVersion;
    public int ActualVersion { get; } = actualVersion;
}

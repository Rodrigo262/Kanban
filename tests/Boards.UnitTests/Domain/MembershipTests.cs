using Boards.Api.Domain;
using Shouldly;

namespace Boards.UnitTests.Domain;

public class MembershipTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _ana = Guid.NewGuid();
    private readonly Board _board;

    public MembershipTests() => _board = new Board("Sprint 1", _owner, Now);

    [Fact]
    public void NewBoard_HasItsCreatorAsOwner()
    {
        _board.Members.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            m => m.UserId.ShouldBe(_owner),
            m => m.Role.ShouldBe(BoardRole.Owner));
    }

    [Fact]
    public void EnsureMember_ForAStranger_ThrowsNotFound_LikeAMissingBoard()
    {
        var ex = Should.Throw<NotFoundException>(() => _board.EnsureMember(Guid.NewGuid()));

        ex.Entity.ShouldBe("Board");
        ex.Id.ShouldBe(_board.Id);
    }

    [Fact]
    public void AddMember_AddsAMemberAfterTheOwner()
    {
        _board.AddMember(_ana, Now.AddMinutes(1));

        _board.Members.Select(m => (m.UserId, m.Role)).ShouldBe([(_owner, BoardRole.Owner), (_ana, BoardRole.Member)]);
    }

    [Fact]
    public void AddMember_Twice_ThrowsConflict()
    {
        _board.AddMember(_ana, Now);

        Should.Throw<ConflictException>(() => _board.AddMember(_ana, Now));
    }

    [Fact]
    public void EnsureOwner_ForAMember_ThrowsForbidden()
    {
        _board.AddMember(_ana, Now);

        Should.Throw<ForbiddenException>(() => _board.EnsureOwner(_ana));
        Should.NotThrow(() => _board.EnsureOwner(_owner));
    }

    [Fact]
    public void RemoveMember_ByTheOwner_UnassignsTheirCards()
    {
        _board.AddMember(_ana, Now);
        var card = _board.AddCard(_board.AddColumn("To do").Id, "Login");
        _board.AssignCard(card.Id, _ana, card.Version, out _);
        var version = card.Version;

        _board.RemoveMember(_ana, removedBy: _owner);

        _board.IsMember(_ana).ShouldBeFalse();
        card.AssigneeId.ShouldBeNull();
        card.Version.ShouldBe(version + 1);
    }

    [Fact]
    public void RemoveMember_Themselves_LetsAMemberLeave()
    {
        _board.AddMember(_ana, Now);

        _board.RemoveMember(_ana, removedBy: _ana);

        _board.IsMember(_ana).ShouldBeFalse();
    }

    [Fact]
    public void RemoveMember_SomeoneElse_ByAMember_ThrowsForbidden()
    {
        var bea = Guid.NewGuid();
        _board.AddMember(_ana, Now);
        _board.AddMember(bea, Now);

        Should.Throw<ForbiddenException>(() => _board.RemoveMember(bea, removedBy: _ana));
    }

    [Fact]
    public void RemoveMember_TheOwner_Throws()
    {
        Should.Throw<DomainException>(() => _board.RemoveMember(_owner, removedBy: _owner));
    }

    [Fact]
    public void AssignCard_ToAMember_IncreasesTheVersion()
    {
        _board.AddMember(_ana, Now);
        var card = _board.AddCard(_board.AddColumn("To do").Id, "Login");

        var changed = _board.AssignCard(card.Id, _ana, expectedVersion: 1, out var assigned);

        changed.ShouldBeTrue();
        assigned.AssigneeId.ShouldBe(_ana);
        assigned.Version.ShouldBe(2);
    }

    [Fact]
    public void AssignCard_ToTheSameAssignee_ChangesNothing()
    {
        var card = _board.AddCard(_board.AddColumn("To do").Id, "Login");
        _board.AssignCard(card.Id, _owner, 1, out _);

        var changed = _board.AssignCard(card.Id, _owner, 2, out var same);

        changed.ShouldBeFalse();
        same.Version.ShouldBe(2);
    }

    [Fact]
    public void AssignCard_ToANonMember_Throws()
    {
        var card = _board.AddCard(_board.AddColumn("To do").Id, "Login");

        Should.Throw<DomainException>(() => _board.AssignCard(card.Id, Guid.NewGuid(), 1, out _));
    }

    [Fact]
    public void AssignCard_WithAStaleVersion_ThrowsConflict()
    {
        var card = _board.AddCard(_board.AddColumn("To do").Id, "Login");
        _board.MoveCard(card.Id, card.ColumnId, 0, 1);

        Should.Throw<ConcurrencyConflictException>(() => _board.AssignCard(card.Id, _owner, 1, out _));
    }

    [Fact]
    public void AssignCard_ToNull_Unassigns()
    {
        var card = _board.AddCard(_board.AddColumn("To do").Id, "Login");
        _board.AssignCard(card.Id, _owner, 1, out _);

        _board.AssignCard(card.Id, null, 2, out var unassigned);

        unassigned.AssigneeId.ShouldBeNull();
    }
}

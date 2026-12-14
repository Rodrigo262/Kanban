using Activity.Api.Domain;
using BuildingBlocks.Contracts;
using Shouldly;

namespace Activity.IntegrationTests;

public class ActivityTextTests
{
    private static readonly Guid Board = Guid.NewGuid();

    [Fact]
    public void CardMovedWithinAColumn_ReadsAsReordered()
    {
        var column = Guid.NewGuid();
        var entry = ActivityText.Describe(new CardMoved
        {
            BoardId = Board, CardId = Guid.NewGuid(), Title = "Login",
            FromColumnId = column, FromColumnTitle = "Doing", ToColumnId = column, ToColumnTitle = "Doing",
            Position = 1, Version = 3,
        });

        entry!.Summary.ShouldBe("Someone reordered “Login” in Doing");
    }

    [Fact]
    public void ColumnMoved_ShowsAOneBasedPosition()
    {
        var entry = ActivityText.Describe(new ColumnMoved { BoardId = Board, ColumnId = Guid.NewGuid(), Title = "Done", Position = 0 });

        entry!.Summary.ShouldBe("Someone moved the column “Done” to position 1");
    }

    [Fact]
    public void BoardDeleted_IsNotAHistoryEntry()
    {
        ActivityText.Describe(new BoardDeleted { BoardId = Board, Name = "Old" }).ShouldBeNull();
    }

    [Fact]
    public void Summary_StartsWithWhoMadeTheChange()
    {
        var entry = ActivityText.Describe(new CardCreated
        {
            BoardId = Board, CardId = Guid.NewGuid(), ColumnId = Guid.NewGuid(), ColumnTitle = "To do",
            Title = "Login", Position = 0, Version = 1, ActorId = Guid.NewGuid(), ActorName = "Ana",
        });

        entry!.Summary.ShouldBe("Ana added “Login” to To do");
    }

    [Fact]
    public void CardAssigned_ReadsAsAssignedTookOrUnassigned()
    {
        var ana = Guid.NewGuid();
        var assigned = new CardAssigned
        {
            BoardId = Board, CardId = Guid.NewGuid(), Title = "Login", BoardName = "Launch",
            AssigneeId = Guid.NewGuid(), AssigneeName = "Bea", Version = 2, ActorId = ana, ActorName = "Ana",
        };

        ActivityText.Describe(assigned)!.Summary.ShouldBe("Ana assigned “Login” to Bea");
        ActivityText.Describe(assigned with { AssigneeId = ana, AssigneeName = "Ana" })!.Summary.ShouldBe("Ana took “Login”");
        ActivityText.Describe(assigned with { AssigneeId = null, AssigneeName = null })!.Summary.ShouldBe("Ana unassigned “Login”");
    }

    [Fact]
    public void MemberRemoved_ByThemselves_ReadsAsLeaving()
    {
        var bea = Guid.NewGuid();
        var removed = new MemberRemoved { BoardId = Board, UserId = bea, DisplayName = "Bea", ActorId = bea, ActorName = "Bea" };

        ActivityText.Describe(removed)!.Summary.ShouldBe("Bea left the board");
        ActivityText.Describe(removed with { ActorId = Guid.NewGuid(), ActorName = "Ana" })!.Summary.ShouldBe("Ana removed Bea from the board");
    }
}

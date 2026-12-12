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

        entry!.Summary.ShouldBe("“Login” reordered in Doing");
    }

    [Fact]
    public void ColumnMoved_ShowsAOneBasedPosition()
    {
        var entry = ActivityText.Describe(new ColumnMoved { BoardId = Board, ColumnId = Guid.NewGuid(), Title = "Done", Position = 0 });

        entry!.Summary.ShouldBe("Column “Done” moved to position 1");
    }

    [Fact]
    public void BoardDeleted_IsNotAHistoryEntry()
    {
        ActivityText.Describe(new BoardDeleted { BoardId = Board, Name = "Old" }).ShouldBeNull();
    }
}

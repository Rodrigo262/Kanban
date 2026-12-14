using Boards.Api.Domain;
using Shouldly;

namespace Boards.UnitTests.Domain;

public class BoardTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_EmptyName_Throws(string? name)
    {
        Should.Throw<DomainException>(() => new Board(name!, Owner, Now));
    }

    [Fact]
    public void Constructor_NameTooLong_Throws()
    {
        Should.Throw<DomainException>(() => new Board(new string('a', Board.NameMaxLength + 1), Owner, Now));
    }

    [Fact]
    public void Constructor_TrimsName()
    {
        new Board("  Sprint 1  ", Owner, Now).Name.ShouldBe("Sprint 1");
    }

    [Fact]
    public void Rename_EmptyName_KeepsPreviousName()
    {
        var board = new Board("Sprint 1", Owner, Now);

        Should.Throw<DomainException>(() => board.Rename(" "));

        board.Name.ShouldBe("Sprint 1");
    }

    [Fact]
    public void AddColumn_AppendsColumnsWithConsecutivePositions()
    {
        var board = new Board("Sprint 1", Owner, Now);

        var todo = board.AddColumn("To do");
        var doing = board.AddColumn("Doing");
        var done = board.AddColumn("Done");

        board.Columns.ShouldBe([todo, doing, done]);
        board.Columns.Select(c => c.Position).ShouldBe([0, 1, 2]);
        todo.BoardId.ShouldBe(board.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void AddColumn_EmptyTitle_Throws(string title)
    {
        var board = new Board("Sprint 1", Owner, Now);

        Should.Throw<DomainException>(() => board.AddColumn(title));
        board.Columns.ShouldBeEmpty();
    }

    [Fact]
    public void RenameColumn_UnknownColumn_ThrowsNotFound()
    {
        var board = new Board("Sprint 1", Owner, Now);

        Should.Throw<NotFoundException>(() => board.RenameColumn(Guid.NewGuid(), "Doing"));
    }

    [Theory]
    [InlineData(0, new[] { "Done", "To do", "Doing" })]
    [InlineData(1, new[] { "To do", "Done", "Doing" })]
    [InlineData(2, new[] { "To do", "Doing", "Done" })]
    public void MoveColumn_ReordersAndRenumbers(int position, string[] expected)
    {
        var board = new Board("Sprint 1", Owner, Now);
        board.AddColumn("To do");
        board.AddColumn("Doing");
        var done = board.AddColumn("Done");

        board.MoveColumn(done.Id, position);

        board.Columns.Select(c => c.Title).ShouldBe(expected);
        board.Columns.Select(c => c.Position).ShouldBe([0, 1, 2]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void MoveColumn_PositionOutOfRange_Throws(int position)
    {
        var board = new Board("Sprint 1", Owner, Now);
        var todo = board.AddColumn("To do");
        board.AddColumn("Doing");
        board.AddColumn("Done");

        Should.Throw<DomainException>(() => board.MoveColumn(todo.Id, position));
    }

    [Fact]
    public void RemoveColumn_RenumbersRemainingColumns()
    {
        var board = new Board("Sprint 1", Owner, Now);
        var todo = board.AddColumn("To do");
        board.AddColumn("Doing");
        board.AddColumn("Done");

        board.RemoveColumn(todo.Id);

        board.Columns.Select(c => c.Title).ShouldBe(["Doing", "Done"]);
        board.Columns.Select(c => c.Position).ShouldBe([0, 1]);
    }
}

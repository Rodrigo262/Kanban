using Boards.Api.Domain;
using Shouldly;

namespace Boards.UnitTests.Domain;

public class CardTests
{
    private readonly Board _board = new("Sprint 1", Guid.NewGuid(), DateTimeOffset.UtcNow);
    private readonly Column _todo;
    private readonly Column _done;

    public CardTests()
    {
        _todo = _board.AddColumn("To do");
        _done = _board.AddColumn("Done");
    }

    private Card[] AddCards(Column column, params string[] titles) =>
        [.. titles.Select(t => _board.AddCard(column.Id, t))];

    private static string[] Titles(Column column) => [.. column.Cards.Select(c => c.Title)];

    private static int[] Positions(Column column) => [.. column.Cards.Select(c => c.Position)];

    [Fact]
    public void AddCard_AppendsAtTheEndWithVersionOne()
    {
        var cards = AddCards(_todo, "A", "B");

        Titles(_todo).ShouldBe(["A", "B"]);
        Positions(_todo).ShouldBe([0, 1]);
        cards.ShouldAllBe(c => c.Version == 1 && c.ColumnId == _todo.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddCard_EmptyTitle_Throws(string title)
    {
        Should.Throw<DomainException>(() => _board.AddCard(_todo.Id, title));
    }

    [Fact]
    public void AddCard_DescriptionTooLong_Throws()
    {
        Should.Throw<DomainException>(() =>
            _board.AddCard(_todo.Id, "A", new string('x', Card.DescriptionMaxLength + 1)));
    }

    [Fact]
    public void AddCard_UnknownColumn_ThrowsNotFound()
    {
        var ex = Should.Throw<NotFoundException>(() => _board.AddCard(Guid.NewGuid(), "A"));
        ex.Entity.ShouldBe("Column");
    }

    [Fact]
    public void UpdateCard_ChangesFieldsAndIncrementsVersion()
    {
        var card = _board.AddCard(_todo.Id, "A");

        _board.UpdateCard(card.Id, "  A2 ", "  details ", expectedVersion: 1);

        card.Title.ShouldBe("A2");
        card.Description.ShouldBe("details");
        card.Version.ShouldBe(2);
    }

    [Fact]
    public void UpdateCard_StaleVersion_ThrowsConflictAndKeepsCard()
    {
        var card = _board.AddCard(_todo.Id, "A");
        _board.UpdateCard(card.Id, "A2", null, expectedVersion: 1);

        var ex = Should.Throw<ConcurrencyConflictException>(() =>
            _board.UpdateCard(card.Id, "A3", null, expectedVersion: 1));

        ex.ActualVersion.ShouldBe(2);
        card.Title.ShouldBe("A2");
    }

    [Theory]
    [InlineData(0, new[] { "C", "A", "B", "D" })]
    [InlineData(1, new[] { "A", "C", "B", "D" })]
    [InlineData(2, new[] { "A", "B", "C", "D" })]
    [InlineData(3, new[] { "A", "B", "D", "C" })]
    public void MoveCard_WithinSameColumn_ReordersAndRenumbers(int position, string[] expected)
    {
        var cards = AddCards(_todo, "A", "B", "C", "D");

        _board.MoveCard(cards[2].Id, _todo.Id, position, expectedVersion: 1);

        Titles(_todo).ShouldBe(expected);
        Positions(_todo).ShouldBe([0, 1, 2, 3]);
    }

    [Fact]
    public void MoveCard_ToAnotherColumn_RenumbersSourceAndTarget()
    {
        var todo = AddCards(_todo, "A", "B", "C");
        AddCards(_done, "X", "Y");

        var moved = _board.MoveCard(todo[0].Id, _done.Id, 1, expectedVersion: 1);

        moved.ColumnId.ShouldBe(_done.Id);
        Titles(_todo).ShouldBe(["B", "C"]);
        Positions(_todo).ShouldBe([0, 1]);
        Titles(_done).ShouldBe(["X", "A", "Y"]);
        Positions(_done).ShouldBe([0, 1, 2]);
    }

    [Fact]
    public void MoveCard_ToEmptyColumn_PlacesCardAtPositionZero()
    {
        var card = _board.AddCard(_todo.Id, "A");

        _board.MoveCard(card.Id, _done.Id, 0, expectedVersion: 1);

        _todo.Cards.ShouldBeEmpty();
        _done.Cards.ShouldHaveSingleItem().Position.ShouldBe(0);
    }

    [Fact]
    public void MoveCard_IncrementsOnlyTheMovedCardVersion()
    {
        var cards = AddCards(_todo, "A", "B", "C");

        _board.MoveCard(cards[2].Id, _todo.Id, 0, expectedVersion: 1);

        cards[2].Version.ShouldBe(2);
        cards[0].Version.ShouldBe(1);
        cards[1].Version.ShouldBe(1);
    }

    [Fact]
    public void MoveCard_StaleVersion_ThrowsConflictAndDoesNotMove()
    {
        var card = _board.AddCard(_todo.Id, "A");
        _board.MoveCard(card.Id, _done.Id, 0, expectedVersion: 1);

        Should.Throw<ConcurrencyConflictException>(() =>
            _board.MoveCard(card.Id, _todo.Id, 0, expectedVersion: 1));

        card.ColumnId.ShouldBe(_done.Id);
        card.Version.ShouldBe(2);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void MoveCard_PositionOutOfRange_ThrowsAndLeavesColumnsUntouched(int position)
    {
        var card = _board.AddCard(_todo.Id, "A");
        AddCards(_done, "X", "Y");

        Should.Throw<DomainException>(() => _board.MoveCard(card.Id, _done.Id, position, expectedVersion: 1));

        card.ColumnId.ShouldBe(_todo.Id);
        card.Version.ShouldBe(1);
        Titles(_done).ShouldBe(["X", "Y"]);
    }

    [Fact]
    public void MoveCard_UnknownTargetColumn_ThrowsNotFound()
    {
        var card = _board.AddCard(_todo.Id, "A");

        var ex = Should.Throw<NotFoundException>(() => _board.MoveCard(card.Id, Guid.NewGuid(), 0, 1));
        ex.Entity.ShouldBe("Column");
    }

    [Fact]
    public void MoveCard_UnknownCard_ThrowsNotFound()
    {
        var ex = Should.Throw<NotFoundException>(() => _board.MoveCard(Guid.NewGuid(), _todo.Id, 0, 1));
        ex.Entity.ShouldBe("Card");
    }

    [Fact]
    public void RemoveCard_RenumbersColumn()
    {
        var cards = AddCards(_todo, "A", "B", "C");

        _board.RemoveCard(cards[0].Id);

        Titles(_todo).ShouldBe(["B", "C"]);
        Positions(_todo).ShouldBe([0, 1]);
    }
}

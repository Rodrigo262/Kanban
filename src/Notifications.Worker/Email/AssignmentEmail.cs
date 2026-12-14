using System.Net;
using BuildingBlocks.Contracts;

namespace Notifications.Worker.Email;

/// <summary>"Ana assigned you “Login”": the email a new assignee receives.</summary>
public static class AssignmentEmail
{
    public static EmailMessage For(CardAssigned assigned, string appBaseUrl)
    {
        var who = string.IsNullOrWhiteSpace(assigned.ActorName) ? "Someone" : assigned.ActorName;
        var link = $"{appBaseUrl.TrimEnd('/')}/boards/{assigned.BoardId}";
        var name = assigned.AssigneeName ?? "";

        var text = $"""
            Hi {name},

            {who} assigned you the card “{assigned.Title}” on the board “{assigned.BoardName}”.

            Open the board: {link}
            """;

        var html = $"""
            <p>Hi {Encode(name)},</p>
            <p>{Encode(who)} assigned you the card <strong>“{Encode(assigned.Title)}”</strong> on the board “{Encode(assigned.BoardName)}”.</p>
            <p><a href="{Encode(link)}">Open the board</a></p>
            """;

        return new EmailMessage(name, assigned.AssigneeEmail!, $"{who} assigned you “{assigned.Title}”", text, html);
    }

    // Titles are user input: never put them in HTML unescaped.
    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}

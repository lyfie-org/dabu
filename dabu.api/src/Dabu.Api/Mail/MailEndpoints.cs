using Dabu.Api.Accounts;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Ledger;
using Dabu.Core.Mail;
using Dabu.Core.Users;

namespace Dabu.Api.Mail;

public static class MailEndpoints
{
    private const string DefaultFolder = "INBOX";

    public static void MapMailEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/mail", GetMail);
        app.MapPut("/api/v1/mail", SaveMail);
        app.MapPost("/api/v1/mail/check", CheckMail);
        app.MapDelete("/api/v1/mail", RemoveMail);
        app.MapPost("/api/v1/mail/alerts/place", PlaceAlerts);
    }

    private static async Task<IResult> GetMail(
        HttpContext context,
        IUserStore users,
        IMailConnectionStore connections,
        IAlertStore alerts,
        FormatLibrary formats,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return Results.Ok(await ViewAsync(user, connections, alerts, formats, cancellationToken));
    }

    private static async Task<IResult> SaveMail(
        MailRequest request,
        HttpContext context,
        IUserStore users,
        IMailConnectionStore connections,
        IAlertStore alerts,
        MailChecker checker,
        FormatLibrary formats,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var existing = await connections.FindForUserAsync(user.Id, cancellationToken);
        var password = string.IsNullOrEmpty(request.Password) ? null : request.Password;
        if (existing is null && password is null)
        {
            return Results.Problem("Enter the password for the mailbox.", statusCode: StatusCodes.Status400BadRequest);
        }

        var connection = new MailConnection(
            existing?.Id ?? Guid.CreateVersion7(),
            user.HouseholdId,
            user.Id,
            request.Host.Trim(),
            request.Port,
            request.Security,
            request.UserName.Trim(),
            string.IsNullOrWhiteSpace(request.Folder) ? DefaultFolder : request.Folder.Trim(),
            existing?.UidValidity,
            existing?.LastUid ?? 0,
            existing?.LastCheckedAt,
            null,
            existing?.AlertsFound ?? 0,
            existing?.CreatedAt ?? time.GetUtcNow());
        await connections.SaveAsync(connection, password, Actors.From(context), cancellationToken);
        await checker.CheckAsync((await connections.FindForUserAsync(user.Id, cancellationToken))!, cancellationToken);
        return Results.Ok(await ViewAsync(user, connections, alerts, formats, cancellationToken));
    }

    private static async Task<IResult> CheckMail(
        HttpContext context,
        IUserStore users,
        IMailConnectionStore connections,
        IAlertStore alerts,
        MailChecker checker,
        FormatLibrary formats,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (await connections.FindForUserAsync(user.Id, cancellationToken) is not { } connection)
        {
            return Results.NotFound();
        }

        await checker.CheckAsync(connection, cancellationToken);
        return Results.Ok(await ViewAsync(user, connections, alerts, formats, cancellationToken));
    }

    private static async Task<IResult> RemoveMail(HttpContext context, IUserStore users, IMailConnectionStore connections, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return await connections.RemoveAsync(user.Id, Actors.From(context), cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> PlaceAlerts(
        PlaceRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IMailConnectionStore connections,
        IAlertStore alerts,
        AlertIntake intake,
        FormatLibrary formats,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var account = (await accounts.ListVisibleAsync(user.Id, cancellationToken))
            .FirstOrDefault(candidate => candidate.Id == request.AccountId && candidate.ClosedAt is null);
        if (account is null)
        {
            return Results.Problem("Pick an open account of yours for these alerts.", statusCode: StatusCodes.Status400BadRequest);
        }

        var actor = Actors.From(context);
        await alerts.PlaceAsync(user.HouseholdId, request.FormatId, request.Hint, account.Id, actor, cancellationToken);
        foreach (var alert in await alerts.WaitingAsync(user.HouseholdId, request.FormatId, request.Hint, cancellationToken))
        {
            await intake.ImportAsync(alert, account.Id, actor, cancellationToken);
        }

        return Results.Ok(await ViewAsync(user, connections, alerts, formats, cancellationToken));
    }

    private static async Task<MailView> ViewAsync(
        User user,
        IMailConnectionStore connections,
        IAlertStore alerts,
        FormatLibrary formats,
        CancellationToken cancellationToken)
    {
        var connection = await connections.FindForUserAsync(user.Id, cancellationToken);
        var unplaced = await alerts.UnplacedAsync(user.Id, cancellationToken);
        var banks = formats.Formats
            .Where(format => format.File == FormatKind.Alert)
            .Select(format => format.Institution ?? format.Name)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
        return new MailView(
            connection is null ? null : ConnectionView.From(connection),
            unplaced.Select(group => UnplacedView.From(group, formats)).ToList(),
            banks);
    }
}

using System.Globalization;
using System.Security.Cryptography;
using Dabu.Core.Audit;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Ledger;
using Dabu.Core.Mail;
using Dabu.Core.Money;

namespace Dabu.Api.Mail;

public sealed class AlertIntake(FormatLibrary formats, IImportStore imports, IAlertStore alerts, IAccountStore accounts, TimeProvider time)
{
    private static readonly string[] Header = ["Date", "Amount", "Payee", "Reference", "Account"];

    public async Task<bool> TakeAsync(MailConnection connection, byte[] raw, CancellationToken cancellationToken)
    {
        AlertMail mail;
        try
        {
            mail = AlertMail.Read(raw);
        }
        catch (UnreadableStatementException)
        {
            return false;
        }

        if (formats.ReadAlert(mail) is not { } reading)
        {
            return false;
        }

        var now = time.GetUtcNow();
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(raw));
        var fileName = $"{reading.Spec.Name} {reading.BookedOn:yyyy-MM-dd}.eml";
        await imports.SaveFileAsync(
            new EvidenceFile(connection.HouseholdId, sha256, fileName, FileFormat.Eml, raw.Length, connection.UserId, now),
            raw,
            cancellationToken);
        var alert = new MailAlert(
            Guid.CreateVersion7(now),
            connection.HouseholdId,
            connection.UserId,
            reading.Spec.Id,
            reading.AccountHint,
            mail.MessageId,
            mail.Sent,
            sha256,
            reading.BookedOn,
            reading.Amount,
            reading.Payee,
            reading.Reference,
            null);
        if (!await alerts.AddAsync(alert, cancellationToken))
        {
            return false;
        }

        if (await alerts.AccountForAsync(connection.HouseholdId, alert.FormatId, alert.Hint, cancellationToken) is { } accountId)
        {
            await ImportAsync(alert, accountId, new Actor(connection.UserId, null), cancellationToken);
        }

        return true;
    }

    public async Task<bool> ImportAsync(MailAlert alert, Guid accountId, Actor actor, CancellationToken cancellationToken)
    {
        var account = (await accounts.ListVisibleAsync(alert.UserId, cancellationToken)).FirstOrDefault(candidate => candidate.Id == accountId);
        if (account is null || account.ClosedAt is not null || formats.Find(alert.FormatId) is not { } spec)
        {
            return false;
        }

        var currency = Currencies.Find(account.Currency);
        var scaled = alert.Amount * (decimal)Math.Pow(10, currency.Exponent);
        if (scaled != decimal.Truncate(scaled))
        {
            return false;
        }

        var now = time.GetUtcNow();
        var batch = new ImportBatch(
            Guid.CreateVersion7(now), alert.HouseholdId, account.Id, alert.FileSha256, $"{spec.Name} {alert.BookedOn:yyyy-MM-dd}.eml", spec.Parser,
            null, Header, null, alert.UserId, now, 1, 0, 0, 0, 0, BatchSource.Alert);
        var row = new ImportRow(
            Guid.CreateVersion7(now),
            batch.Id,
            alert.HouseholdId,
            account.Id,
            1,
            [alert.BookedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), alert.Amount.ToString(CultureInfo.InvariantCulture), alert.Payee ?? "", alert.Reference ?? "", alert.Hint],
            $"alert:{alert.MessageId}",
            alert.BookedOn,
            (long)scaled,
            account.Currency,
            alert.Payee,
            null,
            alert.Reference,
            ImportRowStatus.Pending,
            null,
            null);
        await imports.CreateBatchAsync(batch, [row], null, actor, cancellationToken);
        await imports.TrueUpAsync(batch.Id, cancellationToken);
        await alerts.MarkImportedAsync(alert.Id, batch.Id, cancellationToken);
        return true;
    }
}

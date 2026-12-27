using System.Security.Cryptography;
using System.Text;
using Dabu.Api.Accounts;
using Dabu.Core.Audit;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Statements;
using Dabu.Core.Users;

namespace Dabu.Api.Imports;

public static class ImportEndpoints
{
    public static void MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/files", UploadFile);
        app.MapGet("/api/v1/files/{sha256:regex(^[0-9a-f]{{64}}$)}", DownloadFile);
        app.MapGet("/api/v1/files/{sha256:regex(^[0-9a-f]{{64}}$)}/scrambled", DownloadScrambled);
        app.MapGet("/api/v1/formats", ListFormats);
        app.MapPost("/api/v1/imports", CreateImport);
        app.MapGet("/api/v1/imports", ListImports);
        app.MapGet("/api/v1/imports/{id:guid}", GetImport);
        app.MapDelete("/api/v1/imports/{id:guid}", DiscardImport);
        app.MapGet("/api/v1/import-profiles", ListProfiles);
        app.MapPut("/api/v1/import-profiles/{id:guid}", SaveProfile);
        app.MapDelete("/api/v1/import-profiles/{id:guid}", RemoveProfile);
    }

    private static async Task<IResult> UploadFile(
        string? name,
        HttpContext context,
        IUserStore users,
        IImportStore imports,
        FormatLibrary formats,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var fileName = Path.GetFileName(name?.Trim() ?? "");
        if (fileName.Length is 0 or > 200)
        {
            return Results.Problem("Send the file's name, up to 200 characters.", statusCode: StatusCodes.Status400BadRequest);
        }

        var content = await ReadBodyAsync(context.Request, cancellationToken);
        if (content is null)
        {
            return Results.Problem($"Files can be up to {StatementTable.MaxBytes / 1024 / 1024} MB.", statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        if (content.Length == 0)
        {
            return Results.Problem("The file is empty.", statusCode: StatusCodes.Status400BadRequest);
        }

        StatementFile statement;
        try
        {
            statement = formats.Read(content, PasswordFrom(context));
        }
        catch (PasswordRequiredException exception)
        {
            return PasswordProblem(exception);
        }
        catch (UnreadableStatementException exception)
        {
            return Results.Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        await imports.SaveFileAsync(
            new EvidenceFile(user.HouseholdId, sha256, fileName, statement.Format, content.Length, user.Id, time.GetUtcNow()),
            content,
            cancellationToken);
        return Results.Ok(FileView.From(sha256, fileName, statement));
    }

    private static async Task<IResult> DownloadFile(
        string sha256,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var file = await VisibleFileAsync(sha256, user, accounts, imports, cancellationToken);
        if (file is null)
        {
            return Results.NotFound();
        }

        return Results.File(imports.OpenFile(sha256), ContentType(file.Format), file.Name);
    }

    private static async Task<IResult> DownloadScrambled(
        string sha256,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        FormatLibrary formats,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var file = await VisibleFileAsync(sha256, user, accounts, imports, cancellationToken);
        if (file is null)
        {
            return Results.NotFound();
        }

        StatementFile statement;
        try
        {
            statement = await ReadStatementAsync(file, PasswordFrom(context), imports, formats, cancellationToken);
        }
        catch (PasswordRequiredException exception)
        {
            return PasswordProblem(exception);
        }

        if (statement is not StatementTable table)
        {
            return Results.Problem(
                $"Dabu already reads {file.Format.ToString().ToUpperInvariant()} files, so there is no layout to share.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var headerIndex = table.Mapping is { } mapping ? mapping.HeaderRows - 1 : MappingGuess.HeaderIndex(table.Rows);
        var csv = Redaction.ToCsv(table.Rows, headerIndex);
        return Results.File(Encoding.UTF8.GetBytes(csv), "text/csv", $"{Path.GetFileNameWithoutExtension(file.Name)}-scrambled.csv");
    }

    private static IResult ListFormats(FormatLibrary formats) => Results.Ok(formats.Formats.Select(FormatView.From));

    private static async Task<IResult> CreateImport(
        ImportRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        IEntryStore entries,
        IImportProfileStore profiles,
        FormatLibrary formats,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var account = (await accounts.ListVisibleAsync(user.Id, cancellationToken))
            .FirstOrDefault(account => account.Id == request.AccountId && account.ClosedAt is null);
        if (account is null)
        {
            return Results.Problem("Pick an open account of yours to import into.", statusCode: StatusCodes.Status400BadRequest);
        }

        var file = await VisibleFileAsync(request.Sha256, user, accounts, imports, cancellationToken);
        if (file is null)
        {
            return Results.Problem("Upload the file again; Dabu no longer has it.", statusCode: StatusCodes.Status400BadRequest);
        }

        StatementFile statement;
        try
        {
            statement = await ReadStatementAsync(file, request.Password, imports, formats, cancellationToken);
        }
        catch (PasswordRequiredException exception)
        {
            return PasswordProblem(exception);
        }

        if (statement.Currency is { } fileCurrency && fileCurrency != account.Currency)
        {
            return Results.Problem(
                $"This statement is in {fileCurrency}, but {account.Name} is kept in {account.Currency}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var currency = Currencies.Find(account.Currency);
        var reading = Plan(request, statement, currency, out var problem);
        if (reading is null)
        {
            return Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
        }

        var lines = reading.Lines;
        if (lines.Count == 0)
        {
            return Results.Problem("No row has a date and an amount in the chosen columns.", statusCode: StatusCodes.Status400BadRequest);
        }

        var profileName = request.ProfileId is { } profileId
            ? (await profiles.ListAsync(user.HouseholdId, cancellationToken)).FirstOrDefault(profile => profile.Id == profileId)?.Name
            : null;
        var now = time.GetUtcNow();
        var batch = new ImportBatch(
            request.Id, user.HouseholdId, account.Id, file.Sha256, file.Name, reading.Parser, reading.Mapping, reading.Header,
            profileName, user.Id, now, lines.Count, 0, 0, 0, 0);
        var fingerprints = Fingerprints.Of(lines);
        var rows = lines.Select((line, index) => new ImportRow(
                Guid.CreateVersion7(now),
                batch.Id,
                user.HouseholdId,
                account.Id,
                line.LineNumber,
                line.Cells,
                fingerprints[index],
                line.BookedOn,
                line.MinorUnits,
                account.Currency,
                line.Payee,
                line.Memo,
                line.Reference,
                line.Problem is null ? ImportRowStatus.Pending : ImportRowStatus.Unreadable,
                line.Problem,
                null))
            .ToList();
        var period = statement.Period(lines, currency);
        var checkedStatement = period is null
            ? null
            : new Statement(
                Guid.CreateVersion7(now), user.HouseholdId, account.Id, batch.Id, period.From, period.To, period.Opening, period.Closing,
                account.Currency, user.Id, now);

        var outcome = await imports.CreateBatchAsync(batch, rows, checkedStatement, Actors.From(context), cancellationToken);
        if (outcome == ImportWriteOutcome.Stale)
        {
            return Results.Problem("That import id is already in use.", statusCode: StatusCodes.Status409Conflict);
        }

        if (outcome == ImportWriteOutcome.Done)
        {
            await TrueUpAlertsAsync(batch.Id, user.HouseholdId, imports, entries, Actors.From(context), cancellationToken);
        }

        var saved = await imports.FindBatchAsync(user.HouseholdId, batch.Id, cancellationToken);
        var view = BatchView.From(saved!);
        return outcome == ImportWriteOutcome.Done ? Results.Created($"/api/v1/imports/{batch.Id}", view) : Results.Ok(view);
    }

    private static async Task<IResult> ListImports(
        Guid? accountId,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Select(account => account.Id);
        var accountIds = accountId is { } only ? visible.Where(id => id == only).ToList() : visible.ToList();
        return Results.Ok((await imports.ListBatchesAsync(accountIds, cancellationToken)).Select(BatchView.From));
    }

    private static async Task<IResult> GetImport(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        IStatementStore statements,
        CancellationToken cancellationToken)
    {
        var batch = await VisibleBatchAsync(id, context, users, accounts, imports, cancellationToken);
        if (batch is null)
        {
            return Results.NotFound();
        }

        var problems = await imports.UnreadableRowsAsync(id, cancellationToken);
        var statement = await statements.ForBatchAsync(id, cancellationToken);
        return Results.Ok(new BatchDetail(
            BatchView.From(batch),
            problems.Select(row => new UnreadableLine(row.LineNumber, row.Cells, row.Problem!)).ToList(),
            statement is null ? null : StatementPeriodView.Of(statement)));
    }

    private static async Task<IResult> DiscardImport(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var batch = await VisibleBatchAsync(id, context, users, accounts, imports, cancellationToken);
        if (batch is null || !await imports.DiscardBatchAsync(batch.HouseholdId, id, Actors.From(context), cancellationToken))
        {
            return Results.NotFound();
        }

        return Results.NoContent();
    }

    private static async Task<IResult> ListProfiles(HttpContext context, IUserStore users, IImportProfileStore profiles, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return Results.Ok((await profiles.ListAsync(user.HouseholdId, cancellationToken)).Select(ProfileView.From));
    }

    private static async Task<IResult> SaveProfile(
        Guid id,
        ProfileRequest request,
        HttpContext context,
        IUserStore users,
        IImportProfileStore profiles,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (request.Mapping.Problem(StatementTable.MaxColumns) is { } problem)
        {
            return Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var profile = new ImportProfile(id, user.HouseholdId, request.Name.Trim(), request.Mapping, time.GetUtcNow());
        if (!await profiles.SaveAsync(profile, Actors.From(context), cancellationToken))
        {
            return Results.Problem("A profile with that name already exists.", statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Ok(ProfileView.From(profile));
    }

    private static async Task<IResult> RemoveProfile(
        Guid id,
        HttpContext context,
        IUserStore users,
        IImportProfileStore profiles,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return await profiles.RemoveAsync(user.HouseholdId, id, Actors.From(context), cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static Reading? Plan(ImportRequest request, StatementFile statement, Currency currency, out string problem)
    {
        problem = "";
        if (request.FormatId is { } formatId)
        {
            if (request.Mapping is not null)
            {
                problem = "Send a format or a column mapping, not both.";
                return null;
            }

            if (statement.Spec is not { } spec || spec.Id != formatId)
            {
                problem = "This file is not in that format. Choose the columns instead.";
                return null;
            }

            return new Reading(statement.Lines(currency), spec.Parser, (statement as StatementTable)?.Mapping, statement.Header);
        }

        if (request.Mapping is not { } mapping)
        {
            problem = "Choose the columns, or import the file in the format Dabu recognised.";
            return null;
        }

        if (statement is not StatementTable table)
        {
            problem = "Columns can only be chosen for CSV and Excel files.";
            return null;
        }

        if (mapping.Problem(table.ColumnCount) is { } mappingProblem)
        {
            problem = mappingProblem;
            return null;
        }

        return new Reading(table.Lines(mapping, currency), MappedStatement.Parser, mapping, table.HeaderFor(mapping));
    }

    private static async Task TrueUpAlertsAsync(
        Guid batchId,
        Guid householdId,
        IImportStore imports,
        IEntryStore entries,
        Actor actor,
        CancellationToken cancellationToken)
    {
        var trueUp = await imports.TrueUpAsync(batchId, cancellationToken);
        foreach (var (entryId, bookedOn) in trueUp.EntriesToMove)
        {
            if (await entries.FindAsync(householdId, entryId, cancellationToken) is { } entry && entry.BookedOn != bookedOn)
            {
                await entries.UpdateAsync(entry with { BookedOn = bookedOn }, entry.Revision, actor, cancellationToken);
            }
        }
    }

    private static string? PasswordFrom(HttpContext context) => context.Request.Headers["X-Statement-Password"].FirstOrDefault();

    private static IResult PasswordProblem(PasswordRequiredException exception) =>
        Results.Problem(
            exception.Message,
            statusCode: StatusCodes.Status400BadRequest,
            extensions: new Dictionary<string, object?> { ["passwordRequired"] = true });

    private static async Task<StatementFile> ReadStatementAsync(
        EvidenceFile file,
        string? password,
        IImportStore imports,
        FormatLibrary formats,
        CancellationToken cancellationToken)
    {
        var content = new byte[file.Size];
        await using (var stream = imports.OpenFile(file.Sha256))
        {
            await stream.ReadExactlyAsync(content, cancellationToken);
        }

        return formats.Read(content, password);
    }

    private static string ContentType(FileFormat format) => format switch
    {
        FileFormat.Xlsx => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        FileFormat.Csv => "text/csv",
        FileFormat.Ofx => "application/x-ofx",
        FileFormat.Qif => "application/qif",
        FileFormat.Camt053 => "application/xml",
        FileFormat.Pdf => "application/pdf",
        FileFormat.Eml => "message/rfc822",
        _ => "text/plain",
    };

    private static async Task<EvidenceFile?> VisibleFileAsync(
        string sha256,
        User user,
        IAccountStore accounts,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var file = await imports.FindFileAsync(user.HouseholdId, sha256, cancellationToken);
        if (file is null || file.UploadedBy == user.Id)
        {
            return file;
        }

        var visible = (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Select(account => account.Id).ToList();
        var batches = await imports.ListBatchesAsync(visible, cancellationToken);
        return batches.Any(batch => batch.FileSha256 == sha256) ? file : null;
    }

    private static async Task<ImportBatch?> VisibleBatchAsync(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var batch = await imports.FindBatchAsync(user.HouseholdId, id, cancellationToken);
        if (batch is null)
        {
            return null;
        }

        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        return visible.Any(account => account.Id == batch.AccountId) ? batch : null;
    }

    private sealed record Reading(IReadOnlyList<StatementLine> Lines, string Parser, ColumnMapping? Mapping, IReadOnlyList<string> Header);

    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > StatementTable.MaxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}

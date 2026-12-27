using Dabu.Core.Audit;
using Dabu.Core.Imports;
using Dabu.Core.Ledger;
using Dabu.Core.Statements;
using Dabu.Data.Audit;
using Dabu.Data.Ledger;
using Dabu.Data.Statements;
using Dabu.Data.Storage;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Imports;

internal sealed class SqliteImportStore(SqliteDatabase database, SqliteWriter writer, BlobStore blobs, TimeProvider time) : IImportStore
{
    private const int MatchWindowDays = 3;
    private const int AlertWindowDays = 2;

    public async Task SaveFileAsync(EvidenceFile file, byte[] content, CancellationToken cancellationToken)
    {
        await writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into evidence_file (household_id, sha256, name, format, size, uploaded_by, uploaded_at)
                values (@HouseholdId, @Sha256, @Name, @Format, @Size, @UploadedBy, @UploadedAt)
                on conflict (household_id, sha256) do update set uploaded_by = excluded.uploaded_by, uploaded_at = excluded.uploaded_at
                """,
                new { file.HouseholdId, file.Sha256, file.Name, Format = file.Format.ToString().ToLowerInvariant(), file.Size, file.UploadedBy, file.UploadedAt },
                transaction),
            cancellationToken);
        await blobs.SaveAsync(file.Sha256, content, cancellationToken);
    }

    public async Task<EvidenceFile?> FindFileAsync(Guid householdId, string sha256, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var file = await connection.QuerySingleOrDefaultAsync<FileRecord>(new CommandDefinition(
            """
            select household_id, sha256, name, format, size, uploaded_by, uploaded_at
            from evidence_file where household_id = @householdId and sha256 = @sha256
            """,
            new { householdId, sha256 },
            cancellationToken: cancellationToken));
        return file?.ToFile();
    }

    public Stream OpenFile(string sha256) => blobs.OpenRead(sha256);

    public Task<ImportWriteOutcome> CreateBatchAsync(
        ImportBatch batch,
        IReadOnlyList<ImportRow> rows,
        Statement? statement,
        Actor actor,
        CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var existingHousehold = await connection.QuerySingleOrDefaultAsync<Guid?>(
                "select household_id from import_batch where id = @Id",
                new { batch.Id },
                transaction);
            if (existingHousehold is { } household)
            {
                return household == batch.HouseholdId ? ImportWriteOutcome.AlreadyDone : ImportWriteOutcome.Stale;
            }

            await connection.ExecuteAsync(
                """
                insert into import_batch (id, household_id, account_id, file_sha256, file_name, parser, mapping, header, profile_name,
                    created_by, created_at, rows_read, rows_added, rows_duplicate, rows_unreadable, source)
                values (@Id, @HouseholdId, @AccountId, @FileSha256, @FileName, @Parser, @Mapping, @Header, @ProfileName,
                    @CreatedBy, @CreatedAt, @RowsRead, 0, 0, 0, @Source)
                """,
                new
                {
                    batch.Id,
                    batch.HouseholdId,
                    batch.AccountId,
                    batch.FileSha256,
                    batch.FileName,
                    batch.Parser,
                    Mapping = batch.Mapping is null ? null : ImportRows.ToJson(batch.Mapping),
                    Header = ImportRows.ToJson(batch.Header),
                    batch.ProfileName,
                    batch.CreatedBy,
                    batch.CreatedAt,
                    batch.RowsRead,
                    Source = batch.Source.ToString().ToLowerInvariant(),
                },
                transaction);

            var added = 0;
            var duplicates = 0;
            var unreadable = 0;
            foreach (var row in rows)
            {
                var inserted = await InsertRowAsync(connection, transaction, row) == 1;
                if (row.Status == ImportRowStatus.Unreadable)
                {
                    unreadable++;
                }
                else if (inserted)
                {
                    added++;
                }
                else
                {
                    duplicates++;
                }
            }

            await connection.ExecuteAsync(
                "update import_batch set rows_added = @added, rows_duplicate = @duplicates, rows_unreadable = @unreadable where id = @Id",
                new { batch.Id, added, duplicates, unreadable },
                transaction);
            if (statement is not null)
            {
                await SqliteStatementStore.InsertAsync(connection, transaction, statement);
            }

            await AuditTrail.AppendAsync(connection, transaction, batch.CreatedAt, actor, "import.created", batch.Id.ToString());
            return ImportWriteOutcome.Done;
        }, cancellationToken);

    public async Task<ImportBatch?> FindBatchAsync(Guid householdId, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var batch = await connection.QuerySingleOrDefaultAsync<ImportRows.BatchRecord>(new CommandDefinition(
            $"{ImportRows.SelectBatch} where import_batch.household_id = @householdId and import_batch.id = @id",
            new { householdId, id },
            cancellationToken: cancellationToken));
        return batch?.ToBatch();
    }

    public async Task<IReadOnlyList<ImportBatch>> ListBatchesAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var batches = await connection.QueryAsync<ImportRows.BatchRecord>(new CommandDefinition(
            $"{ImportRows.SelectBatch} where import_batch.account_id in @Accounts order by import_batch.created_at desc",
            new { Accounts = GuidKeys.Of(accountIds) },
            cancellationToken: cancellationToken));
        return batches.Select(batch => batch.ToBatch()).ToList();
    }

    public async Task<IReadOnlyList<ImportRow>> UnreadableRowsAsync(Guid batchId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<ImportRows.RowRecord>(new CommandDefinition(
            $"{ImportRows.SelectRow} where batch_id = @batchId and status = 'unreadable' order by line_number",
            new { batchId },
            cancellationToken: cancellationToken));
        return rows.Select(row => row.ToRow()).ToList();
    }

    public Task<bool> DiscardBatchAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var exists = await connection.ExecuteScalarAsync<long>(
                "select count(*) from import_batch where household_id = @householdId and id = @id",
                new { householdId, id },
                transaction) == 1;
            if (!exists)
            {
                return false;
            }

            await connection.ExecuteAsync(
                """
                update import_row set status = case when status = 'skipped' then 'pending' else status end, superseded_by = null
                where superseded_by in (select id from import_row where batch_id = @id and status in ('pending', 'unreadable'));
                delete from import_row where batch_id = @id and status in ('pending', 'unreadable');
                delete from statement where batch_id = @id and not exists (select 1 from import_row where batch_id = @id);
                delete from import_batch where id = @id and not exists (select 1 from import_row where batch_id = @id);
                """,
                new { id },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "import.discarded", id.ToString());
            return true;
        }, cancellationToken);

    public Task<TrueUp> TrueUpAsync(Guid batchId, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var batch = await connection.QuerySingleAsync<TrueUpBatch>(
                "select account_id, source from import_batch where id = @batchId",
                new { batchId },
                transaction);
            var fromStatement = batch.Source == "file";
            var otherSideExists = await connection.ExecuteScalarAsync<long>(
                "select exists (select 1 from import_batch where account_id = @AccountId and source = @source)",
                new { batch.AccountId, source = fromStatement ? "alert" : "file" },
                transaction) == 1;
            if (!otherSideExists)
            {
                return new TrueUp(0, []);
            }

            var rows = await connection.QueryAsync<TrueUpRow>(
                "select id, status, entry_id, booked_on, minor_units from import_row where batch_id = @batchId and status = 'pending'",
                new { batchId },
                transaction);
            var matched = 0;
            var entriesToMove = new List<(Guid EntryId, DateOnly BookedOn)>();
            foreach (var row in rows)
            {
                var counterpart = await CounterpartAsync(connection, transaction, batch.AccountId, row, fromStatement);
                if (counterpart is null)
                {
                    continue;
                }

                matched++;
                if (!fromStatement)
                {
                    await Supersede(connection, transaction, row.Id, counterpart.Id, "skipped");
                }
                else if (counterpart.Status == "pending")
                {
                    await Supersede(connection, transaction, counterpart.Id, row.Id, "skipped");
                }
                else
                {
                    await Supersede(connection, transaction, counterpart.Id, row.Id, counterpart.Status);
                    await connection.ExecuteAsync(
                        "update import_row set status = 'linked', entry_id = @EntryId where id = @Id",
                        new { counterpart.EntryId, row.Id },
                        transaction);
                    if (counterpart.BookedOn != row.BookedOn)
                    {
                        entriesToMove.Add((counterpart.EntryId!.Value, row.BookedOn));
                    }
                }
            }

            await connection.ExecuteAsync(
                "update import_batch set rows_from_alerts = @matched where id = @batchId and source = 'file'",
                new { matched, batchId },
                transaction);
            return new TrueUp(matched, entriesToMove);
        }, cancellationToken);

    public async Task<int> PendingForAccountThroughAsync(Guid accountId, DateOnly through, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "select count(*) from import_row where account_id = @accountId and status = 'pending' and booked_on <= @through",
            new { accountId, through },
            cancellationToken: cancellationToken));
    }

    public async Task<PendingRows> PendingAsync(Guid householdId, IReadOnlyCollection<Guid> accountIds, int limit, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return new PendingRows([], 0);
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var parameters = new { householdId, Accounts = GuidKeys.Of(accountIds), limit };
        var rows = await connection.QueryAsync<ImportRows.RowRecord>(new CommandDefinition(
            $"""
            {ImportRows.SelectRow}
            where household_id = @householdId and status = 'pending' and account_id in @Accounts
            order by booked_on, id
            limit @limit
            """,
            parameters,
            cancellationToken: cancellationToken));
        var waiting = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "select count(*) from import_row where household_id = @householdId and status = 'pending' and account_id in @Accounts",
            parameters,
            cancellationToken: cancellationToken));
        return new PendingRows(rows.Select(row => row.ToRow()).ToList(), waiting);
    }

    public async Task<ImportRow?> FindRowAsync(Guid householdId, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await FindRowAsync(connection, null, householdId, id);
    }

    public async Task<IReadOnlyList<ImportRow>> TransferCandidatesAsync(ImportRow row, IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        var others = accountIds.Where(id => id != row.AccountId).ToList();
        if (others.Count == 0 || row.BookedOn is not { } bookedOn)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<ImportRows.RowRecord>(new CommandDefinition(
            $"""
            {ImportRows.SelectRow}
            where household_id = @HouseholdId and status = 'pending' and account_id in @Accounts
                and booked_on between @From and @To and currency = @Currency and minor_units = @Opposite
            order by abs(julianday(booked_on) - julianday(@BookedOn)), id
            limit 3
            """,
            new
            {
                row.HouseholdId,
                Accounts = GuidKeys.Of(others),
                From = bookedOn.AddDays(-MatchWindowDays),
                To = bookedOn.AddDays(MatchWindowDays),
                row.Currency,
                Opposite = -row.MinorUnits,
                BookedOn = bookedOn,
            },
            cancellationToken: cancellationToken));
        return rows.Select(candidate => candidate.ToRow()).ToList();
    }

    public async Task<IReadOnlyList<LedgerMatch>> LedgerMatchesAsync(ImportRow row, CancellationToken cancellationToken)
    {
        if (row.BookedOn is not { } bookedOn)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var matches = await connection.QueryAsync<LedgerMatch>(new CommandDefinition(
            """
            select entry.id as entry_id, entry.booked_on, entry.payee
            from posting
            join entry on entry.id = posting.entry_id
            where posting.account_id = @AccountId and posting.minor_units = @MinorUnits
                and posting.booked_on between @From and @To
                and not exists (
                    select 1 from import_row
                    where import_row.entry_id = posting.entry_id and import_row.account_id = posting.account_id
                        and import_row.status in ('accepted', 'linked'))
            order by abs(julianday(posting.booked_on) - julianday(@BookedOn)), entry.id
            limit 3
            """,
            new
            {
                row.AccountId,
                row.MinorUnits,
                From = bookedOn.AddDays(-MatchWindowDays),
                To = bookedOn.AddDays(MatchWindowDays),
                BookedOn = bookedOn,
            },
            cancellationToken: cancellationToken));
        return matches.AsList();
    }

    public Task<ImportWriteOutcome> AcceptAsync(IReadOnlyList<Guid> rowIds, Entry entry, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var rows = new List<ImportRow>();
            foreach (var id in rowIds)
            {
                if (await FindRowAsync(connection, transaction, entry.HouseholdId, id) is not { } row)
                {
                    return ImportWriteOutcome.NotFound;
                }

                rows.Add(row);
            }

            if (rows.All(row => row.Status == ImportRowStatus.Accepted && row.EntryId == entry.Id))
            {
                return ImportWriteOutcome.AlreadyDone;
            }

            var entryIdTaken = await connection.ExecuteScalarAsync<long>("select count(*) from entry where id = @Id", new { entry.Id }, transaction) > 0;
            if (entryIdTaken || rows.Any(row => row.Status != ImportRowStatus.Pending))
            {
                return ImportWriteOutcome.Stale;
            }

            await LedgerRows.InsertAsync(connection, transaction, entry);
            await DecideAsync(connection, transaction, rowIds, ImportRowStatus.Accepted, entry.Id, actor, entry.CreatedAt);
            await AuditTrail.AppendAsync(connection, transaction, entry.CreatedAt, actor, "import.accepted", entry.Id.ToString());
            return ImportWriteOutcome.Done;
        }, cancellationToken);

    public Task<ImportWriteOutcome> LinkAsync(Guid rowId, Guid entryId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            var row = await connection.QuerySingleOrDefaultAsync<ImportRows.RowRecord>(
                $"{ImportRows.SelectRow} where id = @rowId",
                new { rowId },
                transaction);
            if (row is null)
            {
                return ImportWriteOutcome.NotFound;
            }

            if (row.Status == "linked" && row.EntryId == entryId)
            {
                return ImportWriteOutcome.AlreadyDone;
            }

            var matches = await connection.ExecuteScalarAsync<long>(
                """
                select count(*) from posting
                where entry_id = @entryId and account_id = @AccountId and minor_units = @MinorUnits
                    and not exists (
                        select 1 from import_row
                        where import_row.entry_id = @entryId and import_row.account_id = @AccountId
                            and import_row.status in ('accepted', 'linked'))
                """,
                new { entryId, row.AccountId, row.MinorUnits },
                transaction);
            if (row.Status != "pending" || matches == 0)
            {
                return ImportWriteOutcome.Stale;
            }

            await DecideAsync(connection, transaction, [rowId], ImportRowStatus.Linked, entryId, actor, now);
            await AuditTrail.AppendAsync(connection, transaction, now, actor, "import.linked", rowId.ToString());
            return ImportWriteOutcome.Done;
        }, cancellationToken);

    public Task<ImportWriteOutcome> SkipAsync(Guid rowId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            var status = await connection.QuerySingleOrDefaultAsync<string?>(
                "select status from import_row where id = @rowId",
                new { rowId },
                transaction);
            switch (status)
            {
                case null:
                    return ImportWriteOutcome.NotFound;
                case "skipped":
                    return ImportWriteOutcome.AlreadyDone;
                case not "pending":
                    return ImportWriteOutcome.Stale;
            }

            await DecideAsync(connection, transaction, [rowId], ImportRowStatus.Skipped, null, actor, now);
            await AuditTrail.AppendAsync(connection, transaction, now, actor, "import.skipped", rowId.ToString());
            return ImportWriteOutcome.Done;
        }, cancellationToken);

    public Task<ImportWriteOutcome> RestoreAsync(Guid rowId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var row = await connection.QuerySingleOrDefaultAsync<ImportRows.RowRecord>(
                $"{ImportRows.SelectRow} where id = @rowId",
                new { rowId },
                transaction);
            switch (row?.Status)
            {
                case null or "unreadable":
                    return ImportWriteOutcome.NotFound;
                case "pending":
                    return ImportWriteOutcome.AlreadyDone;
            }

            var rowsToReopen = new List<Guid> { rowId };
            if (row.Status == "accepted" && row.EntryId is { } entryId
                && await LedgerRows.FindAsync(connection, transaction, row.HouseholdId, entryId) is { } entry)
            {
                if (entry.Revision != 1)
                {
                    return ImportWriteOutcome.Stale;
                }

                await LedgerRows.RemoveAsync(connection, transaction, entry);
                rowsToReopen = (await connection.QueryAsync<Guid>(
                    "select id from import_row where entry_id = @entryId and status = 'accepted'",
                    new { entryId },
                    transaction)).AsList();
            }

            await connection.ExecuteAsync(
                "update import_row set status = 'pending', entry_id = null, decided_by = null, decided_at = null where id in @Ids",
                new { Ids = GuidKeys.Of(rowsToReopen) },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "import.restored", rowId.ToString());
            return ImportWriteOutcome.Done;
        }, cancellationToken);

    public async Task<IReadOnlyList<ImportSource>> SourcesOfEntryAsync(Guid householdId, Guid entryId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var rows = (await connection.QueryAsync<ImportRows.RowRecord>(new CommandDefinition(
            $"{ImportRows.SelectRow} where household_id = @householdId and entry_id = @entryId and status in ('accepted', 'linked') order by line_number",
            new { householdId, entryId },
            cancellationToken: cancellationToken))).Select(row => row.ToRow()).ToList();
        if (rows.Count == 0)
        {
            return [];
        }

        var batches = (await connection.QueryAsync<ImportRows.BatchRecord>(new CommandDefinition(
                $"{ImportRows.SelectBatch} where import_batch.id in @Ids",
                new { Ids = GuidKeys.Of(rows.Select(row => row.BatchId).Distinct()) },
                cancellationToken: cancellationToken)))
            .ToDictionary(batch => batch.Id, batch => batch.ToBatch());
        return rows.Select(row => new ImportSource(row, batches[row.BatchId])).ToList();
    }

    public async Task<int> ImportedEntryCountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            select count(distinct import_row.entry_id) from import_row
            join entry on entry.id = import_row.entry_id
            where import_row.account_id = @accountId and import_row.status in ('accepted', 'linked')
            """,
            new { accountId },
            cancellationToken: cancellationToken));
    }

    private static Task<int> InsertRowAsync(SqliteConnection connection, SqliteTransaction transaction, ImportRow row) =>
        connection.ExecuteAsync(
            """
            insert into import_row (id, batch_id, household_id, account_id, line_number, cells, fingerprint, booked_on, minor_units,
                currency, payee, memo, reference, status, problem)
            values (@Id, @BatchId, @HouseholdId, @AccountId, @LineNumber, @Cells, @Fingerprint, @BookedOn, @MinorUnits,
                @Currency, @Payee, @Memo, @Reference, @Status, @Problem)
            on conflict (account_id, fingerprint) where fingerprint is not null do nothing
            """,
            new
            {
                row.Id,
                row.BatchId,
                row.HouseholdId,
                row.AccountId,
                row.LineNumber,
                Cells = ImportRows.ToJson(row.Cells),
                row.Fingerprint,
                row.BookedOn,
                row.MinorUnits,
                row.Currency,
                row.Payee,
                row.Memo,
                row.Reference,
                Status = ImportRows.StatusColumn(row.Status),
                row.Problem,
            },
            transaction);

    private static async Task<ImportRow?> FindRowAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid householdId, Guid id)
    {
        var row = await connection.QuerySingleOrDefaultAsync<ImportRows.RowRecord>(
            $"{ImportRows.SelectRow} where household_id = @householdId and id = @id",
            new { householdId, id },
            transaction);
        return row?.ToRow();
    }

    private static Task DecideAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyList<Guid> rowIds,
        ImportRowStatus status,
        Guid? entryId,
        Actor actor,
        DateTimeOffset decidedAt) =>
        connection.ExecuteAsync(
            "update import_row set status = @Status, entry_id = @entryId, decided_by = @UserId, decided_at = @decidedAt where id in @Ids",
            new { Status = ImportRows.StatusColumn(status), entryId, actor.UserId, decidedAt, Ids = GuidKeys.Of(rowIds) },
            transaction);

    private static Task<TrueUpRow?> CounterpartAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid accountId,
        TrueUpRow row,
        bool fromStatement) =>
        connection.QuerySingleOrDefaultAsync<TrueUpRow>(
            fromStatement
                ? """
                  select import_row.id, import_row.status, import_row.entry_id, import_row.booked_on, import_row.minor_units
                  from import_row join import_batch on import_batch.id = import_row.batch_id
                  where import_row.account_id = @accountId and import_row.minor_units = @MinorUnits and import_row.fingerprint is not null
                      and import_row.booked_on between @earliest and @latest
                      and import_batch.source = 'alert' and import_row.status in ('pending', 'accepted') and import_row.superseded_by is null
                  order by abs(julianday(import_row.booked_on) - julianday(@BookedOn)), import_row.id
                  limit 1
                  """
                : """
                  select import_row.id, import_row.status, import_row.entry_id, import_row.booked_on, import_row.minor_units
                  from import_row join import_batch on import_batch.id = import_row.batch_id
                  where import_row.account_id = @accountId and import_row.minor_units = @MinorUnits and import_row.fingerprint is not null
                      and import_row.booked_on between @earliest and @latest and import_batch.source = 'file'
                      and import_row.status in ('pending', 'accepted', 'linked', 'skipped')
                      and not exists (select 1 from import_row alert where alert.superseded_by = import_row.id)
                  order by abs(julianday(import_row.booked_on) - julianday(@BookedOn)), import_row.id
                  limit 1
                  """,
            new { accountId, row.MinorUnits, row.BookedOn, earliest = row.BookedOn.AddDays(-AlertWindowDays), latest = row.BookedOn.AddDays(AlertWindowDays) },
            transaction);

    private static Task Supersede(SqliteConnection connection, SqliteTransaction transaction, Guid alertRowId, Guid statementRowId, string status) =>
        connection.ExecuteAsync(
            "update import_row set status = @status, superseded_by = @statementRowId where id = @alertRowId",
            new { status, statementRowId, alertRowId },
            transaction);

    private sealed record TrueUpBatch(Guid AccountId, string Source);

    private sealed record TrueUpRow(Guid Id, string Status, Guid? EntryId, DateOnly BookedOn, long MinorUnits);

    private sealed record FileRecord(Guid HouseholdId, string Sha256, string Name, string Format, long Size, Guid UploadedBy, DateTimeOffset UploadedAt)
    {
        public EvidenceFile ToFile() => new(HouseholdId, Sha256, Name, Enum.Parse<FileFormat>(Format, ignoreCase: true), Size, UploadedBy, UploadedAt);
    }
}

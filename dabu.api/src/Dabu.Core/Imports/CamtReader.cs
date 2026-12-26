using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Dabu.Core.Imports.Formats;

namespace Dabu.Core.Imports;

public static class CamtReader
{
    private static readonly string[] Header = ["Booked", "Amount", "Currency", "Direction", "Reference", "Counterparty", "Remittance"];

    public static bool Recognises(string text)
    {
        var start = text[..Math.Min(text.Length, 4096)];
        return start.Contains("<Document", StringComparison.Ordinal) && start.Contains("camt.053", StringComparison.Ordinal);
    }

    public static TransactionStatement Read(string text, FormatSpec spec)
    {
        var document = Load(text);
        var statements = document.Descendants().Where(element => element.Name.LocalName == "Stmt").ToList();
        var accounts = statements.Select(AccountOf).Distinct().ToList();
        if (accounts.Count > 1)
        {
            throw new UnreadableStatementException("This file has statements for more than one account. Export one account at a time.");
        }

        var records = new List<TransactionRecord>();
        foreach (var entry in statements.SelectMany(statement => Children(statement, "Ntry")))
        {
            if (records.Count == StatementTable.MaxRows)
            {
                throw new UnreadableStatementException($"The file has more than {StatementTable.MaxRows:N0} transactions. Split it into smaller files.");
            }

            records.Add(ReadEntry(entry));
        }

        if (records.Count == 0)
        {
            throw new UnreadableStatementException("This CAMT.053 file has no entries in it.");
        }

        var currency = statements.Select(statement => Child(statement, "Acct") is { } account ? Child(account, "Ccy")?.Value : null).FirstOrDefault(code => code is not null)
            ?? Children(statements[0], "Ntry").Select(entry => Child(entry, "Amt")?.Attribute("Ccy")?.Value).FirstOrDefault(code => code is not null);
        return new TransactionStatement(FileFormat.Camt053, spec, currency?.Trim().ToUpperInvariant(), Header, records, Balances(statements));
    }

    private static XDocument Load(string text)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersFromEntities = 1024,
            IgnoreComments = true,
        };
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), settings);
            return XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException exception)
        {
            throw new UnreadableStatementException($"This CAMT.053 file is not valid XML: {exception.Message}");
        }
    }

    private static TransactionRecord ReadEntry(XElement entry)
    {
        var lineNumber = ((IXmlLineInfo)entry).LineNumber;
        var amountElement = Child(entry, "Amt");
        var amountText = amountElement?.Value.Trim() ?? "";
        var direction = Child(entry, "CdtDbtInd")?.Value.Trim() ?? "";
        var bookedText = DateIn(Child(entry, "BookgDt")) ?? DateIn(Child(entry, "ValDt")) ?? "";
        var details = Descendant(entry, "TxDtls");
        var reference = Child(entry, "AcctSvcrRef")?.Value.Trim() ?? EndToEndId(details);
        var counterparty = CounterpartyName(details, direction);
        var remittance = details is null ? null : string.Join(" ", details.Descendants().Where(element => element.Name.LocalName == "Ustrd").Select(element => element.Value.Trim()));
        var additional = Child(entry, "AddtlNtryInf")?.Value.Trim();
        var payee = counterparty ?? additional;
        var memo = string.IsNullOrWhiteSpace(remittance) ? (counterparty is null ? null : additional) : remittance;
        string[] cells = [bookedText, amountText, amountElement?.Attribute("Ccy")?.Value ?? "", direction, reference ?? "", counterparty ?? "", remittance ?? additional ?? ""];

        if (Status(entry) is "PDNG")
        {
            return new TransactionRecord(lineNumber, cells, null, null, payee, memo, reference, "The bank marks this entry as pending. Import a later statement once it is booked.");
        }

        if (!DateOnly.TryParseExact(bookedText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var bookedOn))
        {
            return new TransactionRecord(lineNumber, cells, null, null, payee, memo, reference, bookedText.Length == 0 ? "The booking date is missing." : $"\"{bookedText}\" is not a date.");
        }

        if (!LocaleNumber.TryParse(amountText, '.', out var amount) || amount < 0)
        {
            return new TransactionRecord(lineNumber, cells, bookedOn, null, payee, memo, reference, $"\"{amountText}\" is not an amount.");
        }

        return direction switch
        {
            "DBIT" => new TransactionRecord(lineNumber, cells, bookedOn, -amount, payee, memo, reference, null),
            "CRDT" => new TransactionRecord(lineNumber, cells, bookedOn, amount, payee, memo, reference, null),
            _ => new TransactionRecord(lineNumber, cells, bookedOn, null, payee, memo, reference, "The entry does not say whether it is a debit or a credit."),
        };
    }

    private static ReportedBalances Balances(List<XElement> statements)
    {
        var opening = Children(statements[0], "Bal").Select(ReadBalance).FirstOrDefault(balance => balance.Code is "OPBD" or "PRCD");
        var closing = Children(statements[^1], "Bal").Select(ReadBalance).FirstOrDefault(balance => balance.Code is "CLBD");
        DateOnly? from = opening.Code == "PRCD" ? opening.On?.AddDays(1) : opening.On;
        return new ReportedBalances(from, opening.Amount, closing.On, closing.Amount);
    }

    private static (string? Code, DateOnly? On, decimal? Amount) ReadBalance(XElement balance)
    {
        var code = Descendant(balance, "Cd")?.Value.Trim();
        var dateText = DateIn(Child(balance, "Dt")) ?? "";
        DateOnly? on = DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
        var amountText = Child(balance, "Amt")?.Value.Trim() ?? "";
        if (!LocaleNumber.TryParse(amountText, '.', out var amount))
        {
            return (code, on, null);
        }

        return (code, on, Child(balance, "CdtDbtInd")?.Value.Trim() == "DBIT" ? -amount : amount);
    }

    private static string? AccountOf(XElement statement)
    {
        var account = Child(statement, "Acct");
        return account is null ? null : Descendant(account, "IBAN")?.Value.Trim() ?? Descendant(account, "Id")?.Value.Trim();
    }

    private static string? Status(XElement entry)
    {
        var status = Child(entry, "Sts");
        return status is null ? null : (Child(status, "Cd") ?? status).Value.Trim();
    }

    private static string? DateIn(XElement? date)
    {
        var value = date is null ? null : (Child(date, "Dt") ?? Child(date, "DtTm"))?.Value.Trim();
        return value is { Length: >= 10 } ? value[..10] : value;
    }

    private static string? EndToEndId(XElement? details)
    {
        var id = details is null ? null : Descendant(details, "EndToEndId")?.Value.Trim();
        return id is null || id.Equals("NOTPROVIDED", StringComparison.OrdinalIgnoreCase) ? null : id;
    }

    private static string? CounterpartyName(XElement? details, string direction)
    {
        var parties = details is null ? null : Descendant(details, "RltdPties");
        var party = parties is null ? null : Child(parties, direction == "DBIT" ? "Cdtr" : "Dbtr");
        var name = party is null ? null : Descendant(party, "Nm")?.Value.Trim();
        return string.IsNullOrEmpty(name) ? null : name;
    }

    private static XElement? Child(XElement parent, string name) => parent.Elements().FirstOrDefault(element => element.Name.LocalName == name);

    private static IEnumerable<XElement> Children(XElement parent, string name) => parent.Elements().Where(element => element.Name.LocalName == name);

    private static XElement? Descendant(XElement parent, string name) => parent.Descendants().FirstOrDefault(element => element.Name.LocalName == name);
}

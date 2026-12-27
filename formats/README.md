# Statement formats

Each folder here teaches Dabu one statement format. Dabu builds every `format.json` into the app, and the test suite reads every fixture and compares the result with its golden output.

```
formats/
  in-hdfc-bank-account/
    format.json                     the format
    fixtures/statement.txt          a made-up statement in that format
    fixtures/statement.expected.json   what Dabu must read from it
```

The folder name is the format's `id`.

## What Dabu reads

| File | How it is read |
|---|---|
| CSV, TSV, Excel `.xlsx` | A **table** format recognises the file by its header row and says which column holds what. Any other table can still be imported by choosing the columns by hand. |
| PDF | Dabu reads the text of each page, finds the header row and places every word in the column whose header starts at or before the word's right edge. Lines without a date or an amount join the row above, page headers that repeat are dropped, and a line far below the table with no date ends that page. A **pdf** format then works exactly like a table format. Scanned PDFs (pictures of text) are refused. Password-protected PDFs are opened with the password the person types; it is not kept. |
| OFX and QFX | Version 1 (SGML) and version 2 (XML), bank and card statements. |
| QIF | Bank, cash and card accounts. Investment accounts are refused. |
| CAMT.053 | ISO 20022 bank statements, one account per file. Entries marked pending are shown but not imported. |
| MT940 | SWIFT statements, one account per file, including SEPA details in field 86. |
| Email alerts | An **alert** format names the addresses a bank sends transaction alerts from and gives one pattern per kind of message. Dabu reads the subject and the text of the email (or the HTML with its tags removed) and takes the first pattern that matches. |

## format.json, schema 1

```json
{
  "schema": 1,
  "id": "in-kotak-bank-account",
  "version": 1,
  "name": "Kotak Mahindra Bank account statement",
  "institution": "Kotak Mahindra Bank",
  "country": "IN",
  "file": "table",
  "locale": { "dateOrder": "DayMonthYear", "decimalSeparator": "." },
  "table": {
    "header": ["Sl. No.", "Date", "Description", "Chq / Ref number", "Amount", "Dr / Cr", "Balance", "Dr / Cr"],
    "columns": { "date": "Date", "payee": "Description", "reference": "Chq / Ref number", "amount": "Amount", "direction": "Dr / Cr" },
    "spendingIsPositive": false
  }
}
```

| Field | Meaning |
|---|---|
| `schema` | Always `1` for now. Dabu refuses a schema it does not know. |
| `id` | Lowercase letters, digits and hyphens. A bank layout used in one country starts with its country code. |
| `version` | Raise it when a change would read an existing file differently. Every imported row records the format and version that read it. |
| `name`, `institution`, `country` | Shown to people. `country` is a two-letter ISO code; leave it out for formats used everywhere. |
| `file` | `table`, `pdf`, `ofx`, `qif`, `camt053`, `mt940` or `alert`. |
| `locale.dateOrder` | `DayMonthYear`, `MonthDayYear` or `YearMonthDay`. Month names and four-digit years are understood in any order. |
| `locale.decimalSeparator` | `.` or `,`. The other one, spaces and apostrophes are read as digit grouping. Dates and amounts always follow the format, never the language of the server or the browser. |
| `table.header` | Every column name of the header row, in order. A file is recognised when one of its first 30 rows has exactly these names, ignoring case, repeated spaces and empty cells before or after. |
| `table.columns` | Which named column holds `date` and `payee` (both required), and either `amount` or `debit` and `credit`. Optional: `direction` (a column saying Dr or Cr next to a single amount), `memo`, `reference` and `balance` (the running balance after each row, which gives the statement's opening and closing balance). |
| `table.spendingIsPositive` | `true` when money spent is shown as a positive amount, as on many card statements. |
| `table.endsBefore` | Text that starts the first row after the transactions, such as a legend or a summary. The row's cells are joined with spaces before comparing. |

Only map `reference` to a column whose value is different for every transaction. Dabu uses it to recognise a row it has already imported, so a column that repeats, such as "TRANSFER FROM" and an account number, would hide new rows. Values without a letter or a non-zero digit, such as `-` or `0000`, are ignored.

`ofx`, `camt053` and `mt940` need no other fields; their opening and closing balances come from the file. `qif` needs a `locale`. `pdf` needs a `locale` and a `table` section, like `table`.

A fixture of a password-protected PDF names its made-up password in the golden output as `"password"`.

### Alert formats

```json
"alert": {
  "senders": ["alerts@bank.example", "@notify.bank.example"],
  "messages": [
    { "direction": "debit", "pattern": "Rs\\.? ?(?<amount>[\\d,]+\\.\\d{2}) has been debited from account \\*\\*(?<account>\\d{4}) to (?<payee>.+?) on (?<date>\\d{2}-\\d{2}-\\d{2})" }
  ]
}
```

| Field | Meaning |
|---|---|
| `alert.senders` | Addresses the bank sends alerts from. An entry starting with `@` matches the whole domain. Dabu downloads only mail from these senders. |
| `alert.messages[].direction` | `debit` for money out, `credit` for money in. |
| `alert.messages[].pattern` | A .NET regular expression, matched case-insensitively without backtracking, so it cannot slow the server down. It needs the groups `amount` and `account` (the digits the bank shows for the account); `date`, `payee` and `reference` are optional. Without a date, the day the email was sent is used. |

Alert formats need a `locale` for their dates and amounts. Their fixtures are `.eml` files; one that is from the bank but is not a transaction (a "your statement is ready" email) should be included, and its golden output has every field `null`.

## Adding a format

1. Import a statement from your bank in Dabu. If Dabu does not recognise it, the column step offers a **scrambled copy**: every name and number in it is replaced with random letters and digits, while the column names, dates and the shape of each value stay. It is made on your server.
2. Look through the scrambled copy before you share it. Use it as the starting point for a fixture, and replace anything that still looks real with made-up values.
3. Write `format.json` and put the fixture in `fixtures/`.
4. Create the golden output and check every line of it by hand:

   ```bash
   DABU_UPDATE_GOLDENS=1 dotnet test dabu.api/tests/Dabu.Tests --filter FullyQualifiedName~FormatLibraryTests
   ```

5. Run the tests again without `DABU_UPDATE_GOLDENS`. They also check that no other format recognises your fixture.

Never add a real statement, account number, name or amount, even from your own account.

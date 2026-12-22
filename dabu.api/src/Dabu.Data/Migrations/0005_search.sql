alter table entry add column search_rowid integer;

create unique index entry_by_search_rowid on entry (search_rowid);

create virtual table entry_search using fts5(
    household,
    payee,
    memo,
    tags,
    amounts,
    tokenize = 'unicode61 remove_diacritics 2'
);

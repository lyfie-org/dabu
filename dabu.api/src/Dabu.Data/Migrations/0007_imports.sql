create table evidence_file (
    household_id blob not null references household (id),
    sha256 text not null check (length(sha256) = 64),
    name text not null,
    format text not null check (format in ('csv', 'xlsx')),
    size integer not null,
    uploaded_by blob not null references app_user (id),
    uploaded_at integer not null,
    primary key (household_id, sha256)
) strict, without rowid;

create table import_profile (
    id blob primary key,
    household_id blob not null references household (id),
    name text not null,
    mapping text not null,
    updated_at integer not null
) strict;

create unique index import_profile_by_name on import_profile (household_id, name collate nocase);

create table import_batch (
    id blob primary key,
    household_id blob not null references household (id),
    account_id blob not null references account (id),
    file_sha256 text not null,
    file_name text not null,
    parser text not null,
    mapping text not null,
    header text not null,
    profile_name text,
    created_by blob not null references app_user (id),
    created_at integer not null,
    rows_read integer not null,
    rows_added integer not null,
    rows_duplicate integer not null,
    rows_unreadable integer not null,
    foreign key (household_id, file_sha256) references evidence_file (household_id, sha256)
) strict;

create index import_batch_by_account on import_batch (account_id, created_at);
create index import_batch_by_file on import_batch (household_id, file_sha256);

create table import_row (
    id blob primary key,
    batch_id blob not null references import_batch (id),
    household_id blob not null,
    account_id blob not null,
    line_number integer not null,
    cells text not null,
    fingerprint text,
    booked_on text,
    minor_units integer,
    currency text not null,
    payee text,
    memo text,
    reference text,
    status text not null check (status in ('pending', 'accepted', 'linked', 'skipped', 'unreadable')),
    problem text,
    entry_id blob,
    decided_by blob,
    decided_at integer,
    check ((status = 'unreadable') = (fingerprint is null))
) strict;

create unique index import_row_by_fingerprint on import_row (account_id, fingerprint) where fingerprint is not null;
create index import_row_waiting on import_row (household_id, booked_on, id) where status = 'pending';
create index import_row_by_batch on import_row (batch_id, line_number);
create index import_row_by_entry on import_row (entry_id) where entry_id is not null;

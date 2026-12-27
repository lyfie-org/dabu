create table evidence_file_rebuilt (
    household_id blob not null references household (id),
    sha256 text not null check (length(sha256) = 64),
    name text not null,
    format text not null check (format in ('csv', 'xlsx', 'ofx', 'qif', 'camt053', 'mt940', 'pdf', 'eml')),
    size integer not null,
    uploaded_by blob not null references app_user (id),
    uploaded_at integer not null,
    primary key (household_id, sha256)
) strict, without rowid;

insert into evidence_file_rebuilt (household_id, sha256, name, format, size, uploaded_by, uploaded_at)
select household_id, sha256, name, format, size, uploaded_by, uploaded_at from evidence_file;

drop table evidence_file;
alter table evidence_file_rebuilt rename to evidence_file;

alter table import_batch add column source text not null default 'file' check (source in ('file', 'alert'));
alter table import_batch add column rows_from_alerts integer not null default 0;
alter table import_row add column superseded_by blob;

create index import_row_for_true_up on import_row (account_id, minor_units, booked_on) where fingerprint is not null;

create table mail_connection (
    id blob primary key,
    household_id blob not null references household (id),
    user_id blob not null unique references app_user (id),
    host text not null,
    port integer not null check (port between 1 and 65535),
    security text not null check (security in ('tls', 'starttls', 'none')),
    user_name text not null,
    password blob not null,
    folder text not null,
    uid_validity integer,
    last_uid integer not null default 0,
    last_checked_at integer,
    last_error text,
    alerts_found integer not null default 0,
    created_at integer not null
) strict;

create table alert_account (
    household_id blob not null references household (id),
    format_id text not null,
    hint text not null,
    account_id blob not null references account (id),
    primary key (household_id, format_id, hint)
) strict, without rowid;

create table mail_alert (
    id blob primary key,
    household_id blob not null references household (id),
    user_id blob not null references app_user (id),
    format_id text not null,
    hint text not null,
    message_id text not null,
    received_at integer not null,
    file_sha256 text not null,
    booked_on text not null,
    amount text not null,
    payee text,
    reference text,
    batch_id blob references import_batch (id),
    foreign key (household_id, file_sha256) references evidence_file (household_id, sha256),
    unique (household_id, message_id)
) strict;

create index mail_alert_waiting on mail_alert (household_id, format_id, hint) where batch_id is null;

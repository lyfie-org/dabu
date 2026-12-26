create table evidence_file_rebuilt (
    household_id blob not null references household (id),
    sha256 text not null check (length(sha256) = 64),
    name text not null,
    format text not null check (format in ('csv', 'xlsx', 'ofx', 'qif', 'camt053', 'mt940', 'pdf')),
    size integer not null,
    uploaded_by blob not null references app_user (id),
    uploaded_at integer not null,
    primary key (household_id, sha256)
) strict, without rowid;

insert into evidence_file_rebuilt (household_id, sha256, name, format, size, uploaded_by, uploaded_at)
select household_id, sha256, name, format, size, uploaded_by, uploaded_at from evidence_file;

drop table evidence_file;
alter table evidence_file_rebuilt rename to evidence_file;

create table statement (
    id blob primary key,
    household_id blob not null references household (id),
    account_id blob not null references account (id),
    batch_id blob references import_batch (id),
    period_from text,
    period_to text not null,
    opening_minor_units integer,
    closing_minor_units integer not null,
    currency text not null,
    created_by blob not null references app_user (id),
    created_at integer not null
) strict;

create index statement_by_account on statement (account_id, period_to);
create unique index statement_by_batch on statement (batch_id) where batch_id is not null;

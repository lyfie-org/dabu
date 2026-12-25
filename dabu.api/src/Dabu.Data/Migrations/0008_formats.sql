create table evidence_file_rebuilt (
    household_id blob not null references household (id),
    sha256 text not null check (length(sha256) = 64),
    name text not null,
    format text not null check (format in ('csv', 'xlsx', 'ofx', 'qif', 'camt053', 'mt940')),
    size integer not null,
    uploaded_by blob not null references app_user (id),
    uploaded_at integer not null,
    primary key (household_id, sha256)
) strict, without rowid;

insert into evidence_file_rebuilt (household_id, sha256, name, format, size, uploaded_by, uploaded_at)
select household_id, sha256, name, format, size, uploaded_by, uploaded_at from evidence_file;

drop table evidence_file;
alter table evidence_file_rebuilt rename to evidence_file;

create table import_batch_rebuilt (
    id blob primary key,
    household_id blob not null references household (id),
    account_id blob not null references account (id),
    file_sha256 text not null,
    file_name text not null,
    parser text not null,
    mapping text,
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

insert into import_batch_rebuilt (id, household_id, account_id, file_sha256, file_name, parser, mapping, header, profile_name,
    created_by, created_at, rows_read, rows_added, rows_duplicate, rows_unreadable)
select id, household_id, account_id, file_sha256, file_name, parser, mapping, header, profile_name,
    created_by, created_at, rows_read, rows_added, rows_duplicate, rows_unreadable
from import_batch;

drop table import_batch;
alter table import_batch_rebuilt rename to import_batch;

create index import_batch_by_account on import_batch (account_id, created_at);
create index import_batch_by_file on import_batch (household_id, file_sha256);

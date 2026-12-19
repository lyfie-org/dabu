create table household (
    id blob primary key,
    name text not null,
    created_at integer not null
) strict;

insert into household (id, name, created_at)
select
    unhex(printf('%012x', created_at) || '7' || substr(hex(randomblob(2)), 2) || '8' || substr(hex(randomblob(8)), 2)),
    'Home',
    created_at
from app_user
order by created_at
limit 1;

create table app_user_rebuilt (
    id blob primary key,
    household_id blob not null references household (id),
    user_name text not null collate nocase unique,
    display_name text not null,
    password_hash text not null,
    role text not null check (role in ('admin', 'member')),
    created_at integer not null,
    disabled_at integer
) strict;

insert into app_user_rebuilt (id, household_id, user_name, display_name, password_hash, role, created_at)
select id, (select id from household), user_name, display_name, password_hash, 'admin', created_at
from app_user;

drop table app_user;
alter table app_user_rebuilt rename to app_user;

create table session (
    id blob primary key,
    user_id blob not null references app_user (id),
    ticket blob not null,
    user_agent text,
    address text,
    created_at integer not null,
    last_seen_at integer not null,
    expires_at integer not null
) strict;

create index session_by_user on session (user_id);

create table sign_in_failure (
    id blob primary key,
    user_name text not null collate nocase,
    address text,
    failed_at integer not null
) strict;

create index sign_in_failure_by_user on sign_in_failure (user_name, failed_at);
create index sign_in_failure_by_address on sign_in_failure (address, failed_at);

create table audit_event (
    id blob primary key,
    occurred_at integer not null,
    user_id blob references app_user (id),
    action text not null,
    address text,
    detail text
) strict;

create table job (
    id blob primary key,
    kind text not null,
    idempotency_key text not null unique,
    run_at integer not null,
    attempts integer not null default 0,
    lease_owner text,
    lease_expires_at integer,
    last_error text,
    completed_at integer,
    failed_at integer
) strict;

create index job_due on job (run_at) where completed_at is null and failed_at is null;

create table user_settings (
    user_id blob primary key references app_user (id),
    locale text,
    base_currency text,
    date_format text check (date_format in ('iso', 'dmy', 'mdy')),
    week_start integer check (week_start between 0 and 6),
    month_start_day integer not null default 1 check (month_start_day between 1 and 28),
    financial_year_start_month integer not null default 1 check (financial_year_start_month between 1 and 12)
) strict;

create table update_status (
    id integer primary key check (id = 1),
    latest_version text,
    etag text,
    checked_at integer not null
) strict;

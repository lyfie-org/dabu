create table totp_secret (
    user_id blob primary key references app_user (id),
    secret blob not null,
    confirmed_at integer,
    last_used_step integer not null default 0
) strict;

create table recovery_code (
    id blob primary key,
    user_id blob not null references app_user (id),
    code_hash blob not null,
    used_at integer
) strict;

create index recovery_code_by_user on recovery_code (user_id);

create table auth_challenge (
    id blob primary key,
    kind text not null check (kind in ('second_factor', 'passkey_registration', 'passkey_sign_in', 'external_link')),
    user_id blob references app_user (id),
    state text,
    attempts integer not null default 0,
    expires_at integer not null
) strict;

create table passkey (
    id blob primary key,
    user_id blob not null references app_user (id),
    public_key blob not null,
    sign_count integer not null,
    name text not null,
    created_at integer not null,
    last_used_at integer
) strict;

create index passkey_by_user on passkey (user_id);

create table external_login (
    issuer text not null,
    subject text not null,
    user_id blob not null references app_user (id),
    created_at integer not null,
    primary key (issuer, subject)
) strict;

create index external_login_by_user on external_login (user_id);

create table app_user (
    id blob primary key,
    user_name text not null collate nocase unique,
    display_name text not null,
    password_hash text not null,
    created_at integer not null
) strict;

create table data_protection_key (
    name text primary key,
    xml text not null
) strict;

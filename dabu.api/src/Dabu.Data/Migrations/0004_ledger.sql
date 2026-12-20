create table account (
    id blob primary key,
    household_id blob not null references household (id),
    owner_id blob not null references app_user (id),
    name text not null,
    kind text not null check (kind in ('bank', 'card', 'cash', 'loan', 'asset', 'investment')),
    currency text not null check (length(currency) = 3),
    created_at integer not null,
    closed_at integer
) strict;

create index account_by_owner on account (owner_id);

create table account_share (
    account_id blob not null references account (id),
    user_id blob not null references app_user (id),
    primary key (account_id, user_id)
) strict, without rowid;

create index account_share_by_user on account_share (user_id);

create table category (
    id blob primary key,
    household_id blob not null references household (id),
    parent_id blob references category (id),
    name text not null,
    created_at integer not null
) strict;

create unique index category_unique_name on category (household_id, coalesce(parent_id, x''), name collate nocase);

create table entry (
    id blob primary key,
    household_id blob not null references household (id),
    booked_on text not null check (booked_on glob '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'),
    payee text,
    raw_payee text,
    memo text,
    revision integer not null,
    created_by blob not null references app_user (id),
    created_at integer not null,
    updated_at integer not null
) strict, without rowid;

create table posting (
    id blob not null,
    entry_id blob not null references entry (id),
    household_id blob not null,
    booked_on text not null,
    kind text not null check (kind in ('account', 'category', 'uncategorized', 'exchange', 'opening')),
    account_id blob references account (id),
    category_id blob references category (id),
    minor_units integer not null check (minor_units <> 0),
    currency text not null check (length(currency) = 3),
    primary key (entry_id, id),
    check ((kind = 'account') = (account_id is not null)),
    check ((kind = 'category') = (category_id is not null))
) strict, without rowid;
create index posting_by_account on posting (account_id, booked_on desc, entry_id desc) where account_id is not null;
create index posting_by_category on posting (category_id, booked_on) where category_id is not null;

create table tag (
    id blob primary key,
    household_id blob not null references household (id),
    name text not null collate nocase,
    unique (household_id, name)
) strict;

create table entry_tag (
    entry_id blob not null references entry (id),
    tag_id blob not null references tag (id),
    primary key (entry_id, tag_id)
) strict, without rowid;

create table entry_revision (
    id blob primary key,
    entry_id blob not null,
    household_id blob not null,
    revision integer not null,
    change text not null check (change in ('updated', 'deleted')),
    recorded_at integer not null,
    recorded_by blob,
    snapshot text not null
) strict;

create index entry_revision_by_entry on entry_revision (entry_id, revision);

create table posting_month (
    household_id blob not null,
    target_kind text not null,
    target_id blob not null,
    currency text not null,
    month integer not null,
    minor_units integer not null,
    postings integer not null,
    primary key (household_id, target_kind, target_id, currency, month)
) strict, without rowid;

create index posting_month_by_target on posting_month (target_id, target_kind);

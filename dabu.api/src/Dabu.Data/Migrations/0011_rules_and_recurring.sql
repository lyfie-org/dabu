create table rule (
    id blob primary key,
    household_id blob not null references household (id),
    stage text not null check (stage in ('pre', 'default', 'post')),
    position integer not null,
    name text not null,
    conditions text not null,
    actions text not null,
    updated_at integer not null
) strict;

create index rule_by_household on rule (household_id, stage, position);

create table learned_choice (
    household_id blob not null references household (id),
    key text not null,
    payee text,
    category_id blob,
    uses integer not null,
    last_used_at integer not null,
    primary key (household_id, key)
) strict, without rowid;

create table recurring_item (
    id blob primary key,
    household_id blob not null references household (id),
    account_id blob not null references account (id),
    name text not null,
    payee_key text not null,
    category_id blob,
    amount integer not null,
    currency text not null,
    cadence text not null check (cadence in ('weekly', 'monthly', 'quarterly', 'yearly')),
    first_due text not null,
    tolerance_percent integer not null check (tolerance_percent between 0 and 100),
    created_at integer not null
) strict;

create index recurring_item_by_account on recurring_item (account_id);

create table recurring_dismissed (
    household_id blob not null references household (id),
    account_id blob not null references account (id),
    payee_key text not null,
    primary key (account_id, payee_key)
) strict, without rowid;

drop index posting_by_account;
create index posting_by_account on posting (account_id, booked_on, entry_id, minor_units) where account_id is not null;

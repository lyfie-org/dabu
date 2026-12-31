create table budget (
    id blob primary key,
    owner_id blob not null references app_user (id),
    category_id blob not null references category (id),
    currency text not null check (length(currency) = 3),
    rollover_from integer,
    created_at integer not null,
    unique (owner_id, category_id)
) strict;

create index budget_by_category on budget (category_id);

create table budget_limit (
    budget_id blob not null references budget (id),
    from_month integer not null,
    minor_units integer not null check (minor_units > 0),
    primary key (budget_id, from_month)
) strict, without rowid;

create table home_layout (
    user_id blob primary key references app_user (id),
    cards text not null
) strict;

drop index posting_by_category;
create index posting_by_category on posting (category_id, booked_on, currency, minor_units) where category_id is not null;
create index posting_uncategorized on posting (household_id, booked_on, currency, minor_units) where kind = 'uncategorized';

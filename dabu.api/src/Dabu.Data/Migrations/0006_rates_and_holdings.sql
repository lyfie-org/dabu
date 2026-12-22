create table exchange_rate (
    base text not null check (length(base) = 3),
    quote text not null check (length(quote) = 3),
    on_date text not null,
    source text not null check (source in ('fetched', 'manual')),
    rate_scaled integer not null check (rate_scaled > 0),
    recorded_at integer not null,
    recorded_by blob,
    primary key (base, quote, source, on_date)
) strict, without rowid;

create table holding (
    id blob primary key,
    account_id blob not null references account (id),
    name text not null,
    quantity_scaled integer not null check (quantity_scaled >= 0),
    price_scaled integer not null check (price_scaled >= 0),
    priced_on text not null,
    updated_at integer not null
) strict;

create index holding_by_account on holding (account_id);

# dabu

A free, open-source personal finance app you host yourself. Track your accounts, budgets, bank statements and receipts in one place, on your own home server. Your financial data never leaves your network.

Dabu runs as one container with one volume, on amd64 and arm64, so a Raspberry Pi is enough.

## Status

Early development. There is nothing to track money with yet.

## Run it

```bash
git clone https://github.com/lyfie-org/dabu.git
cd dabu
docker compose up -d --build
```

Open http://localhost:8080 and create the first account.

## Licence

[AGPL-3.0](LICENSE)

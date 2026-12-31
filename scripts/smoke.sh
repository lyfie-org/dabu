#!/usr/bin/env bash
set -euo pipefail

repo=$(cd "$(dirname "$0")/.." && pwd)
project="dabu-smoke-$$"
port="${DABU_PORT:-18080}"
base="http://127.0.0.1:$port"
cookies=$(mktemp)
phone=$(mktemp)
compose=(docker compose --project-directory "$repo" -f "$repo/docker-compose.yml" -p "$project")

export DABU_PORT="$port"
export PUID="${PUID:-1234}"
export PGID="${PGID:-1234}"

cleanup() {
    "${compose[@]}" down --volumes --remove-orphans >/dev/null 2>&1 || true
    rm -f "$cookies" "$phone"
}
trap cleanup EXIT

step() {
    printf '%-58s' "$1"
}

pass() {
    echo "ok"
}

fail() {
    echo "FAILED: $1"
    "${compose[@]}" logs --no-color | tail -40
    exit 1
}

status_of() {
    curl -s -o /dev/null -w '%{http_code}' -b "$cookies" -c "$cookies" "$@"
}

json() {
    curl -s -b "$cookies" -c "$cookies" "$@"
}

step "Start with docker compose up -d on a fresh volume"
"${compose[@]}" up -d --build --wait --quiet-pull >/dev/null 2>&1 || fail "compose up did not become healthy"
pass

step "Health answers ok"
health=$(json "$base/health")
[[ $health == *'"status":"ok"'* && $health == *'"database":"ok"'* ]] || fail "$health"
pass

step "A fresh server asks for setup"
[[ $(json "$base/api/v1/setup") == '{"required":true}' ]] || fail "setup not required"
pass

step "The web app is served"
[[ $(json "$base/") == *'<div id="root">'* ]] || fail "index.html missing"
pass

step "Setup creates the first account"
code=$(status_of -H 'Content-Type: application/json' \
    -d '{"userName":"smoke","displayName":"Smoke Test","password":"correct horse battery"}' "$base/api/v1/setup")
[[ $code == 201 ]] || fail "setup returned $code"
pass

step "A second setup is refused"
code=$(curl -s -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' \
    -d '{"userName":"other","displayName":"Other","password":"correct horse battery"}' "$base/api/v1/setup")
[[ $code == 409 ]] || fail "second setup returned $code"
pass

step "Signed-out requests are refused"
[[ $(curl -s -o /dev/null -w '%{http_code}' "$base/api/v1/me") == 401 ]] || fail "me without a session"
pass

step "The session survives a container restart"
"${compose[@]}" restart >/dev/null 2>&1
for _ in $(seq 1 30); do
    [[ $(curl -s -o /dev/null -w '%{http_code}' "$base/health") == 200 ]] && break
    sleep 1
done
[[ $(json "$base/api/v1/me") == *'"userName":"smoke"'* ]] || fail "session lost after restart"
pass

step "Sign in works after the restart"
code=$(curl -s -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' \
    -d '{"userName":"smoke","password":"correct horse battery"}' "$base/api/v1/session")
[[ $code == 200 ]] || fail "sign in returned $code"
pass

step "Responses carry a strict content security policy"
headers=$(curl -s -D - -o /dev/null "$base/")
[[ ${headers,,} == *"content-security-policy: default-src 'self'"* ]] || fail "no CSP header"
pass

step "Personal settings are saved and read back"
code=$(status_of -X PUT -H 'Content-Type: application/json' \
    -d '{"locale":"en-IN","baseCurrency":"INR","dateFormat":"dmy","weekStart":1,"monthStartDay":1,"financialYearStartMonth":4}' \
    "$base/api/v1/settings")
[[ $code == 200 ]] || fail "saving settings returned $code"
[[ $(json "$base/api/v1/settings") == *'"financialYearStartMonth":4'* ]] || fail "settings not read back"
pass

step "A second device can be signed out from the first"
curl -s -o /dev/null -c "$phone" -H 'Content-Type: application/json' \
    -d '{"userName":"smoke","password":"correct horse battery"}' "$base/api/v1/session"
sessions=$(json "$base/api/v1/sessions")
[[ $(grep -o '"current"' <<<"$sessions" | wc -l) -ge 2 ]] || fail "expected two sessions: $sessions"
[[ $(status_of -X DELETE "$base/api/v1/sessions/others") == 200 ]] || fail "ending other sessions failed"
[[ $(curl -s -o /dev/null -w '%{http_code}' -b "$phone" "$base/api/v1/me") == 401 ]] || fail "phone still signed in"
[[ $(status_of "$base/api/v1/me") == 200 ]] || fail "this device was signed out too"
pass

step "Repeated wrong passwords are throttled"
for _ in 1 2 3 4 5; do
    curl -s -o /dev/null -H 'Content-Type: application/json' \
        -d '{"userName":"nobody","password":"wrong password"}' "$base/api/v1/session"
done
code=$(curl -s -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' \
    -d '{"userName":"nobody","password":"wrong password"}' "$base/api/v1/session")
[[ $code == 429 ]] || fail "sixth failure returned $code"
pass

step "Sign-in methods and security settings answer"
[[ $(json "$base/api/v1/session/methods") == '{"passkeys":false,"externalLogin":null}' ]] || fail "sign-in methods"
[[ $(json "$base/api/v1/security") == *'"totpEnabled":false'* ]] || fail "security overview"
pass

step "An expense lowers the account balance"
account=$(cat /proc/sys/kernel/random/uuid)
category=$(cat /proc/sys/kernel/random/uuid)
entry=$(cat /proc/sys/kernel/random/uuid)
code=$(status_of -H 'Content-Type: application/json' \
    -d "{\"id\":\"$account\",\"name\":\"Savings\",\"kind\":\"bank\",\"currency\":\"INR\",\"openingBalance\":\"1000.00\"}" \
    "$base/api/v1/accounts")
[[ $code == 201 ]] || fail "creating an account returned $code"
code=$(status_of -H 'Content-Type: application/json' -d "{\"id\":\"$category\",\"name\":\"Food\"}" "$base/api/v1/categories")
[[ $code == 201 ]] || fail "creating a category returned $code"
code=$(status_of -H 'Content-Type: application/json' \
    -d "{\"id\":\"$entry\",\"bookedOn\":\"2026-12-01\",\"payee\":\"Shop\",\"lines\":[{\"accountId\":\"$account\",\"amount\":\"-120.50\"},{\"categoryId\":\"$category\",\"amount\":\"120.50\"}]}" \
    "$base/api/v1/entries")
[[ $code == 201 ]] || fail "creating an entry returned $code"
[[ $(json "$base/api/v1/accounts") == *'"amount":"879.50","currency":"INR"'* ]] || fail "balance after the expense"
pass

step "Importing a statement again adds nothing"
statement=$'Date,Narration,Amount\n01/12/2026,Grocer,-450.00\n02/12/2026,Salary,90000.00\n'
import_statement() {
    local upload sha guess
    upload=$(json -H 'Content-Type: application/octet-stream' --data-binary "$statement" "$base/api/v1/files?name=smoke.csv")
    sha=$(grep -o '"sha256":"[0-9a-f]*"' <<<"$upload" | cut -d'"' -f4)
    guess=$(grep -o '"guess":{[^}]*}' <<<"$upload" | cut -d: -f2-)
    json -H 'Content-Type: application/json' \
        -d "{\"id\":\"$(cat /proc/sys/kernel/random/uuid)\",\"accountId\":\"$account\",\"sha256\":\"$sha\",\"mapping\":$guess}" \
        "$base/api/v1/imports"
}
[[ $(import_statement) == *'"added":2,"duplicates":0'* ]] || fail "first import"
[[ $(import_statement) == *'"added":0,"duplicates":2'* ]] || fail "second import"
[[ $(json "$base/api/v1/review") == '{"waiting":2,'* ]] || fail "review queue"
pass

step "A known bank layout imports without choosing columns"
upload=$(json -H 'Content-Type: application/octet-stream' --data-binary "@$repo/formats/in-kotak-bank-account/fixtures/statement.csv" \
    "$base/api/v1/files?name=kotak.csv")
[[ $upload == *'"recognised":{"id":"in-kotak-bank-account"'* ]] || fail "layout not recognised"
sha=$(grep -o '"sha256":"[0-9a-f]*"' <<<"$upload" | cut -d'"' -f4)
batch=$(json -H 'Content-Type: application/json' \
    -d "{\"id\":\"$(cat /proc/sys/kernel/random/uuid)\",\"accountId\":\"$account\",\"sha256\":\"$sha\",\"formatId\":\"in-kotak-bank-account\"}" \
    "$base/api/v1/imports")
[[ $batch == *'"added":5,"duplicates":0,"unreadable":0'* ]] || fail "import in a known layout"
pass

step "A closing balance is checked against the ledger"
check=$(json -H 'Content-Type: application/json' \
    -d "{\"id\":\"$(cat /proc/sys/kernel/random/uuid)\",\"on\":\"$(date -u +%Y-%m-%d)\",\"closing\":\"879.50\"}" \
    "$base/api/v1/accounts/$account/statements")
[[ $check == *'"matches":true'* ]] || fail "the closing balance does not match the ledger"
pass

step "A mailbox password is stored encrypted"
mail=$(json -X PUT -H 'Content-Type: application/json' \
    -d '{"host":"127.0.0.1","port":9,"security":"None","userName":"smoke@example.com","password":"smoke-mail-password"}' \
    "$base/api/v1/mail")
[[ $mail == *'"lastError":"Dabu could not read mail from 127.0.0.1:9.'* ]] || fail "unreachable mailbox: $mail"
key=$("${compose[@]}" exec -T dabu stat -c '%a %u:%g' /data/keys/secrets.key)
[[ $key == "600 $PUID:$PGID" ]] || fail "secrets.key is $key"
"${compose[@]}" exec -T dabu sh -c '! grep -q smoke-mail-password /data/dabu.db /data/dabu.db-wal 2>/dev/null' || fail "the mailbox password is stored in the clear"
pass

step "A rule fills in rows waiting for review"
code=$(status_of -X PUT -H 'Content-Type: application/json' \
    -d '{"name":"Smoke grocer","stage":"Default","when":{"payeeContains":"grocer"},"then":{"setPayee":"Corner grocer"}}' \
    "$base/api/v1/rules/$(cat /proc/sys/kernel/random/uuid)")
[[ $code == 200 ]] || fail "saving a rule returned $code"
[[ $(json "$base/api/v1/review") == *'"rules":["Smoke grocer"]'* ]] || fail "the rule did not fill in the waiting row"
[[ $(json "$base/api/v1/bills") == '[]' ]] || fail "bills did not answer"
pass

step "A budget counts spending and the forecast answers"
code=$(status_of -X PUT -H 'Content-Type: application/json' -d "{\"categoryId\":\"$category\",\"limit\":\"500\",\"rollover\":true}" \
    "$base/api/v1/budgets/$(cat /proc/sys/kernel/random/uuid)")
[[ $code == 204 ]] || fail "saving a budget returned $code"
[[ $(json "$base/api/v1/budgets?month=2026-12") == *'"spent":{"amount":"120.50","currency":"INR"}'* ]] || fail "the budget did not count the expense"
[[ $(json "$base/api/v1/forecast?days=30") == *'"points":['* ]] || fail "the forecast did not answer"
pass

step "The update status reports the running version"
[[ $(json "$base/api/v1/updates") == *"\"currentVersion\":\"$(cat "$repo/VERSION")\""* ]] || fail "update status"
pass

step "Data files belong to PUID:PGID ($PUID:$PGID)"
owner=$("${compose[@]}" exec -T dabu stat -c %u:%g /data/dabu.db)
[[ $owner == "$PUID:$PGID" ]] || fail "dabu.db is owned by $owner"
blob_owners=$("${compose[@]}" exec -T dabu find /data/blobs -type f -exec stat -c %u:%g {} + | sort -u)
[[ $blob_owners == "$PUID:$PGID" ]] || fail "stored statements are owned by $blob_owners"
pass

step "The server process does not run as root"
process_uid=$("${compose[@]}" exec -T dabu sh -c 'stat -c %u /proc/$(pgrep -f Dabu.Api.dll | head -n 1)')
[[ $process_uid == "$PUID" ]] || fail "server runs as uid $process_uid"
pass

echo "Smoke test passed."

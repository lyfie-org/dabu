const knownServers: Record<string, string> = {
  'gmail.com': 'imap.gmail.com',
  'googlemail.com': 'imap.gmail.com',
  'icloud.com': 'imap.mail.me.com',
  'me.com': 'imap.mail.me.com',
  'yahoo.com': 'imap.mail.yahoo.com',
  'yahoo.co.in': 'imap.mail.yahoo.com',
};

export function guessMailServer(address: string): string {
  const domain = address.trim().toLowerCase().split('@')[1] ?? '';
  return knownServers[domain] ?? (domain.includes('.') ? `imap.${domain}` : '');
}

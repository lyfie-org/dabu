import { describe, expect, it } from 'vitest';
import { guessMailServer } from './mailServer';

describe('mail server', () => {
  it('knows the common providers', () => {
    expect(guessMailServer('Asha@Gmail.com')).toBe('imap.gmail.com');
    expect(guessMailServer('asha@icloud.com')).toBe('imap.mail.me.com');
  });

  it('guesses from the domain otherwise, and waits for a whole address', () => {
    expect(guessMailServer('asha@example.com')).toBe('imap.example.com');
    expect(guessMailServer('asha')).toBe('');
  });
});

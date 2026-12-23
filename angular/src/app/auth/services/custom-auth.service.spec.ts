import { InMemoryOAuthStorage } from './in-memory-oauth-storage';
import { parseJwtPayload } from './custom-auth.service';

describe('InMemoryOAuthStorage & JWT Helper (RM-027)', () => {
  let storage: InMemoryOAuthStorage;

  beforeEach(() => {
    storage = new InMemoryOAuthStorage();
  });

  it('stores access_token strictly in RAM and never writes to localStorage', () => {
    storage.setItem('access_token', 'ram-only-jwt-token');
    storage.setItem('expires_at', '9999999999999');

    expect(storage.getItem('access_token')).toBe('ram-only-jwt-token');
    expect(storage.getItem('expires_at')).toBe('9999999999999');

    if (typeof localStorage !== 'undefined' && typeof localStorage.getItem === 'function') {
      expect(localStorage.getItem('access_token')).toBeNull();
      expect(localStorage.getItem('expires_at')).toBeNull();
    }

    storage.removeItem('access_token');
    expect(storage.getItem('access_token')).toBeNull();

    storage.clear();
    expect(storage.getItem('expires_at')).toBeNull();
  });

  it('parses JWT payload claims safely', () => {
    const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
    const payload = btoa(JSON.stringify({ sub: 'u-123', tenantid: 't-456', exp: 1999999999 }));
    const fakeJwt = `${header}.${payload}.sig`;

    const decoded = parseJwtPayload(fakeJwt);
    expect(decoded?.['sub']).toBe('u-123');
    expect(decoded?.['tenantid']).toBe('t-456');
    expect(parseJwtPayload('invalid-token')).toBeNull();
  });
});

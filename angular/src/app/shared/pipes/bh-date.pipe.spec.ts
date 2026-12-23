import { describe, it, expect } from 'vitest';
import { formatLocalizedDateValue, isEnglishLanguage } from './bh-date.pipe';

describe('BhDatePipe helpers', () => {
  it('detects English vs Vietnamese language codes accurately', () => {
    expect(isEnglishLanguage('en')).toBe(true);
    expect(isEnglishLanguage('en-US')).toBe(true);
    expect(isEnglishLanguage('vi')).toBe(false);
    expect(isEnglishLanguage('vi-VN')).toBe(false);
    expect(isEnglishLanguage(undefined)).toBe(false);
  });

  it('formats ISO date as DD/MM/YYYY for Vietnamese and MM/DD/YYYY for English', () => {
    expect(formatLocalizedDateValue('2026-12-09', 'vi', 'date')).toBe('09/12/2026');
    expect(formatLocalizedDateValue('2026-12-09', 'en', 'date')).toBe('12/09/2026');
  });

  it('formats datetime preserving HH:mm for both Vietnamese and English', () => {
    const dt = new Date(2026, 11, 9, 14, 30, 0);
    expect(formatLocalizedDateValue(dt, 'vi', 'datetime')).toBe('09/12/2026 14:30');
    expect(formatLocalizedDateValue(dt, 'en', 'datetime')).toBe('12/09/2026 14:30');
  });

  it('returns fallback em-dash for null, undefined, or empty input', () => {
    expect(formatLocalizedDateValue(null, 'vi', 'date')).toBe('—');
    expect(formatLocalizedDateValue(undefined, 'en', 'date')).toBe('—');
    expect(formatLocalizedDateValue('', 'vi', 'date')).toBe('—');
  });
});

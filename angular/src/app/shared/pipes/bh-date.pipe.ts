import { Pipe, PipeTransform, inject } from '@angular/core';
import { SessionStateService } from '@abp/ng.core';

export type BhDateFormatMode = 'date' | 'datetime' | 'timeFirst';

export function isEnglishLanguage(lang: string | null | undefined): boolean {
  return (lang || '').trim().toLowerCase().startsWith('en');
}

export function formatLocalizedDateValue(
  value: string | Date | number | null | undefined,
  lang: string | null | undefined,
  mode: BhDateFormatMode = 'date'
): string {
  if (value === null || value === undefined || value === '') {
    return '—';
  }

  const en = isEnglishLanguage(lang);

  // Fast path for date-only ISO strings (YYYY-MM-DD) to avoid timezone day-shift
  if (typeof value === 'string') {
    const trimmed = value.trim();
    const dateOnlyMatch = /^(\d{4})-(\d{2})-(\d{2})$/.exec(trimmed);
    if (dateOnlyMatch) {
      const [, y, m, d] = dateOnlyMatch;
      return en ? `${m}/${d}/${y}` : `${d}/${m}/${y}`;
    }

    // ISO datetime without time mode requested -> extract date part safely if midnight/date-only intent
    if (mode === 'date') {
      const isoPrefixMatch = /^(\d{4})-(\d{2})-(\d{2})T00:00:00/.exec(trimmed);
      if (isoPrefixMatch) {
        const [, y, m, d] = isoPrefixMatch;
        return en ? `${m}/${d}/${y}` : `${d}/${m}/${y}`;
      }
    }
  }

  const dt = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(dt.getTime())) {
    return String(value);
  }

  const dd = String(dt.getDate()).padStart(2, '0');
  const mm = String(dt.getMonth() + 1).padStart(2, '0');
  const yyyy = String(dt.getFullYear());
  const datePart = en ? `${mm}/${dd}/${yyyy}` : `${dd}/${mm}/${yyyy}`;

  if (mode === 'date') {
    return datePart;
  }

  const hh = String(dt.getHours()).padStart(2, '0');
  const min = String(dt.getMinutes()).padStart(2, '0');
  const timePart = `${hh}:${min}`;

  return mode === 'timeFirst' ? `${timePart} ${datePart}` : `${datePart} ${timePart}`;
}

@Pipe({
  name: 'bhDate',
  standalone: true,
  pure: false,
})
export class BhDatePipe implements PipeTransform {
  private readonly sessionState = inject(SessionStateService);

  transform(
    value: string | Date | number | null | undefined,
    mode: BhDateFormatMode = 'date'
  ): string {
    return formatLocalizedDateValue(value, this.sessionState.getLanguage(), mode);
  }
}

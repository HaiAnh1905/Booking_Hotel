import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class CustomerBreadcrumbService {
  readonly dynamicTitle = signal<string | null>(null);

  setDynamicTitle(title?: string | null): void {
    const clean = (title || '').trim();
    this.dynamicTitle.set(clean || null);
  }

  clear(): void {
    this.dynamicTitle.set(null);
  }
}

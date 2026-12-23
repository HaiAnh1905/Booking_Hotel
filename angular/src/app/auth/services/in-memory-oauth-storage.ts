import { Injectable } from '@angular/core';
import { OAuthStorage } from 'angular-oauth2-oidc';

/**
 * RM-027: Lưu trữ OAuth token duy nhất trong bộ nhớ RAM (In-Memory),
 * không ghi xuống localStorage / sessionStorage để chống đánh cắp token qua XSS.
 */
@Injectable({
  providedIn: 'root',
})
export class InMemoryOAuthStorage extends OAuthStorage {
  private readonly store = new Map<string, string>();

  override getItem(key: string): string | null {
    return this.store.has(key) ? (this.store.get(key) ?? null) : null;
  }

  override removeItem(key: string): void {
    this.store.delete(key);
  }

  override setItem(key: string, data: string): void {
    this.store.set(key, data);
  }

  clear(): void {
    this.store.clear();
  }
}

import { ChangeDetectionStrategy, Component, ElementRef, EventEmitter, HostListener, Input, OnInit, Output, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { SessionStateService } from '@abp/ng.core';
import { LanguageOption } from '../../models/ui-models';

@Component({
  selector: 'bh-language-switcher',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="dropdown bh-lang-dropdown" [class.show]="isOpen()">
      <button
        type="button"
        class="btn bh-lang-btn dropdown-toggle"
        (click)="toggleDropdown($event)"
        [attr.aria-expanded]="isOpen()"
      >
        <span class="flag-icon me-1">{{ currentLanguage()?.flagIcon }}</span>
        <span class="lang-code fw-bold">{{ currentLanguage()?.shortCode }}</span>
      </button>

      @if (isOpen()) {
        <div class="dropdown-menu dropdown-menu-end show bh-lang-menu shadow-sm">
          @for (lang of languages; track lang.cultureName) {
            <button
              type="button"
              class="dropdown-item d-flex align-items-center bh-lang-item"
              [class.active]="lang.cultureName === currentLanguage()?.cultureName"
              (click)="selectLanguage(lang.cultureName)"
            >
              <span class="flag-icon me-2">{{ lang.flagIcon }}</span>
              <span class="lang-name flex-grow-1">{{ lang.displayName }}</span>
              @if (lang.cultureName === currentLanguage()?.cultureName) {
                <i class="fa-solid fa-check text-success ms-2"></i>
              }
            </button>
          }
        </div>
      }
    </div>
  `,
  styleUrls: ['./bh-language-switcher.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhLanguageSwitcherComponent implements OnInit {
  private sessionState = inject(SessionStateService);
  private elementRef = inject(ElementRef<HTMLElement>);

  @Input() mode: 'compact' | 'full' = 'full';
  @Output() openChange = new EventEmitter<boolean>();

  readonly languages: LanguageOption[] = [
    {
      cultureName: 'vi',
      displayName: 'Tiếng Việt',
      shortCode: 'VI',
      flagIcon: '🇻🇳',
    },
    {
      cultureName: 'en',
      displayName: 'English',
      shortCode: 'EN',
      flagIcon: '🇬🇧',
    },
  ];

  isOpen = signal<boolean>(false);
  currentLanguage = signal<LanguageOption | undefined>(this.languages[0]);

  ngOnInit() {
    const savedLang = localStorage.getItem('bh_selected_language');
    const activeCulture = savedLang || this.sessionState.getLanguage() || 'vi';
    const found = this.languages.find(l => l.cultureName.startsWith(activeCulture.substring(0, 2))) || this.languages[0];
    this.currentLanguage.set(found);

    if (savedLang && savedLang !== this.sessionState.getLanguage()) {
      this.sessionState.setLanguage(found.cultureName);
    }

    this.sessionState.getLanguage$().subscribe(lang => {
      if (lang) {
        const matching = this.languages.find(l => l.cultureName.startsWith(lang.substring(0, 2)));
        if (matching) {
          this.currentLanguage.set(matching);
        }
      }
    });
  }

  private setOpen(open: boolean): void {
    if (this.isOpen() !== open) {
      this.isOpen.set(open);
      this.openChange.emit(open);
    }
  }

  toggleDropdown(event?: MouseEvent) {
    event?.stopPropagation();
    this.setOpen(!this.isOpen());
  }

  @HostListener('document:pointerdown', ['$event'])
  @HostListener('document:click', ['$event'])
  onDocumentOutsideInteraction(event: Event): void {
    if (!this.isOpen()) return;
    const target = event.target as Node | null;
    if (!target || !this.elementRef.nativeElement.contains(target)) {
      this.setOpen(false);
    }
  }

  @HostListener('document:focusin', ['$event'])
  onDocumentFocusIn(event: FocusEvent): void {
    if (!this.isOpen()) return;
    const target = event.target as Node | null;
    if (target && !this.elementRef.nativeElement.contains(target)) {
      this.setOpen(false);
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.setOpen(false);
  }

  selectLanguage(cultureName: string) {
    this.setOpen(false);
    localStorage.setItem('bh_selected_language', cultureName);
    this.sessionState.setLanguage(cultureName);
    const selected = this.languages.find(l => l.cultureName === cultureName);
    if (selected) {
      this.currentLanguage.set(selected);
    }
  }
}

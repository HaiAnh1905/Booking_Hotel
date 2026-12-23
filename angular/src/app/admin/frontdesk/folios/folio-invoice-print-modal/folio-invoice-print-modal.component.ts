import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  FolioLineItemDto,
  FrontdeskFolioDetailDto,
} from '../../../services/folio/folio.service';
import { BhDatePipe } from '../../../../shared/pipes/bh-date.pipe';

@Component({
  selector: 'bh-folio-invoice-print-modal',
  standalone: true,
  imports: [CommonModule, LocalizationPipe, BhDatePipe],
  templateUrl: './folio-invoice-print-modal.component.html',
  styleUrls: ['./folio-invoice-print-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FolioInvoicePrintModalComponent {
  private readonly localization = inject(LocalizationService);

  readonly isOpen = input<boolean>(false);
  readonly folio = input<FrontdeskFolioDetailDto | null>(null);
  readonly closed = output<void>();

  readonly issuedDate = new Date();

  readonly activeLineItems = computed<FolioLineItemDto[]>(() => {
    const f = this.folio();
    if (!f) return [];
    return (f.lineItems || []).filter(item => !item.isVoided);
  });

  readonly isVietnamese = computed(() => {
    const lang = (this.localization.currentLang || 'vi').toLowerCase();
    return lang.startsWith('vi');
  });

  getLineDescription(item: FolioLineItemDto): string {
    return this.isVietnamese() ? item.descriptionVi : item.descriptionEn;
  }

  onPrint(): void {
    window.print();
  }

  onClose(): void {
    this.closed.emit();
  }
}

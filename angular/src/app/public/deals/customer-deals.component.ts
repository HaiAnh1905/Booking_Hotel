import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import {
  CustomerPlatformPromotionService,
  CustomerVoucherWalletDto,
  CustomerWalletVoucherItemDto,
  CustomerWalletVoucherStatus,
  PublicPlatformPromotionDto,
} from '../services/customer-platform-promotion.service';
import { isCustomerOnlyRole } from '../../admin/guards/role-based-redirect.guard';
import { BhToastrService } from '../../shared/components/toastr/bh-toastr.service';
import { BhEmptyStateComponent } from '../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhModalComponent } from '../../shared/components/modal/bh-modal.component';
import { BhDatePipe } from '../../shared/pipes/bh-date.pipe';
import { BhModalConfig } from '../../shared/models/ui-models';

type TermsInspectableDeal = {
  code: string;
  name: string;
  description?: string | null;
  discountType: number;
  discountValue: number;
  maxDiscountAmount?: number | null;
  startDate: string;
  endDate: string;
  minOrderAmount?: number | null;
  minNights?: number | null;
  maxUsageCount?: number | null;
  remainingUsageCount?: number | null;
  maxUsagePerCustomer?: number | null;
};

@Component({
  selector: 'bh-customer-deals',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    LocalizationPipe,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhModalComponent,
    BhDatePipe,
  ],
  templateUrl: './customer-deals.component.html',
  styleUrls: ['./customer-deals.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerDealsComponent implements OnInit {
  private readonly dealsService = inject(CustomerPlatformPromotionService);
  private readonly authService = inject(AuthService);
  private readonly oAuthStorage = inject(OAuthStorage);
  private readonly configState = inject(ConfigStateService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly WalletStatus = CustomerWalletVoucherStatus;

  readonly activeTab = signal<'discover' | 'wallet'>('discover');
  readonly isLoadingDiscover = signal<boolean>(true);
  readonly isLoadingWallet = signal<boolean>(false);
  readonly claimingId = signal<string | null>(null);

  readonly publicDeals = signal<PublicPlatformPromotionDto[]>([]);
  readonly wallet = signal<CustomerVoucherWalletDto>({
    totalCount: 0,
    availableCount: 0,
    usedCount: 0,
    expiredOrExhaustedCount: 0,
    items: [],
  });
  readonly selectedWalletFilter = signal<CustomerWalletVoucherStatus | null>(null);

  // Terms modal
  readonly termsModalDeal = signal<TermsInspectableDeal | null>(null);
  readonly termsModalConfig = computed<BhModalConfig>(() => ({
    titleKey: '::CustomerDeals:TermsModalTitle',
    titleParams: [this.termsModalDeal()?.code ?? ''],
    iconClass: 'bi bi-ticket-perforated-fill text-danger',
    confirmTextKey: '::Common:Close',
    confirmVariant: 'secondary',
    hideCancelButton: true,
    size: 'md',
  }));

  get isAuthenticated(): boolean {
    return this.authService.isAuthenticated;
  }

  get isCustomerRoleOnly(): boolean {
    if (!this.isAuthenticated) return false;
    return isCustomerOnlyRole(this.oAuthStorage, this.configState);
  }

  readonly filteredWalletItems = computed<CustomerWalletVoucherItemDto[]>(() => {
    const filter = this.selectedWalletFilter();
    const items = this.wallet().items ?? [];
    if (filter === null) return items;
    return items.filter(x => x.walletStatus === filter);
  });

  ngOnInit(): void {
    this.route.queryParamMap.subscribe(params => {
      const tab = params.get('tab');
      if (tab === 'wallet') {
        this.activeTab.set('wallet');
        if (this.isCustomerRoleOnly) {
          this.loadWallet();
        }
      } else {
        this.activeTab.set('discover');
      }
    });

    this.loadPublicDeals();
    if (this.isCustomerRoleOnly) {
      this.loadWallet();
    }
  }

  switchTab(tab: 'discover' | 'wallet'): void {
    this.activeTab.set(tab);
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { tab: tab === 'wallet' ? 'wallet' : null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });

    if (tab === 'wallet' && this.isCustomerRoleOnly) {
      this.loadWallet();
    } else if (tab === 'discover') {
      this.loadPublicDeals();
    }
  }

  loadPublicDeals(): void {
    this.isLoadingDiscover.set(true);
    this.dealsService.getPublicList().subscribe({
      next: list => {
        this.publicDeals.set(list ?? []);
        this.isLoadingDiscover.set(false);
      },
      error: () => {
        this.publicDeals.set([]);
        this.isLoadingDiscover.set(false);
      },
    });
  }

  loadWallet(): void {
    if (!this.isCustomerRoleOnly) {
      return;
    }

    this.isLoadingWallet.set(true);
    this.dealsService.getMyWallet().subscribe({
      next: res => {
        this.wallet.set(
          res ?? {
            totalCount: 0,
            availableCount: 0,
            usedCount: 0,
            expiredOrExhaustedCount: 0,
            items: [],
          }
        );
        this.isLoadingWallet.set(false);
      },
      error: () => {
        this.isLoadingWallet.set(false);
      },
    });
  }

  claimDeal(deal: PublicPlatformPromotionDto): void {
    if (!this.isAuthenticated) {
      this.toastr.info('::CustomerDeals:LoginToClaimToast', '::Toastr:Info');
      this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/deals' } });
      return;
    }

    if (!this.isCustomerRoleOnly) {
      this.toastr.warning('::BookingHotel:CustomerOnlyDealsAction', '::Toastr:Warning');
      return;
    }

    if (this.claimingId() || deal.isClaimed) {
      return;
    }

    this.claimingId.set(deal.id);
    this.dealsService.claim(deal.id).subscribe({
      next: res => {
        this.claimingId.set(null);
        this.publicDeals.update(list =>
          list.map(item =>
            item.id === deal.id
              ? { ...item, isClaimed: true, canClaim: false, claimedAt: res.claimedAt }
              : item
          )
        );
        this.toastr.success(
          this.localization.instant(
            res.alreadyClaimed
              ? '::CustomerDeals:AlreadyClaimedToast'
              : '::CustomerDeals:ClaimSuccessToast',
            res.code
          ),
          '::Toastr:Success'
        );
        this.loadWallet();
      },
      error: err => {
        this.claimingId.set(null);
        const msg =
          err?.error?.error?.message || this.localization.instant('::Common:ErrorOccurred');
        this.toastr.error(msg, '::Toastr:Error');
      },
    });
  }

  openTerms(deal: TermsInspectableDeal): void {
    this.termsModalDeal.set(deal);
  }

  closeTerms(): void {
    this.termsModalDeal.set(null);
  }

  copyCode(code: string): void {
    if (typeof navigator !== 'undefined' && navigator.clipboard) {
      navigator.clipboard.writeText(code).catch(() => {});
    }
    this.toastr.success(
      this.localization.instant('::Promotions:CodeCopiedToast', code),
      '::Toastr:Success'
    );
  }

  goToHotels(): void {
    this.router.navigate(['/hotels']);
  }

  goToLogin(): void {
    this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/deals?tab=wallet' } });
  }

  getDiscountHeadline(deal: { discountType: number; discountValue: number }): string {
    if (deal.discountType === 1) {
      return `-${deal.discountValue}%`;
    }
    return `-${this.formatVnd(deal.discountValue)} ₫`;
  }

  getWalletStatusClass(status: CustomerWalletVoucherStatus): string {
    switch (status) {
      case CustomerWalletVoucherStatus.Available:
        return 'status-available';
      case CustomerWalletVoucherStatus.Used:
        return 'status-used';
      case CustomerWalletVoucherStatus.ExpiredOrExhausted:
      default:
        return 'status-expired';
    }
  }

  getWalletStatusLabelKey(status: CustomerWalletVoucherStatus): string {
    switch (status) {
      case CustomerWalletVoucherStatus.Available:
        return '::CustomerDeals:WalletStatus:Available';
      case CustomerWalletVoucherStatus.Used:
        return '::CustomerDeals:WalletStatus:Used';
      case CustomerWalletVoucherStatus.ExpiredOrExhausted:
      default:
        return '::CustomerDeals:WalletStatus:ExpiredOrExhausted';
    }
  }

  formatVnd(value: number | null | undefined): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 }).format(value ?? 0);
  }
}

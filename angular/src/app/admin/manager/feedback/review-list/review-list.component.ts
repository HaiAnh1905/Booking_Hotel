import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { PropertyContextService } from '../../../services/property-context.service';
import {
  ManagerFeedbackService,
  ReplyReviewDto,
  ReviewDto,
} from '../../../services/manager/manager-feedback.service';
import { BhDatePipe } from '../../../../shared/pipes/bh-date.pipe';
import { BhModalComponent } from '../../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhLoadingSpinnerComponent } from '../../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../../shared/models/ui-models';
import { environment } from '../../../../../environments/environment';

@Component({
  selector: 'bh-review-list',
  standalone: true,
  imports: [
    BhDatePipe,
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhModalComponent,
    BhSearchableSelectComponent,
    BhLoadingSpinnerComponent,
  ],
  templateUrl: './review-list.component.html',
  styleUrls: ['./review-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewListComponent implements OnInit {
  private readonly feedbackService = inject(ManagerFeedbackService);
  readonly propertyService = inject(PropertyContextService);
  private readonly router = inject(Router);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly reviews = signal<ReviewDto[]>([]);
  readonly isLoading = signal<boolean>(false);
  readonly minScoreFilter = signal<number | undefined>(undefined);
  readonly replyFilter = signal<'all' | 'pending' | 'replied'>('all');
  readonly visibilityFilter = signal<'all' | 'visible' | 'hidden' | 'reported'>('all');
  readonly searchText = signal<string>('');
  private readonly apiBase = (environment.apis?.default?.url || '').replace(/\/$/, '');
  readonly errorMessage = signal<string>('');

  // Reply Modal State
  readonly isReplyModalOpen = signal<boolean>(false);
  readonly selectedReview = signal<ReviewDto | null>(null);
  readonly replyContent = signal<string>('');
  readonly isSubmittingReply = signal<boolean>(false);

  // Moderation (Hide/Unhide) Modal State
  readonly isHideModalOpen = signal<boolean>(false);
  readonly hideTargetReview = signal<ReviewDto | null>(null);
  readonly hideReason = signal<string>('');
  readonly isModerating = signal<boolean>(false);
  readonly unhideBusyId = signal<string | null>(null);

  readonly replyModalConfig: BhModalConfig = {
    titleKey: '::Manager:Feedback:ReplyModalTitle',
    iconClass: 'fa-solid fa-reply text-info',
    confirmTextKey: '::Manager:Feedback:SendReply',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
  };

  readonly hideModalConfig: BhModalConfig = {
    titleKey: '::Reviews:HideModalTitle',
    iconClass: 'fa-solid fa-eye-slash text-danger',
    confirmTextKey: '::Reviews:HideConfirmBtn',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
  };

  readonly replyFilterOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: 'all', label: this.localization.instant('::Reviews:FilterReplyAll') },
      { value: 'pending', label: this.localization.instant('::Reviews:FilterReplyPending') },
      { value: 'replied', label: this.localization.instant('::Reviews:FilterReplyDone') },
    ];
  });

  readonly visibilityFilterOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: 'all', label: this.localization.instant('::Reviews:FilterVisAll') },
      { value: 'visible', label: this.localization.instant('::Reviews:FilterVisVisible') },
      { value: 'hidden', label: this.localization.instant('::Reviews:FilterVisHidden') },
      { value: 'reported', label: this.localization.instant('::Reviews:FilterVisReported') },
    ];
  });

  // Real operational KPIs computed strictly from DB reviews
  readonly visibleReviews = computed(() => this.reviews().filter(r => !r.isHidden));

  readonly avgVisibleScore = computed<number | null>(() => {
    const visible = this.visibleReviews();
    if (visible.length === 0) return null;
    const sum = visible.reduce((acc, r) => acc + r.overallScore, 0);
    return Math.round((sum / visible.length) * 10) / 10;
  });

  readonly totalReviewsCount = computed(() => this.reviews().length);

  readonly unrepliedCount = computed(
    () => this.reviews().filter(r => !r.isHidden && !r.officialReply).length
  );

  readonly hiddenCount = computed(() => this.reviews().filter(r => r.isHidden).length);

  readonly filteredReviews = computed<ReviewDto[]>(() => {
    const reply = this.replyFilter();
    const vis = this.visibilityFilter();
    const kw = this.searchText().trim().toLowerCase();

    return this.reviews().filter(r => {
      if (reply === 'pending' && !!r.officialReply) return false;
      if (reply === 'replied' && !r.officialReply) return false;
      if (vis === 'visible' && r.isHidden) return false;
      if (vis === 'hidden' && !r.isHidden) return false;
      if (vis === 'reported' && (r.reportCount ?? 0) <= 0) return false;
      if (kw) {
        const hay = `${r.bookingCode} ${r.guestFullName} ${r.comment} ${r.officialReply || ''}`.toLowerCase();
        if (!hay.includes(kw)) return false;
      }
      return true;
    });
  });

  constructor() {
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadReviews();
      }
    });
  }

  ngOnInit(): void {}

  loadReviews(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.isLoading.set(true);
    this.errorMessage.set('');

    this.feedbackService.getReviews(hotelId, this.minScoreFilter()).subscribe({
      next: data => {
        this.reviews.set(data || []);
        this.isLoading.set(false);
      },
      error: err => {
        this.errorMessage.set(err?.error?.error?.message || err.message || 'Error loading reviews');
        this.isLoading.set(false);
      },
    });
  }

  onFilterChange(score?: number): void {
    this.minScoreFilter.set(score);
    this.loadReviews();
  }

  onReplyFilterChange(value: string | null): void {
    this.replyFilter.set((value as 'all' | 'pending' | 'replied') || 'all');
  }

  onVisibilityFilterChange(value: string | null): void {
    this.visibilityFilter.set((value as 'all' | 'visible' | 'hidden' | 'reported') || 'all');
  }

  resolvePhotoUrl(url?: string | null): string {
    if (!url) return '';
    if (/^https?:\/\//i.test(url)) return url;
    return `${this.apiBase}${url.startsWith('/') ? '' : '/'}${url}`;
  }

  openReplyModal(review: ReviewDto): void {
    this.selectedReview.set(review);
    this.replyContent.set(review.officialReply || '');
    this.isReplyModalOpen.set(true);
  }

  closeReplyModal(): void {
    if (this.isSubmittingReply()) return;
    this.isReplyModalOpen.set(false);
    this.selectedReview.set(null);
    this.replyContent.set('');
  }

  submitReply(): void {
    const review = this.selectedReview();
    const hotelId = this.propertyService.currentHotelId();
    if (!review || !hotelId || this.isSubmittingReply()) return;

    const content = this.replyContent().trim();
    if (!content) {
      this.toastr.warning(this.localization.instant('::Reviews:ReplyRequired'));
      return;
    }

    this.isSubmittingReply.set(true);
    const input: ReplyReviewDto = {
      hotelId,
      replyContent: content,
    };

    this.feedbackService.replyToReview(review.id, input).subscribe({
      next: updated => {
        this.isSubmittingReply.set(false);
        this.isReplyModalOpen.set(false);
        this.selectedReview.set(null);
        this.replyContent.set('');
        this.reviews.update(list => list.map(r => (r.id === updated.id ? updated : r)));
        this.toastr.success(this.localization.instant('::Reviews:ReplySuccess'));
      },
      error: err => {
        this.isSubmittingReply.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Common:Error')
        );
      },
    });
  }

  openHideModal(review: ReviewDto): void {
    this.hideTargetReview.set(review);
    this.hideReason.set(review.hiddenReason || '');
    this.isHideModalOpen.set(true);
  }

  closeHideModal(): void {
    if (this.isModerating()) return;
    this.isHideModalOpen.set(false);
    this.hideTargetReview.set(null);
    this.hideReason.set('');
  }

  submitHideReview(): void {
    const review = this.hideTargetReview();
    const hotelId = this.propertyService.currentHotelId();
    if (!review || !hotelId || this.isModerating()) return;

    const reason = this.hideReason().trim();
    if (reason.length < 5) {
      this.toastr.warning(this.localization.instant('::Reviews:HideReasonPlaceholder'));
      return;
    }

    this.isModerating.set(true);
    this.feedbackService
      .setReviewVisibility(review.id, {
        hotelId,
        isHidden: true,
        reason,
      })
      .subscribe({
        next: updated => {
          this.isModerating.set(false);
          this.isHideModalOpen.set(false);
          this.hideTargetReview.set(null);
          this.hideReason.set('');
          this.reviews.update(list => list.map(r => (r.id === updated.id ? updated : r)));
          this.toastr.success(this.localization.instant('::Reviews:HideSuccess'));
        },
        error: err => {
          this.isModerating.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('::Common:Error')
          );
        },
      });
  }

  unhideReview(review: ReviewDto): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || this.unhideBusyId()) return;

    this.unhideBusyId.set(review.id);
    this.feedbackService
      .setReviewVisibility(review.id, {
        hotelId,
        isHidden: false,
      })
      .subscribe({
        next: updated => {
          this.unhideBusyId.set(null);
          this.reviews.update(list => list.map(r => (r.id === updated.id ? updated : r)));
          this.toastr.success(this.localization.instant('::Reviews:UnhideSuccess'));
        },
        error: err => {
          this.unhideBusyId.set(null);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('::Common:Error')
          );
        },
      });
  }

  navigateToComplaints(): void {
    this.router.navigate(['/manager/complaints'], {
      queryParams: { hotelId: this.propertyService.currentHotelId() },
    });
  }

  getStarArray(count: number): number[] {
    return Array.from({ length: count }, (_, i) => i + 1);
  }
}

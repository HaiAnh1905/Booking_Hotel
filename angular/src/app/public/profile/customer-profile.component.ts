import {
  ChangeDetectionStrategy,
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { AuthService, LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { environment } from '../../../environments/environment';
import { BhDatePipe } from '../../shared/pipes/bh-date.pipe';
import { BhLoadingSpinnerComponent } from '../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhModalComponent } from '../../shared/components/modal/bh-modal.component';
import { BhDateInputComponent } from '../../shared/components/date-input/bh-date-input.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../shared/models/ui-models';
import {
  ActiveSessionDto,
  CustomerProfileDto,
  CustomerProfileService,
} from '../services/customer-profile.service';
import { RealtimeConnectionService } from '../../shared/services/realtime/realtime-connection.service';

declare const google: any;

@Component({
  selector: 'bh-customer-profile',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhDatePipe,
    BhLoadingSpinnerComponent,
    BhModalComponent,
    BhDateInputComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './customer-profile.component.html',
  styleUrls: ['./customer-profile.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerProfileComponent implements OnInit, OnDestroy {
  private readonly profileService = inject(CustomerProfileService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly toastr = inject(BhToastrService);
  private readonly authService = inject(AuthService);
  private readonly realtimeService = inject(RealtimeConnectionService);
  private readonly router = inject(Router);

  readonly isLoading = signal<boolean>(true);
  readonly profile = signal<CustomerProfileDto | null>(null);
  readonly activeTab = signal<'overview' | 'personal' | 'security'>('overview');

  // Personal Information form state
  readonly firstName = signal<string>('');
  readonly lastName = signal<string>('');
  readonly dateOfBirth = signal<string>('');
  readonly gender = signal<string>('');
  readonly nationality = signal<string>('');
  readonly address = signal<string>('');
  readonly isSavingPersonal = signal<boolean>(false);
  readonly isUploadingAvatar = signal<boolean>(false);
  readonly isDeletingAvatar = signal<boolean>(false);

  // Email change/verify OTP modal state
  readonly isEmailModalOpen = signal<boolean>(false);
  readonly emailModalMode = signal<'verify' | 'change'>('change');
  readonly newEmailInput = signal<string>('');
  readonly emailOtpCode = signal<string>('');
  readonly emailOtpSent = signal<boolean>(false);
  readonly emailOtpNotice = signal<string>('');
  readonly isRequestingEmailOtp = signal<boolean>(false);
  readonly isConfirmingEmail = signal<boolean>(false);
  readonly emailCooldown = signal<number>(0);
  private emailCooldownTimer: ReturnType<typeof setInterval> | null = null;

  // Phone change/verify OTP modal state
  readonly isPhoneModalOpen = signal<boolean>(false);
  readonly phoneModalMode = signal<'verify' | 'change'>('change');
  readonly newPhoneInput = signal<string>('');
  readonly phoneOtpCode = signal<string>('');
  readonly phoneOtpSent = signal<boolean>(false);
  readonly phoneOtpNotice = signal<string>('');
  readonly isRequestingPhoneOtp = signal<boolean>(false);
  readonly isConfirmingPhone = signal<boolean>(false);
  readonly phoneCooldown = signal<number>(0);
  private phoneCooldownTimer: ReturnType<typeof setInterval> | null = null;

  // Security: Change password state
  readonly currentPassword = signal<string>('');
  readonly newPassword = signal<string>('');
  readonly confirmPassword = signal<string>('');
  readonly showCurrentPassword = signal<boolean>(false);
  readonly showNewPassword = signal<boolean>(false);
  readonly showConfirmPassword = signal<boolean>(false);
  readonly isChangingPassword = signal<boolean>(false);

  // Security: Sessions state
  readonly sessions = signal<ActiveSessionDto[]>([]);
  readonly isLoadingSessions = signal<boolean>(false);
  readonly revokingSessionId = signal<string | null>(null);
  readonly isLogoutAllModalOpen = signal<boolean>(false);
  readonly isLoggingOutAll = signal<boolean>(false);

  // Security: Google linking state
  readonly isGoogleActionBusy = signal<boolean>(false);
  readonly isUnlinkGoogleModalOpen = signal<boolean>(false);

  readonly todayIso = (() => {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  })();

  readonly maxDobIso = (() => {
    const now = new Date();
    return `${now.getFullYear() - 18}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  })();

  readonly minDobIso = (() => {
    const now = new Date();
    return `${now.getFullYear() - 120}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  })();

  readonly dobErrorKey = computed<string | null>(() => {
    const raw = (this.dateOfBirth() || '').trim();
    if (!raw) return null;
    const iso = raw.split('T')[0].slice(0, 10);
    if (iso < this.minDobIso || iso > this.todayIso) return 'Profile:InvalidDateOfBirth';
    if (iso > this.maxDobIso) return 'Profile:MinimumAgeRequired';
    return null;
  });

  readonly resolvedAvatarUrl = computed<string | null>(() =>
    this.profileService.resolveAvatarUrl(this.profile()?.avatarUrl)
  );

  readonly profileCooldownRemainingDays = computed<number>(() => {
    const nextStr = this.profile()?.nextProfileUpdateAllowedAt;
    if (!nextStr) return 0;
    const diffMs = new Date(nextStr).getTime() - Date.now();
    return diffMs > 0 ? Math.max(1, Math.ceil(diffMs / (24 * 60 * 60 * 1000))) : 0;
  });

  readonly isProfileUpdateLocked = computed<boolean>(
    () => this.profileCooldownRemainingDays() > 0
  );

  readonly passwordCooldownRemainingDays = computed<number>(() => {
    const nextStr = this.profile()?.nextPasswordChangeAllowedAt;
    if (!nextStr) return 0;
    const diffMs = new Date(nextStr).getTime() - Date.now();
    return diffMs > 0 ? Math.max(1, Math.ceil(diffMs / (24 * 60 * 60 * 1000))) : 0;
  });

  readonly isPasswordChangeLocked = computed<boolean>(
    () => this.passwordCooldownRemainingDays() > 0
  );

  readonly avatarInitials = computed<string>(() => {
    const p = this.profile();
    if (!p) return '?';
    const name = (p.fullName || p.email || '?').trim();
    const parts = name.split(/\s+/).filter(Boolean);
    if (parts.length >= 2) {
      return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
    }
    return name.slice(0, 2).toUpperCase();
  });

  readonly genderOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.localization.instant('Profile:NotUpdated') },
    { value: 'Male', label: this.localization.instant('Profile:GenderMale') },
    { value: 'Female', label: this.localization.instant('Profile:GenderFemale') },
    { value: 'Other', label: this.localization.instant('Profile:GenderOther') },
    { value: 'PreferNotToSay', label: this.localization.instant('Profile:GenderPreferNotToSay') },
  ]);

  readonly nationalityOptions: SelectOption[] = [
    { value: '', label: '—' },
    { value: 'Việt Nam', label: 'Việt Nam' },
    { value: 'United States', label: 'United States' },
    { value: 'Japan', label: 'Japan' },
    { value: 'South Korea', label: 'South Korea' },
    { value: 'Singapore', label: 'Singapore' },
    { value: 'Thailand', label: 'Thailand' },
    { value: 'Australia', label: 'Australia' },
    { value: 'United Kingdom', label: 'United Kingdom' },
    { value: 'France', label: 'France' },
    { value: 'Germany', label: 'Germany' },
    { value: 'Canada', label: 'Canada' },
    { value: 'China', label: 'China' },
    { value: 'Taiwan', label: 'Taiwan' },
    { value: 'Malaysia', label: 'Malaysia' },
    { value: 'Indonesia', label: 'Indonesia' },
    { value: 'Other', label: 'Other / Khác' },
  ];

  readonly passwordChecks = computed(() => {
    const pwd = this.newPassword();
    return {
      minLength: pwd.length >= 8,
      hasUpper: /[A-Z]/.test(pwd),
      hasLower: /[a-z]/.test(pwd),
      hasDigit: /[0-9]/.test(pwd),
      hasSpecial: /[^A-Za-z0-9]/.test(pwd),
    };
  });

  readonly emailModalConfig: BhModalConfig = {
    titleKey: 'Profile:ChangeEmailModalTitle',
    confirmTextKey: 'Profile:ChangeEmailModalConfirm',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-envelope-circle-check',
  };

  readonly verifyEmailModalConfig: BhModalConfig = {
    titleKey: 'Profile:VerifyEmailModalTitle',
    confirmTextKey: 'Profile:VerifyEmailModalConfirm',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-circle-check',
  };

  readonly phoneModalConfig: BhModalConfig = {
    titleKey: 'Profile:ChangePhoneModalTitle',
    confirmTextKey: 'Profile:ChangePhoneModalConfirm',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-mobile-screen-button',
  };

  readonly verifyPhoneModalConfig: BhModalConfig = {
    titleKey: 'Profile:VerifyPhoneModalTitle',
    confirmTextKey: 'Profile:VerifyPhoneModalConfirm',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-circle-check',
  };

  readonly logoutAllModalConfig: BhModalConfig = {
    titleKey: 'Profile:LogoutAllConfirmTitle',
    messageKey: 'Profile:LogoutAllConfirmMessage',
    confirmTextKey: 'Profile:LogoutAllBtn',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
    iconClass: 'fa-solid fa-right-from-bracket',
  };

  readonly unlinkGoogleModalConfig: BhModalConfig = {
    titleKey: 'Profile:GoogleUnlinkBtn',
    confirmTextKey: 'Profile:GoogleUnlinkBtn',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'sm',
    iconClass: 'fa-solid fa-link-slash',
  };

  ngOnInit(): void {
    this.loadProfile();
  }

  ngOnDestroy(): void {
    this.clearEmailTimer();
    this.clearPhoneTimer();
  }

  switchTab(tab: 'overview' | 'personal' | 'security'): void {
    this.activeTab.set(tab);
    if (tab === 'security') {
      this.loadSessions();
      if (!this.profile()?.isGoogleLinked) {
        setTimeout(() => this.mountGoogleLinkButton(), 80);
      }
    }
  }

  loadProfile(): void {
    this.isLoading.set(true);
    this.profileService.getProfile().subscribe({
      next: dto => {
        this.applyProfileDto(dto);
        this.isLoading.set(false);
      },
      error: err => {
        this.isLoading.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  private applyProfileDto(dto: CustomerProfileDto): void {
    this.profile.set(dto);
    this.firstName.set(dto.firstName || '');
    this.lastName.set(dto.lastName || '');
    this.dateOfBirth.set(dto.dateOfBirth || '');
    this.gender.set(dto.gender || '');
    this.nationality.set(dto.nationality || '');
    this.address.set(dto.address || '');
  }

  getGenderLabel(val?: string | null): string {
    switch (val) {
      case 'Male':
        return this.localization.instant('Profile:GenderMale');
      case 'Female':
        return this.localization.instant('Profile:GenderFemale');
      case 'Other':
        return this.localization.instant('Profile:GenderOther');
      case 'PreferNotToSay':
        return this.localization.instant('Profile:GenderPreferNotToSay');
      default:
        return this.localization.instant('Profile:NotUpdated');
    }
  }

  // --- Avatar ---
  onAvatarFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    const allowed = ['image/jpeg', 'image/png', 'image/webp'];
    if (!allowed.includes(file.type)) {
      this.toastr.warning(
        this.localization.instant('Profile:AvatarInvalidFormat'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    if (file.size > 2 * 1024 * 1024) {
      this.toastr.warning(
        this.localization.instant('Profile:AvatarTooLarge'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    this.isUploadingAvatar.set(true);
    this.profileService.uploadAvatar(file).subscribe({
      next: res => {
        this.isUploadingAvatar.set(false);
        this.profile.update(curr => (curr ? { ...curr, avatarUrl: res.avatarUrl } : curr));
        this.toastr.success(
          this.localization.instant('Profile:AvatarUploadSuccess'),
          this.localization.instant('Toastr:Success')
        );
      },
      error: err => {
        this.isUploadingAvatar.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  removeAvatar(): void {
    if (this.isDeletingAvatar()) return;
    this.isDeletingAvatar.set(true);
    this.profileService.deleteAvatar().subscribe({
      next: () => {
        this.isDeletingAvatar.set(false);
        this.profile.update(curr => (curr ? { ...curr, avatarUrl: null } : curr));
        this.toastr.success(
          this.localization.instant('Profile:AvatarDeleteSuccess'),
          this.localization.instant('Toastr:Success')
        );
      },
      error: err => {
        this.isDeletingAvatar.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  // --- Save Personal Info ---
  savePersonalInfo(): void {
    const fn = this.firstName().trim();
    if (!fn) {
      this.toastr.warning(
        this.localization.instant('Profile:FirstNameRequired'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    const rawDob = (this.dateOfBirth() || '').trim();
    const normalizedDob = rawDob ? rawDob.split('T')[0].slice(0, 10) : null;
    if (normalizedDob) {
      if (normalizedDob < this.minDobIso || normalizedDob > this.todayIso) {
        this.toastr.warning(
          this.localization.instant('Profile:InvalidDateOfBirth'),
          this.localization.instant('Toastr:Warning')
        );
        return;
      }
      if (normalizedDob > this.maxDobIso) {
        this.toastr.warning(
          this.localization.instant('Profile:MinimumAgeRequired', '18'),
          this.localization.instant('Toastr:Warning')
        );
        return;
      }
    }

    this.isSavingPersonal.set(true);
    this.profileService
      .updateProfile({
        firstName: fn,
        lastName: this.lastName().trim() || null,
        dateOfBirth: normalizedDob,
        gender: this.gender().trim() || null,
        nationality: this.nationality().trim() || null,
        address: this.address().trim() || null,
      })
      .subscribe({
        next: updated => {
          this.isSavingPersonal.set(false);
          this.applyProfileDto(updated);
          this.toastr.success(
            this.localization.instant('Profile:UpdateSuccess'),
            this.localization.instant('Toastr:Success')
          );
        },
        error: err => {
          this.isSavingPersonal.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
            this.localization.instant('Toastr:Error')
          );
        },
      });
  }

  // --- Email OTP Verify / Change ---
  openVerifyEmailModal(): void {
    const current = this.profile()?.email || '';
    if (!current) return;
    this.emailModalMode.set('verify');
    this.newEmailInput.set(current);
    this.emailOtpCode.set('');
    this.emailOtpSent.set(false);
    this.emailOtpNotice.set('');
    this.isEmailModalOpen.set(true);
  }

  openChangeEmailModal(): void {
    this.emailModalMode.set('change');
    this.newEmailInput.set('');
    this.emailOtpCode.set('');
    this.emailOtpSent.set(false);
    this.emailOtpNotice.set('');
    this.isEmailModalOpen.set(true);
  }

  requestEmailOtp(): void {
    const email = this.newEmailInput().trim();
    if (!email || !email.includes('@')) {
      this.toastr.warning(
        this.localization.instant('Profile:EmailInvalid'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }
    if (
      this.emailModalMode() === 'change' &&
      email.toLowerCase() === (this.profile()?.email || '').toLowerCase()
    ) {
      this.toastr.warning(
        this.localization.instant('Profile:EmailSameAsCurrent'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    this.isRequestingEmailOtp.set(true);
    this.profileService.requestEmailChange(email).subscribe({
      next: res => {
        this.isRequestingEmailOtp.set(false);
        this.emailOtpSent.set(true);
        this.emailOtpNotice.set(
          this.localization.instant('Profile:OtpSentEmail', res.maskedDestination)
        );
        this.startEmailCooldown(res.cooldownSeconds || 60);
      },
      error: err => {
        this.isRequestingEmailOtp.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  confirmEmailChange(): void {
    const email = this.newEmailInput().trim();
    const otp = this.emailOtpCode().trim();
    if (!this.emailOtpSent() || !otp) {
      this.toastr.warning(
        this.localization.instant('Profile:OtpInvalid'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    this.isConfirmingEmail.set(true);
    this.profileService.confirmEmailChange(email, otp).subscribe({
      next: updated => {
        this.isConfirmingEmail.set(false);
        this.isEmailModalOpen.set(false);
        this.applyProfileDto(updated);
        this.toastr.success(
          this.localization.instant(
            this.emailModalMode() === 'verify'
              ? 'Profile:VerifyEmailSuccess'
              : 'Profile:EmailChangedSuccess'
          ),
          this.localization.instant('Toastr:Success')
        );
      },
      error: err => {
        this.isConfirmingEmail.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OtpInvalid'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  private startEmailCooldown(seconds: number): void {
    this.clearEmailTimer();
    this.emailCooldown.set(seconds);
    this.emailCooldownTimer = setInterval(() => {
      const next = this.emailCooldown() - 1;
      if (next <= 0) {
        this.emailCooldown.set(0);
        this.clearEmailTimer();
      } else {
        this.emailCooldown.set(next);
      }
    }, 1000);
  }

  private clearEmailTimer(): void {
    if (this.emailCooldownTimer) {
      clearInterval(this.emailCooldownTimer);
      this.emailCooldownTimer = null;
    }
  }

  // --- Phone OTP Verify / Change ---
  openVerifyPhoneModal(): void {
    const current = this.profile()?.phoneNumber || '';
    if (!current) return;
    this.phoneModalMode.set('verify');
    this.newPhoneInput.set(current);
    this.phoneOtpCode.set('');
    this.phoneOtpSent.set(false);
    this.phoneOtpNotice.set('');
    this.isPhoneModalOpen.set(true);
  }

  openChangePhoneModal(): void {
    this.phoneModalMode.set('change');
    this.newPhoneInput.set('');
    this.phoneOtpCode.set('');
    this.phoneOtpSent.set(false);
    this.phoneOtpNotice.set('');
    this.isPhoneModalOpen.set(true);
  }

  requestPhoneOtp(): void {
    const phone = this.newPhoneInput().trim();
    if (!phone) {
      this.toastr.warning(
        this.localization.instant('Profile:PhoneInvalid'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    this.isRequestingPhoneOtp.set(true);
    this.profileService.requestPhoneChange(phone).subscribe({
      next: res => {
        this.isRequestingPhoneOtp.set(false);
        this.phoneOtpSent.set(true);
        const key =
          res.deliveryChannel === 'Sms'
            ? 'Profile:OtpSentSms'
            : 'Profile:OtpSentEmailFallback';
        this.phoneOtpNotice.set(this.localization.instant(key, res.maskedDestination));
        this.startPhoneCooldown(res.cooldownSeconds || 60);
      },
      error: err => {
        this.isRequestingPhoneOtp.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  confirmPhoneChange(): void {
    const phone = this.newPhoneInput().trim();
    const otp = this.phoneOtpCode().trim();
    if (!this.phoneOtpSent() || !otp) {
      this.toastr.warning(
        this.localization.instant('Profile:OtpInvalid'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    this.isConfirmingPhone.set(true);
    this.profileService.confirmPhoneChange(phone, otp).subscribe({
      next: updated => {
        this.isConfirmingPhone.set(false);
        this.isPhoneModalOpen.set(false);
        this.applyProfileDto(updated);
        this.toastr.success(
          this.localization.instant(
            this.phoneModalMode() === 'verify'
              ? 'Profile:VerifyPhoneSuccess'
              : 'Profile:PhoneChangedSuccess'
          ),
          this.localization.instant('Toastr:Success')
        );
      },
      error: err => {
        this.isConfirmingPhone.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OtpInvalid'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  private startPhoneCooldown(seconds: number): void {
    this.clearPhoneTimer();
    this.phoneCooldown.set(seconds);
    this.phoneCooldownTimer = setInterval(() => {
      const next = this.phoneCooldown() - 1;
      if (next <= 0) {
        this.phoneCooldown.set(0);
        this.clearPhoneTimer();
      } else {
        this.phoneCooldown.set(next);
      }
    }, 1000);
  }

  private clearPhoneTimer(): void {
    if (this.phoneCooldownTimer) {
      clearInterval(this.phoneCooldownTimer);
      this.phoneCooldownTimer = null;
    }
  }

  // --- Security: Change Password ---
  submitChangePassword(): void {
    const p = this.profile();
    if (!p || this.isChangingPassword()) return;

    if (p.hasPassword && !this.currentPassword().trim()) {
      this.toastr.warning(
        this.localization.instant('Profile:CurrentPasswordRequired'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    if (!this.newPassword().trim()) {
      this.toastr.warning(
        this.localization.instant('Profile:NewPasswordRequired'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    if (this.newPassword() !== this.confirmPassword()) {
      this.toastr.warning(
        this.localization.instant('Profile:PasswordConfirmMismatch'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }

    this.isChangingPassword.set(true);
    this.profileService
      .changePassword({
        currentPassword: p.hasPassword ? this.currentPassword() : null,
        newPassword: this.newPassword(),
        confirmPassword: this.confirmPassword(),
      })
      .subscribe({
        next: res => {
          this.isChangingPassword.set(false);
          this.currentPassword.set('');
          this.newPassword.set('');
          this.confirmPassword.set('');
          this.profile.update(curr => {
            if (!curr) return curr;
            const now = new Date();
            const nextAllowed = new Date(now.getTime() + 30 * 24 * 60 * 60 * 1000);
            return {
              ...curr,
              hasPassword: true,
              loginMethods: curr.loginMethods.includes('Password')
                ? curr.loginMethods
                : ['Password', ...curr.loginMethods],
              lastPasswordChangedAt: now.toISOString(),
              nextPasswordChangeAllowedAt: nextAllowed.toISOString(),
            };
          });

          const msg =
            res.revokedOtherSessionsCount > 0
              ? this.localization.instant(
                  'Profile:ChangePasswordSuccessRevokedOthers',
                  String(res.revokedOtherSessionsCount)
                )
              : this.localization.instant('Profile:ChangePasswordSuccess');
          this.toastr.success(msg, this.localization.instant('Toastr:Success'));
          this.loadSessions();
        },
        error: err => {
          this.isChangingPassword.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
            this.localization.instant('Toastr:Error')
          );
        },
      });
  }

  goToForgotPassword(): void {
    this.router.navigate(['/auth/forgot-password']);
  }

  // --- Security: Active Sessions ---
  loadSessions(): void {
    this.isLoadingSessions.set(true);
    this.profileService.getActiveSessions().subscribe({
      next: list => {
        this.sessions.set(list);
        this.isLoadingSessions.set(false);
      },
      error: () => {
        this.sessions.set([]);
        this.isLoadingSessions.set(false);
      },
    });
  }

  isMobileDevice(deviceName: string): boolean {
    return /iphone|ipad|android/i.test(deviceName || '');
  }

  revokeSession(session: ActiveSessionDto): void {
    if (this.revokingSessionId()) return;
    this.revokingSessionId.set(session.tokenFamilyId);
    this.profileService.revokeSession(session.tokenFamilyId).subscribe({
      next: () => {
        this.revokingSessionId.set(null);
        if (session.isCurrentSession) {
          this.completeLocalLogout();
          return;
        }
        this.sessions.update(list =>
          list.filter(item => item.tokenFamilyId !== session.tokenFamilyId)
        );
        this.toastr.success(
          this.localization.instant('Profile:RevokeSessionSuccess'),
          this.localization.instant('Toastr:Success')
        );
      },
      error: err => {
        this.revokingSessionId.set(null);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  confirmLogoutAllDevices(): void {
    if (this.isLoggingOutAll()) return;
    this.isLoggingOutAll.set(true);
    this.profileService.logoutAllDevices().subscribe({
      next: () => {
        this.isLoggingOutAll.set(false);
        this.isLogoutAllModalOpen.set(false);
        this.toastr.success(
          this.localization.instant('Profile:LogoutAllSuccess'),
          this.localization.instant('Toastr:Success')
        );
        this.completeLocalLogout();
      },
      error: err => {
        this.isLoggingOutAll.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  private completeLocalLogout(): void {
    this.profileService.clear();
    void this.realtimeService.stop();
    this.authService.logout().subscribe({
      next: () => this.router.navigate(['/auth/login']),
      error: () => this.router.navigate(['/auth/login']),
    });
  }

  // --- Security: Google Linking ---
  private mountGoogleLinkButton(): void {
    if (typeof window === 'undefined') return;
    const clientId = environment.googleClientId;
    const mountEl = document.getElementById('googleLinkProfileBtn');
    if (!clientId || !mountEl) return;

    let attempts = 0;
    const tryInit = () => {
      if (typeof google !== 'undefined' && google.accounts?.id) {
        google.accounts.id.initialize({
          client_id: clientId,
          callback: (res: any) => {
            if (res?.credential) {
              this.handleGoogleLinkCredential(res.credential);
            }
          },
        });
        const lang = (this.sessionState.getLanguage() || 'vi').toLowerCase().startsWith('en')
          ? 'en'
          : 'vi';
        mountEl.innerHTML = '';
        google.accounts.id.renderButton(mountEl, {
          theme: 'outline',
          size: 'medium',
          text: 'continue_with',
          locale: lang,
        });
      } else if (attempts < 15) {
        attempts++;
        setTimeout(tryInit, 300);
      }
    };
    tryInit();
  }

  private handleGoogleLinkCredential(idToken: string): void {
    this.isGoogleActionBusy.set(true);
    this.profileService.linkGoogle(idToken).subscribe({
      next: updated => {
        this.isGoogleActionBusy.set(false);
        this.applyProfileDto(updated);
        this.toastr.success(
          this.localization.instant('Profile:GoogleLinkedSuccess'),
          this.localization.instant('Toastr:Success')
        );
      },
      error: err => {
        this.isGoogleActionBusy.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:GoogleTokenInvalid'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }

  confirmUnlinkGoogle(): void {
    if (this.isGoogleActionBusy()) return;
    this.isGoogleActionBusy.set(true);
    this.profileService.unlinkGoogle().subscribe({
      next: updated => {
        this.isGoogleActionBusy.set(false);
        this.isUnlinkGoogleModalOpen.set(false);
        this.applyProfileDto(updated);
        this.toastr.success(
          this.localization.instant('Profile:GoogleUnlinkedSuccess'),
          this.localization.instant('Toastr:Success')
        );
        setTimeout(() => this.mountGoogleLinkButton(), 80);
      },
      error: err => {
        this.isGoogleActionBusy.set(false);
        this.isUnlinkGoogleModalOpen.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
          this.localization.instant('Toastr:Error')
        );
      },
    });
  }
}

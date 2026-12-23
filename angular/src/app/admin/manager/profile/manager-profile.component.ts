import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { AuthService, LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
import { BhDateInputComponent } from '../../../shared/components/date-input/bh-date-input.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import { PropertyContextService } from '../../services/property-context.service';
import { RealtimeConnectionService } from '../../../shared/services/realtime/realtime-connection.service';
import { ActiveSessionDto } from '../../../public/services/customer-profile.service';
import {
  ManagerAssignedHotelDto,
  ManagerProfileDto,
  ManagerProfileService,
} from '../../services/manager/manager-profile.service';

@Component({
  selector: 'bh-manager-profile',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhDatePipe,
    BhDateInputComponent,
    BhSearchableSelectComponent,
    BhModalComponent,
    BhLoadingSpinnerComponent,
  ],
  templateUrl: './manager-profile.component.html',
  styleUrls: ['./manager-profile.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ManagerProfileComponent implements OnInit {
  private readonly profileService = inject(ManagerProfileService);
  readonly propertyService = inject(PropertyContextService);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly authService = inject(AuthService);
  private readonly realtimeService = inject(RealtimeConnectionService);
  private readonly router = inject(Router);

  readonly isLoading = signal<boolean>(true);
  readonly profile = signal<ManagerProfileDto | null>(null);
  readonly activeTab = signal<'personal' | 'security'>('personal');

  // Personal form state
  readonly firstName = signal<string>('');
  readonly lastName = signal<string>('');
  readonly phoneNumber = signal<string>('');
  readonly dateOfBirth = signal<string>('');
  readonly gender = signal<string>('');
  readonly address = signal<string>('');
  readonly isSaving = signal<boolean>(false);
  readonly isUploadingAvatar = signal<boolean>(false);
  readonly isDeletingAvatar = signal<boolean>(false);

  // Security form state
  readonly currentPassword = signal<string>('');
  readonly newPassword = signal<string>('');
  readonly confirmPassword = signal<string>('');
  readonly showCurrentPassword = signal<boolean>(false);
  readonly showNewPassword = signal<boolean>(false);
  readonly showConfirmPassword = signal<boolean>(false);
  readonly isChangingPassword = signal<boolean>(false);

  // Sessions
  readonly sessions = signal<ActiveSessionDto[]>([]);
  readonly isLoadingSessions = signal<boolean>(false);
  readonly revokingSessionId = signal<string | null>(null);
  readonly isLogoutAllModalOpen = signal<boolean>(false);
  readonly isLoggingOutAll = signal<boolean>(false);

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

  readonly avatarInitials = computed<string>(() => {
    const p = this.profile();
    if (!p) return 'HM';
    const parts = (p.fullName || p.userName || 'HM').trim().split(/\s+/).filter(Boolean);
    if (parts.length >= 2) {
      return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
    }
    return (parts[0] || 'HM').slice(0, 2).toUpperCase();
  });

  readonly genderOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.localization.instant('Profile:NotUpdated') },
    { value: 'Male', label: this.localization.instant('Profile:GenderMale') },
    { value: 'Female', label: this.localization.instant('Profile:GenderFemale') },
    { value: 'Other', label: this.localization.instant('Profile:GenderOther') },
    { value: 'PreferNotToSay', label: this.localization.instant('Profile:GenderPreferNotToSay') },
  ]);

  readonly passwordChecks = computed(() => {
    const pw = this.newPassword();
    return {
      minLength: pw.length >= 8,
      hasUpper: /[A-Z]/.test(pw),
      hasLower: /[a-z]/.test(pw),
      hasDigit: /[0-9]/.test(pw),
      hasSpecial: /[^A-Za-z0-9]/.test(pw),
    };
  });

  readonly logoutAllModalConfig: BhModalConfig = {
    titleKey: 'Profile:LogoutAllConfirmTitle',
    messageKey: 'Profile:LogoutAllConfirmMessage',
    confirmTextKey: 'Profile:LogoutAllBtn',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
    iconClass: 'fa-solid fa-right-from-bracket',
  };

  ngOnInit(): void {
    this.loadProfile();
  }

  switchTab(tab: 'personal' | 'security'): void {
    this.activeTab.set(tab);
    if (tab === 'security') {
      this.loadSessions();
    }
  }

  loadProfile(): void {
    this.isLoading.set(true);
    this.profileService.getProfile().subscribe({
      next: res => {
        this.applyProfile(res);
        this.isLoading.set(false);
        if (this.activeTab() === 'security') {
          this.loadSessions();
        }
      },
      error: () => {
        this.isLoading.set(false);
      },
    });
  }

  private applyProfile(p: ManagerProfileDto): void {
    this.profile.set(p);
    this.firstName.set(p.firstName || '');
    this.lastName.set(p.lastName || '');
    this.phoneNumber.set(p.phoneNumber || '');
    this.dateOfBirth.set(p.dateOfBirth || '');
    this.gender.set(p.gender || '');
    this.address.set(p.address || '');
  }

  switchAssignedHotel(hotel: ManagerAssignedHotelDto): void {
    this.propertyService.setActiveHotel(hotel.hotelId);
    this.toastr.success(
      this.localization.instant('ManagerProfile:SwitchedHotelSuccess', hotel.name),
      this.localization.instant('Toastr:Success')
    );
  }

  onAvatarFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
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

  saveProfile(): void {
    if (this.isSaving()) return;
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

    this.isSaving.set(true);
    this.profileService
      .updateProfile({
        firstName: fn,
        lastName: this.lastName().trim() || null,
        phoneNumber: this.phoneNumber().trim() || null,
        dateOfBirth: normalizedDob,
        gender: this.gender() || null,
        address: this.address().trim() || null,
      })
      .subscribe({
        next: updated => {
          this.isSaving.set(false);
          this.applyProfile(updated);
          this.toastr.success(
            this.localization.instant('ManagerProfile:UpdateSuccess'),
            this.localization.instant('Toastr:Success')
          );
        },
        error: err => {
          this.isSaving.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Profile:OperationFailed'),
            this.localization.instant('Toastr:Error')
          );
        },
      });
  }

  submitChangePassword(): void {
    const p = this.profile();
    if (!p || this.isChangingPassword()) return;

    if (p.hasPassword && !this.currentPassword()) {
      this.toastr.warning(
        this.localization.instant('Profile:CurrentPasswordRequired'),
        this.localization.instant('Toastr:Warning')
      );
      return;
    }
    if (!this.newPassword()) {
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
          const nowIso = new Date().toISOString();
          this.profile.update(curr =>
            curr ? { ...curr, hasPassword: true, lastPasswordChangedAt: nowIso } : curr
          );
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

  loadSessions(): void {
    this.isLoadingSessions.set(true);
    this.profileService.getActiveSessions().subscribe({
      next: list => {
        this.sessions.set(list || []);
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
    this.propertyService.clear();
    void this.realtimeService.stop();
    this.authService.logout().subscribe({
      next: () => void this.router.navigate(['/auth/login']),
      error: () => void this.router.navigate(['/auth/login']),
    });
  }
}

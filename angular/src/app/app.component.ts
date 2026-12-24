import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DynamicLayoutComponent } from '@abp/ng.core';
import { LoaderBarComponent } from '@abp/ng.theme.shared';
import { BhToastrContainerComponent } from './shared/components/toastr/bh-toastr-container.component';
import { BhConfirmModalComponent } from './shared/components/confirm-modal/bh-confirm-modal.component';
import { RealtimeSessionHandlerService } from './shared/services/realtime/realtime-session-handler.service';
import { ScrollRestorationService } from './shared/services/scroll-restoration.service';

@Component({
  selector: 'app-root',
  template: `
    <abp-loader-bar />
    <abp-dynamic-layout />
    <bh-toastr-container />
    <bh-confirm-modal />
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  imports: [LoaderBarComponent, DynamicLayoutComponent, BhToastrContainerComponent, BhConfirmModalComponent],
})
export class AppComponent {
  private readonly realtimeSession = inject(RealtimeSessionHandlerService);
  private readonly scrollRestoration = inject(ScrollRestorationService);

  constructor() {
    this.realtimeSession.initialize();
    this.scrollRestoration.initialize();
  }
}

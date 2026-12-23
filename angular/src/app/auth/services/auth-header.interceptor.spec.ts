import { TestBed } from '@angular/core/testing';
import {
  HttpClient,
  HttpErrorResponse,
  HTTP_INTERCEPTORS,
  provideHttpClient,
  withInterceptorsFromDi,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { Subject, of } from 'rxjs';
import { AuthHeaderInterceptor } from './auth-header.interceptor';
import { CustomAuthService } from './custom-auth.service';

describe('AuthHeaderInterceptor (RM-027)', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let refreshSubject: Subject<string | null>;
  let authStub: {
    getAccessToken: ReturnType<typeof vi.fn>;
    trySilentRefresh: ReturnType<typeof vi.fn>;
    clearMemorySession: ReturnType<typeof vi.fn>;
    navigateToLogin: ReturnType<typeof vi.fn>;
  };
  let routerStub: { url: string };

  beforeEach(() => {
    refreshSubject = new Subject<string | null>();
    authStub = {
      getAccessToken: vi.fn(() => 'expired.jwt.token'),
      trySilentRefresh: vi.fn(() => refreshSubject.asObservable()),
      clearMemorySession: vi.fn(),
      navigateToLogin: vi.fn(),
    };
    routerStub = { url: '/frontdesk/reservations' };

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting(),
        { provide: HTTP_INTERCEPTORS, useClass: AuthHeaderInterceptor, multi: true },
        { provide: CustomAuthService, useValue: authStub },
        { provide: Router, useValue: routerStub },
      ],
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('sets withCredentials=true for /api/app/auth/* endpoints', () => {
    http.post('/api/app/auth/login-with-email', {}).subscribe();
    const req = httpMock.expectOne('/api/app/auth/login-with-email');
    expect(req.request.withCredentials).toBe(true);
    req.flush({ isSuccess: true });
  });

  it('queues concurrent 401 requests, triggers only ONE silent refresh, and replays all requests', () => {
    const results: string[] = [];

    http.get<string>('/api/app/frontdesk/a').subscribe(r => results.push(r));
    http.get<string>('/api/app/frontdesk/b').subscribe(r => results.push(r));
    http.get<string>('/api/app/frontdesk/c').subscribe(r => results.push(r));

    const reqA = httpMock.expectOne('/api/app/frontdesk/a');
    const reqB = httpMock.expectOne('/api/app/frontdesk/b');
    const reqC = httpMock.expectOne('/api/app/frontdesk/c');

    expect(reqA.request.headers.get('Authorization')).toBe('Bearer expired.jwt.token');

    // All 3 return 401 concurrently
    reqA.flush(null, { status: 401, statusText: 'Unauthorized' });
    reqB.flush(null, { status: 401, statusText: 'Unauthorized' });
    reqC.flush(null, { status: 401, statusText: 'Unauthorized' });

    // Only 1 refresh call must be issued
    expect(authStub.trySilentRefresh).toHaveBeenCalledTimes(1);

    // Emit fresh token from the single refresh call
    refreshSubject.next('fresh.jwt.token');
    refreshSubject.complete();

    // All 3 requests are replayed with the fresh Bearer token
    const retryA = httpMock.expectOne('/api/app/frontdesk/a');
    const retryB = httpMock.expectOne('/api/app/frontdesk/b');
    const retryC = httpMock.expectOne('/api/app/frontdesk/c');

    expect(retryA.request.headers.get('Authorization')).toBe('Bearer fresh.jwt.token');
    expect(retryB.request.headers.get('Authorization')).toBe('Bearer fresh.jwt.token');
    expect(retryC.request.headers.get('Authorization')).toBe('Bearer fresh.jwt.token');

    retryA.flush('A-ok');
    retryB.flush('B-ok');
    retryC.flush('C-ok');

    expect(results).toEqual(['A-ok', 'B-ok', 'C-ok']);
  });

  it('clears memory session and redirects to /auth/login when refresh fails on protected route', () => {
    authStub.trySilentRefresh.mockReturnValue(of(null));
    let capturedStatus = 0;

    http.get('/api/app/frontdesk/dashboard').subscribe({
      error: (err: HttpErrorResponse) => {
        capturedStatus = err.status;
      },
    });

    const req = httpMock.expectOne('/api/app/frontdesk/dashboard');
    req.flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(capturedStatus).toBe(401);
    expect(authStub.clearMemorySession).toHaveBeenCalled();
    expect(authStub.navigateToLogin).toHaveBeenCalledWith({ returnUrl: '/frontdesk/reservations' });
  });
});

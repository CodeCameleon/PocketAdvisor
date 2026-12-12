import { afterNextRender, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { UserService } from '../../core/services/user';
import { ApiErrorService } from '../../core/services/api-error';
import { AuthCard } from '../auth-card/auth-card';

@Component({
  selector: 'app-verify-email',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    AuthCard,
  ],
  templateUrl: './verify-email.html',
  styleUrl: './verify-email.css',
})
export class VerifyEmail {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly userService = inject(UserService);
  private readonly apiErrorService = inject(ApiErrorService);

  readonly loading = signal(true);
  readonly success = signal(false);
  readonly errorMessage = signal('');

  /** Whether the page was opened from a verification link, rather than to request a new one. */
  readonly hasToken = signal(true);

  /** The form for requesting a new verification link when the current one cannot be used. */
  readonly resendForm = this.fb.nonNullable.group({
    email: [''],
  });

  readonly resendLoading = signal(false);
  readonly resendErrorMessage = signal('');
  readonly resendSubmitted = signal(false);

  constructor() {
    afterNextRender(() => {
      const token = decodeURIComponent(this.route.snapshot.queryParamMap.get('token') ?? '');

      // Without a token there is nothing to verify: the page only offers a new link.
      if (!token) {
        this.hasToken.set(false);
        this.loading.set(false);
        return;
      }

      this.userService.verifyEmail({ token }).subscribe({
        next: () => {
          this.loading.set(false);
          this.success.set(true);
        },
        error: (err: HttpErrorResponse) => {
          this.loading.set(false);
          const errors = err.error?.errors as Record<string, string[]> | undefined;
          const message = errors ? Object.values(errors).flat()[0] : undefined;
          this.errorMessage.set(message ?? 'An unexpected error occurred. Please try again.');
        },
      });
    });
  }

  onResend(): void {
    this.resendLoading.set(true);
    this.resendErrorMessage.set('');

    this.userService.resendVerification(this.resendForm.getRawValue()).subscribe({
      next: () => {
        this.resendLoading.set(false);
        this.resendSubmitted.set(true);
      },
      error: (err) => {
        this.resendLoading.set(false);
        this.resendErrorMessage.set(this.apiErrorService.applyErrors(err, this.resendForm));
      },
    });
  }
}

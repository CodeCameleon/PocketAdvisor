import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { ExchangeRateResponse } from '../models/exchange-rate-response';
import { CurrencyCode } from '../enums/currency-code';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root',
})
export class ExchangeRateService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/exchange-rates`;

  /** Returns the suggested rate between two currencies on a date (yyyy-MM-dd), from the stored ECB rates. */
  getExchangeRate(
    from: CurrencyCode,
    to: CurrencyCode,
    date: string,
  ): Observable<ExchangeRateResponse> {
    return this.http.get<ExchangeRateResponse>(`${this.base}`, {
      params: { from, to, date },
    });
  }
}

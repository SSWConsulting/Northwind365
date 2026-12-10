import { ErrorHandler, Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import type { ApplicationInsights } from '@microsoft/applicationinsights-web';

import { Client } from './northwind-traders-api';

/**
 * Browser telemetry for Application Insights: page views, route changes, users, sessions and client errors.
 * The connection string comes from GET /api/config at run time; without one nothing is imported and nothing
 * is sent. No user identifiers are set, so users are the SDK's anonymous cookie ids.
 */
@Injectable({ providedIn: 'root' })
export class TelemetryService {
  private readonly client = inject(Client);
  private appInsights?: ApplicationInsights;

  /** Never throws and is safe to call without awaiting: telemetry must not break the app. */
  async start(): Promise<void> {
    try {
      const config = await firstValueFrom(this.client.getConfig());
      const connectionString = config?.applicationInsightsConnectionString;
      if (!connectionString) {
        return;
      }

      // A dynamic import, so the SDK is a lazy chunk that is only downloaded when telemetry is on
      const { ApplicationInsights } = await this.loadSdk();
      const appInsights = new ApplicationInsights({
        config: {
          connectionString,
          // Single page app: a page view for every router navigation (the first one is tracked below)
          enableAutoRouteTracking: true,
          enableUnhandledPromiseRejectionTracking: true,
          autoTrackPageVisitTime: true
        }
      });
      appInsights.loadAppInsights();
      appInsights.trackPageView();
      this.appInsights = appInsights;
    } catch (error) {
      console.warn('Application Insights telemetry is not available', error);
    }
  }

  /** Reports an error Angular caught, which the SDK's window.onerror hook never sees. No-op when telemetry is off. */
  trackException(error: unknown): void {
    try {
      this.appInsights?.trackException({ exception: error instanceof Error ? error : new Error(String(error)) });
    } catch (e) {
      console.warn('Application Insights could not track an exception', e);
    }
  }

  protected loadSdk(): Promise<typeof import('@microsoft/applicationinsights-web')> {
    return import('@microsoft/applicationinsights-web');
  }
}

/** Keeps Angular's default error logging and also reports the error to Application Insights. */
@Injectable()
export class TelemetryErrorHandler extends ErrorHandler {
  private readonly telemetry = inject(TelemetryService);

  override handleError(error: unknown): void {
    super.handleError(error);
    this.telemetry.trackException(error);
  }
}

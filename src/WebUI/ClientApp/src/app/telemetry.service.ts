import { HttpErrorResponse } from '@angular/common/http';
import { ErrorHandler, Injectable, inject } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter, firstValueFrom } from 'rxjs';
import type { ApplicationInsights } from '@microsoft/applicationinsights-web';

import { Client, SwaggerException } from './northwind-traders-api';

/**
 * Browser telemetry for Application Insights: page views (one per router navigation), users, sessions and client errors.
 * The connection string comes from GET /api/config at run time; without one nothing is imported and nothing
 * is sent. No user identifiers are set, so users are the SDK's anonymous cookie ids.
 */
@Injectable({ providedIn: 'root' })
export class TelemetryService {
  private readonly client = inject(Client);
  private readonly router = inject(Router);
  private appInsights?: ApplicationInsights;
  private lastTrackedUrl?: string;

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
          // Page views come from the Angular router (below): the SDK's route tracking records one on every
          // pushState/replaceState, including the replaceState for a navigation to the current URL
          enableAutoRouteTracking: false,
          enableUnhandledPromiseRejectionTracking: true,
          autoTrackPageVisitTime: true
        }
      });
      appInsights.loadAppInsights();
      this.appInsights = appInsights;
      this.trackPageViews(appInsights);
    } catch (error) {
      console.warn('Application Insights telemetry is not available', error);
    }
  }

  /**
   * One page view per router navigation to a URL other than the last one tracked. Subscribes first and then
   * checks router.navigated, so the first navigation is counted once whether it ended before the SDK loaded
   * (tracked here) or ends after (tracked by the subscription).
   */
  private trackPageViews(appInsights: ApplicationInsights): void {
    const track = (url: string) => {
      if (url !== this.lastTrackedUrl) {
        this.lastTrackedUrl = url;
        appInsights.trackPageView();
      }
    };
    this.router.events
      .pipe(filter((event): event is NavigationEnd => event instanceof NavigationEnd))
      .subscribe(event => track(event.urlAfterRedirects));
    if (this.router.navigated) {
      track(this.router.url);
    }
  }

  /**
   * Reports an error Angular caught, which the SDK's window.onerror hook never sees. No-op when telemetry is off.
   * Only the type, status, title and URL path are sent, never the error object itself: the generated client throws
   * response bodies (ProblemDetails with validation errors that can echo what the user typed).
   */
  trackException(error: unknown): void {
    try {
      this.appInsights?.trackException(toTelemetryException(error));
    } catch (e) {
      console.warn('Application Insights could not track an exception', e);
    }
  }

  protected loadSdk(): Promise<typeof import('@microsoft/applicationinsights-web')> {
    return import('@microsoft/applicationinsights-web');
  }
}

function toTelemetryException(error: unknown): { exception: Error, properties?: { status: number } } {
  if (error instanceof HttpErrorResponse) {
    return {
      exception: new Error(`HTTP ${error.status}${error.statusText ? ' ' + error.statusText : ''}: ${urlPath(error.url)}`),
      properties: { status: error.status }
    };
  }
  if (error instanceof SwaggerException) {
    // The generated client's message is a fixed text; its response, headers and result are left out
    return { exception: new Error(`HTTP ${error.status}: ${error.message}`), properties: { status: error.status } };
  }
  if (error instanceof Error) {
    return { exception: error };
  }
  if (typeof error === 'object' && error !== null && typeof (error as { status?: unknown }).status === 'number') {
    // A ProblemDetails-shaped body: take the status and the title, never detail or errors
    const { status, title } = error as { status: number, title?: unknown };
    return {
      exception: new Error(`HTTP ${status}${typeof title === 'string' ? ': ' + title : ''}`),
      properties: { status }
    };
  }
  return { exception: new Error(`Non-Error value of type ${error === null ? 'null' : typeof error}`) };
}

/** The path of a URL without its query string or fragment; empty when there is no URL. */
function urlPath(url: string | null): string {
  if (!url) {
    return '';
  }
  try {
    return new URL(url, 'http://localhost').pathname;
  } catch {
    return '';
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

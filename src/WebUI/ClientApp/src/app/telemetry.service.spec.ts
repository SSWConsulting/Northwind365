import { HttpErrorResponse } from '@angular/common/http';
import { ErrorHandler } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NavigationEnd, Router } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';

import { TelemetryErrorHandler, TelemetryService } from './telemetry.service';
import { Client, SwaggerException } from './northwind-traders-api';

describe('TelemetryService', () => {
  let getConfig: jasmine.Spy;
  let service: TelemetryService;
  let loadSdk: jasmine.Spy;
  let sdkConfig: any;
  let routerEvents: Subject<unknown>;
  let router: { events: Subject<unknown>, navigated: boolean, url: string };
  let appInsights: { loadAppInsights: jasmine.Spy, trackPageView: jasmine.Spy, trackException: jasmine.Spy };

  beforeEach(() => {
    getConfig = jasmine.createSpy('getConfig');
    appInsights = {
      loadAppInsights: jasmine.createSpy('loadAppInsights'),
      trackPageView: jasmine.createSpy('trackPageView'),
      trackException: jasmine.createSpy('trackException')
    };
    // A fake SDK, so no script is loaded and no request leaves the browser
    class FakeApplicationInsights {
      constructor(init: unknown) { sdkConfig = init; return appInsights as any; }
    }
    routerEvents = new Subject<unknown>();
    router = { events: routerEvents, navigated: false, url: '/' };
    TestBed.configureTestingModule({
      providers: [{ provide: Client, useValue: { getConfig } }, { provide: Router, useValue: router }]
    });
    service = TestBed.inject(TelemetryService);
    loadSdk = spyOn<any>(service, 'loadSdk').and.resolveTo({ ApplicationInsights: FakeApplicationInsights });
    sdkConfig = undefined;
  });

  it('should not load or initialise the SDK without a connection string', async () => {
    getConfig.and.returnValue(of({ applicationInsightsConnectionString: undefined }));

    await service.start();

    expect(loadSdk).not.toHaveBeenCalled();
    expect(appInsights.loadAppInsights).not.toHaveBeenCalled();
  });

  it('should not load the SDK when the connection string is null or empty', async () => {
    for (const value of [null, '']) {
      getConfig.and.returnValue(of({ applicationInsightsConnectionString: value }));
      await service.start();
    }

    expect(loadSdk).not.toHaveBeenCalled();
  });

  const withConnectionString = () =>
    getConfig.and.returnValue(of({ applicationInsightsConnectionString: 'InstrumentationKey=abc' }));
  const navigationEnd = (url: string) => routerEvents.next(new NavigationEnd(1, url, url));

  it('should initialise the SDK without its own route tracking', async () => {
    withConnectionString();

    await service.start();

    expect(loadSdk).toHaveBeenCalledTimes(1);
    expect(sdkConfig.config.connectionString).toBe('InstrumentationKey=abc');
    expect(sdkConfig.config.enableAutoRouteTracking).toBeFalse();
    expect(appInsights.loadAppInsights).toHaveBeenCalledTimes(1);
  });

  it('should track the current page when the first navigation ended before the SDK was running', async () => {
    withConnectionString();
    router.navigated = true;
    router.url = '/customers';

    await service.start();
    expect(appInsights.trackPageView).toHaveBeenCalledTimes(1);

    // The navigation that already ended is not reported again
    navigationEnd('/customers');
    expect(appInsights.trackPageView).toHaveBeenCalledTimes(1);
  });

  it('should track the first navigation once when it ends after the SDK is running', async () => {
    withConnectionString();

    await service.start();
    expect(appInsights.trackPageView).not.toHaveBeenCalled();

    navigationEnd('/products');
    expect(appInsights.trackPageView).toHaveBeenCalledTimes(1);
  });

  it('should not track a navigation to the URL that was tracked last', async () => {
    withConnectionString();
    await service.start();

    navigationEnd('/products');
    navigationEnd('/products');

    expect(appInsights.trackPageView).toHaveBeenCalledTimes(1);
  });

  it('should track a navigation to a new URL', async () => {
    withConnectionString();
    await service.start();

    navigationEnd('/products');
    navigationEnd('/orders');
    navigationEnd('/products');

    expect(appInsights.trackPageView).toHaveBeenCalledTimes(3);
  });

  it('should ignore router events that are not the end of a navigation', async () => {
    withConnectionString();
    await service.start();

    routerEvents.next({ type: 'NavigationStart' });

    expect(appInsights.trackPageView).not.toHaveBeenCalled();
  });

  it('should report exceptions only after the SDK is running', async () => {
    getConfig.and.returnValue(of({ applicationInsightsConnectionString: 'InstrumentationKey=abc' }));
    service.trackException(new Error('before'));
    expect(appInsights.trackException).not.toHaveBeenCalled();

    await service.start();
    service.trackException(new Error('after'));

    expect(appInsights.trackException).toHaveBeenCalledTimes(1);
  });

  it('should swallow a failing config request with a warning', async () => {
    const warn = spyOn(console, 'warn');
    getConfig.and.returnValue(throwError(() => new Error('offline')));

    await expectAsync(service.start()).toBeResolved();

    expect(warn).toHaveBeenCalled();
    expect(loadSdk).not.toHaveBeenCalled();
  });

  it('should swallow a failing SDK import with a warning', async () => {
    const warn = spyOn(console, 'warn');
    getConfig.and.returnValue(of({ applicationInsightsConnectionString: 'InstrumentationKey=abc' }));
    loadSdk.and.rejectWith(new Error('chunk failed'));

    await expectAsync(service.start()).toBeResolved();

    expect(warn).toHaveBeenCalled();
  });

  describe('trackException', () => {
    const sent = () => appInsights.trackException.calls.mostRecent().args[0];

    beforeEach(async () => {
      withConnectionString();
      await service.start();
    });

    it('should send an Error as it is', () => {
      const error = new Error('boom');

      service.trackException(error);

      expect(sent().exception).toBe(error);
    });

    it('should send only the status and title of a ProblemDetails, never detail or errors', () => {
      service.trackException({
        status: 400,
        title: 'One or more validation errors occurred.',
        detail: 'detail-secret',
        errors: { Phone: ['typed-by-user-0412345678'] }
      });

      expect(sent().exception.message).toBe('HTTP 400: One or more validation errors occurred.');
      expect(sent().properties).toEqual({ status: 400 });
      const everything = JSON.stringify(sent(), (_k, v) => v instanceof Error ? { message: v.message } : v);
      expect(everything).not.toContain('typed-by-user');
      expect(everything).not.toContain('detail-secret');
    });

    it('should send only the status when the ProblemDetails title is not a string', () => {
      service.trackException({ status: 500, title: { typed: 'by-user' } });

      expect(sent().exception.message).toBe('HTTP 500');
      expect(JSON.stringify(sent().exception.message)).not.toContain('by-user');
    });

    it('should send the status, status text and path of an HttpErrorResponse but not its query string', () => {
      service.trackException(new HttpErrorResponse({
        status: 500,
        statusText: 'Internal Server Error',
        url: 'https://localhost/app/api/customers?search=typed-by-user#frag',
        error: { detail: 'body-secret' }
      }));

      expect(sent().exception.message).toBe('HTTP 500 Internal Server Error: /app/api/customers');
      expect(sent().properties).toEqual({ status: 500 });
      expect(JSON.stringify(sent().exception.message)).not.toContain('typed-by-user');
    });

    it('should send the status and message of a SwaggerException but not its response', () => {
      service.trackException(new SwaggerException('A server side error occurred.', 409, 'response-secret', { h: 'header-secret' }, null));

      expect(sent().exception.message).toBe('HTTP 409: A server side error occurred.');
      expect(sent().properties).toEqual({ status: 409 });
      expect(JSON.stringify(sent().exception.message)).not.toContain('secret');
    });

    it('should describe a string by its type, not its content', () => {
      service.trackException('typed-by-user');

      expect(sent().exception.message).toBe('Non-Error value of type string');
    });

    it('should describe an object without a status by its type', () => {
      service.trackException({ errors: { Name: ['typed-by-user'] } });

      expect(sent().exception.message).toBe('Non-Error value of type object');
    });
  });

  describe('TelemetryErrorHandler', () => {
    it('should still log through Angular and report nothing when telemetry is off', () => {
      const log = spyOn(ErrorHandler.prototype, 'handleError');
      const handler = TestBed.runInInjectionContext(() => new TelemetryErrorHandler());
      const error = new Error('boom');

      handler.handleError(error);

      expect(log).toHaveBeenCalledWith(error);
      expect(appInsights.trackException).not.toHaveBeenCalled();
    });

    it('should log through Angular and report to Application Insights when telemetry is on', async () => {
      withConnectionString();
      await service.start();
      const log = spyOn(ErrorHandler.prototype, 'handleError');
      const handler = TestBed.runInInjectionContext(() => new TelemetryErrorHandler());

      handler.handleError({ status: 500, title: 'Boom' });

      expect(log).toHaveBeenCalled();
      expect(appInsights.trackException).toHaveBeenCalledTimes(1);
    });
  });
});

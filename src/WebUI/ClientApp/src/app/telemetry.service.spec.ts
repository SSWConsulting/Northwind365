import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { TelemetryService } from './telemetry.service';
import { Client } from './northwind-traders-api';

describe('TelemetryService', () => {
  let getConfig: jasmine.Spy;
  let service: TelemetryService;
  let loadSdk: jasmine.Spy;
  let sdkConfig: any;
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
    TestBed.configureTestingModule({ providers: [{ provide: Client, useValue: { getConfig } }] });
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

  it('should initialise the SDK with route tracking and track the first page view', async () => {
    getConfig.and.returnValue(of({ applicationInsightsConnectionString: 'InstrumentationKey=abc' }));

    await service.start();

    expect(loadSdk).toHaveBeenCalledTimes(1);
    expect(sdkConfig.config.connectionString).toBe('InstrumentationKey=abc');
    expect(sdkConfig.config.enableAutoRouteTracking).toBeTrue();
    expect(appInsights.loadAppInsights).toHaveBeenCalledTimes(1);
    expect(appInsights.trackPageView).toHaveBeenCalledTimes(1);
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
});

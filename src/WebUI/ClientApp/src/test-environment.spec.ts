import '@angular/compiler';
import { Component, NgZone, ɵNoopNgZone as NoopNgZone } from '@angular/core';
import { TestBed } from '@angular/core/testing';

// @angular/build:unit-test sets up TestBed itself. Because the build's polyfills list 'zone.js',
// it provides zone change detection (as main.ts does) and fails on unknown elements and properties.
// These specs keep that true if the polyfills or the test target change.
@Component({ selector: 'app-host', template: '', standalone: false })
class HostComponent { }

describe('Test environment', () => {
  it('runs with zone.js change detection, like the app', () => {
    expect(TestBed.inject(NgZone)).not.toBeInstanceOf(NoopNgZone);
  });

  // The templates are set at run time, because the AOT compiler would reject them at build time.
  it('fails on unknown elements', () => {
    TestBed.configureTestingModule({ declarations: [HostComponent] })
      .overrideTemplate(HostComponent, '<app-missing></app-missing>');

    expect(() => TestBed.createComponent(HostComponent)).toThrowError(/app-missing/);
  });

  it('fails on unknown properties', () => {
    TestBed.configureTestingModule({ declarations: [HostComponent] })
      .overrideTemplate(HostComponent, '<div [missingInput]="1"></div>');

    // Property bindings are checked on the first change detection, not on creation.
    expect(() => TestBed.createComponent(HostComponent).detectChanges()).toThrowError(/missingInput/);
  });
});

import { ErrorHandler, NgModule, inject, provideAppInitializer } from '@angular/core';
import { PlatformLocation } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HTTP_INTERCEPTORS, provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import { AppRoutingModule } from './app.routing.module';

import { AppComponent } from './app.component';
import { HomeComponent } from './home/home.component';
import { ProductsComponent } from './products/products.component';
import { CustomersComponent } from './customers/customers.component';
import { OrdersComponent } from './orders/orders.component';
import { NavTopMenuComponent } from './nav-top-menu/nav-top-menu.component';
import { NavSideMenuComponent } from './nav-side-menu/nav-side-menu.component';
import { CustomerDetailComponent } from './customer-detail/customer-detail.component';

import { API_BASE_URL, Client } from './northwind-traders-api';

import { TelemetryErrorHandler, TelemetryService } from './telemetry.service';

import { CamelCaseToText } from '../pipes/camel-case-to-text';

import { ModalModule } from 'ngx-bootstrap/modal';
import { AppIconsModule } from './app.icons.module';
import { ApiAuthorizationModule } from 'src/api-authorization/api-authorization.module';
import { AuthorizeInterceptor } from 'src/api-authorization/authorize.interceptor';
import { ToastrModule } from 'ngx-toastr';
import { BrowserModule } from '@angular/platform-browser';
import { BrowserAnimationsModule } from '@angular/platform-browser/animations';

export function apiBaseUrlFactory(platformLocation: PlatformLocation): string {
  return platformLocation.getBaseHrefFromDOM().replace(/\/$/, '');
}

@NgModule({
  declarations: [
    AppComponent,
    NavTopMenuComponent,
    NavSideMenuComponent,
    HomeComponent,
    ProductsComponent,
    CustomersComponent,
    OrdersComponent,
    CustomerDetailComponent,
    CamelCaseToText
  ],
  bootstrap: [AppComponent],
  imports: [
    BrowserModule,
    BrowserAnimationsModule,
    FormsModule,
    AppIconsModule,
    AppRoutingModule,
    ApiAuthorizationModule,
    ModalModule,
    ToastrModule.forRoot()
  ],
  providers: [
    { provide: HTTP_INTERCEPTORS, useClass: AuthorizeInterceptor, multi: true },
    // The base href without its trailing slash ("/app"): root-relative, so the API is called on the same origin
    // under the app's path base, and the AuthorizeInterceptor still treats it as same-origin.
    { provide: API_BASE_URL, useFactory: apiBaseUrlFactory, deps: [PlatformLocation] },
    Client,
    provideHttpClient(withInterceptorsFromDi()),
    { provide: ErrorHandler, useClass: TelemetryErrorHandler },
    // Starts browser telemetry after bootstrap without awaiting it, so a slow or failing config request cannot delay or break start-up
    provideAppInitializer(() => { void inject(TelemetryService).start(); })
  ]
})
export class AppModule { }

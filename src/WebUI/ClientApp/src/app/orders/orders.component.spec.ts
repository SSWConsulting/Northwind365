import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { OrdersComponent } from './orders.component';
import { Client, OrdersListVm } from '../northwind-traders-api';

describe('OrdersComponent', () => {
  let fixture: ComponentFixture<OrdersComponent>;
  let getOrdersList: jasmine.Spy;

  const vm: OrdersListVm = {
    orders: [
      {
        orderId: 2, customerId: 'ALFKI', customerName: 'Alfreds Futterkiste',
        orderDate: new Date(2024, 1, 10), shippedDate: undefined, lineCount: 3, total: 120.5
      },
      {
        orderId: 1, customerId: 'ANATR', customerName: 'Ana Trujillo',
        orderDate: new Date(2024, 0, 10), shippedDate: new Date(2024, 0, 15), lineCount: 1, total: 20
      }
    ]
  };

  beforeEach(async () => {
    getOrdersList = jasmine.createSpy('getOrdersList').and.returnValue(of(vm));

    await TestBed.configureTestingModule({
      declarations: [ OrdersComponent ],
      providers: [ { provide: Client, useValue: { getOrdersList } } ]
    }).compileComponents();

    fixture = TestBed.createComponent(OrdersComponent);
    fixture.detectChanges();
  });

  it('should create and load the orders', () => {
    expect(fixture.componentInstance).toBeTruthy();
    expect(getOrdersList).toHaveBeenCalledTimes(1);
  });

  it('should show one row per order with the customer, lines and total', () => {
    const rows = fixture.nativeElement.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Alfreds Futterkiste');
    expect(rows[0].textContent).toContain('$120.50');
    expect(rows[0].textContent).toContain('Not shipped');
    expect(rows[1].textContent).toContain('Jan 15, 2024');
  });
});

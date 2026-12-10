import { Component, inject, OnInit } from '@angular/core';
import { Client, OrdersListVm } from '../northwind-traders-api';

@Component({
    selector: 'app-orders',
    templateUrl: './orders.component.html',
    standalone: false
})
export class OrdersComponent implements OnInit {
  private client = inject(Client);

  protected vm: OrdersListVm;

  ngOnInit(): void {
    this.client.getOrdersList().subscribe(result => {
      this.vm = result;
    });
  }
}

import { Injectable, signal } from '@angular/core';
import { Toast } from './toast.model';

@Injectable({
  providedIn: 'root',
})
export class ToastService {
  toasts = signal<Toast[]>([]);

  show(message: string, type: Toast['type'] = 'info', visibleForMs = 5000) {
    const id = crypto.randomUUID();
    this.toasts.update((toast) => [...toast, {id, message, type}]);

    setTimeout(() => this.remove(id), visibleForMs);
  }

  remove(id: string) {
    this.toasts.update((toast) => toast.filter((t) => t.id !== id));
  }
}

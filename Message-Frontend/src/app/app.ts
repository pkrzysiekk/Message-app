import { Component, effect, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { UserService } from './core/services/user/user-service';
import { MessageService } from './core/services/message/message-service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly title = signal('Message-Frontend');
  protected readonly userService = inject(UserService);
  private readonly messageService = inject(MessageService);

  constructor() {
    // One real-time connection for the whole session (online status, messages, group changes),
    // not only while the chat page is open.
    effect(() => {
      if (this.userService.localUser()) this.messageService.startConnection();
      else this.messageService.endConnection();
    });
  }

  ngOnInit() {
    // Route guards normally load the user already; this covers pages without one.
    this.userService.loadLocalUser().subscribe();
  }
}

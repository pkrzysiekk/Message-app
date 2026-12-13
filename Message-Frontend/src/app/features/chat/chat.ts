import {
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  model,
  Signal,
  signal,
  ViewChild,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { form, Field, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';

import { Chat } from '../../core/services/chat/models/chat';
import { Message } from '../../core/services/message/models/message';
import { MessageService } from '../../core/services/message/message-service';
import { UserService } from '../../core/services/user/user-service';
import { Image } from '../../core/models/image';

import { ImageParsePipe } from '../../shared/pipes/image-parse-pipe/image-parse-pipe';
import { MessageToDataUrlPipe } from '../../shared/pipes/message-to-dataUrl-pipe';
import { takeUntil } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { GroupService } from '../../core/services/group/group-service';
import { GroupOptions } from '../group-view/group-options/group-options';
import { ChatDetails } from './chat-details/chat-details';
import { ChatService } from '../../core/services/chat/chat-service';

@Component({
  selector: 'app-chat',
  imports: [DatePipe, Field, ImageParsePipe, RouterLink, MessageToDataUrlPipe, ChatDetails],
  templateUrl: './chat.html',
  styleUrl: './chat.css',
})
export class ChatComponent {
  @ViewChild('chatContainer') chatContainer!: ElementRef<HTMLDivElement>;
  selectedChat: Signal<Chat | null>;
  messages = signal<Message[]>([]);
  messagesFromHub = signal<Message[]>([]);
  paginationPage = signal(1);
  paginationPageSize = signal(20);
  userAvatars = signal<Map<number, Image>>(new Map());
  messageService = inject(MessageService);
  chatService = inject(ChatService);
  userService = inject(UserService);
  groupService = inject(GroupService);
  showChatDetails = signal<boolean>(false);
  destroyRef = inject(DestroyRef);

  chatMessages = computed(() => {
    const allMessages = [...this.messages(), ...this.messagesFromHub()];

    const uniqueMessagesMap = new Map<number, Message>();
    allMessages.forEach((m) => {
      if (!uniqueMessagesMap.has(m.messageId!)) {
        uniqueMessagesMap.set(m.messageId!, m);
      }
    });
    return Array.from(uniqueMessagesMap.values());
  });

  avatarFor = (userId: number) => computed(() => this.userAvatars().get(userId));

  constructor() {
    this.selectedChat = this.chatService.selectedChat;
    this.handleChatChange();
    this.handleSignalR();
    this.loadUsersAvatar();
    this.handleMessageDelete();
    this.handleUserChatInfoUpdate();
  }

  handleChatChange() {
    effect(() => {
      const chat = this.selectedChat();
      if (!chat) return;
      this.resetChatState();

      this.messageService
        .getChatMessages(chat.id!, this.paginationPageSize())
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((msgs) => {
          this.messages.set(msgs);
          requestAnimationFrame(() => this.scrollToBottom());
        });
    });
  }

  private lastReportedMessageId: number | null = null;

  handleUserChatInfoUpdate() {
    effect(() => {
      const chat = this.selectedChat();
      if (!chat) return;
      const list = this.chatMessages();
      if (list.length == 0) return;
      const lastMessage = list[list.length - 1];
      // Only report when the newest message actually changed.
      if (lastMessage.messageId === this.lastReportedMessageId) return;
      this.lastReportedMessageId = lastMessage.messageId ?? null;
      this.chatService.updateUserChatInfo(lastMessage).subscribe();
    });
  }

  handleMessageDelete() {
    this.messageService.incomingDeletedMessage$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((msgDeleted) => {
        if (msgDeleted.chatId !== this.selectedChat()?.id) return;

        this.messages.update((list) => this.replaceMessage(list, msgDeleted));

        this.messagesFromHub.update((list) => this.replaceMessage(list, msgDeleted));
      });
  }

  onMessageDelete(msgId: number) {
    this.messageService.removeMessage(msgId);
  }

  handleSignalR() {
    this.messageService.messagesFromHub$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((msg) => {
        if (msg.chatId !== this.selectedChat()?.id) return;

        if (this.messagesFromHub().some((m) => m.messageId == msg.messageId)) return;
        this.messagesFromHub.update((list) => [...list, msg]);

        requestAnimationFrame(() => {
          if (this.isNearBottom()) {
            this.scrollToBottom();
          }
        });
      });
  }

  isLoadingOlder = signal(false);
  hasOlderMessages = signal(true);

  onScroll() {
    const el = this.chatContainer.nativeElement;
    if (el.scrollTop > 40 || this.isLoadingOlder() || !this.hasOlderMessages()) return;
    if (!this.chatMessages().length) return;
    this.isLoadingOlder.set(true);

    const oldHeight = el.scrollHeight;
    const oldScrollTop = el.scrollTop;

    const lastMessage = this.chatMessages()[0];

    this.messageService
      .getChatMessages(this.selectedChat()!.id!, this.paginationPageSize(), lastMessage?.sentAt)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        error: () => this.isLoadingOlder.set(false),
        next: (msgs) => {
        this.isLoadingOlder.set(false);
        if (msgs.length < this.paginationPageSize()) this.hasOlderMessages.set(false);
        if (!msgs.length) return;

        this.messages.update((list) => [...msgs, ...list]);
        requestAnimationFrame(() => {
          const newHeight = el.scrollHeight;
          el.scrollTop = oldScrollTop + (newHeight - oldHeight);
        });
        },
      });
  }

  loadUsersAvatar() {
    effect(() => {
      this.chatMessages().forEach((m) => {
        if (!m.senderId) return;
        if (this.userAvatars().has(m.senderId)) return;

        this.userService
          .getUser(m.senderId)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe((user) => {
            if (!user?.avatar) return;

            this.userAvatars.update((map) => {
              const copy = new Map(map);
              copy.set(m.senderId!, user.avatar!);
              return copy;
            });
          });
      });
    });
  }

  messageToSendModel = model({ message: '' });
  messageToSendForm = form(this.messageToSendModel, (schema) => required(schema.message));

  sendError = signal<string | null>(null);
  /** Files are sent through SignalR (5 MB limit) as base64, which adds ~33%. */
  readonly maxFileSizeBytes = 3.5 * 1024 * 1024;

  onSend() {
    const text = this.messageToSendModel().message.trim();
    const chat = this.selectedChat();
    if (!text || !chat) return;

    this.sendError.set(null);
    this.messageToSendModel.set({ message: '' });
    this.messageService.sendTextMessage(text, chat.id!).catch(() => {
      // Give the text back so the user doesn't lose it.
      if (!this.messageToSendModel().message) this.messageToSendModel.set({ message: text });
      this.sendError.set("Message wasn't sent. Check your connection and try again.");
    });
  }

  onSendByKey(event: KeyboardEvent) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.onSend();
    }
  }

  onFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    // Reset so picking the same file again still triggers (change).
    input.value = '';
    const chat = this.selectedChat();
    if (!file || !chat) return;

    this.sendError.set(null);
    if (file.size > this.maxFileSizeBytes) {
      this.sendError.set('File is too large (max 3.5 MB).');
      return;
    }
    this.messageService.sendFile(file, chat.id!).catch(() => {
      this.sendError.set("File wasn't sent. Check your connection and try again.");
    });
  }

  isImage(message: Message) {
    return message.type?.startsWith('image');
  }

  resetChatState() {
    this.messages.set([]);
    this.messagesFromHub.set([]);
    this.userAvatars.set(new Map());
    this.paginationPage.set(1);
    this.hasOlderMessages.set(true);
    this.isLoadingOlder.set(false);
    this.sendError.set(null);
    this.lastReportedMessageId = null;
  }

  scrollToBottom() {
    const el = this.chatContainer?.nativeElement;
    if (!el) return;
    el.scrollTop = el.scrollHeight;
  }

  isNearBottom(threshold = 80) {
    const el = this.chatContainer.nativeElement;
    return el.scrollHeight - el.scrollTop - el.clientHeight < threshold;
  }

  isToday(date: string) {
    const d = new Date(date);
    const now = new Date();
    return (
      d.getDate() === now.getDate() &&
      d.getMonth() === now.getMonth() &&
      d.getFullYear() === now.getFullYear()
    );
  }

  isUserSender(message: Message) {
    return message.senderId == this.userService.localUser()?.id;
  }

  /** Messages from the same sender within this window are shown as one group. */
  private readonly messageGroupWindowMs = 5 * 60 * 1000;

  private isSameGroup(a?: Message, b?: Message) {
    if (!a || !b || a.senderId !== b.senderId || !a.sentAt || !b.sentAt) return false;
    if (!this.isSameDay(a.sentAt, b.sentAt)) return false;
    const diff = Math.abs(new Date(b.sentAt).getTime() - new Date(a.sentAt).getTime());
    return diff < this.messageGroupWindowMs;
  }

  private isSameDay(a: string, b: string) {
    return new Date(a).toDateString() === new Date(b).toDateString();
  }

  isGroupStart(index: number) {
    const list = this.chatMessages();
    return !this.isSameGroup(list[index - 1], list[index]);
  }

  isGroupEnd(index: number) {
    const list = this.chatMessages();
    return !this.isSameGroup(list[index], list[index + 1]);
  }

  /** True when the message starts a new calendar day (shows a date divider above it). */
  isNewDay(index: number) {
    const list = this.chatMessages();
    const prev = list[index - 1];
    const cur = list[index];
    if (!cur?.sentAt) return false;
    return !prev?.sentAt || !this.isSameDay(prev.sentAt, cur.sentAt);
  }

  canModifyMessage(message: Message) {
    const notDeleted = message.status !== 3;
    const userRole = this.groupService.selectedUserGroupRole();
    const userId = this.userService.localUser()?.id;
    const userHasAdminRole = userRole === 1 || userRole === 2;
    const userIsSender = message.senderId != null && message.senderId == userId;
    return (userHasAdminRole || userIsSender) && notDeleted;
  }

  replaceMessage(list: Message[], updated: Message): Message[] {
    return list.map((m) => (m.messageId === updated.messageId ? updated : m));
  }

  onChatDetails = () => {
    this.showChatDetails.set(!this.showChatDetails());
  };

  ngOnDestroy() {
    this.resetChatState();
  }
}

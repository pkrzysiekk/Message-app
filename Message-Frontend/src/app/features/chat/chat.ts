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
import { form, Field, maxLength, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';

import { Chat } from '../../core/services/chat/models/chat';
import { Message } from '../../core/services/message/models/message';
import { MessageService } from '../../core/services/message/message-service';
import { UserService } from '../../core/services/user/user-service';

import { avatarUrl } from '../../shared/pipes/avatar-url-pipe';
import { MessageToDataUrlPipe } from '../../shared/pipes/message-to-dataUrl-pipe';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { GroupService } from '../../core/services/group/group-service';
import { ChatDetails } from './chat-details/chat-details';
import { ChatService } from '../../core/services/chat/chat-service';

@Component({
  selector: 'app-chat',
  imports: [DatePipe, Field, RouterLink, MessageToDataUrlPipe, ChatDetails],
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
  /** senderId → avatarVersion (null = no avatar). */
  userAvatars = signal<Map<number, number | null>>(new Map());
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

  avatarFor(userId: number | null | undefined) {
    if (userId == null) return avatarUrl(null);
    return avatarUrl({ id: userId, avatarVersion: this.userAvatars().get(userId) });
  }

  /** "Anna is typing…" – names expire a few seconds after the last typing event. */
  typingUsers = signal<string[]>([]);
  private typingTimers = new Map<string, ReturnType<typeof setTimeout>>();
  private lastTypingSentAt = 0;

  constructor() {
    this.selectedChat = this.chatService.selectedChat;
    this.handleChatChange();
    this.handleSignalR();
    this.loadUsersAvatar();
    this.handleMessageDelete();
    this.handleUserChatInfoUpdate();
    this.handleMessageEdits();
    this.handleTyping();
  }

  handleMessageEdits() {
    this.messageService.editedMessage$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((msg) => {
      if (msg.chatId !== this.selectedChat()?.id) return;
      this.messages.update((list) => this.replaceMessage(list, msg));
      this.messagesFromHub.update((list) => this.replaceMessage(list, msg));
    });
  }

  handleTyping() {
    this.messageService.typing$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(({ chatId, username }) => {
      if (chatId !== this.selectedChat()?.id) return;
      clearTimeout(this.typingTimers.get(username));
      if (!this.typingUsers().includes(username)) this.typingUsers.update((u) => [...u, username]);
      this.typingTimers.set(
        username,
        setTimeout(() => {
          this.typingUsers.update((u) => u.filter((n) => n !== username));
          this.typingTimers.delete(username);
        }, 4000),
      );
    });
  }

  typingLabel = computed(() => {
    const names = this.typingUsers();
    if (names.length === 0) return '';
    if (names.length === 1) return `${names[0]} is typing…`;
    if (names.length === 2) return `${names[0]} and ${names[1]} are typing…`;
    return 'Several people are typing…';
  });

  /** Called on input; tells the others at most every 2 s. */
  onTyping() {
    const chat = this.selectedChat();
    const now = Date.now();
    if (!chat || now - this.lastTypingSentAt < 2000) return;
    this.lastTypingSentAt = now;
    this.messageService.sendTyping(chat.id!);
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
    this.messageService.removeMessage(msgId).catch(() => {
      this.sendError.set("Message wasn't deleted. Please try again.");
    });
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

    const oldestMessage = this.chatMessages()[0];

    this.messageService
      .getChatMessages(this.selectedChat()!.id!, this.paginationPageSize(), oldestMessage?.messageId)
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

  private requestedAvatars = new Set<number>();

  /** Looks up each sender once to learn their avatar version (the image itself is a cached URL). */
  loadUsersAvatar() {
    effect(() => {
      this.chatMessages().forEach((m) => {
        const senderId = m.senderId;
        if (senderId == null || this.requestedAvatars.has(senderId)) return;
        this.requestedAvatars.add(senderId);

        this.userService
          .getUser(senderId)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe((user) => {
            this.userAvatars.update((map) => new Map(map).set(senderId, user?.avatarVersion ?? null));
          });
      });
    });
  }

  messageToSendModel = model({ message: '' });
  messageToSendForm = form(this.messageToSendModel, (schema) => {
    required(schema.message);
    maxLength(schema.message, 4000);
  });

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
    if (!['image/png', 'image/jpeg', 'image/gif', 'image/webp'].includes(file.type)) {
      this.sendError.set('Only PNG, JPEG, GIF or WebP images can be sent.');
      return;
    }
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
    this.requestedAvatars.clear();
    this.typingTimers.forEach((t) => clearTimeout(t));
    this.typingTimers.clear();
    this.typingUsers.set([]);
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

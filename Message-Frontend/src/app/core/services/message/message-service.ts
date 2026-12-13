import { inject, Injectable, Sanitizer } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { BehaviorSubject, map, Subject } from 'rxjs';
import { Message } from './models/message';
import { DomSanitizer } from '@angular/platform-browser';
import { HttpClient } from '@angular/common/http';
import { ChatService } from '../chat/chat-service';
import { GroupService } from '../group/group-service';
import { AudioService } from '../audio/audio-service';
@Injectable({
  providedIn: 'root',
})
export class MessageService {
  private connection: signalR.HubConnection;
  private refreshGroups = new Subject<void>();
  refreshGroups$ = this.refreshGroups.asObservable();
  private refreshChat = new Subject<void>();
  refreshChat$ = this.refreshChat.asObservable();
  groupService = inject(GroupService);
  chatService = inject(ChatService);
  audioService = inject(AudioService);
  groupChats = this.chatService.groupChats;
  baseApiUrl = 'https://localhost:5000/api/message';
  http = inject(HttpClient);
  incomingMessage$ = new Subject<Message>();
  incomingDeletedMessage = new Subject<Message>();
  incomingDeletedMessage$ = this.incomingDeletedMessage.asObservable();

  messagesFromHub$ = this.incomingMessage$.asObservable();
  textEncoder = new TextEncoder();
  textDecoder = new TextDecoder();

  constructor() {
    this.connection = new signalR.HubConnectionBuilder()
      .withUrl('https://localhost:5000/ChatHub')
      .withAutomaticReconnect()
      .build();
  }

  getChatMessages(chatId: number, pageSize: number, messageSince: string | undefined = undefined) {
    const messageRequestUrl = messageSince
      ? `${this.baseApiUrl}/${chatId}/messages?messageSince=${messageSince}&pageSize=${pageSize}`
      : `${this.baseApiUrl}/${chatId}/messages?pageSize=${pageSize}`;
    return this.http.get<Message[]>(messageRequestUrl).pipe(
      map((msgs) =>
        msgs.map((msg) => {
          if (msg.type !== 'text/plain') return msg;
          const decodedContent = this.decodeBase64ToUtf8(msg.content);
          msg.content = decodedContent;
          return msg;
        }),
      ),
    );
  }

  private handlersRegistered = false;

  startConnection() {
    // Leaving and re-entering /groups calls this again: register handlers only once,
    // otherwise every message is received (and the sound played) several times.
    if (this.handlersRegistered) {
      this.connectIfIdle();
      return;
    }
    this.handlersRegistered = true;
    this.connection.on('ReceiveMessage', (message: Message, groupId: number) => {
      this.addMessage(message);
      this.notifyAboutNewMessage(message, groupId);
    });
    this.connection.on('ReceiveMessageRemovedEvent', (message: Message) => {
      this.notifyMessageDelete(message);
    });
    this.connection.on('ReceiveAddToGroupEvent', (groupId: number) => {
      this.connection.invoke('JoinGroup', groupId).then(() => this.refreshGroups.next());
    });
    this.connection.on('ReceiveAddToChatEvent', (chatId: number) => {
      this.connection.invoke('JoinChat', chatId).then(() => {
        this.refreshGroups.next();
        this.refreshChat.next();
      });
    });
    this.connection.on('ReceiveRemovedFromGroupEvent', (groupId: number) => {
      console.log('removed');

      this.connection.invoke('RefreshConnectionState').then(() => {
        this.refreshGroups.next();
        this.refreshChat.next();
      });
    });
    this.connection.on('ReceiveGroupRoleChangedEvent', (groupId: number) => {
      console.log('fired');
      this.connection.invoke('RefreshRoles', groupId).then(() => {
        this.refreshChat.next();
      });
    });
    this.connection.on('ReceiveChatDeletedEvent', (groupId: number) => {
      this.refreshChat.next();
    });
    this.connectIfIdle();
  }

  private connectIfIdle() {
    if (this.connection.state !== signalR.HubConnectionState.Disconnected) return;
    this.connection.start().catch((err) => console.error(err));
  }

  endConnection() {
    this.connection.stop();
  }

  sendJoinChatEvent(groupId: number, chatId: number) {
    this.connection.invoke('SendNewChatRequest', groupId, chatId);
  }

  sendJoinGroupEvent(groupId: number) {
    this.connection
      .invoke('SendNewGroupRequest', groupId)
      .catch((err) => console.error('Error sending group request:', err));
  }

  notifyMessageDelete(message: Message) {
    if (message.type === 'text/plain') {
      message.content = this.decodeBase64ToUtf8(message.content);
    }
    this.incomingDeletedMessage.next(message);
  }

  sendGroupStateChanged(groupId: number) {
    this.connection.invoke('SendConnectionStateChanged', groupId);
  }

  sendGroupRemovedEvent(groupId: number) {
    this.connection.invoke('SendGroupRemovedEvent', groupId);
  }

  addMessage(message: Message) {
    if (message.type === 'text/plain') {
      const decodedContent = this.decodeBase64ToUtf8(message.content);
      message.content = decodedContent;
    }
    this.incomingMessage$.next(message);
  }

  notifyAboutNewMessage(message: Message, groupId: number) {
    const groupToUpdate = this.groupService.groups().find((g) => g.groupId == groupId);
    const isChatOpened = this.chatService.selectedChat()?.id == message.chatId;
    // Our own messages (e.g. sent from another tab) are not "new".
    if (message.senderId != null && message.senderId == this.chatService.userService.localUser()?.id)
      return;
    const openedGroupChats = this.groupChats()?.find((c) => c.id == message.chatId);
    if (groupToUpdate && !isChatOpened) {
      groupToUpdate.hasNewMessages = true;
      this.groupService.groups.update((g) =>
        g.map((group) => (group.groupId == groupId ? { ...groupToUpdate } : group)),
      );
      this.audioService.playMessageAlert();
    }

    if (openedGroupChats && !isChatOpened) {
      openedGroupChats.newMessageCount!++;
      this.groupChats.update((gc) =>
        gc!.map((c) => (c.id == message.chatId ? { ...openedGroupChats } : c)),
      );
    }
  }

  sendTextMessage(messageContent: string, chatId: number) {
    const encodedMessage = this.encodeUtf8ToBase64(messageContent);
    const message: Message = {
      chatId: chatId,
      content: encodedMessage,
      type: 'text/plain',
    };
    return this.connection.invoke('SendMessage', message);
  }

  removeMessage(messageId: number) {
    this.connection.invoke('RemoveMessage', messageId);
  }

  SendUserRoleUpdatedEvent(userId: number, groupId: number) {
    this.connection.invoke('SendUserRoleUpdatedEvent', userId, groupId);
  }

  sendUserRemovedEvent(userIdToRemove: number, groupId: number) {
    this.connection.invoke('SendUserRemovedEvent', userIdToRemove, groupId);
  }

  sendChatRemovedEvent(groupId: number, chatId: number) {
    this.connection.invoke('SendChatRemovedEvent', groupId, chatId);
  }

  sendFile(file: File, chatId: number): Promise<void> {
    return new Promise((resolve, reject) => {
      const fileReader = new FileReader();
      fileReader.onerror = () => reject(fileReader.error);
      fileReader.onload = () => {
        const content = fileReader.result as string;
        const base64 = content.replace('data:', '').replace(/^.+,/, '');
        const message: Message = {
          chatId: chatId,
          content: base64,
          type: file.type || 'application/octet-stream',
        };
        this.connection.invoke('SendMessage', message).then(() => resolve(), reject);
      };
      fileReader.readAsDataURL(file);
    });
  }

  decodeBase64ToUtf8(base64: string) {
    const binary = atob(base64);
    const buffer = new Uint8Array(binary.length);
    for (let i = 0; i < buffer.length; i++) {
      buffer[i] = binary.charCodeAt(i);
    }
    return this.textDecoder.decode(buffer);
  }

  encodeUtf8ToBase64(text: string) {
    const bytes = this.textEncoder.encode(text);
    let binary = '';
    for (const b of bytes) {
      binary += String.fromCharCode(b);
    }
    return btoa(binary);
  }
}

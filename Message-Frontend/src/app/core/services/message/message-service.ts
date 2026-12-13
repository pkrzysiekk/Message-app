import { environment } from '../../../../environments/environment';
import { inject, Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { map, Subject } from 'rxjs';
import { Message } from './models/message';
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
  baseApiUrl = `${environment.apiUrl}/message`;
  http = inject(HttpClient);
  incomingMessage$ = new Subject<Message>();
  incomingDeletedMessage = new Subject<Message>();
  incomingDeletedMessage$ = this.incomingDeletedMessage.asObservable();

  messagesFromHub$ = this.incomingMessage$.asObservable();
  textEncoder = new TextEncoder();
  textDecoder = new TextDecoder();

  constructor() {
    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(environment.hubUrl)
      .withAutomaticReconnect()
      .build();
  }

  /**
   * Newest page when beforeId is omitted, otherwise the page of messages older than beforeId.
   * Returned oldest → newest.
   */
  getChatMessages(chatId: number, pageSize: number, beforeId: number | undefined = undefined) {
    const params = new URLSearchParams({ pageSize: String(pageSize) });
    if (beforeId != null) params.set('beforeId', String(beforeId));
    return this.http.get<Message[]>(`${this.baseApiUrl}/${chatId}/messages?${params}`).pipe(
      map((msgs) => msgs.map((msg) => this.decode(msg))),
    );
  }

  private handlersRegistered = false;
  /** Fired when another user starts typing in a chat. */
  private typing = new Subject<{ chatId: number; username: string }>();
  typing$ = this.typing.asObservable();
  private editedMessage = new Subject<Message>();
  editedMessage$ = this.editedMessage.asObservable();
  /** userId → isOnline, pushed by the server for friends and group mates. */
  private presence = new Subject<{ userId: number; isOnline: boolean }>();
  presence$ = this.presence.asObservable();
  private removedFromGroup = new Subject<number>();
  removedFromGroup$ = this.removedFromGroup.asObservable();

  /** False after logout, so a pending retry doesn't reconnect. */
  private shouldBeConnected = false;

  startConnection() {
    this.shouldBeConnected = true;
    // Leaving and re-entering /groups calls this again: register handlers only once,
    // otherwise every message is received (and the sound played) several times.
    if (this.handlersRegistered) {
      this.connectIfIdle();
      return;
    }
    this.handlersRegistered = true;
    // The server decides who receives every event (from the database), so the client
    // never has to join or leave SignalR groups.
    this.connection.on('ReceiveMessage', (message: Message, groupId: number) => {
      this.addMessage(message);
      this.notifyAboutNewMessage(message, groupId);
    });
    this.connection.on('ReceiveMessageEditedEvent', (message: Message) => {
      this.editedMessage.next(this.decode(message));
    });
    this.connection.on('ReceiveMessageRemovedEvent', (message: Message) => {
      this.notifyMessageDelete(message);
    });
    this.connection.on('ReceiveGroupsChanged', () => {
      this.refreshGroups.next();
    });
    this.connection.on('ReceiveRemovedFromGroupEvent', (groupId: number) => {
      this.groupService.forgetGroup(groupId);
      this.removedFromGroup.next(groupId);
      this.refreshGroups.next();
    });
    this.connection.on('ReceiveGroupMembersChanged', (groupId: number) => {
      if (this.groupService.selectedGroup()?.groupId == groupId) {
        this.groupService.membersVersion.update((v) => v + 1);
        this.groupService.setUserGroupRole(groupId);
        this.refreshChat.next();
      }
    });
    this.connection.on('ReceiveChatsChanged', (groupId: number) => {
      if (this.groupService.selectedGroup()?.groupId == groupId) this.refreshChat.next();
    });
    this.connection.on('ReceiveUserIsTypingEvent', (chatId: number, username: string) => {
      this.typing.next({ chatId, username });
    });
    this.connection.on('ReceivePresenceChanged', (userId: number, isOnline: boolean) => {
      this.presence.next({ userId, isOnline });
    });
    // Events sent while the connection was down are lost: reload what may have changed.
    this.connection.onreconnected(() => {
      this.refreshGroups.next();
      this.refreshChat.next();
    });
    this.connectIfIdle();
  }

  private connectIfIdle() {
    if (!this.shouldBeConnected) return;
    if (this.connection.state !== signalR.HubConnectionState.Disconnected) return;
    this.connection.start().catch(() => {
      // withAutomaticReconnect only covers dropped connections; retry the first start too.
      setTimeout(() => this.connectIfIdle(), 5000);
    });
  }

  endConnection() {
    this.shouldBeConnected = false;
    this.connection.stop();
  }

  notifyMessageDelete(message: Message) {
    this.incomingDeletedMessage.next(this.decode(message));
  }

  /** Text arrives base64-encoded (byte[] on the server); turn it back into a string. */
  private decode(message: Message): Message {
    if (message.type === 'text/plain') message.content = this.decodeBase64ToUtf8(message.content);
    return message;
  }



  addMessage(message: Message) {
    this.incomingMessage$.next(this.decode(message));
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
    return this.connection.invoke('RemoveMessage', messageId);
  }

  editMessage(messageId: number, text: string) {
    return this.http
      .put<Message>(`${this.baseApiUrl}/${messageId}`, { content: this.encodeUtf8ToBase64(text) })
      .pipe(map((m) => this.decode(m)));
  }

  /** Tells the others in the chat that we are typing (throttled by the caller). */
  sendTyping(chatId: number) {
    if (this.connection.state !== signalR.HubConnectionState.Connected) return;
    this.connection.invoke('SendUserIsTypingEvent', chatId).catch(() => {});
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
          type: file.type,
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

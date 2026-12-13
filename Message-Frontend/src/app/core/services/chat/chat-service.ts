import { environment } from '../../../../environments/environment';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Chat } from './models/chat';
import { UserService } from '../user/user-service';
import { Message } from '../message/models/message';

@Injectable({
  providedIn: 'root',
})
export class ChatService {
  userService = inject(UserService);
  private _selectedChat = signal<Chat | null>(null);
  selectedChat = this._selectedChat.asReadonly();
  groupChats = signal<Chat[] | null>(null);
  http = inject(HttpClient);
  baseApiUrl = `${environment.apiUrl}/chat`;
  get(id: number) {
    return this.http.get<Chat>(`${this.baseApiUrl}/${id}`);
  }

  create(chat: Chat) {
    return this.http.post<Chat>(`${this.baseApiUrl}`, {
      groupId: chat.groupId,
      chatName: chat.chatName,
      forRole: chat.forRole,
    });
  }

  update(chat: Chat) {
    return this.http.put<Chat>(`${this.baseApiUrl}/${chat.id}`, {
      chatName: chat.chatName,
      forRole: chat.forRole,
    });
  }

  remove(id: number) {
    return this.http.delete(`${this.baseApiUrl}/${id}`);
  }

  getAllGroupChats(groupId: number) {
    return this.http.get<Chat[]>(`${this.baseApiUrl}/group/${groupId}`);
  }

  getAllUserChatsInGroup(groupId: number) {
    return this.http.get<Chat[]>(`${this.baseApiUrl}/${groupId}/chats`);
  }

  /** Moves the read marker of the chat forward to this message. */
  updateUserChatInfo(lastMessageRead: Message) {
    return this.http.put(`${this.baseApiUrl}/user-chat-info`, {
      chatId: lastMessageRead.chatId,
      lastMessageId: lastMessageRead.messageId,
    });
  }

  getUserNewMessagesCountByChat(chatId: number) {
    return this.http.get<number>(`${this.baseApiUrl}/user-chat-info/${chatId}`);
  }

  setSelectedChat(chat: Chat | null) {
    this._selectedChat.set(chat);
  }
}

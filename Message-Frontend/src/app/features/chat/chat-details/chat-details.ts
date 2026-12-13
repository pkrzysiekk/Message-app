import { Component, inject, model, signal } from '@angular/core';
import { Chat } from '../../../core/services/chat/models/chat';
import { MessageService } from '../../../core/services/message/message-service';
import { GroupService } from '../../../core/services/group/group-service';
import { ChatService } from '../../../core/services/chat/chat-service';

@Component({
  selector: 'app-chat-details',
  imports: [],
  templateUrl: './chat-details.html',
  styleUrl: './chat-details.css',
})
export class ChatDetails {
  selectedChat = model<Chat | null>(null);
  closeModal = model<() => void>();
  showDeleteModal = signal<boolean>(false);
  messageService = inject(MessageService);
  chatService = inject(ChatService);
  groupService = inject(GroupService);

  onModalClose() {
    if (!this.closeModal()) return;
    this.closeModal()!();
  }

  onDeleteClick() {
    this.showDeleteModal.set(!this.showDeleteModal());
  }

  removeChat() {
    const chatId = this.selectedChat()?.id!;
    this.chatService.remove(chatId).subscribe({
      next: () => {
        this.messageService.sendChatRemovedEvent(this.groupService.selectedGroup()?.groupId!, chatId);
        this.showDeleteModal.set(false);
        this.onModalClose();
        this.chatService.groupChats.update((list) => list?.filter((c) => c.id !== chatId) ?? null);
        this.chatService.setSelectedChat(null);
      },
    });
  }
}

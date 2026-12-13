import { MessageStatus } from './message-status';
import { MessageType } from './message-type';

export interface Message {
  messageId?: number;
  /** Null when the sender's account was deleted. */
  senderId?: number | null;
  senderName?: string;
  chatId: number;
  content: string;
  sentAt?: string;
  status?: MessageStatus;
  groupId?: number;
  type?: string;
}

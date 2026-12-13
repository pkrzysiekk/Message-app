import { Pipe, PipeTransform } from '@angular/core';
import { environment } from '../../../environments/environment';

export const AVATAR_PLACEHOLDER = 'pic_placeholder.png';

/** URL of a user's avatar; the version in the query string makes long browser caching safe. */
export function avatarUrl(user?: { id: number; avatarVersion?: number | null } | null): string {
  if (!user?.avatarVersion) return AVATAR_PLACEHOLDER;
  return `${environment.apiUrl}/user/${user.id}/avatar?v=${user.avatarVersion}`;
}

@Pipe({ name: 'avatarUrl' })
export class AvatarUrlPipe implements PipeTransform {
  transform(user?: { id: number; avatarVersion?: number | null } | null): string {
    return avatarUrl(user);
  }
}

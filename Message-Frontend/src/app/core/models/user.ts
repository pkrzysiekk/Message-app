export interface User {
  id: number;
  username: string;
  /** Only present for the logged-in user (GET /api/user/me). */
  email?: string;
  lastSeen: string;
  isOnline: boolean;
  /** Null when the user has no avatar; bumps on every change (cache busting). */
  avatarVersion?: number | null;
}

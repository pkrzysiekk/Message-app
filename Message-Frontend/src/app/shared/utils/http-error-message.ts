import { HttpErrorResponse } from '@angular/common/http';

/** Turns any HttpErrorResponse into a message that can be shown to the user. */
export function httpErrorMessage(e: HttpErrorResponse): string {
  if (e.status === 0) return "Can't reach the server. Make sure the backend is running.";

  const body = e.error;
  if (typeof body === 'string' && body.trim()) return body;
  if (body && typeof body === 'object') {
    // Backend exception handler: { error: "..." }
    if (typeof body.error === 'string' && body.error.trim()) return body.error;
    // ASP.NET ProblemDetails / validation errors: { title, errors: { field: [msg] } }
    if (body.errors && typeof body.errors === 'object') {
      const messages = Object.values(body.errors).flat().filter(Boolean);
      if (messages.length) return messages.join(' ');
    }
    if (typeof body.title === 'string' && body.title.trim()) return body.title;
    if (typeof body.message === 'string' && body.message.trim()) return body.message;
  }
  if (e.status >= 500) return `Server error (HTTP ${e.status}). Please try again later.`;
  return `Something went wrong (HTTP ${e.status}).`;
}

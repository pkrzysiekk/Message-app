# 📬 Message-app

**Message-app** is a real-time group messenger for friends, study groups and small teams.
You add friends, create groups, split each group into topic chats, and talk with text and
images. Messages, typing indicators, online status and group changes reach everyone the
moment they happen, without refreshing the page.

![Group chat with an image message](assets/chat.jpg)

## What you can do

- **Chat in real time.** Send text and images (PNG, JPEG, GIF, WebP). Edit or delete your
  messages, and see who is typing.
- **Organise conversations.** Create groups, add chats per topic, and limit a chat to admins
  if it should stay private.
- **Manage roles.** Groups have an owner, admins and members. Admins invite people and manage
  chats. The owner can hand the group over or delete it.
- **Keep up with friends.** Send, accept or decline invitations, search for people and see
  who is online.
- **Use it on any screen.** The layout adapts from a wide desktop to a phone.
- **Never miss a message.** Unread counters on chats and markers on groups show where
  something new arrived.

| Friends and invitations | User profile |
| --- | --- |
| ![Friends list with a pending invitation](assets/friends.jpg) | ![User profile with online status](assets/profile.jpg) |
| **Group settings** | **Creating a group** |
| ![Group members and settings](assets/group-settings.jpg) | ![Create group dialog](assets/create-group.jpg) |
| **Dashboard** | **Login** |
| ![Dashboard](assets/home.jpg) | ![Login page](assets/login.jpg) |

On a phone the app shows one screen at a time: groups, then chats, then the conversation.

![Groups, chats and a conversation on a phone](assets/mobile.jpg)

## Technologies

| Area | Stack |
| --- | --- |
| Backend | ASP.NET Core 10 (C#), Clean Architecture: Domain, Application, Infrastructure, Presentation |
| Real time | SignalR (WebSockets) |
| Database | PostgreSQL 17, Entity Framework Core 10 with migrations |
| Authentication | ASP.NET Core Identity, RS256-signed JWT in an `HttpOnly` cookie |
| Frontend | Angular 21 (standalone components, signals, signal forms), Tailwind CSS 4, Angular Material |
| Deployment | Docker, Docker Compose, nginx (TLS, reverse proxy, security headers) |
| CI | GitHub Actions: backend build, frontend build, Docker images |

Structure:

- `Message-Backend/` – the API. `Message-Backend.Domain` holds entities and business rules,
  `Message-Backend.Application` services and access checks, `Message-Backend.Infrastructure`
  the database, `Message-Backend.Presentation` the controllers and the SignalR hub, and
  `Message-Backend` the start-up project and migrations.
- `Message-Frontend/` – the Angular single-page app.
- `docker-compose.yml` – the whole stack: PostgreSQL, the API and nginx serving the frontend.

## Running with Docker

The only requirement is Docker with Compose.

```bash
docker compose up --build
```

Open **https://localhost:8443** (http://localhost:8080 redirects there). The certificate is
self-signed, so the browser asks you to accept it once. On first start the database is
created and migrated automatically and kept in the `db-data` volume. Register an account
and start chatting.

To stop it, run `docker compose down`. Add `-v` to also delete the data.

Settings such as the database password, ports or your own JWT keys go into a `.env` file next
to `docker-compose.yml`; see [`.env.example`](.env.example). To use a real certificate, mount
a folder with `tls.crt` and `tls.key` at `/etc/nginx/certs` in the `web` service.

> **Demo secrets.** The repository ships with demo secrets so it runs out of the box: the RSA
> key pair for JWTs (`Message-Backend/Message-Backend/RSA/*.pem`), `backendCert.pfx` and the
> database password. They are public, so replace them before any real deployment.

## Running locally (development)

Requirements: .NET SDK 10, Node.js 22 and PostgreSQL.

```bash
# API on https://localhost:5000 (Swagger at /swagger); applies migrations on start-up
dotnet dev-certs https --trust
cd Message-Backend/Message-Backend
dotnet run

# Frontend on http://localhost:4200
cd Message-Frontend
npm install
npm start
```

The connection string is in `Message-Backend/Message-Backend/appsettings.json`
(`ConnectionStrings:MessageDb`).

## Security

- Every group, chat and message request is checked on the server against membership and
  role, and real-time events go only to users who may see them.
- Sessions use short-lived JWTs that refresh while you are active. Login is rate-limited, and
  an account locks for 5 minutes after 5 wrong passwords.
- Uploaded images are checked by size, type and file signature.
- In Docker the API is reachable only through nginx, which terminates TLS and sets a strict
  Content Security Policy.

## Contact

Questions or ideas? Open an issue on GitHub.

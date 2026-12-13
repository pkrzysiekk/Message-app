# 📬 Message-app

[![Languages](https://img.shields.io/badge/C%23-46.6%25-239120)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![Languages](https://img.shields.io/badge/TypeScript-34.5%25-3178C6)](https://www.typescriptlang.org/)
[![Languages](https://img.shields.io/badge/HTML-16.6%25-e34c26)](https://developer.mozilla.org/en-US/docs/Web/HTML)
[![Languages](https://img.shields.io/badge/CSS-1.9%25-264de4)](https://developer.mozilla.org/en-US/docs/Web/CSS)
[![Languages](https://img.shields.io/badge/SCSS-0.4%25-c6538c)](https://sass-lang.com/documentation/)

##  Overview

**Message-app** is a well-crafted instant-messaging application, combining a robust C# backend with a modern frontend based on TypeScript, HTML, CSS, and SCSS.  
The project focuses on security, clear code structure, and an intuitive user experience.

---

##  Key Features

- **Reliable and fast C# backend**  
  The backend is built with performance and scalability in mind, using industry-standard practices.

- **Modern frontend (TypeScript, HTML, CSS, SCSS)**  
  The user interface is responsive, clear, and user-friendly. TypeScript ensures type safety and easier long-term maintenance.

- **Security and privacy**  
  The app follows best practices to ensure user data and conversations are protected.

- **Easy to extend and maintain**  
  The architecture makes it simple to introduce new features and integrate external systems.

---

##  User Interface Examples

Below you can see selected views from the application:

### 1. User Profile Quick View  
![User profile view](assets/image1.png)  
_Viewing a user's profile card, role, and leaving the group._

### 2. Friend Invitation Dialog  
![Invite friends](assets/image2.png)  
_Easily search and invite friends to your groups._

### 3. Create Group Modal  
![Create group modal](assets/image3.png)  
_Creating new group is simple and quick._

### 4. Chat Window  
![Group chat example](assets/image4.png)  
_Elegant chat interface for smooth communication._

### 5. Sending Images in Chat  
![Sending images in chat](assets/image5.png)  
_Share images directly in the chat! A message with a picture attached appears seamlessly alongside text messages for a richer conversation experience._

---

##  Code Structure

- `Message-Backend/` – ASP.NET Core 10 API (Clean Architecture)
  - `Message-Backend.Domain` – entities and business rules (roles, group membership, messages)
  - `Message-Backend.Application` – services, DTOs, access checks
  - `Message-Backend.Infrastructure` – EF Core (PostgreSQL), ASP.NET Identity repositories
  - `Message-Backend.Presentation` – REST controllers and the SignalR hub
  - `Message-Backend` – start-up project, configuration and migrations
- `Message-Frontend/` – Angular 21 single-page app (signals, Tailwind CSS)
- `docker-compose.yml` – the whole stack: PostgreSQL, API and nginx serving the frontend

---

##  Running

### With Docker (recommended)

Requirements: Docker with Compose v2.

```bash
docker compose up --build
```

Open **https://localhost:8443** (http://localhost:8080 redirects there). The certificate is
self-signed, so the browser asks you to accept it once. The database is created and migrated
automatically on first start and kept in the `db-data` volume.

Settings (database password, ports, your own JWT keys) go into a `.env` file next to
`docker-compose.yml` – see [`.env.example`](.env.example). To use a real certificate, mount a
folder with `tls.crt` and `tls.key` at `/etc/nginx/certs` in the `web` service.

### Locally (development)

Requirements: .NET SDK 10, Node.js 22, PostgreSQL.

1. Backend – set the connection string in `Message-Backend/Message-Backend/appsettings.json`
   (`ConnectionStrings:MessageDb`), then:
   ```bash
   dotnet dev-certs https --trust
   cd Message-Backend/Message-Backend
   dotnet run
   ```
   The API listens on https://localhost:5000 and applies migrations on start-up.
   Swagger UI: https://localhost:5000/swagger.
2. Frontend:
   ```bash
   cd Message-Frontend
   npm install
   npm start
   ```
   Open http://localhost:4200.

### Demo secrets

The repository contains **demo** secrets so the project runs out of the box: the RSA key pair
used to sign JWTs (`Message-Backend/Message-Backend/RSA/*.pem`), `backendCert.pfx` and the
database password in `appsettings.json`. They are public – never use them for a real
deployment. Generate your own keys (see `.env.example`) and set `DB_PASSWORD`.

---

##  Security

- Authentication with RS256-signed JWTs stored in an `HttpOnly`, `Secure` cookie; sessions are
  refreshed while the user is active.
- Every group, chat and message request is authorised on the server against the database
  (membership and role), including real-time events – recipients are computed per event.
- Login and registration are rate-limited, and accounts are locked for 5 minutes after
  5 failed passwords.
- Uploaded images are checked by size, type and file signature.
- In Docker the API is not exposed directly; nginx terminates TLS and adds security headers
  (CSP, `X-Frame-Options`, `nosniff`).

---

##  Why Choose Message-app?

- Uses proven technologies: **46.6% C#** (backend), **34.5% TypeScript** (frontend)
- Excellent code readability and modular structure
- High quality – built with care and attention to detail
- The architecture is ready for easy extension and long-term support

---

##  Contact

Have questions or want to contribute?  
Open an Issue or contact directly via GitHub!

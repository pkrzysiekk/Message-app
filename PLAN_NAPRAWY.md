# Plan naprawy – Message-app

Plan powstał na podstawie przeglądu kodu backendu (ASP.NET Core 9 + SignalR + EF Core/PostgreSQL) i frontendu (Angular 21). Problemy są pogrupowane według priorytetu: najpierw bezpieczeństwo, potem poprawność działania, na końcu jakość i utrzymanie. Każdy punkt wskazuje plik, opisuje problem i proponuje poprawkę.

Legenda priorytetów: 🔴 krytyczny · 🟠 wysoki · 🟡 średni · 🟢 niski

---

## Etap 0 – Sekrety w repozytorium 🔴 (zrobić od razu)

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 0.1 | Prywatny klucz RSA do podpisywania JWT jest w repozytorium. Każdy z dostępem do repo może wystawić sobie token dowolnego użytkownika. | `Message-Backend/Message-Backend/RSA/private_key.pem` | Wygenerować nową parę kluczy, usunąć plik z repo (`git rm --cached`), ładować klucz ze zmiennej środowiskowej / user-secrets / pliku poza repo. |
| 0.2 | Certyfikat HTTPS (`.pfx`) w repo, a jego hasło i connection string do bazy w `appsettings.json`. | `Message-Backend/Message-Backend/backendCert.pfx`, `appsettings.json` | Wygenerować nowy certyfikat, zmienić hasło do bazy. W `appsettings.json` zostawić puste wartości, prawdziwe trzymać w `dotnet user-secrets` (dev) i zmiennych środowiskowych (prod). Dodać `appsettings.example.json`. |
| 0.3 | `.gitignore` zawiera `*.pem` i `*.pfx`, ale pliki dodano wcześniej, więc nadal są śledzone. | `.gitignore` | Po `git rm --cached` reguły zaczną działać. Do decyzji: czy wyczyścić historię (`git filter-repo`), co zmienia hashe commitów i wymaga force-pusha. Rotacja kluczy (0.1, 0.2) jest konieczna niezależnie od tego. |
| 0.4 | Śledzone pliki z `bin/Debug` (8 plików `*.deps.json` / `*.runtimeconfig.json`). | `Message-Backend/*/bin/` | `git rm -r --cached Message-Backend/*/bin`. |

---

## Etap 1 – Autoryzacja i kontrola dostępu 🔴

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 1.1 | **`GET api/message/{chatId}/messages` nie ma żadnej polityki autoryzacji.** Każdy zalogowany użytkownik może czytać wiadomości z dowolnego czatu (IDOR). | `Message-Backend.Presentation/Controllers/MessageController.cs:71` | Dodać `[Authorize(Policy = "UserHasRequiredRoleInGroup")]` (handler już czyta `chatId` z trasy) albo jawne sprawdzenie `IsUserInChat`. |
| 1.2 | Zbyt duży `pageSize` – brak górnego limitu, można pobrać całą historię czatu jednym żądaniem. | `Message-Backend.Application/Services/MessageService.cs` (`GetChatMessages`) | `pageSize = Math.Clamp(pageSize, 1, 100)`. |
| 1.3 | Hub `SendMessage` sprawdza członkostwo na podstawie listy `Context.Items["ChatIds"]` zapisanej przy połączeniu. Po usunięciu z grupy lub obniżeniu roli użytkownik **nadal może pisać** i **nadal otrzymuje wiadomości** (pozostaje w grupach SignalR `chat:X` / `group:X`). | `Message-Backend.Presentation/Hubs/ChatHub.cs:173`, `RefreshRoles`, `RefreshConnectionState` | W `SendMessage` sprawdzać uprawnienia w bazie (`IsUserInChat` + rola ≥ `ForRole`). W `RefreshRoles`/`RefreshConnectionState` wywoływać też `Groups.RemoveFromGroupAsync` dla czatów, do których użytkownik stracił dostęp. Po usunięciu użytkownika z grupy usuwać jego połączenia z grup SignalR po stronie serwera (np. mapowanie userId → connectionIds albo osobna grupa `user:{id}`). |
| 1.4 | `SendUserIsTypingEvent` nie sprawdza, czy wywołujący należy do czatu – każdy może wysyłać „pisze…” do dowolnego czatu. | `ChatHub.cs:221` | Dodać `IsUserInChat(chatId, userId)`. |
| 1.5 | Usunięcie czatu (`DELETE api/chat/{chatId}`) wymaga tylko dostępu do czatu – **zwykły Member może usunąć czat**. | `Controllers/ChatController.cs:52` | Wymagać roli Admin/Owner w grupie czatu (nowa polityka lub `CanCreateChatWithProvidedRole` z groupId ustalanym z czatu w bazie). |
| 1.6 | `PUT api/chat` – `groupId` jest brany z body, a nie z czatu w bazie. Admin grupy A może zmodyfikować czat z grupy B, podając `groupId` A i `id` czatu B; może też przenieść czat do innej grupy. | `AuthHandlers/CanCreateChatWithProvidedRoleHandler.cs`, `ChatController.Put` | Przy aktualizacji pobierać czat z bazy, sprawdzać rolę w **jego** grupie i nie pozwalać na zmianę `GroupId`. |
| 1.7 | `UserIsSenderHandler` przekazuje `ChatId` zamiast `GroupId` do `GetUserRoleInGroup` – edycja wiadomości działa przypadkowo albo kończy się 404. | `AuthHandlers/UserIsSenderHandler.cs:39` | Zmienić na `fetchedChat.GroupId`. |
| 1.8 | Eskalacja ról: Admin może nadać rolę Owner (sobie lub innym), usunąć Ownera z grupy albo usunąć całą grupę. | `GroupController` (`AddUserToGroup`, `UpdateUserRole`, `RemoveUserFromGroup`, `Delete`), `Domain/Entities/Group.cs:41` | Reguły w domenie: nie można nadać roli wyższej niż własna, nie można modyfikować/usuwać użytkownika z rolą ≥ własnej, usunięcie grupy tylko przez Ownera. |
| 1.9 | `PUT api/chat/user-chat-info` i `GET user-chat-info/{chatId}` nie sprawdzają dostępu do czatu; `LastMessageId` może wskazywać wiadomość z innego czatu. | `ChatController.cs:88`, `UserChatService.Update` | Sprawdzić, że `message.ChatId == userChat.ChatId`, a użytkownik ma dostęp do czatu. |
| 1.10 | `CanSendRemoveGroup` nie sprawdza, kim jest wywołujący – każdy może rozgłosić „grupa usunięta” dla dowolnego nieistniejącego `groupId`. `SendNewChatRequest` nie sprawdza, czy `chatId` należy do `groupId`. | `Application/Services/MessageAuthorizationService.cs`, `ChatHub.cs` | Docelowo zdarzenia o zmianach (usunięcie grupy/czatu, zmiana roli, dodanie do grupy) emitować **z serwera** po udanej operacji w kontrolerze (`IHubContext<ChatHub, IChatClient>`), a nie na prośbę klienta. Usuwa to całą klasę metod „Send…Event” z huba. |
| 1.11 | Wyciek e-maili: `UserDto` (z adresem e-mail) zwracają `GET api/user/{id}`, wyszukiwarka i lista członków grupy. | `Application/Models/DTOs/UserDto.cs`, `UserController`, `GroupController.GetGroupMembers` | Osobny `PublicUserDto` bez e-maila; pełny DTO tylko w `GET api/user/me`. |
| 1.12 | Klient ustawia `Status` i `Type` wiadomości (`MessageDto` → `ToBo`). Można wysłać wiadomość od razu ze statusem „Deleted” lub z dowolnym MIME. | `Application/Mappers/MessageMapper.cs`, `ChatHub.SendMessage` | Na serwerze wymuszać `Status = Sent`, akceptować tylko listę dozwolonych typów (`text/plain`, `image/png`, `image/jpeg`, `image/gif`, `image/webp`), limitować rozmiar treści. |
| 1.13 | Edycja wiadomości (`PUT api/message/{id}`) jest możliwa także dla wiadomości usuniętych. | `MessageService.Update` | Rzucać `EntityAlreadyDeleted`, gdy `Status == Deleted`. |

---

## Etap 2 – Uwierzytelnianie i konfiguracja 🟠

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 2.1 | JWT bez walidacji issuer/audience (`ValidateIssuer = false`, `ValidateAudience = false`), choć wartości są ustawiane przy wystawianiu tokenu. | `Message-Backend/Program.cs:150` | Włączyć walidację, ustawić `ValidIssuer`/`ValidAudience` z konfiguracji, `ClockSkew` ~1 min. |
| 2.2 | `RsaHelper` czyta `appsettings.json` ręcznie w konstruktorze statycznym, z pominięciem konfiguracji środowiskowej (user-secrets, zmienne środowiskowe). | `Application/Helpers/RsaHelper.cs` | Zastąpić `IOptions<JwtOptions>` + serwis singleton ładujący klucze z konfiguracji. |
| 2.3 | Brak ochrony przed brute-force logowania: `CheckPasswordAsync` nie liczy nieudanych prób, brak rate limitingu. | `Application/Services/AuthService.cs`, `Program.cs` | Użyć `SignInManager.CheckPasswordSignInAsync(..., lockoutOnFailure: true)`, skonfigurować lockout, dodać `AddRateLimiter` na `/api/auth/*`. |
| 2.4 | Wylogowanie usuwa cookie bez tych samych opcji (`Secure`, `SameSite=None`) – część przeglądarek go nie usunie. Brak `Expires` na cookie przy logowaniu. | `Controllers/AuthController.cs` | Wspólne `CookieOptions` dla `Append` i `Delete`; `Expires` zgodny z czasem życia tokenu. |
| 2.5 | `[OnlyAnnonymous]` istnieje, ale nie jest użyty; `AuthController` dziedziczy po `Controller` bez `[ApiController]` (brak automatycznej walidacji modelu). | `Controllers/AuthController.cs`, `ApiRequests/*` | `ControllerBase` + `[ApiController]`, atrybuty walidacji (`[Required]`, `[EmailAddress]`, `[StringLength]`) w requestach. |
| 2.6 | Polityka haseł: 6 znaków, bez innych wymagań. | `Program.cs` | Min. 8–10 znaków lub sprawdzanie popularnych haseł. |
| 2.7 | `EnableDetailedErrors = true` w SignalR także na produkcji; handler wyjątków zwraca `exception.Message` dla błędów 500. | `Program.cs:51`, `Program.cs` (UseExceptionHandler) | Detailed errors tylko w Development; dla 500 zwracać ogólny komunikat i logować szczegóły. Użyć `ProblemDetails`. |
| 2.8 | `MaximumReceiveMessageSize = 5 MB` dla wszystkich wywołań huba; brak limitu rozmiaru avatara. | `Program.cs:52`, `UserService.SetAvatar` | Limit dla avatara (np. 2 MB, tylko obrazy). Rozważyć wysyłanie plików przez REST (upload) zamiast przez hub. |
| 2.9 | **Brak migracji EF w repozytorium**, a aplikacja wywołuje `Database.Migrate()` przy starcie. Po świeżym sklonowaniu baza nie zostanie utworzona. `.gitignore` ignoruje też `MessageContextModelSnapshot.cs`. | `Program.cs:182`, `.gitignore` | Wygenerować i dodać migracje (`dotnet ef migrations add Initial`), usunąć regułę ignorującą snapshot. |
| 2.10 | Zbędne pakiety: `EntityFrameworkCore.Sqlite`, `SqlServer`, `CodeGeneration.Design`; `using SQLitePCL` w `GroupController`. Podwójna rejestracja `IUserService`. | `Message-Backend.csproj`, `Program.cs`, `GroupController.cs` | Usunąć nieużywane zależności i duplikat. |
| 2.11 | CORS i adresy API zaszyte w kodzie (`https://localhost:4200`, `https://localhost/api/...` w każdym serwisie frontendu). | `Program.cs`, `Message-Frontend/src/app/core/services/**` | Originy CORS z konfiguracji; we frontendzie plik `environment.ts` z `apiUrl` / `hubUrl`. |
| 2.12 | nginx: `proxy_ssl_verify off`, przekazywanie `Authorization`, choć token jest w cookie; brak przekierowania dla `listen [::]:443`. | `Message-Backend/Message-Backend/nginx.conf` | Uporządkować konfigurację; rozważyć HTTP między nginx a Kestrel na localhost (bez podwójnego TLS). |

---

## Etap 3 – Błędy funkcjonalne backendu 🟠

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 3.1 | `UserChat.LastMessageId` to `int?`, a `Message.Id` to `long` – niezgodność typów (przepełnienie przy dużej liczbie wiadomości). Brak relacji FK skonfigurowanej jawnie. | `Domain/Entities/UserChat.cs:10`, `MessageContext` | Zmienić na `long?` + migracja. |
| 3.2 | Usunięcie użytkownika z grupy nie usuwa jego rekordów `UserChat`; obniżenie roli nie usuwa `UserChat` czatów, do których stracił dostęp → błędne liczniki nieprzeczytanych. | `GroupService.RemoveUserFromGroup`, `UpdateUserRoleInGroup` | Synchronizować `UserChat` (usuwać nieaktualne), najlepiej w jednej transakcji. |
| 3.3 | `GetNewMessagesCountByChat` zwraca NullReferenceException, gdy brak `UserChat` dla czatu (np. czat utworzony przed dodaniem funkcji). | `UserChatService.GetNewMessagesCountByChat` | Obsłużyć `null` (utworzyć rekord lub zwrócić liczbę wszystkich wiadomości). |
| 3.4 | Po odrzuceniu zaproszenia do znajomych nie da się wysłać nowego – `AreInvited` zwraca `true` także dla statusu `Rejected`. | `FriendsService.cs:25`, `:112` | Pozwolić na ponowne zaproszenie, gdy poprzednie jest `Rejected` (aktualizować istniejący rekord). |
| 3.5 | Usunięcie konta: brak decyzji, co z grupami, których użytkownik jest jedynym Ownerem, oraz z jego wiadomościami (kaskada usuwa historię innych rozmów). | `UserRepository.Delete`, `MessageContext` | Przekazanie własności lub usunięcie pustych grup; wiadomości anonimizować (np. „Usunięty użytkownik”) zamiast kasować. |
| 3.6 | `RemoveMessage` w hubie – brak obsługi `NotFoundException` / `EntityAlreadyDeleted` (wyjątek leci do klienta). `JoinGroup`/`RefreshRoles` zakładają, że `Context.Items["ChatIds"]` nie jest null. | `ChatHub.cs` | Po wdrożeniu 1.3 usunąć `Context.Items["ChatIds"]` całkowicie; obsłużyć wyjątki domenowe w hubie (`HubException`). |
| 3.7 | `GetUserChats` wywołuje `_userService.GetById` tylko po to, żeby rzucić 404; `GetUserChatsInGroup` filtruje w pamięci; `GetUsersInGroup` jest synchroniczne (`ToList`) w metodzie async. | `ChatService.cs`, `GroupService.cs` | Filtrowanie po `groupId` w zapytaniu SQL; `ToListAsync`. |
| 3.8 | `GroupService.GetUserRoleInGroup` ładuje całą grupę z członkami przy każdym sprawdzeniu uprawnień (wielokrotnie na żądanie). | `GroupService.cs` | Zapytanie bezpośrednio do `UserGroups` (`FirstOrDefaultAsync(ug => ug.UserId == ... && ug.GroupId == ...)`). |
| 3.9 | Avatary (bajty) są dołączane do każdego `UserDto` – listy członków i wyszukiwarka zwracają duże odpowiedzi. | `UserMapper`, `UserRepository.GetAll` | Zwracać URL `api/user/{id}/avatar` zamiast treści; dodać cache (`ETag` / `Cache-Control`). |
| 3.10 | Handlery autoryzacji czytają body żądania wielokrotnie, próbując różnych DTO (`RequestBodyHelper`). Kruche i kosztowne. | `Presentation/Helpers/RequestBodyHelper.cs` | Przenieść `groupId`/`chatId` do trasy (`api/group/{groupId}/...`) i używać resource-based authorization (`IAuthorizationService.AuthorizeAsync(User, resource, policy)`) w kontrolerach. |

---

## Etap 4 – Frontend 🟠/🟡

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 4.1 | **Brak guardów na chronionych trasach** (`/app`, `/groups`, `/friends`, `/profile`, `/user`). `isUserAuthenticated` nigdy nie jest ustawiane na `true`, więc `unauthenticatedGuard` zawsze przepuszcza. | `app.routes.ts`, `core/route-guards/unauthenticated-guard.ts`, `core/services/auth/auth.service.ts` | Ustalać stan logowania przez `GET api/user/me` (cookie HttpOnly), dodać `authGuard` na chronione trasy, a `unauthenticatedGuard` oprzeć na tym samym stanie. |
| 4.2 | `startConnection()` rejestruje handlery `connection.on(...)` przy każdym wejściu na stronę grup → **zdublowane powiadomienia, dźwięki i wiadomości** po ponownym wejściu. | `core/services/message/message-service.ts:56`, `features/groups/groups/groups.ts:65` | Rejestrować handlery raz (w konstruktorze) albo `connection.off(...)` w `endConnection`; nie startować, gdy stan ≠ `Disconnected`. |
| 4.3 | Po automatycznym ponownym połączeniu (`withAutomaticReconnect`) brak odświeżenia danych – wiadomości wysłane w czasie przerwy znikają z widoku. | `message-service.ts` | `connection.onreconnected(() => refreshChat/refreshGroups)`; wskaźnik stanu połączenia w UI. |
| 4.4 | Subskrypcje `refreshGroups$` / `refreshChat$` bez `takeUntilDestroyed` → wycieki i wielokrotne wywołania po nawigacji. | `features/groups/groups/groups.ts:73`, `features/group-view/group-view.ts:122` | Dodać `takeUntilDestroyed(this.destroyRef)`. |
| 4.5 | `canModifyMessage` porównuje `message.messageId` z `userId` zamiast `message.senderId` – przycisk usuwania pokazuje się przypadkowo. Status i role porównywane z „magicznymi liczbami”. | `features/chat/chat.ts:253` | `message.senderId == userId`; używać enumów `MessageStatus` / `GroupRole`. |
| 4.6 | `handleUserChatInfoUpdate` wysyła `PUT user-chat-info` przy każdej zmianie listy wiadomości (także przy doczytywaniu starszych i przy usunięciu). | `features/chat/chat.ts` | Wysyłać tylko, gdy zmieni się `messageId` ostatniej wiadomości (`distinctUntilChanged`) i karta jest widoczna; dodać debounce. |
| 4.7 | Błędy `invoke('SendMessage')` i `sendFile` nie są obsługiwane – użytkownik nie wie, że wiadomość nie dotarła. Brak limitu rozmiaru/typu pliku przed wysłaniem; `input` pliku nie jest resetowany (nie da się wysłać tego samego pliku drugi raz). | `message-service.ts`, `features/chat/chat.ts` (`onFileSelected`) | `catch` + komunikat w UI; walidacja `file.size`/`file.type` zgodna z backendem; `input.value = ''`. |
| 4.8 | Paginacja: `onScroll` może wysłać kilka równoległych żądań (brak flagi `loading`) i nie wie, kiedy skończyła się historia. | `features/chat/chat.ts` | Flaga `isLoading` + `hasMore`. |
| 4.9 | Martwy kod: `AuthService.getInvites` (nieistniejący endpoint), `features/groups/group-layoutdd/`, `paginationPage`, `SendMessageRequest` w backendzie, komentarze `TODO`. | różne | Usunąć. |
| 4.10 | Liczne `console.log` (ok. 30) w kodzie produkcyjnym. | różne | Usunąć lub zastąpić serwisem logowania aktywnym tylko w trybie dev. |
| 4.11 | SSR (`@angular/ssr`) jest skonfigurowane, ale serwisy używają `FileReader`, `atob`, `Audio` i SignalR bez sprawdzania platformy. | `message-service.ts`, `audio-service.ts` | `isPlatformBrowser` / `afterNextRender` lub wyłączenie SSR dla tras aplikacji (`RenderMode.Client`). |
| 4.12 | Zbędne zależności: `ng`, `serve` w `dependencies`. | `Message-Frontend/package.json` | Usunąć. |

---

## Etap 5 – Testy, CI i dokumentacja 🟡/🟢

1. **Testy backendu** – dodać projekt `Message-Backend.Tests` (xUnit + `WebApplicationFactory` + Testcontainers/PostgreSQL). Najpierw testy regresji dla Etapu 1: dostęp do wiadomości obcego czatu, usuwanie czatu przez Membera, eskalacja ról, pisanie po usunięciu z grupy.
2. **Testy frontendu** – obecne `*.spec.ts` sprawdzają tylko utworzenie komponentu. Dodać testy dla `MessageService` (dekodowanie, rejestracja handlerów), guardów i `ChatComponent.canModifyMessage`.
3. **CI (GitHub Actions)** – `dotnet build` + `dotnet test`, `npm ci && ng build && ng test`; skanowanie sekretów (np. gitleaks), żeby nie wróciły do repo.
4. **Docker Compose** – PostgreSQL + backend + frontend + nginx, żeby projekt dało się uruchomić jednym poleceniem.
5. **README** – sekcja „Uruchomienie” (wymagania, konfiguracja sekretów, migracje). Poprawić ścieżki w „Code Structure” (`Backend/` → `Message-Backend/`, `Frontend/` → `Message-Frontend/`) i sekcję o bezpieczeństwie, która obecnie nie odpowiada stanowi kodu.

---

## Proponowana kolejność prac

| Krok | Zakres | Szacunek |
|------|--------|----------|
| 1 | Etap 0 (rotacja kluczy, usunięcie sekretów i `bin/`) | 0,5 dnia |
| 2 | 1.1, 1.3, 1.4, 1.5, 1.7, 2.9 – najgroźniejsze luki + brakujące migracje | 1–2 dni |
| 3 | Pozostałe punkty Etapu 1 i 4.1 (guardy) | 2–3 dni |
| 4 | Etap 2 (uwierzytelnianie, konfiguracja) | 1–2 dni |
| 5 | Etap 3 + 4.2–4.8 (błędy funkcjonalne, SignalR po stronie klienta) | 2–3 dni |
| 6 | Etap 5 (testy, CI, Docker, README) – testy regresji najlepiej pisać równolegle z krokami 2–5 | 2–3 dni |

Każdy krok to osobna gałąź i osobny PR, żeby zmiany w autoryzacji dało się przejrzeć i przetestować niezależnie.

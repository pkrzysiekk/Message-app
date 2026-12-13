# Plan naprawy – Message-app

Plan powstał na podstawie przeglądu kodu backendu (ASP.NET Core 10 + SignalR + EF Core/PostgreSQL) i frontendu (Angular 21). Problemy są pogrupowane według priorytetu: najpierw bezpieczeństwo, potem poprawność działania, na końcu jakość i utrzymanie. Każdy punkt wskazuje plik, opisuje problem i proponuje poprawkę.

Legenda priorytetów: 🔴 krytyczny · 🟠 wysoki · 🟡 średni · 🟢 niski · ✅ zrobione

### ✅ Plan wdrożony (13.12.2026, gałąź `naprawa-i-konteneryzacja`)

Wszystkie etapy 0–7 są zaimplementowane. Najważniejsze zmiany:
- **Dostęp:** jeden `AccessService` sprawdza w bazie członkostwo i rolę dla każdej grupy, czatu i wiadomości (koniec z IDOR i z handlerami czytającymi body). Reguły ról są w encji `Group`.
- **SignalR:** odbiorców każdego zdarzenia liczy serwer z bazy (`Clients.Users`). Klient nie wysyła już zdarzeń typu „Send…Event” i nie dołącza do grup. Doszły edycja na żywo, „pisze…” i status online.
- **Model danych:** migracja `PlanFixes` przenosi treść wiadomości do `Message.Content` (dane zachowane). Do tego `SenderId` nullable („Deleted user”), poprawny FK `LastMessageId`, `AvatarVersion` zamiast przesyłania obrazka w JSON, limity nazw, unikalna para znajomych i naprawione daty grup.
- **Auth:** walidacja issuer/audience, odświeżanie sesji, rate limiting i blokada konta po 5 błędnych hasłach, minimalna długość hasła 8 i unikalny e-mail. Publiczne DTO nie zawierają e-maila.
- **Frontend:** adresy z `environment`, statyczny build bez SSR, stronicowanie po `beforeId`, awatary jako adresy URL z cache, usunięte martwe pliki i `console.log`.
- **Docker:** `docker compose up --build` uruchamia Postgresa, API (healthcheck, klucze JWT jako secrets) i nginx z TLS na https://localhost:8443.
- **CI:** `.github/workflows/ci.yml` buduje backend, frontend i obrazy. README ma instrukcje uruchomienia.

Uwaga: po zmianie issuer/audience stare ciasteczka logowania są nieważne, trzeba zalogować się ponownie.

### Stan na 13.12.2026

Zrobione do tej pory:
- Backend przeniesiony na .NET 10, przypięty `Microsoft.Bcl.Cryptography` (podatność w zależności przechodniej).
- Dodana migracja `Initial` i snapshot modelu (punkt 2.9), CORS dopuszcza `http://localhost:4200`, w Development używany jest certyfikat deweloperski .NET.
- Frontend: nowy wygląd całej aplikacji oraz poprawki z Etapu 4 (oznaczone ✅). Dodatkowo: blokada zaproszenia samego siebie (UI i `FriendsService.SendInvite`), poprawne stany relacji na profilu, wyszukiwarka z debounce i bez własnego konta.

Etap 6 zawiera znaleziska z drugiego, dokładniejszego przeglądu backendu. Część z nich potwierdzono na działającej aplikacji (oznaczenie „potwierdzone”). Etap 7 opisuje konteneryzację całej aplikacji.

---

## Etap 0 – Pliki demonstracyjne w repozytorium 🟢

Klucz RSA (`RSA/*.pem`), certyfikat `backendCert.pfx` oraz hasło i connection string w `appsettings.json` są w repozytorium **celowo**: to konfiguracja demonstracyjna, żeby projekt dało się uruchomić bez generowania własnych kluczy. Nie trzeba ich rotować.

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 0.1 | Nie widać od razu, że te sekrety są tylko demonstracyjne. | `README.md` | Dodać w README notkę, że klucze i hasła w repo służą tylko do lokalnego demo, a przy prawdziwym wdrożeniu trzeba je wygenerować na nowo i trzymać poza repo (user-secrets / zmienne środowiskowe). |
| 0.2 | `.gitignore` ma reguły `*.pem` i `*.pfx`, które są sprzeczne z celowym trzymaniem tych plików w repo. | `.gitignore` | Usunąć te reguły albo dodać wyjątki (`!Message-Backend/Message-Backend/RSA/*.pem`, `!Message-Backend/Message-Backend/backendCert.pfx`). |
| 0.3 | Śledzone pliki z `bin/Debug` (8 plików `*.deps.json` / `*.runtimeconfig.json`). | `Message-Backend/*/bin/` | `git rm -r --cached Message-Backend/*/bin`. |

---

## Etap 1 – Autoryzacja i kontrola dostępu 🔴

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 1.1 | **`GET api/message/{chatId}/messages` nie ma żadnej polityki autoryzacji.** Każdy zalogowany użytkownik może czytać wiadomości z dowolnego czatu (IDOR). **Potwierdzone:** konto spoza grupy pobrało wiadomości czatu 1. | `Message-Backend.Presentation/Controllers/MessageController.cs:71` | Dodać `[Authorize(Policy = "UserHasRequiredRoleInGroup")]` (handler już czyta `chatId` z trasy) albo jawne sprawdzenie `IsUserInChat`. |
| 1.2 | Zbyt duży `pageSize` – brak górnego limitu, można pobrać całą historię czatu jednym żądaniem. | `Message-Backend.Application/Services/MessageService.cs` (`GetChatMessages`) | `pageSize = Math.Clamp(pageSize, 1, 100)`. |
| 1.3 | Hub `SendMessage` sprawdza członkostwo na podstawie listy `Context.Items["ChatIds"]` zapisanej przy połączeniu. Po usunięciu z grupy lub obniżeniu roli użytkownik **nadal może pisać** i **nadal otrzymuje wiadomości** (pozostaje w grupach SignalR `chat:X` / `group:X`). | `Message-Backend.Presentation/Hubs/ChatHub.cs:173`, `RefreshRoles`, `RefreshConnectionState` | W `SendMessage` sprawdzać uprawnienia w bazie (`IsUserInChat` + rola ≥ `ForRole`). W `RefreshRoles`/`RefreshConnectionState` wywoływać też `Groups.RemoveFromGroupAsync` dla czatów, do których użytkownik stracił dostęp. Po usunięciu użytkownika z grupy usuwać jego połączenia z grup SignalR po stronie serwera (np. mapowanie userId → connectionIds albo osobna grupa `user:{id}`). |
| 1.4 | `SendUserIsTypingEvent` nie sprawdza, czy wywołujący należy do czatu – każdy może wysyłać „pisze…” do dowolnego czatu. | `ChatHub.cs:221` | Dodać `IsUserInChat(chatId, userId)`. |
| 1.5 | Usunięcie czatu (`DELETE api/chat/{chatId}`) wymaga tylko dostępu do czatu – **zwykły Member może usunąć czat**. | `Controllers/ChatController.cs:52` | Wymagać roli Admin/Owner w grupie czatu (nowa polityka lub `CanCreateChatWithProvidedRole` z groupId ustalanym z czatu w bazie). |
| 1.6 | `PUT api/chat` – `groupId` jest brany z body, a nie z czatu w bazie. Admin grupy A może zmodyfikować czat z grupy B, podając `groupId` A i `id` czatu B; może też przenieść czat do innej grupy. | `AuthHandlers/CanCreateChatWithProvidedRoleHandler.cs`, `ChatController.Put` | Przy aktualizacji pobierać czat z bazy, sprawdzać rolę w **jego** grupie i nie pozwalać na zmianę `GroupId`. |
| 1.7 | `UserIsSenderHandler` przekazuje `ChatId` zamiast `GroupId` do `GetUserRoleInGroup` – edycja wiadomości działa przypadkowo albo kończy się 404. | `AuthHandlers/UserIsSenderHandler.cs:39` | Zmienić na `fetchedChat.GroupId`. |
| 1.8 | Eskalacja ról: Admin może nadać rolę Owner (sobie lub innym), usunąć Ownera z grupy albo usunąć całą grupę. | `GroupController` (`AddUserToGroup`, `UpdateUserRole`, `RemoveUserFromGroup`, `Delete`), `Domain/Entities/Group.cs:41` | Reguły w domenie: nie można nadać roli wyższej niż własna, nie można modyfikować/usuwać użytkownika z rolą ≥ własnej, usunięcie grupy tylko przez Ownera. |
| 1.9 | `PUT api/chat/user-chat-info` i `GET user-chat-info/{chatId}` nie sprawdzają dostępu do czatu; `LastMessageId` może wskazywać wiadomość z innego czatu. | `ChatController.cs:88`, `UserChatService.Update` | Sprawdzić, że `message.ChatId == userChat.ChatId`, a użytkownik ma dostęp do czatu. |
| 1.10 | `CanSendRemoveGroup` nie sprawdza, kim jest wywołujący – każdy może rozgłosić „grupa usunięta” dla dowolnego nieistniejącego `groupId`. `SendNewChatRequest` nie sprawdza, czy `chatId` należy do `groupId`. | `Application/Services/MessageAuthorizationService.cs`, `ChatHub.cs` | Docelowo zdarzenia o zmianach (usunięcie grupy/czatu, zmiana roli, dodanie do grupy) emitować **z serwera** po udanej operacji w kontrolerze (`IHubContext<ChatHub, IChatClient>`), a nie na prośbę klienta. Usuwa to całą klasę metod „Send…Event” z huba. |
| 1.11 | Wyciek e-maili: `UserDto` (z adresem e-mail) zwracają `GET api/user/{id}`, wyszukiwarka i lista członków grupy. **Potwierdzone** dla profilu i wyszukiwarki. | `Application/Models/DTOs/UserDto.cs`, `UserController`, `GroupController.GetGroupMembers` | Osobny `PublicUserDto` bez e-maila; pełny DTO tylko w `GET api/user/me`. |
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
| 2.9 ✅ | **Brak migracji EF w repozytorium**, a aplikacja wywołuje `Database.Migrate()` przy starcie. Po świeżym sklonowaniu baza nie zostanie utworzona. `.gitignore` ignoruje też `MessageContextModelSnapshot.cs`. | `Program.cs:182`, `.gitignore` | Wygenerować i dodać migracje (`dotnet ef migrations add Initial`), usunąć regułę ignorującą snapshot. |
| 2.10 | Zbędne pakiety: `EntityFrameworkCore.Sqlite`, `SqlServer`, `CodeGeneration.Design`; `using SQLitePCL` w `GroupController`. Podwójna rejestracja `IUserService`. | `Message-Backend.csproj`, `Program.cs`, `GroupController.cs` | Usunąć nieużywane zależności i duplikat. |
| 2.11 | CORS i adresy API zaszyte w kodzie (`https://localhost:4200`, `https://localhost/api/...` w każdym serwisie frontendu). | `Program.cs`, `Message-Frontend/src/app/core/services/**` | Originy CORS z konfiguracji; we frontendzie plik `environment.ts` z `apiUrl` / `hubUrl`. |
| 2.12 | nginx: `proxy_ssl_verify off`, przekazywanie `Authorization`, choć token jest w cookie; brak przekierowania dla `listen [::]:443`. | `Message-Backend/Message-Backend/nginx.conf` | Uporządkować konfigurację; rozważyć HTTP między nginx a Kestrel na localhost (bez podwójnego TLS). |

---

## Etap 3 – Błędy funkcjonalne backendu 🟠

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 3.1 | `UserChat.LastMessageId` to `int?`, a `Message.Id` to `long` – niezgodność typów (przepełnienie przy dużej liczbie wiadomości). Brak relacji FK skonfigurowanej jawnie: nawigacja `UserChat.Message` utworzyła w bazie osobną kolumnę cieniową `MessageId` (widać `IX_UserChats_MessageId` w migracji), która nigdy nie jest wypełniana, a `LastMessageId` nie ma klucza obcego. | `Domain/Entities/UserChat.cs:10`, `MessageContext` | Zmienić na `long?`, skonfigurować `HasOne(uc => uc.Message).WithMany().HasForeignKey(uc => uc.LastMessageId).OnDelete(DeleteBehavior.SetNull)` + migracja usuwająca kolumnę `MessageId`. |
| 3.2 | Usunięcie użytkownika z grupy nie usuwa jego rekordów `UserChat`; obniżenie roli nie usuwa `UserChat` czatów, do których stracił dostęp → błędne liczniki nieprzeczytanych. | `GroupService.RemoveUserFromGroup`, `UpdateUserRoleInGroup` | Synchronizować `UserChat` (usuwać nieaktualne), najlepiej w jednej transakcji. |
| 3.3 | `GetNewMessagesCountByChat` zwraca NullReferenceException, gdy brak `UserChat` dla czatu (np. czat utworzony przed dodaniem funkcji). | `UserChatService.GetNewMessagesCountByChat` | Obsłużyć `null` (utworzyć rekord lub zwrócić liczbę wszystkich wiadomości). |
| 3.4 | Po odrzuceniu zaproszenia do znajomych nie da się wysłać nowego – `AreInvited` zwraca `true` także dla statusu `Rejected`. | `FriendsService.cs:25`, `:112` | Pozwolić na ponowne zaproszenie, gdy poprzednie jest `Rejected` (aktualizować istniejący rekord). |
| 3.5 | Usunięcie konta: brak decyzji, co z grupami, których użytkownik jest jedynym Ownerem, oraz z jego wiadomościami (kaskada usuwa historię innych rozmów). | `UserRepository.Delete`, `MessageContext` | Przekazanie własności lub usunięcie pustych grup; wiadomości anonimizować (np. „Usunięty użytkownik”) zamiast kasować. |
| 3.6 | `RemoveMessage` w hubie – brak obsługi `NotFoundException` / `EntityAlreadyDeleted` (wyjątek leci do klienta). `JoinGroup`/`RefreshRoles` zakładają, że `Context.Items["ChatIds"]` nie jest null. | `ChatHub.cs` | Po wdrożeniu 1.3 usunąć `Context.Items["ChatIds"]` całkowicie; obsłużyć wyjątki domenowe w hubie (`HubException`). |
| 3.7 | `GetUserChats` wywołuje `_userService.GetById` tylko po to, żeby rzucić 404; `GetUserChatsInGroup` filtruje w pamięci; `GetUsersInGroup` jest synchroniczne (`ToList`) w metodzie async. | `ChatService.cs`, `GroupService.cs` | Filtrowanie po `groupId` w zapytaniu SQL; `ToListAsync`. |
| 3.8 | `GroupService.GetUserRoleInGroup` ładuje całą grupę z członkami przy każdym sprawdzeniu uprawnień (wielokrotnie na żądanie). | `GroupService.cs` | Zapytanie bezpośrednio do `UserGroups` (`FirstOrDefaultAsync(ug => ug.UserId == ... && ug.GroupId == ...)`). |
| 3.9 | Avatary (bajty) są dołączane do każdego `UserDto` – listy członków i wyszukiwarka zwracają duże odpowiedzi. **Potwierdzone:** `GET api/user/2` ma ok. 640 KB (base64 avatara); wyszukiwarka zwraca do 8 takich obiektów naraz. | `UserMapper`, `UserRepository.GetAll` | Zwracać URL `api/user/{id}/avatar` zamiast treści; dodać cache (`ETag` / `Cache-Control`). |
| 3.10 | Handlery autoryzacji czytają body żądania wielokrotnie, próbując różnych DTO (`RequestBodyHelper`). Kruche i kosztowne. | `Presentation/Helpers/RequestBodyHelper.cs` | Przenieść `groupId`/`chatId` do trasy (`api/group/{groupId}/...`) i używać resource-based authorization (`IAuthorizationService.AuthorizeAsync(User, resource, policy)`) w kontrolerach. |

---

## Etap 4 – Frontend 🟠/🟡

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 4.1 ✅ | **Brak guardów na chronionych trasach** (`/app`, `/groups`, `/friends`, `/profile`, `/user`). `isUserAuthenticated` nigdy nie jest ustawiane na `true`, więc `unauthenticatedGuard` zawsze przepuszcza. | `app.routes.ts`, `core/route-guards/unauthenticated-guard.ts`, `core/services/auth/auth.service.ts` | Ustalać stan logowania przez `GET api/user/me` (cookie HttpOnly), dodać `authGuard` na chronione trasy, a `unauthenticatedGuard` oprzeć na tym samym stanie. |
| 4.2 ✅ | `startConnection()` rejestruje handlery `connection.on(...)` przy każdym wejściu na stronę grup → **zdublowane powiadomienia, dźwięki i wiadomości** po ponownym wejściu. | `core/services/message/message-service.ts:56`, `features/groups/groups/groups.ts:65` | Rejestrować handlery raz (w konstruktorze) albo `connection.off(...)` w `endConnection`; nie startować, gdy stan ≠ `Disconnected`. |
| 4.3 | Po automatycznym ponownym połączeniu (`withAutomaticReconnect`) brak odświeżenia danych – wiadomości wysłane w czasie przerwy znikają z widoku. | `message-service.ts` | `connection.onreconnected(() => refreshChat/refreshGroups)`; wskaźnik stanu połączenia w UI. |
| 4.4 ✅ | Subskrypcje `refreshGroups$` / `refreshChat$` bez `takeUntilDestroyed` → wycieki i wielokrotne wywołania po nawigacji. | `features/groups/groups/groups.ts:73`, `features/group-view/group-view.ts:122` | Dodać `takeUntilDestroyed(this.destroyRef)`. |
| 4.5 ✅ | `canModifyMessage` porównuje `message.messageId` z `userId` zamiast `message.senderId` – przycisk usuwania pokazuje się przypadkowo. Status i role porównywane z „magicznymi liczbami”. | `features/chat/chat.ts:253` | `message.senderId == userId`; używać enumów `MessageStatus` / `GroupRole`. |
| 4.6 ✅ | `handleUserChatInfoUpdate` wysyła `PUT user-chat-info` przy każdej zmianie listy wiadomości (także przy doczytywaniu starszych i przy usunięciu). | `features/chat/chat.ts` | Wysyłać tylko, gdy zmieni się `messageId` ostatniej wiadomości (`distinctUntilChanged`) i karta jest widoczna; dodać debounce. |
| 4.7 ✅ | Błędy `invoke('SendMessage')` i `sendFile` nie są obsługiwane – użytkownik nie wie, że wiadomość nie dotarła. Brak limitu rozmiaru/typu pliku przed wysłaniem; `input` pliku nie jest resetowany (nie da się wysłać tego samego pliku drugi raz). | `message-service.ts`, `features/chat/chat.ts` (`onFileSelected`) | `catch` + komunikat w UI; walidacja `file.size`/`file.type` zgodna z backendem; `input.value = ''`. |
| 4.8 ✅ | Paginacja: `onScroll` może wysłać kilka równoległych żądań (brak flagi `loading`) i nie wie, kiedy skończyła się historia. | `features/chat/chat.ts` | Flaga `isLoading` + `hasMore`. |
| 4.9 | Martwy kod: ~~`AuthService.getInvites`~~ ✅ (nieistniejący endpoint), `features/groups/group-layoutdd/`, `paginationPage`, `SendMessageRequest` w backendzie, komentarze `TODO`. | różne | Usunąć. |
| 4.10 | Liczne `console.log` (ok. 30) w kodzie produkcyjnym. | różne | Usunąć lub zastąpić serwisem logowania aktywnym tylko w trybie dev. |
| 4.11 | SSR (`@angular/ssr`) jest skonfigurowane, ale serwisy używają `FileReader`, `atob`, `Audio` i SignalR bez sprawdzania platformy. | `message-service.ts`, `audio-service.ts` | `isPlatformBrowser` / `afterNextRender` lub wyłączenie SSR dla tras aplikacji (`RenderMode.Client`). |
| 4.12 | Zbędne zależności: `ng`, `serve` w `dependencies`. | `Message-Frontend/package.json` | Usunąć. |

---

## Etap 5 – CI i dokumentacja 🟡/🟢

Testy automatyczne są świadomie poza zakresem planu.

1. **CI (GitHub Actions)** – `dotnet build`, `npm ci && ng build`.
2. **Docker Compose** – opisane szczegółowo w Etapie 7. CI powinno budować także obrazy Dockera (`docker compose build`).
3. **README** – sekcja „Uruchomienie” (wymagania, konfiguracja sekretów, migracje). Poprawić ścieżki w „Code Structure” (`Backend/` → `Message-Backend/`, `Frontend/` → `Message-Frontend/`) i sekcję o bezpieczeństwie, która obecnie nie odpowiada stanowi kodu.

---

## Etap 6 – Backend: dodatkowe znaleziska 🟠/🟡

Drugi przegląd całego backendu (kontrolery, hub, handlery autoryzacji, serwisy, model EF, migracja). Punkty, które pokrywają się z Etapami 1–3, są tam uzupełnione; poniżej tylko nowe.

### 6A. Błędy działania

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 6.1 | 🔴 **Zwykły członek nie może opuścić grupy.** `DELETE api/group/{userId}/remove` wymaga polityki `RequireAdminRoleInGroup`, więc Member usuwający samego siebie dostaje 403 (hub w `CanDeleteMember` przewiduje `userId == userIdToRemove`, REST już nie). Ostatni Owner może za to wyjść i grupa zostaje bez właściciela. | `Controllers/GroupController.cs` (`RemoveUserFromGroup`), `Domain/Entities/Group.cs` | Osobny endpoint `DELETE api/group/{groupId}/leave` dla samego siebie. W domenie: ostatni Owner nie może wyjść bez przekazania własności (albo wyjście = usunięcie grupy, jeśli jest jedynym członkiem). |
| 6.2 | 🟠 **`messageSince` bez strefy czasowej → 500.** `GET api/message/1/messages?messageSince=2027-01-01T00:00:00` zwraca błąd Npgsql „Cannot write DateTime with Kind=Unspecified…” (**potwierdzone**). Frontend wysyła datę z `Z`, więc działa przypadkiem. | `Controllers/MessageController.cs` (`GetMessages`), `MessageService.GetChatMessages` | Kursor po `messageId` (`?before=123`) zamiast po dacie – rozwiązuje też 6.3. Jeśli data zostaje: `DateTimeOffset` i `.UtcDateTime`. Globalnie: konwerter JSON / model binder wymuszający UTC. |
| 6.3 | 🟡 Paginacja `SentAt < lastSentAt` gubi wiadomości z identycznym znacznikiem czasu (np. kilka plików wysłanych naraz). | `MessageService.GetChatMessages` | Paginacja kluczem `(SentAt, Id)` albo samym `Id` (rosnące `bigint`). |
| 6.4 | 🟠 **Osierocone treści wiadomości.** Klucz obcy biegnie `Message.MessageContentId → MessageContent` z kaskadą od treści do wiadomości. Usunięcie czatu, grupy lub użytkownika kasuje wiadomości (kaskada), ale rekordy `MessageContent` z bajtami zostają na zawsze. | `Infrastructure/Data/MessageContext.cs`, `Domain/Entities/Message*.cs` | Odwrócić relację (`MessageContent.MessageId` z `OnDelete(Cascade)`) albo trzymać treść jako kolumnę/encję owned w `Message`. Migracja + jednorazowe usunięcie sierot. |
| 6.5 | 🟠 **Status online i „ostatnio widziany” nigdy się nie zmieniają.** Wywołania `ChangeOnlineStatus` w `OnConnectedAsync`/`OnDisconnectedAsync` są zakomentowane; API zwraca każdemu `isOnline: false` i `lastSeen: 0001-01-01` (**potwierdzone**). UI pokazuje wszystkich jako offline. | `Hubs/ChatHub.cs`, `UserService.ChangeOnlineStatus` | Licznik połączeń na użytkownika (kilka kart = kilka połączeń; `ConcurrentDictionary<int,int>` w singletonie albo Redis przy kilku instancjach). Online przy pierwszym połączeniu, offline + `LastSeen = UtcNow` przy ostatnim rozłączeniu; zdarzenie do znajomych/grup. Do czasu wdrożenia ukryć status w UI. |
| 6.6 | 🟠 **`PUT api/group` i `POST api/group` nadpisują dane z body.** `Repository.Update` robi `SetValues` z całego DTO – `CreatedAt` i `Type` wracają do wartości domyślnych, jeśli klient ich nie wyśle. Przy tworzeniu `CreatedAt` też pochodzi od klienta (frontend go nie wysyła, więc grupy mają datę `0001-01-01`/`-infinity`). | `GroupController.Post/Put`, `GroupService.CreateGroup`, `Repository.Update` | Serwer ustawia `CreatedAt = DateTime.UtcNow`. Aktualizacja przez osobny request (`RenameGroupRequest { Name }`) i zmianę tylko wybranych pól. Ta sama zasada dla czatu (1.6). |
| 6.7 | 🟡 Sesja wygasa po 60 minutach bez odświeżenia: cookie jest sesyjne, token 60 min, brak odnawiania. Po godzinie każde żądanie dostaje 401 (frontend wyloguje w trakcie pisania), a otwarte połączenie SignalR dalej działa ze starym tokenem. | `AuthController.LogIn`, `Program.cs` | Odnawianie tokenu (middleware wystawiające nowe cookie, gdy zostało < 15 min, albo refresh token). W `MapHub` ustawić `options.CloseOnAuthenticationExpiration = true`. |
| 6.8 | 🟡 Liczniki nieprzeczytanych liczą też własne wiadomości użytkownika (np. wysłane z innej karty/urządzenia) i wiadomości usunięte. | `GroupService.GroupHasNewMessages`, `UserChatService.GetUserNewChatMessageCount`, `MessageService.GetNewMessagesCountByChat` | Filtr `m.SenderId != userId && m.Status != Deleted`. |
| 6.9 | 🟡 Deweloperski endpoint `GET api/chat/user-chats` („For Development Only”) zwraca 500 (**potwierdzone**): `SameUserHandler` wywołuje `GetRouteValue("userId").ToString()` na `null`. | `ChatController.GetAllUserChats`, `AuthHandlers/SameUserHandler.cs` | Usunąć endpoint; w handlerze obsłużyć brak `userId` (`Fail`, bez wyjątku). |
| 6.10 | 🟡 Handlery autoryzacji parsują `messageId` przez `Int32.Parse`, choć `Message.Id` to `long` – od ~2,1 mld wiadomości każde żądanie kończy się 500; brak `TryParse` daje 500 przy złym id zamiast 400. | `CanReadMessageHandler`, `UserIsSenderHandler`, `UserCanDeleteMessageHandler` | `long.TryParse` + `context.Fail()`. Docelowo resource-based authorization (3.10). |

### 6B. Bezpieczeństwo i walidacja

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 6.11 | 🟠 Admin może dodać do grupy **dowolnego** użytkownika po samym id, bez jego zgody i bez relacji znajomości (UI pokazuje tylko znajomych, ale API tego nie wymaga). | `GroupController.AddUserToGroup` | Zaproszenia do grupy z akceptacją albo co najmniej wymóg znajomości z zapraszającym. |
| 6.12 | 🟡 `GET api/chat/group/{groupId}` zwraca wszystkie czaty grupy, także te dostępne tylko dla Admin/Owner – Member widzi ich nazwy. | `ChatController.GetAllGroupChats` | Zwracać `GetUserChatsInGroup` albo filtrować po roli. |
| 6.13 | 🟡 `POST api/message` dubluje `SendMessage` z huba: nie rozsyła wiadomości do odbiorców, przyjmuje `Status`/`Type` od klienta i zwraca encję `Message` zamiast DTO. | `MessageController.Post` | Usunąć albo przepiąć na ten sam serwis + `IHubContext` (jedna ścieżka wysyłania). |
| 6.14 | 🟡 Brak walidacji długości i pustości: nazwa grupy/czatu może być pusta lub mieć tysiące znaków, treść wiadomości tekstowej nie ma limitu, kolumny są typu `text`. | `GroupDto`, `ChatDto`, `MessageDto`, `MessageContext` | `[Required]`, `[StringLength]` w DTO, `HasMaxLength` w modelu, limit znaków wiadomości (np. 4000) sprawdzany w hubie. |
| 6.15 | 🟡 Kilka kont może mieć ten sam e-mail (`RequireUniqueEmail` nie jest ustawione). | `Program.cs` (`AddIdentityCore`) | `options.User.RequireUniqueEmail = true` (po sprawdzeniu istniejących duplikatów). |
| 6.16 | 🟡 `UserManagerException` mapuje się na **403** – rejestracja zajętej nazwy, słabe hasło czy złe stare hasło zwracają „Forbidden”. | `Program.cs` (exception handler), `UserRepository` | Błędy walidacji Identity → 400, `DuplicateUserName`/`DuplicateEmail` → 409; 403 zostawić dla braku uprawnień. |
| 6.17 | 🟡 Brak unikalnego indeksu na parze znajomych – równoległe zaproszenia (A→B i B→A albo podwójne kliknięcie) tworzą duplikaty, a `FirstOrDefault` zwraca losowy rekord. | `MessageContext`, `FriendsService.SendInvite` | Unikalny indeks na `(LEAST(UserId,FriendId), GREATEST(UserId,FriendId))` (indeks wyrażeniowy w migracji) albo sprawdzenie w transakcji `Serializable`. |

### 6C. Porządki i wydajność

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 6.18 | 🟢 Kolumna `User.AvatarId` (NOT NULL) jest nieużywana – relacja idzie przez `Avatar.UserId`. | `Domain/Entities/User.cs` | Usunąć + migracja. |
| 6.19 | 🟢 N+1: `GetUsersFromFriends` pobiera każdego znajomego osobnym zapytaniem (a wcześniej już ładuje `User`/`Friend` przez `Include`). | `FriendsService.GetUsersFromFriends` | Jedno zapytanie z projekcją na drugą stronę relacji. |
| 6.20 | 🟢 Wyszukiwarka zwraca też wywołującego i szuka tylko po prefiksie, bez stronicowania. | `UserService.SearchForUsers` | Wykluczyć `userId` wywołującego; rozważyć `ILIKE '%term%'` z indeksem trigramowym. |
| 6.21 | 🟢 Drobny martwy kod: `IChatClient.SendUserIsTypingEvent` (metoda klienta, której frontend nie obsługuje), nieużywany enum `MessageType`, zakomentowany kod w `UserService`, puste `catch (Exception e)` w `MessageAuthorizationService`, zdublowane `using System.Security.Claims` w `ChatHub`. | różne | Usunąć; puste `catch` zawęzić do `NotFoundException`. |

---

## Proponowana kolejność prac

| Krok | Zakres | Szacunek |
|------|--------|----------|
| 1 | Etap 0 (notka w README, `.gitignore`, usunięcie `bin/`) | 1 godz. |
| 2 | 1.1, 1.3, 1.4, 1.5, 1.7, 6.1 – najgroźniejsze luki i brak możliwości opuszczenia grupy | 1–2 dni |
| 3 | Pozostałe punkty Etapu 1 oraz 6.11–6.17 (walidacja, e-maile, kody błędów) | 2–3 dni |
| 4 | Etap 2 (uwierzytelnianie, konfiguracja) + 6.7 (odnawianie sesji) | 1–2 dni |
| 5 | Etap 3 + 6.2–6.6, 6.8 (model danych, migracje, paginacja, status online) | 2–3 dni |
| 6 | Pozostałe punkty Etapu 4 (4.3, 4.9–4.12) i 6C (porządki) | 1 dzień |
| 7 | Etap 7 (Docker) – wymaga wcześniej 2.2 i 2.11 | 1–2 dni |
| 8 | Etap 5 (CI z budowaniem obrazów, README) | 1 dzień |

Każdy krok to osobna gałąź i osobny PR, żeby zmiany w autoryzacji dało się przejrzeć i przetestować niezależnie.

---

## Etap 7 – Konteneryzacja całej aplikacji (backend + frontend + baza) 🟡

Cel: `docker compose up --build` uruchamia całą aplikację pod jednym adresem, bez instalowania .NET, Node i PostgreSQL oraz bez ręcznych migracji i certyfikatów dla backendu.

### 7.1 Docelowy układ

```
przeglądarka ──https://localhost──▶ web (nginx, port 443/80)
                                     ├─ /           → statyczny build Angulara
                                     ├─ /api/*      → api:8080
                                     └─ /ChatHub    → api:8080 (WebSocket)
api (ASP.NET Core 10, HTTP :8080, tylko w sieci Dockera) ──▶ db (PostgreSQL 17, wolumen)
```

Dlaczego jeden adres (reverse proxy) zamiast osobnych portów:
- frontend i API mają to samo pochodzenie, więc znika CORS, a cookie z tokenem może mieć `SameSite=Lax`/`Strict` zamiast `None`;
- TLS kończy się na nginx – backend nie potrzebuje `backendCert.pfx` ani zaufanego certyfikatu deweloperskiego;
- na zewnątrz wystawiony jest tylko port nginx; API i baza są dostępne wyłącznie w sieci Dockera.

### 7.2 Zmiany w kodzie wymagane przed konteneryzacją

| # | Problem | Plik | Naprawa |
|---|---------|------|---------|
| 7.2.1 | Adres `https://localhost:5000` jest wpisany na sztywno w 7 plikach frontendu. | `core/services/**` (auth, chat, friends, group, message, user), `features/user/search/search.ts` | Plik `src/environments/environment.ts` z `apiUrl: '/api'` i `hubUrl: '/ChatHub'` (względne – działają za proxy); `environment.development.ts` z `https://localhost:5000/...` dla `ng serve`. Alternatywnie proxy dev-servera (`proxy.conf.json`), wtedy wszędzie adresy względne. |
| 7.2.2 | Bazowy `appsettings.json` wymusza Kestrel na `https://127.0.0.1:5000` z plikiem `.pfx`. Jawna konfiguracja Kestrel ma pierwszeństwo przed `ASPNETCORE_URLS`/`ASPNETCORE_HTTP_PORTS`, więc w kontenerze backend nasłuchiwałby tylko na loopbacku. | `appsettings.json`, `appsettings.Development.json` | Przenieść sekcję `Kestrel` do `appsettings.Development.json` (lokalne uruchomienie bez Dockera); w kontenerze `ASPNETCORE_HTTP_PORTS=8080`. |
| 7.2.3 | Za proxy backend nie wie, że klient łączy się przez HTTPS (`UseHttpsRedirection` robiłby pętlę przekierowań, a `Request.IsHttps` jest fałszywe). | `Program.cs` | `app.UseForwardedHeaders()` z `ForwardedHeaders.XForwardedFor | XForwardedProto` (zaufana sieć Dockera); `UseHttpsRedirection` tylko poza kontenerem. |
| 7.2.4 | `RsaHelper` czyta `appsettings.json` i klucze ręcznie z `Directory.GetCurrentDirectory()` – zmienne środowiskowe go nie dotyczą. Pliki `RSA/*.pem` nie są kopiowane przy `dotnet publish` (w `.csproj` jest tylko `<Folder Include="RSA\" />`). | `Application/Helpers/RsaHelper.cs`, `Message-Backend.csproj` | Najpierw punkt 2.2 (`IOptions<JwtOptions>`). Klucze montować jako sekrety Dockera (`/run/secrets/jwt_private.pem`) i wskazywać ścieżką przez `Jwt__PrivateKeyLocation`. Do czasu zmiany: `<None Update="RSA\*.pem" CopyToPublishDirectory="PreserveNewest" />`. |
| 7.2.5 | Connection string wskazuje `Host=localhost`. | `appsettings.json` | W kontenerze nadpisać zmienną `ConnectionStrings__MessageDb=Host=db;Port=5432;Database=MessageAppDb;Username=...;Password=...`. |
| 7.2.6 | Brak endpointu zdrowia – Compose nie ma jak sprawdzić, czy backend wstał (migracje, połączenie z bazą). | `Program.cs` | `builder.Services.AddHealthChecks().AddDbContextCheck<MessageContext>()` (pakiet `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore`) i `app.MapHealthChecks("/health")`. |
| 7.2.7 | SSR (`outputMode: "server"`) nie ma sensu w tej aplikacji: wszystkie strony są za logowaniem, a guardy i tak decydują w przeglądarce. Serwer SSR to dodatkowy kontener Node. | `angular.json`, `app.config.server.ts`, `src/server.ts` | Przełączyć na `outputMode: "static"` (lub usunąć SSR) – frontend staje się zbiorem plików serwowanych przez nginx. Rozwiązuje też 4.11. |
| 7.2.8 | Cookie `token` ma `SameSite=None` (wymagane tylko przy różnych pochodzeniach). | `AuthController` | Po przejściu na jedno pochodzenie: `SameSite=Lax`, `Secure=true`; wspólne `CookieOptions` z punktem 2.4. |
| 7.2.9 | `Database.Migrate()` przy starcie jest w porządku dla jednej instancji, ale przy kilku replikach migracje uruchomią się równolegle. | `Program.cs` | Na demo zostawić (z `EnableRetryOnFailure` czeka na bazę). Docelowo: `dotnet ef migrations bundle` jako jednorazowa usługa `migrate` w Compose, a API startuje po jej zakończeniu. |
| 7.2.10 | Stary `Message-Backend/Message-Backend/nginx.conf` (punkt 2.12) nie pasuje do nowego układu. | `nginx.conf` | Usunąć; konfiguracja nginx trafia do obrazu frontendu (7.4). |

### 7.3 Obraz backendu – `Message-Backend/Dockerfile`

Build wieloetapowy: SDK do budowania, lekki runtime do uruchomienia, użytkownik bez uprawnień roota (domyślny w obrazach .NET 8+).

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# najpierw same projekty – cache warstwy z restore
COPY Message-Backend.sln ./
COPY Message-Backend/Message-Backend.csproj Message-Backend/
COPY Message-Backend.Application/*.csproj Message-Backend.Application/
COPY Message-Backend.Domain/*.csproj Message-Backend.Domain/
COPY Message-Backend.Infrastructure/*.csproj Message-Backend.Infrastructure/
COPY Message-Backend.Presentation/*.csproj Message-Backend.Presentation/
RUN dotnet restore Message-Backend/Message-Backend.csproj
COPY . .
RUN dotnet publish Message-Backend/Message-Backend.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Message-Backend.dll"]
```

`Message-Backend/.dockerignore`: `**/bin`, `**/obj`, `**/*.user`, `backendCert.pfx`.

### 7.4 Obraz frontendu – `Message-Frontend/Dockerfile` + `nginx.conf`

```dockerfile
FROM node:22-alpine AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npx ng build --configuration production

FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist/Message-Frontend/browser /usr/share/nginx/html
```

Najważniejsze elementy `nginx.conf`:
- `try_files $uri $uri/ /index.html;` – odświeżenie strony na `/groups/groups` nie kończy się 404;
- `location /api/ { proxy_pass http://api:8080; }` z nagłówkami `X-Forwarded-For` / `X-Forwarded-Proto`;
- `location /ChatHub { proxy_pass http://api:8080; proxy_http_version 1.1; proxy_set_header Upgrade $http_upgrade; proxy_set_header Connection "upgrade"; proxy_read_timeout 1h; }` – bez tego SignalR spada do long pollingu;
- `client_max_body_size 6m;` – zgodnie z limitem avatara i wiadomości (2.8);
- długi cache dla plików z hashem (`*.js`, `*.css`), `no-cache` dla `index.html`;
- nagłówki bezpieczeństwa: `X-Content-Type-Options`, `Referrer-Policy`, `Content-Security-Policy` (z `img-src 'self' data:`, bo obrazki są data-URL).

HTTPS: certyfikat montowany do `/etc/nginx/certs` (lokalnie np. z `mkcert localhost` albo `dotnet dev-certs https --export-path ... --format Pem`). Dla samego `localhost` przeglądarki akceptują też cookie `Secure` po HTTP, więc wariant bez TLS (port 8080) wystarczy do szybkiego demo.

`Message-Frontend/.dockerignore`: `node_modules`, `dist`, `.angular`.

### 7.5 `docker-compose.yml` w katalogu głównym

```yaml
services:
  db:
    image: postgres:17-alpine
    environment:
      POSTGRES_DB: MessageAppDb
      POSTGRES_USER: ${DB_USER}
      POSTGRES_PASSWORD: ${DB_PASSWORD}
    volumes: [pgdata:/var/lib/postgresql/data]
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ${DB_USER} -d MessageAppDb"]
      interval: 5s
      retries: 10

  api:
    build: ./Message-Backend
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ConnectionStrings__MessageDb: Host=db;Port=5432;Database=MessageAppDb;Username=${DB_USER};Password=${DB_PASSWORD}
      Jwt__PrivateKeyLocation: /run/secrets/jwt_private
      Jwt__PublicKeyLocation: /run/secrets/jwt_public
    secrets: [jwt_private, jwt_public]
    depends_on:
      db: { condition: service_healthy }
    healthcheck:
      test: ["CMD", "curl", "-fs", "http://localhost:8080/health"]
      interval: 10s

  web:
    build: ./Message-Frontend
    ports: ["443:443", "80:80"]
    volumes: [./certs:/etc/nginx/certs:ro]
    depends_on:
      api: { condition: service_healthy }

volumes:
  pgdata:

secrets:
  jwt_private: { file: ./Message-Backend/Message-Backend/RSA/private_key.pem }
  jwt_public:  { file: ./Message-Backend/Message-Backend/RSA/public_key.pem }
```

Obraz `aspnet:10.0` nie zawiera `curl` – w etapie końcowym Dockerfile backendu trzeba go doinstalować (`apt-get install -y --no-install-recommends curl`) albo zastąpić healthcheck małym poleceniem w samej aplikacji (np. `dotnet Message-Backend.dll --health`).

Do tego `.env.example` z `DB_USER` / `DB_PASSWORD` (prawdziwy `.env` w `.gitignore`). Klucze demonstracyjne z repo (Etap 0) mogą zostać domyślnym źródłem sekretów.

### 7.6 Praca lokalna i CI

| # | Zadanie | Szczegóły |
|---|---------|-----------|
| 7.6.1 | Tryb deweloperski bez przebudowywania obrazów | `docker compose up db` – sama baza w kontenerze, backend przez `dotnet run`, frontend przez `ng serve`. Opisać w README. |
| 7.6.2 | Budowanie obrazów w CI | Krok `docker compose build` w GitHub Actions (Etap 5); opcjonalnie publikacja do GHCR z tagiem commita. |
| 7.6.3 | Logi | Backend loguje na stdout (domyślnie); `docker compose logs -f api`. Rozważyć format JSON (`AddJsonConsole`). |
| 7.6.4 | Kopia bazy | Opisać w README `docker compose exec db pg_dump ...` – dane są tylko w wolumenie `pgdata`. |
| 7.6.5 | Sprawdzenie | Po `docker compose up --build`: rejestracja, logowanie, utworzenie grupy i czatu, wysłanie wiadomości z dwóch przeglądarek (WebSocket przez nginx), upload avatara, restart kontenerów – dane zostają. |

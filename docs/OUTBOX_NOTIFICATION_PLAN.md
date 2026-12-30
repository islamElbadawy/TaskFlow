# TaskFlow Transactional Outbox & Background Retry Plan (Notifications + Emails)

Complete design and implementation plan for adding a **Transactional Outbox** (`outbox_messages`) + **Background Worker** + **On-Session-Open Push Flush** to TaskFlow, following the existing Clean Architecture and `DeadlineReminderWorker` conventions.

---

## 1. Goals & Guarantees

1. **Zero lost notifications or emails:** Every `Notification` row and its delivery outbox entries (`Push` + `Email`) are saved in the **same PostgreSQL transaction** as the Task/Comment mutation (`IUnitOfWork.SaveChangesAsync`).
2. **Never fail user requests:** SignalR disconnects or SMTP outages never cause a `500` on Task/Comment endpoints — delivery is decoupled via the outbox.
3. **Two tailored delivery triggers:**
   - **Push Notifications (`Channel = Push`):**
     - Fast-path push right after `SaveChanges` if the user is online.
     - **On-Session-Open Trigger:** Whenever a user opens a new session and connects to `NotificationHub` (`OnConnectedAsync`), any `Pending` push outbox messages for that `UserId` are immediately pushed to their session and marked `Sent`.
   - **Emails (`Channel = Email`):**
     - Processed by a scheduled `OutboxProcessorWorker` (`BackgroundService` + `PeriodicTimer`, configurable interval e.g. every **10 minutes** via `Outbox:IntervalMinutes`), with exponential backoff retries up to `MaxAttempts` (e.g. `5`), then marked `DeadLetter`.

---

## 2. Architecture Flow

```mermaid
flowchart TD
    Cmd["Task / Comment Command Handler"]
    Cmd -->|"StageAsync()"| UoW["Single PostgreSQL Transaction (SaveChangesAsync)"]
    UoW --> T1["tasks / comments"]
    UoW --> T2["notifications (In-App history)"]
    UoW --> T3["outbox_messages (Push + Email, Status = Pending)"]

    T3 -->|"1. User opens session\nNotificationHub.OnConnectedAsync()"| Hub["Flush Pending Push rows\nfor this UserId -> Mark Sent"]
    T3 -->|"2. PeriodicTimer (every 10 min)\nOutboxProcessorWorker"| Mail["Send Pending Email rows via MailKit\nSuccess -> Sent | Fail -> Backoff / DeadLetter"]
```

---

## 3. Data Model (`outbox_messages` table)

### 3.1 New Enums (`src/TaskFlow.Domain/Enums/`)
- **`OutboxChannel.cs`:** `Push`, `Email`
- **`OutboxStatus.cs`:** `Pending`, `Processing`, `Sent`, `DeadLetter`

### 3.2 New Entity (`src/TaskFlow.Domain/Entities/OutboxMessage.cs`)
Inherits from `BaseEntity` (time-ordered Guid v7 `Id`, `CreatedAt`, `UpdatedAt`):

| Column (`snake_case`) | C# Type | Purpose |
|---|---|---|
| `channel` | `OutboxChannel` (stored as string) | `Push` or `Email` |
| `status` | `OutboxStatus` (stored as string) | `Pending`, `Processing`, `Sent`, `DeadLetter` |
| `recipient_user_id` | `Guid?` | Indexed for instant per-user flush on `NotificationHub.OnConnectedAsync` |
| `notification_id` | `Guid?` | Optional link to `notifications.id` (`ON DELETE SET NULL`) |
| `payload_json` | `string` (`jsonb`) | Serialized `NotificationDto` (for `Push`) or `EmailMessage` (for `Email`) |
| `attempt_count` | `int` | Number of delivery attempts so far |
| `max_attempts` | `int` | Default `5` before moving to `DeadLetter` |
| `next_attempt_at` | `DateTime` (`timestamptz`) | When the worker is allowed to retry next |
| `processed_at` | `DateTime?` (`timestamptz`) | Timestamp when marked `Sent` |
| `last_error` | `string?` (`max 2000`) | Last exception message for debugging |

### 3.3 Indexes (`OutboxMessageConfiguration.cs`)
- `ix_outbox_messages_channel_status_next_attempt` on `(channel, status, next_attempt_at)` — fast worker polling.
- `ix_outbox_messages_recipient_channel_status` on `(recipient_user_id, channel, status)` — fast session-open push lookup for one user.

---

## 4. Configuration (`appsettings.json` + `OutboxSettings.cs`)

Add `OutboxSettings` in `src/TaskFlow.Application/Common/Settings/OutboxSettings.cs`:

```json
"Outbox": {
  "Enabled": true,
  "IntervalMinutes": 10,
  "BatchSize": 50,
  "MaxAttempts": 5,
  "BaseRetryDelayMinutes": 10,
  "RetentionDays": 7
}
```

- `IntervalMinutes`: how often `OutboxProcessorWorker` polls for due `Email` (and any stale `Push`) messages (default **10 minutes**; can be set to `15` or `30`).
- `BaseRetryDelayMinutes`: exponential backoff (`10m → 20m → 40m → 80m → DeadLetter`).
- `RetentionDays`: auto-purge `Sent` outbox rows older than 7 days to keep the table small.

---

## 5. Component-by-Component Changes

### 5.1 Domain Layer (`src/TaskFlow.Domain/`)
- Add `Enums/OutboxChannel.cs` and `Enums/OutboxStatus.cs`.
- Add `Entities/OutboxMessage.cs` with clean domain methods:
  - `MarkSent(DateTime utcNow)`
  - `RecordFailure(string error, DateTime utcNow, TimeSpan baseDelay)` (increments `AttemptCount`, sets `Status = DeadLetter` if `>= MaxAttempts`, else sets `NextAttemptAt` with exponential backoff).
- Add `IRepository<OutboxMessage> OutboxMessages { get; }` to `IUnitOfWork`.

### 5.2 Application Layer (`src/TaskFlow.Application/`)
- Add `Common/Settings/OutboxSettings.cs`.
- Add `Common/Interfaces/IUserConnectionTracker.cs`:
  - `void OnConnected(Guid userId)` / `void OnDisconnected(Guid userId)` / `bool IsOnline(Guid userId)` — lightweight singleton backed by `ConcurrentDictionary<Guid, int>` (handles multiple open tabs per user safely).
- Add `Common/Interfaces/IOutboxProcessor.cs`:
  - `Task<int> ProcessDueEmailsAsync(CancellationToken ct)` — called by `OutboxProcessorWorker` every **10 minutes** (retries failed/pending emails with exponential backoff).
  - `Task<int> FlushPendingPushForUserAsync(Guid userId, CancellationToken ct)` — called by `NotificationHub.OnConnectedAsync()` on every new open session (skips deactivated users).
  - `Task<int> CleanupSentMessagesAsync(CancellationToken ct)` — purges `Sent` rows older than `RetentionDays`.

### 5.3 Infrastructure Layer (`src/TaskFlow.Infrastructure/`)
- Add `Data/Configurations/OutboxMessageConfiguration.cs` + `DbSet<OutboxMessage>` in `ApplicationDbContext` + EF Core migration `AddOutboxMessages`.
- Update `Services/NotificationService.cs`:
  - `StageAsync(...)`: stages the `Notification` **and** stages `OutboxMessage` rows (`Push`, plus `Email` when `NotificationEmails.IsEmailed(type)`). Everything commits atomically with `SaveChangesAsync()`.
  - `PublishStagedAsync(...)`:
    - **Push fast path:** Checks `IUserConnectionTracker.IsOnline(userId)`. If the user has an active session, sends via SignalR and marks the `Push` outbox row `Sent`. If offline or SignalR throws, leaves it `Pending` so `NotificationHub.OnConnectedAsync()` flushes it on their next open session.
    - **Email fast path:** Attempts immediate send via `IOutboxProcessor` (or leaves `Pending` for the 10-minute `OutboxProcessorWorker` if SMTP fails or the process restarts).
- Add `Services/OutboxProcessor.cs`:
  - Processes due `Email` rows in batches (`BatchSize`), calling `ISmtpEmailSender` directly so real SMTP failures are caught and recorded on the outbox row (`AttemptCount`, `LastError`, `NextAttemptAt`).
  - Uses safe row claiming (`Status = Processing` / PostgreSQL `FOR UPDATE SKIP LOCKED`) so multiple API instances never double-send.
- Add `BackgroundJobs/OutboxProcessorWorker.cs`:
  - Mirrors `DeadlineReminderWorker.cs` (`BackgroundService` + `PeriodicTimer(TimeSpan.FromMinutes(settings.IntervalMinutes))` defaulting to **10 minutes** + `IServiceScopeFactory`).
- Register `OutboxSettings`, `IOutboxProcessor`, and `AddHostedService<OutboxProcessorWorker>()` in `DependencyInjection.cs`.

### 5.4 API Layer (`src/TaskFlow.API/`)
- Add `Services/UserConnectionTracker.cs` (singleton implementing `IUserConnectionTracker`).
- Update `Hubs/NotificationHub.cs`:
  - Override `OnConnectedAsync()`: read `Context.UserIdentifier`, call `tracker.OnConnected(userId)`, resolve `IOutboxProcessor` in a DI scope, and call `FlushPendingPushForUserAsync(userId)` so every undelivered push notification is immediately delivered when an active user opens a new session.
  - Override `OnDisconnectedAsync(Exception? ex)`: call `tracker.OnDisconnected(userId)`.
- *(Optional)* Add Admin endpoint `POST /api/outbox/process` (mirrors `POST /api/reminders/run`) to manually trigger email outbox processing in Swagger/Postman/tests.

---

## 6. Verification & Testing Plan

1. **Migration & Build:** `dotnet ef migrations add AddOutboxMessages` and `dotnet build`.
2. **Integration Tests (`tests/TaskFlow.IntegrationTests/OutboxTests.cs`):**
   - **Atomic persistence:** Assigning a task creates both `Notification` and `OutboxMessage` (`Push` + `Email`) rows in PostgreSQL.
   - **Online vs. offline push delivery:** Connected user receives immediate push (`Status == Sent`); offline user's push stays `Pending` until they connect to `/hubs/notifications`, then `OnConnectedAsync` fires `ReceiveNotification` and marks it `Sent`.
   - **Email retry & recovery (10-minute worker):** Simulate SMTP failure → verify `AttemptCount == 1`, `Status == Pending`, `LastError` populated, `NextAttemptAt` pushed forward → restore SMTP → run `ProcessDueEmailsAsync` → verify email arrives in Mailpit and row becomes `Sent`.
   - **Dead-lettering:** Exceed `MaxAttempts` → verify row transitions to `DeadLetter` and is no longer retried.
3. **Full Suite:** Confirm all existing 111 integration tests + new outbox tests pass (`dotnet test -c Release`).

---

## 7. Confirmed Decisions & Recommended Commit Order (for Next Session)

### Confirmed Decisions
- **Single Outbox table (`outbox_messages`)** for both `Push` notifications and `Email` messages.
- **Email schedule:** Immediate best-effort send + **10-minute** `OutboxProcessorWorker` retry loop with exponential backoff (`MaxAttempts = 5` → `DeadLetter`).
- **Push delivery:** Active connection tracking (`IUserConnectionTracker`) in `NotificationHub` — online users get immediate push (`Sent`); offline users stay `Pending` and receive all pending pushes automatically on every new **Open Session** (`OnConnectedAsync`).

### Recommended Commit Order
1. `Add OutboxMessage domain entity, enums, EF configuration, and migration`
2. `Add OutboxSettings, IUserConnectionTracker, and IOutboxProcessor contracts`
3. `Wire NotificationService to stage OutboxMessage rows and implement OutboxProcessor + 10-min worker`
4. `Flush pending push notifications on NotificationHub.OnConnectedAsync with connection tracking`
5. `Add integration tests for transactional outbox push flush and email retries`

# Architecture

## Components

```mermaid
flowchart LR
    subgraph Browser
        UI[React + TypeScript portal]
    end
    subgraph web [web container: nginx]
        Static[Static SPA files]
        Proxy[/api reverse proxy/]
    end
    subgraph api [api container: ASP.NET Core 8]
        Auth[JWT bearer auth<br/>PatientOnly / StaffOnly policies]
        Ctl[Controllers]
        Svc[AvailabilityService<br/>AppointmentService]
        EF[EF Core 8 DbContext]
    end
    DB[(SQL Server 2022)]

    UI -- HTTPS + Bearer JWT --> Proxy --> Auth --> Ctl --> Svc --> EF --> DB
    UI --> Static
```

* **Portal** (`frontend/`): Vite + React 19 + TypeScript + React Router. A typed `fetch` client attaches the JWT, turns ProblemDetails into readable errors, and turns an HTTP 409 into a `SlotTakenError` that carries the remaining openings.
* **API** (`backend/src/ClinicScheduling.Api`): controllers stay thin. Business rules live in two services injected by DI:
  * `AvailabilityService`: open-slot search and staff slot publishing, with overlap validation.
  * `AppointmentService`: book, cancel, reschedule, and list (scoped to the caller).
* **Database**: SQL Server, schema owned by EF Core migrations (`Data/Migrations`), applied on startup.

## Data model

```mermaid
erDiagram
    Users ||--o{ Appointments : "books (PatientId)"
    Providers ||--o{ TimeSlots : has
    TimeSlots ||--o{ Appointments : "reserved by"

    Users {
        uniqueidentifier Id PK
        nvarchar Email UK
        nvarchar FullName
        nvarchar PasswordHash
        nvarchar Role "Patient | Staff"
    }
    Providers {
        int Id PK
        nvarchar FullName
        nvarchar Specialty
        nvarchar Location
    }
    TimeSlots {
        int Id PK
        int ProviderId FK
        datetime2 StartUtc "UK with ProviderId"
        datetime2 EndUtc "CHECK EndUtc > StartUtc"
        uniqueidentifier PublishedByUserId
    }
    Appointments {
        uniqueidentifier Id PK
        int SlotId FK
        uniqueidentifier PatientId FK
        nvarchar Status "Booked | Cancelled | Rescheduled"
        datetime2 BookedAtUtc
        datetime2 CancelledAtUtc
        uniqueidentifier RescheduledToAppointmentId
    }
```

A slot is **open** when it starts in the future and has no `Booked` appointment. Times are stored as UTC `datetime2`. A value converter marks them as UTC when they are read back, so JSON always carries a trailing `Z`.

## Preventing double bookings

```sql
CREATE UNIQUE INDEX [UX_Appointments_SlotId_Active]
    ON [Appointments] ([SlotId])
    WHERE [Status] = 'Booked';
```

* At most **one active reservation per slot**, enforced by the database rather than by application code.
* `Cancelled` and `Rescheduled` rows are outside the filter. They stay in the table for history, and the slot can be booked again.
* `BookAsync` deliberately does **not** check "is it free?" before inserting. Under concurrency that check-then-insert races: two requests can both see the slot as free. The insert is the only check. When it violates the index (SQL error 2601/2627 naming `UX_Appointments_SlotId_Active`), the service returns `SlotTaken` and the controller answers:

```http
HTTP/1.1 409 Conflict
{ "message": "That time was just booked by another patient. ...", "slotId": 42,
  "remainingOpenings": [ { "id": 43, "startUtc": "...Z", ... } ] }
```

`remainingOpenings` holds up to 20 open slots for the same provider, so the portal can show them right away.

## Rescheduling in one transaction

```mermaid
sequenceDiagram
    participant P as Patient
    participant API as AppointmentService
    participant DB as SQL Server
    P->>API: POST /api/appointments/{id}/reschedule {newSlotId}
    API->>DB: load original (must belong to caller and be Booked)
    API->>DB: BEGIN TRANSACTION
    API->>DB: INSERT new appointment (Booked) for newSlotId
    alt new slot already taken (unique index)
        DB-->>API: error 2601
        API->>DB: ROLLBACK
        API-->>P: 409 + remaining openings (original untouched)
    else reserved
        API->>DB: UPDATE original SET Status='Rescheduled', RescheduledToAppointmentId=new
        alt any failure
            API->>DB: ROLLBACK (new reservation removed)
            API-->>P: 500 (original booking kept)
        else ok
            API->>DB: COMMIT
            API-->>P: 200 new appointment
        end
    end
```

The new slot is reserved **before** the original is released. So at no point can the patient end up with no booking, and if the new slot is gone, nothing has changed.

## Security

* **Authentication**: `POST /api/auth/login` checks the password with ASP.NET Core Identity's `PasswordHasher` (PBKDF2; no plain-text passwords) and issues an HS256 JWT with `sub`, `email`, `name`, `jti` and `role` claims. The API validates issuer, audience, lifetime and signature on every request.
* **Authorization**:
  * `StaffOnly`: `POST /api/slots`.
  * `PatientOnly`: book and reschedule (staff can't book on a patient's behalf in this version).
  * List, get and cancel are scoped in the query itself (`a.PatientId == callerId` unless the caller is staff). Another patient's appointment looks like it doesn't exist (404).
* **Registration** always creates a `Patient`. A staff account is seeded (`staff@clinic.local`) and would come from an admin process in production.
* **Input validation**: DataAnnotations on DTOs (automatic 400 ProblemDetails), plus business validation (slots must be in the future, end after start, at most 8 hours, no overlap with each other or with existing slots).
* **SQL injection**: EF Core parameterises every query. **XSS**: React escapes rendered content. **CSRF**: the API uses bearer tokens, not cookies, so the browser never attaches credentials automatically.
* **Secrets**: the signing key and connection string come from configuration (environment variables in Docker; Key Vault or App Service settings in Azure). The API refuses to start with a key under 32 characters.

## Trade-offs and possible extensions

* The JWT is kept in `localStorage` for simplicity. A production build might use short-lived tokens with an httpOnly refresh cookie.
* `EnableRetryOnFailure` isn't turned on, because user-initiated transactions would then need to be wrapped in `CreateExecutionStrategy().ExecuteAsync(...)`. Add both together if you deploy to Azure SQL.
* Possible additions: provider management endpoints, email/SMS confirmations, a staff "book on behalf of" flow, and paging on appointment lists.

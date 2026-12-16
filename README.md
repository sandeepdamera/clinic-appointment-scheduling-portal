# Clinic Appointment Scheduling Portal

A full-stack scheduling portal where **patients** search provider availability, book appointments and reschedule visits, and **clinic staff** publish new time slots.

Built with **React + TypeScript** (Vite), **ASP.NET Core 8 Web API**, **Entity Framework Core 8** and **SQL Server 2022**.

![Find an appointment](docs/screenshots/1-find.png)

## Highlights

| Requirement | How it is implemented |
|---|---|
| Patients see only their own bookings; only staff publish slots | JWT bearer auth with `sub` and `role` claims. `PatientOnly` / `StaffOnly` authorization policies. The patient id always comes from the token, never from the request body. Another patient's appointment returns **404** so ids can't be probed. |
| No double bookings, cancelled appointments kept | A **filtered unique index** `UX_Appointments_SlotId_Active` on `Appointments(SlotId) WHERE Status = 'Booked'`. Cancelled and rescheduled rows fall outside the filter, so history is retained and the slot can be booked again. |
| Conflict → HTTP 409 + remaining openings | SQL Server error 2601 on that index is translated to **HTTP 409** with a body listing the provider's remaining open slots. The portal shows them right away so the patient can pick another time in one click. |
| Safe rescheduling | One EF Core transaction: **reserve the new slot first, then release the original**. If either step fails, both are rolled back and the patient keeps the original booking. |
| Proven under concurrency | xUnit integration test sends **20 concurrent bookings** from 20 distinct patients for the same slot against a real SQL Server, and expects **one 201 and nineteen 409s**. It then checks that the only active reservation belongs to the patient who got the confirmation. |

## Quick start (Docker)

Requires Docker Desktop (or Docker Engine with Compose v2).

```bash
cp .env.example .env          # optional: change the SA password and JWT key
docker compose up --build
```

| What | URL |
|---|---|
| Portal | http://localhost:3000 |
| Swagger UI | http://localhost:8080/swagger |
| Health | http://localhost:8080/health |

The API applies EF Core migrations on startup and seeds demo data:

| Role | Email | Password |
|---|---|---|
| Patient | `patient@clinic.local` | `Patient#2025` |
| Staff | `staff@clinic.local` | `Staff#2025` |

New patients can also register from the portal. Staff accounts can't self-register.

## Local development

Prerequisites: .NET 8 SDK, Node.js 20+, Docker (for SQL Server and the integration tests).

```bash
# 1. SQL Server
docker compose up -d sqlserver

# 2. API on http://localhost:5080 (Swagger at /swagger)
cd backend/src/ClinicScheduling.Api
dotnet run

# 3. Portal on http://localhost:5173 (proxies /api to :5080)
cd frontend
npm install
npm run dev
```

The development settings (`appsettings.Development.json`) include a throwaway JWT signing key and turn on demo seeding. In any other environment, supply `Jwt__SigningKey` (32+ characters) and `ConnectionStrings__Clinic` through environment variables or a secret store such as Azure Key Vault.

## Tests

```bash
# API: 16 xUnit integration tests against a real SQL Server 2022 (Testcontainers starts it in Docker)
cd backend && dotnet test

# Portal: Vitest + React Testing Library
cd frontend && npm test
```

To reuse an existing SQL Server instead of a container, set `TEST_SQLSERVER_CONNECTION` (each test class creates and drops its own database). See [docs/testing.md](docs/testing.md).

## Project structure

```
.
├── backend/
│   ├── src/ClinicScheduling.Api/
│   │   ├── Auth/            JWT options, token issuing, policies, claim helpers
│   │   ├── Contracts/       Request/response DTOs
│   │   ├── Controllers/     Auth, Providers, Slots, Appointments
│   │   ├── Data/            DbContext, filtered unique index, migrations, seeding
│   │   ├── Domain/          User, Provider, TimeSlot, Appointment
│   │   └── Services/        AvailabilityService (read + publish), AppointmentService (book/cancel/reschedule)
│   ├── tests/ClinicScheduling.Api.Tests/   xUnit integration tests
│   └── Dockerfile
├── frontend/
│   ├── src/api/             Typed fetch client (SlotTakenError for 409s)
│   ├── src/auth/            Auth context (JWT in localStorage)
│   ├── src/components/      Layout, SlotPicker, ConflictNotice, RequireRole
│   ├── src/pages/           Find, My appointments, Staff publish, Staff appointments, Login, Register
│   ├── Dockerfile, nginx.conf
├── docs/                    Architecture, API reference, testing, screenshots
├── docker-compose.yml
└── .github/workflows/ci.yml
```

## Documentation

- [Architecture](docs/architecture.md): components, data model, double-booking and rescheduling design, security
- [API reference](docs/api.md): every endpoint with request/response examples
- [Testing](docs/testing.md): what each test proves and how to run it
- [Publishing to GitHub](docs/github-setup.md)

## Screenshots

| Slot taken → remaining openings (HTTP 409) | Rescheduling |
|---|---|
| ![409 conflict](docs/screenshots/3-conflict.png) | ![Reschedule](docs/screenshots/4-reschedule.png) |

| Staff: publish slots | Staff: all appointments |
|---|---|
| ![Publish](docs/screenshots/6-staff-publish.png) | ![All appointments](docs/screenshots/7-staff-appointments.png) |

# API reference

Base URL: `http://localhost:8080` (Docker) or `http://localhost:5080` (`dotnet run`). Interactive docs are at `/swagger`; click **Authorize** and paste a token.

All endpoints except register and login require `Authorization: Bearer <jwt>`. Errors use RFC 7807 ProblemDetails (`title`, `detail`, `status`). Times are ISO-8601 UTC (`...Z`).

| Method | Path | Who | Success | Errors |
|---|---|---|---|---|
| POST | `/api/auth/register` | anyone | 201 `AuthResponse` | 400, 409 email taken |
| POST | `/api/auth/login` | anyone | 200 `AuthResponse` | 401 |
| GET | `/api/auth/me` | signed in | 200 `User` | 401 |
| GET | `/api/providers?specialty=` | signed in | 200 `Provider[]` | 401 |
| GET | `/api/slots/available?providerId=&specialty=&fromUtc=&toUtc=` | signed in | 200 `Slot[]` (open, future, max 200) | 401 |
| POST | `/api/slots` | **Staff** | 201 `Slot[]` | 400 invalid/overlap, 403, 404 provider |
| GET | `/api/appointments?includeHistory=false` | signed in | 200 `Appointment[]`: own for patients, all for staff | 401 |
| GET | `/api/appointments/{id}` | owner or staff | 200 `Appointment` | 404 |
| POST | `/api/appointments` | **Patient** | 201 `Appointment` + `Location` | 400, 403, 404 slot, **409 `SlotConflict`** |
| POST | `/api/appointments/{id}/reschedule` | **Patient** (owner) | 200 new `Appointment` | 400, 403, 404, **409 `SlotConflict`** |
| POST | `/api/appointments/{id}/cancel` | owner or staff | 200 `Appointment` | 400 not active, 404 |
| GET | `/health` | anyone | 200 `Healthy` (includes DB check) | 503 |

## Examples

### Sign in

```http
POST /api/auth/login
Content-Type: application/json

{ "email": "patient@clinic.local", "password": "Patient#2025" }
```

```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "expiresAtUtc": "2026-12-16T01:14:08Z",
  "user": { "id": "908bb635-...", "email": "patient@clinic.local", "fullName": "Demo Patient", "role": "Patient" }
}
```

### Search availability

```http
GET /api/slots/available?providerId=1&fromUtc=2026-12-18T00:00:00Z
```

```json
[
  { "id": 13, "providerId": 1, "providerName": "Dr. Maya Patel", "specialty": "Family Medicine",
    "startUtc": "2026-12-18T14:00:00Z", "endUtc": "2026-12-18T14:30:00Z" }
]
```

### Book

```http
POST /api/appointments
{ "slotId": 13, "reason": "Annual physical" }
```

`201 Created`, `Location: /api/appointments/b8c12afd-...`

```json
{
  "id": "b8c12afd-...", "patientId": "908bb635-...", "patientName": "Demo Patient",
  "status": "Booked", "reason": "Annual physical",
  "bookedAtUtc": "2026-12-16T00:14:08Z", "cancelledAtUtc": null, "rescheduledToAppointmentId": null,
  "slot": { "id": 13, "providerId": 1, "providerName": "Dr. Maya Patel", "specialty": "Family Medicine",
            "startUtc": "2026-12-18T14:00:00Z", "endUtc": "2026-12-18T14:30:00Z" }
}
```

### Slot already taken

```http
HTTP/1.1 409 Conflict
```

```json
{
  "message": "That time was just booked by another patient. Please choose one of the remaining openings.",
  "slotId": 13,
  "remainingOpenings": [
    { "id": 14, "providerId": 1, "providerName": "Dr. Maya Patel", "specialty": "Family Medicine",
      "startUtc": "2026-12-18T14:30:00Z", "endUtc": "2026-12-18T15:00:00Z" }
  ]
}
```

### Reschedule

```http
POST /api/appointments/b8c12afd-.../reschedule
{ "newSlotId": 16 }
```

Returns `200` with the **new** appointment. The original is kept with `status: "Rescheduled"` and `rescheduledToAppointmentId` pointing to the new one (visible with `?includeHistory=true`). On `409`, nothing changed.

### Publish slots (staff)

```http
POST /api/slots
Authorization: Bearer <staff token>
{
  "providerId": 1,
  "slots": [
    { "startUtc": "2027-01-08T14:00:00Z", "endUtc": "2027-01-08T14:30:00Z" },
    { "startUtc": "2027-01-08T14:30:00Z", "endUtc": "2027-01-08T15:00:00Z" }
  ]
}
```

`201` with the created slots. `400` if any slot is in the past, ends before it starts, is longer than 8 hours, or overlaps another submitted or existing slot for that provider. A patient token gets `403`.

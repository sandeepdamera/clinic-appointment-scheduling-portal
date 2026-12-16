# Testing

## API integration tests (xUnit)

`backend/tests/ClinicScheduling.Api.Tests` hosts the real API in memory with `WebApplicationFactory<Program>` and points it at a **real SQL Server 2022**. The double-booking guarantee is a SQL Server filtered unique index, so the EF in-memory provider or SQLite would prove nothing.

* `SqlServerFixture` starts one `mcr.microsoft.com/mssql/server:2022-latest` container per run with Testcontainers. Set `TEST_SQLSERVER_CONNECTION` to use an existing server instead.
* Each test class gets a fresh database (migrations applied on startup, dropped on dispose).

```bash
cd backend
dotnet test                                              # all
dotnet test --filter "FullyQualifiedName~ConcurrentBookingTests"   # just the race test
```

| Test | Proves |
|---|---|
| `ConcurrentBookingTests.Twenty_concurrent_bookings_for_one_slot_yield_one_201_and_nineteen_409s` | 20 distinct patients fire `POST /api/appointments` for the same slot at the same moment (released together by a `TaskCompletionSource` gate). Exactly one `201` and nineteen `409`s. Every 409 names the slot. The database holds a single `Booked` row, owned by the patient who got the 201. |
| `BookingTests.Booking_a_taken_slot_returns_409_with_remaining_openings` | The 409 body lists the provider's other open slots. |
| `BookingTests.Cancelled_appointment_is_retained_and_slot_can_be_booked_again` | The filtered index keeps cancelled history and lets the slot be rebooked. |
| `BookingTests.Booked_slot_disappears_from_availability_search` | Search hides booked slots. |
| `BookingTests.Booking_an_unknown_slot_returns_404` | Validation. |
| `BookingTests.Times_are_returned_as_utc` | JSON times carry `Z`. |
| `RescheduleTests.Reschedule_moves_booking_and_keeps_original_as_history` | Success path: the new appointment is Booked, the old one is Rescheduled and linked, and the old slot reopens. |
| `RescheduleTests.Reschedule_to_a_taken_slot_returns_409_and_patient_keeps_original` | Conflict on step 1: 409, and the original is untouched. |
| `RescheduleTests.Failure_while_releasing_original_rolls_back_the_new_reservation` | A `SaveChangesInterceptor` throws during step 2. The new reservation is rolled back and the original is still Booked. |
| `RescheduleTests.Patient_cannot_reschedule_someone_elses_appointment` | Ownership from the JWT. |
| `AuthorizationTests.*` | Anonymous → 401. Patient publishing slots → 403, staff → 201. Overlapping slots → 400. Patients list/get/cancel only their own appointments. Staff can't book. Wrong password → 401. |

## Portal tests (Vitest + React Testing Library)

```bash
cd frontend
npm test
```

* `api/client.test.ts`: bearer header, 409 → `SlotTakenError` with openings, ProblemDetails messages, token cleared on 401.
* `pages/FindAppointmentPage.test.tsx`: on a 409 the page shows the conflict message and the remaining openings as bookable buttons; a successful booking shows a confirmation.
* `utils/slots.test.ts`: the staff form splits a time window into visits.

## CI

`.github/workflows/ci.yml` runs on every push and pull request: API build + all integration tests (Docker is available on `ubuntu-latest`), portal lint + tests + build, then `docker compose build`.

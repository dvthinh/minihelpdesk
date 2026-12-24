# MiniHelpdesk – REST API Documentation

Base URL: `/api/v1`  
Interactive OpenAPI / Swagger UI: `/swagger`

## Authentication

All endpoints except `POST /api/v1/auth/login` and `POST /api/v1/auth/logout` require authentication via either:
- **Bearer Header**: `Authorization: Bearer <accessToken>`
- **HttpOnly Cookie**: `mh_access_token` (automatically set on login for browser clients)

---

## 1. Authentication Endpoints

### `POST /api/v1/auth/login`
Authenticates a user, sets the `HttpOnly` cookie, and returns a JWT token.

**Request**
```json
{
  "email": "admin@minihelpdesk.local",
  "password": "Admin@123!"
}
```

**Response (`200 OK`)**
```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "tokenType": "Bearer",
  "expiresAtUtc": "2026-12-24T10:30:00Z",
  "user": {
    "id": 1,
    "fullName": "Alex Morgan",
    "email": "admin@minihelpdesk.local",
    "role": "Admin",
    "isActive": true,
    "createdAt": "2026-10-25T08:00:00"
  }
}
```

### `POST /api/v1/auth/refresh`
Rotates a valid refresh token (from body `{ "refreshToken": "..." }` or `mh_refresh_token` HttpOnly cookie) and issues a new Access + Refresh token pair (`200 OK`). Replaying an already-revoked refresh token triggers family revocation (`401 Unauthorized`).

### `POST /api/v1/auth/logout`
Revokes the current JWT access token `jti` in `RevokedAccessTokens`, revokes the refresh token, and clears authentication cookies (`204 No Content`).

### `POST /api/v1/auth/revoke-all` *(Authenticated)*
Revokes all active refresh sessions for the signed-in user plus the current JWT `jti` (`204 No Content`).

### `POST /api/v1/auth/change-password` *(Authenticated)*
Allows any signed-in user (Admin, Agent, or Requester) to change their own password (`200 OK`). Verifies `currentPassword`, hashes `newPassword` with BCrypt, revokes all prior refresh sessions and the previous JWT `jti`, and returns a rotated Access + Refresh token pair (`HttpOnly` cookies updated automatically).
```json
{
  "currentPassword": "Requester@123!",
  "newPassword": "NewSecurePass2026!",
  "confirmPassword": "NewSecurePass2026!"
}
```

### `GET /api/v1/auth/me`
Returns the authenticated user's profile (`200 OK`). Never includes `passwordHash`.

---

## 2. Dashboard Endpoints

### `GET /api/v1/dashboard/summary`
Returns role-scoped KPI summary counts (`200 OK`).
```json
{
  "totalTickets": 30,
  "openTickets": 6,
  "inProgressTickets": 7,
  "resolvedTickets": 9,
  "closedTickets": 8,
  "highPriorityTickets": 13,
  "ticketsLast7Days": 24
}
```

### `GET /api/v1/dashboard/charts`
Returns 7-day creation trend, status distribution, and priority distribution (`200 OK`).

---

## 3. Ticket Endpoints

### `GET /api/v1/tickets`
Searches and filters tickets with server-side pagination.

**Query Parameters**
| Parameter | Type | Default | Description |
| --- | --- | --- | --- |
| `pageNumber` | int | `1` | 1-based page number (`>= 1`) |
| `pageSize` | int | `10` | Page size (`1..100`) |
| `keyword` | string | null | Matches `TicketCode`, `Title`, or `Description` |
| `status` | enum | null | `Open`, `InProgress`, `Resolved`, `Closed` |
| `priority` | enum | null | `Low`, `Normal`, `High`, `Urgent` |
| `categoryId` | int | null | Filter by category ID |
| `assignedUserId` | int | null | Filter by assigned agent ID |
| `dateFrom` | datetime | null | Inclusive start UTC date |
| `dateTo` | datetime | null | Inclusive end UTC date |
| `sortBy` | string | `createdAt` | `createdAt`, `updatedAt`, `ticketCode`, `title`, `priority`, `status` |
| `sortDir` | string | `desc` | `asc` or `desc` |

### `GET /api/v1/tickets/{id}`
Returns full details of a ticket if permitted by role/ownership (`200 OK`, `403 Forbidden`, `404 Not Found`).

### `POST /api/v1/tickets`
Creates a new ticket with an automatically generated `TicketCode` (`201 Created`).
```json
{
  "title": "VPN disconnects intermittently",
  "description": "Tunnel drops every 15 minutes on Windows 11.",
  "categoryId": 1,
  "priority": "High",
  "assignedUserId": null
}
```
> Note: Only `Admin` may supply a non-null `assignedUserId` during creation.

### `PUT /api/v1/tickets/{id}`
Updates ticket title, description, category, and (for Admin/Agent) priority (`200 OK`).

### `PATCH /api/v1/tickets/{id}/status` *(Admin, Agent)*
Transitions ticket status according to workflow rules and logs `TicketHistory`.
```json
{ "status": "InProgress" }
```

### `PATCH /api/v1/tickets/{id}/priority` *(Admin, Agent)*
Updates ticket priority and logs `TicketHistory`.
```json
{ "priority": "Urgent" }
```

### `PATCH /api/v1/tickets/{id}/assign` *(Admin only)*
Assigns or unassigns an active Agent/Admin and logs `TicketHistory`.
```json
{ "assignedUserId": 2 }
```

### `GET /api/v1/tickets/{id}/history`
Returns reverse-chronological audit trail for the ticket (`200 OK`).

### `GET /api/v1/tickets/{id}/comments`
Returns chronological comments for the ticket (`200 OK`).

### `POST /api/v1/tickets/{id}/comments`
Adds a top-level comment or threaded reply (`parentCommentId` optional; validated to belong to the same ticket) (`201 Created`) and dispatches email notifications to the ticket requester, assignee, and replied-to author.
```json
{
  "content": "Diagnostics complete; applying VPN client patch.",
  "parentCommentId": 12
}
```

### `GET /api/v1/tickets/{id}/attachments`
Lists attachments uploaded to the ticket (`200 OK`).

### `POST /api/v1/tickets/{id}/attachments`
Uploads a single file (`multipart/form-data`, form field `file`, max 10 MB). Enforces extension/MIME whitelist, binary magic-byte verification, and pluggable virus scanning (`BasicSignature` EICAR / `ClamAv`) before saving outside `wwwroot` (`201 Created`, `400 Bad Request` on validation or malware detection).

### `POST /api/v1/tickets/{id}/attachments/batch`
Uploads up to 10 files/images in a single request (`multipart/form-data`, repeated form field `files`, 50 MB total ceiling). Each file passes the full MIME/magic-byte and virus-scan pipeline (`201 Created`).

### `GET /api/v1/tickets/{id}/attachments/{attachmentId}/preview`
Streams safe inline images (`image/png`, `image/jpeg`, `image/gif`, `image/webp`) for the Ticket Detail visual gallery and lightbox viewer (`200 OK`; returns `400 Bad Request` for non-image files).

### `GET /api/v1/tickets/{id}/attachments/{attachmentId}/download`
Streams the attachment with original filename and content type (`200 OK`).

### `DELETE /api/v1/tickets/{id}/attachments/{attachmentId}`
Deletes an attachment (Admin or original uploader only, `204 No Content`).

---

## 3b. SLA Escalation Endpoint *(Admin only)*

### `POST /api/v1/sla/run-escalations`
Manually executes an overdue SLA sweep (the same logic runs automatically on schedule via `SlaEscalationBackgroundService`). Returns `{ checkedCount, escalatedCount, notificationsSent, executedAtUtc }` (`200 OK`).

---

## 4. Category Endpoints

- `GET /api/v1/categories?onlyActive=true` *(Authenticated)* – List categories with ticket counts.
- `POST /api/v1/categories` *(Admin)* – Create category (`201 Created`, `409 Conflict` if duplicate).
- `PUT /api/v1/categories/{id}` *(Admin)* – Update name/description (`200 OK`).
- `PATCH /api/v1/categories/{id}/active` *(Admin)* – Activate/deactivate (`204 No Content`). Body: `{ "isActive": false }`.

---

## 5. User Management Endpoints *(Admin only)*

- `GET /api/v1/users?role=Agent&isActive=true` – List users (never returns `passwordHash`).
- `POST /api/v1/users` – Create user with BCrypt-hashed password (`201 Created`, `409 Conflict` if duplicate email).
- `PUT /api/v1/users/{id}` – Update name, email, role, and optional `newPassword` (`200 OK`).
- `PATCH /api/v1/users/{id}/active` – Activate/deactivate user (`204 No Content`; prevents self-deactivation).

---

## 6. Report Endpoints *(Admin only)*

All report endpoints accept optional `dateFrom` and `dateTo` query parameters:
- `GET /api/v1/reports/tickets-by-status`
- `GET /api/v1/reports/tickets-by-priority`
- `GET /api/v1/reports/tickets-by-category`
- `GET /api/v1/reports/agent-performance`
- `GET /api/v1/reports/export-csv` – Returns `text/csv; charset=utf-8` with UTF-8 BOM and formula-injection escaping. Also accepts optional `status`, `priority`, `categoryId`, `assignedUserId`.

---

## 7. Standardized Error Responses (RFC 7807 ProblemDetails)

**400 Validation Error**
```json
{
  "title": "Validation Failed",
  "status": 400,
  "detail": "One or more validation errors occurred.",
  "instance": "/api/v1/tickets",
  "errors": {
    "title": ["Title must be between 3 and 200 characters."]
  },
  "traceId": "0HN9A1B2C3D4"
}
```

**403 Forbidden**
```json
{
  "title": "Forbidden",
  "status": 403,
  "detail": "Only administrators can assign tickets.",
  "instance": "/api/v1/tickets/1/assign",
  "traceId": "0HN9A1B2C3D5"
}
```

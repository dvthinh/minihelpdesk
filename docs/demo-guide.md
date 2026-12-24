# MiniHelpdesk – 4-Minute Client Demo Guide

Use this script to record a concise, high-impact walkthrough video for Upwork clients or technical reviewers.

## Preparation (Before Recording)
1. Ensure SQL Server is running and `MiniHelpdeskDB` is initialized with `001`–`005` scripts.
2. Start the API:
   ```powershell
   dotnet run --project src/MiniHelpdesk.API
   ```
3. Open `http://localhost:5080` in a clean browser window (1440×900 recommended).

---

## Demo Script (3–5 Minutes)

### 1. Login & Role Security (0:00 – 0:30)
- Show the clean login page and click the **Admin** demo quick-fill button (`admin@minihelpdesk.local`).
- Mention that login issues a JWT stored in an **`HttpOnly`, `SameSite=Strict` cookie** for browser security while also returning a Bearer token for API clients.
- Click **Sign In**.

### 2. Live SQL Dashboard (0:30 – 1:10)
- Walk through the 7 KPI cards (Total, Open, In Progress, Resolved, Closed, High/Urgent, Last 7 Days).
- Highlight the 3 Chart.js charts (7-day creation trend, status doughnut, priority bar chart) and explain that every metric comes directly from SQL Server Stored Procedures via Dapper.

### 3. Ticket Search, Filtering & Pagination (1:10 – 1:50)
- Navigate to **Tickets**.
- Filter by **Priority = Urgent** or search by keyword (e.g., `VPN`).
- Show server-side pagination controls and sorting options, noting that filtering and paging run in `sp_Ticket_Search` using SQL `OFFSET/FETCH`.

### 4. Creating a New Ticket (1:50 – 2:25)
- Click **New Ticket**.
- Enter a title (e.g., `"Payroll export PDF missing header logo"`), choose Category (`Software Issues`), Priority (`High`), and assign an agent.
- Submit and point out the automatically generated concurrency-safe code (e.g., `HD-2026-000031`).

### 5. Ticket Detail, Status Workflow, Comments & Audit History (2:25 – 3:15)
- Open the newly created ticket.
- Under **Workflow Actions**, transition status from `Open` → `In Progress` and click **Update**.
- Post a comment in the **Comments** section.
- Point to the **Audit History** timeline on the right, showing transactional entries for `Created`, `Assigned`, and `StatusChanged` with timestamps and actors.

### 6. Reports & Safe CSV Export (3:15 – 3:55)
- Navigate to **Reports**.
- Show status, priority, and category charts plus the **Agent Workload & Performance** table.
- Select a date range, click **Apply Range**, then click **Export CSV** to download real filtered database rows with CSV formula-injection protection.

### 7. Swagger / OpenAPI Documentation (3:55 – 4:25)
- Click **API Docs (Swagger)** in the sidebar.
- Briefly scroll through the `/api/v1` endpoints (`Auth`, `Dashboard`, `Tickets`, `Categories`, `Users`, `Reports`) and show JWT Bearer authorization support.
- Optionally show a quick role check by logging out and signing in as **Requester** (`requester@minihelpdesk.local`) to prove admin sections are hidden and requester data is strictly isolated.

# TeamFlow

**Collaborative Project Management Platform** · Evolving from the Team Task Board internship assignment.

Use the sidebar to switch between **Personal Projects** and a workspace. Workspace Projects, Calendar, Reports, Members, and Settings follow the workspace URL. My Tasks and notifications remain account-wide. Messaging is deferred: the API is disabled and migration 0006 is not required; existing messaging data and migration history are preserved.

Sign in to organize projects, move tasks through **To Do**, **In Progress**, and **Done**, review overdue work, and discuss tasks when MySQL comments are configured. Workspace invitations and shared access are opt-in.

[Architecture](docs/architecture.md) · [Roadmap](docs/roadmap.md) · [Database migrations and recovery](docs/database-migrations.md)

- **Frontend:** React, Vite, React Router, and responsive CSS. The board supports title search, priority filters, and pagination by status.
- **Backend:** ASP.NET Core 10 Web API with controllers, services, DTOs, and EF Core.
- **Data and identity:** MySQL 8.0 stores users, projects, and tasks. Firebase Authentication handles sign-in. Current TeamFlow discussions use optional MySQL comments; the original Firestore implementation is preserved for the assignment baseline.

## Run locally

**Prerequisites:** .NET 10 SDK, Node.js 26 with npm, MySQL 8.0, and a Firebase project. Commands below use PowerShell 7 and start from the repository root.

### 1. Prepare MySQL

For a new database, follow [Current TeamFlow database setup](#current-teamflow-database-setup). For an existing database, review the [migration procedures](docs/database-migrations.md). Do not point this branch at the original `team_task_board` schema; use the preserved baseline version for that database. The API does not create, migrate, or seed tables at startup.

### 2. Configure Firebase

1. In Firebase Console, enable **Authentication → Email/Password**, add `localhost` to the authorized domains if needed, and register a Web App.
2. Keep Firestore disabled for TeamFlow. No Google service-account key is required for Firebase email/password sign-in.

### 3. Start the API

```powershell
dotnet dev-certs https --trust
.\backend\Start-TeamFlowDev.ps1 -FirebaseProjectId 'your-firebase-project-id'
```

The API listens at `https://localhost:7237`. The launcher defaults to `teamflow_dev` and accepts an alternate local database and dedicated account. Comment grants are disabled in this environment. A protected API URL opened directly in the browser returns `401` because the browser address bar does not send a Firebase token.

| Backend variable | Purpose |
| --- | --- |
| `ConnectionStrings__TaskBoard` | MySQL connection string; set privately in the API process environment. |
| `Firebase__ProjectId` | Firebase project used to validate ID tokens. |
| `Frontend__Origin` | Allowed browser origin; defaults to `http://localhost:5173`. |
| `GOOGLE_APPLICATION_CREDENTIALS` | Legacy assignment only. Leave unset for TeamFlow. |

[backend/.env.example](backend/.env.example) lists the settings. ASP.NET Core does not automatically load dotenv files.

### 4. Start the web app

In a second terminal, copy the environment template:

```powershell
Copy-Item frontend/.env.example frontend/.env.local
```

Fill in `VITE_FIREBASE_API_KEY`, `VITE_FIREBASE_AUTH_DOMAIN`, `VITE_FIREBASE_PROJECT_ID`, and `VITE_FIREBASE_APP_ID` from **Firebase Console → Project settings → Your apps**. Keep `VITE_API_URL=https://localhost:7237` for local development. Use the same Firebase project as the API. Vite exposes `VITE_*` values to the browser: never place passwords, ID tokens, or private keys in them.

```powershell
Set-Location frontend
npm ci
npm run dev
```

Open [http://localhost:5173](http://localhost:5173), sign up, and create your first project. Restart Vite after changing environment values.

Open **Workspaces** in the top bar. Create a workspace, check that **Members** lists you as **Owner**, create a project, and edit the name under **Settings**. The original **Projects** page remains available. From a second Firebase account, the first account’s workspace URL and its members/projects endpoints should return `404`.

## API reference

Use [Projects.http](backend/Projects.http) and [Tasks.http](backend/Tasks.http) for runnable examples. Set the relevant IDs and supply a fresh `FIREBASE_ID_TOKEN` in the ignored `backend/.env` for a compatible REST client. All routes below require `Authorization: Bearer <Firebase ID token>`.

| Method | Route | Success | Purpose |
| --- | --- | --- | --- |
| GET | `/api/projects` | 200 | List the caller's projects. |
| POST | `/api/projects` | 201 | Create a project. |
| GET | `/api/projects/{id}` | 200 | Read an owned project. |
| GET | `/api/projects/{id}/tasks` | 200 | List and filter tasks in an owned project. |
| POST | `/api/projects/{id}/tasks` | 201 | Create a task. |
| GET | `/api/tasks/{id}` | 200 | Read an owned task. |
| PUT | `/api/tasks/{id}` | 200 | Replace editable task fields, including status. |
| DELETE | `/api/tasks/{id}` | 204 | Delete an owned task. |
| POST | `/api/tasks/{id}/comment-access` | 204 | Issue or renew permission to access comments. |
| GET | `/api/reports/overdue-by-user` | 200 | Count overdue tasks by assignee across the caller's projects. |

Task lists accept `status`, `priority`, `search`, `page` (one-based), and `pageSize` (up to 100). Results contain `items`, `page`, `pageSize`, and `totalCount`. The API uses Problem Details for errors, including `400` for invalid input, `401` for missing or invalid authentication, and `404` for missing or unowned resources.

## Architecture and security

- **Identity and ownership:** React sends a Firebase ID token to the API. The API verifies the token and uses its subject as the Firebase UID. It provisions the MySQL user on first project creation and never links accounts by email. Assignees do not gain project access.
- **EF Core and MySQL:** EF Core provides typed queries and change tracking over the existing schema. The `(project_id, priority)` index supports project-scoped task lookups, including priority filters; it does not index title search. Due dates are mapped to MySQL `DATE` and exposed as date-only values. A new or changed due date cannot be in the past; keeping an existing overdue date is allowed.
- **Overdue report:** A single parameterized SQL query uses `JOIN` and `GROUP BY`. It counts only assigned, unfinished tasks due before the current UTC date, within projects the caller owns.
- **Realtime comments:** The API checks each task's MySQL ownership before issuing a two-minute Firestore access grant. Clients cannot write the grant. Firestore rules enforce the authenticated UID and grant expiry. React uses `onSnapshot` on `taskAccess/{taskId}/comments` and renews access while details are open without polling for comments.

## Tests and verification

From the repository root:

```powershell
dotnet build backend -c Release
dotnet run --project tests/BackendChecks -c Release
npm --prefix frontend test
npm --prefix frontend run build
```

**Team Task Board baseline results:** Both builds passed. **25 backend checks passed**: 23 offline and 2 live MySQL checks. The database checks verified dated and undated task round-trips and that overdue counts exclude completed, future, unassigned, and undated tasks. **8 frontend tests passed.** GitHub Actions runs the offline checks and builds without Firebase credentials or a database.

**Live checks passed:** Two Firebase accounts passed the API smoke test with comment-access checks. Manual checks confirmed mobile layout, logout and protected-route redirects, and two-tab realtime comments without refresh. Firestore Rules Playground denied account B's read of account A's comment and denied account A's attempt to update its own access grant.

To repeat live checks:

- **MySQL:** Initialize a fresh `team_task_board_test` database with [Initialize-TestDatabase.ps1](database/Initialize-TestDatabase.ps1), or apply a copy of the schema targeting that database only. Do not seed it. Set `TaskBoardTest__ConnectionString` at a masked prompt using `Read-Host 'Test MySQL connection string' -MaskInput`, then run `dotnet run --project tests/BackendChecks -c Release -- --mysql`. The runner only accepts the test database and rolls back fixture inserts. Remove the environment variable afterward.
- **API:** With the API running, execute `./backend/Test-TaskApi.ps1 -OwnerProjectId 123 -CheckComments`, replacing `123` with a project owned by the first test account. Enter fresh ID tokens for two distinct accounts at the masked prompts. The script creates and deletes a temporary task.
- **Realtime:** Open the same task as its owner in two browser tabs. Post in one tab and confirm the other updates without refreshing or reopening the task.

## Known limitations

- The board uses numeric MySQL assignee IDs; there is no team directory or invitation flow. The report is scoped to the caller's projects rather than a separate manager role.
- The comments panel shows the latest 100 messages. Task deletion does not remove stored comments, and an existing grant can remain valid until it expires. ID token revocation is not checked before token expiry.
- The last npm audit reported four high-severity entries tied to Firestore's transitive `@grpc/grpc-js` dependency, including [GHSA-m9gg-hp2v-232j](https://github.com/advisories/GHSA-m9gg-hp2v-232j). No compatible fix was identified in that review; no forced downgrade or dependency override was applied.

## AI usage disclosure

OpenAI Codex assisted with interpreting the assignment, implementing and reviewing the application and Firestore rules, and drafting tests and documentation. Offline and live verification are recorded separately above.

### Notification bell and deadline reminders

The inbox uses MySQL task communication from migration 0005. Set
`Communication__Enabled=true` and `VITE_COMMUNICATION_ENABLED=true` for
your TeamFlow database with `Firestore__Disabled=true`. For deadline reminders, apply
`database/migrations/0007_deadline_reminders.sql` once to the intended application database, then set
`Communication__RemindersEnabled=true`. The running API scans once per minute.
`Communication__ReminderHours` defaults to 24. Date-only deadlines expire at the
end of their UTC day. A unique key prevents duplicate alerts for the same task,
recipient, due date and reminder type. Completed and inaccessible tasks are excluded.

Display names are saved to Firebase Authentication. Light, Dark and System
preferences are scoped to the signed-in user in the current browser.

### Current TeamFlow database setup

TeamFlow uses one MySQL application schema chosen through
`ConnectionStrings__TaskBoard`. The original assignment database is historical.
The local launcher defaults to `teamflow_dev` and accepts `-Database` and
`-DatabaseUser` for another local setup. It prompts for the password.

Generate a fresh-install SQL file without contacting MySQL:

```powershell
Set-Location D:\TeamTaskBoard
.\database\New-TeamFlowInstallSql.ps1 -Database teamflow_local |
    Set-Content -Encoding ascii .\teamflow-local.install.sql
```

Review the SQL and run it in MySQL Workbench only against a **new** application
database on the intended server. Keep Workbench configured to stop on error.
The generated file creates its target and then applies the baseline plus
0001–0005 and 0007. It includes neither seed data nor deferred messaging (0006).
The generated SQL file is disposable. Keep it outside version control.

For existing databases, apply only approved missing migrations after verifying
the current schema and backing it up. Base startup requires 0001 and 0003.
Invitations require 0002, MySQL discussions require 0004, communication requires
0005, and deadline reminders require 0005 and 0007. Keep Firestore disabled,
Messaging deferred and shared access off until its role matrix passes. The API
performs read-only schema preflight at startup and reports missing essentials by
migration name. See [database migration procedures](docs/database-migrations.md).

Personal task assignments are owner-only. Workspace assignments require an
active Owner, Admin or Member of that workspace, even with shared reads off.
An unchanged historical assignee can remain on the record. Reassignment must
use the eligible picker or leave the task unassigned. Every task PUT requires
the most recently read version. A legacy NULL version is represented as 0.
Missing versions return 400 and stale versions return 409. Reload the board task
or select the refreshed calendar result before retrying.

The notification bell retries failures with exponential backoff capped at the
normal polling interval. Requests are serialized, inbox mutations request a
refresh and sign-out or unmount aborts the subscription.

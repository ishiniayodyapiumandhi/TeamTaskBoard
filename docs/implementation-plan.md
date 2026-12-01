# TeamFlow implementation tracker

Scope: the existing React, ASP.NET Core, EF Core, MySQL and Firebase application. Complete milestones in order. A rendered page, compiled API, or documented design is not proof that a live workflow works.

| Phase / feature | Frontend | API / persistence | Authorization | Tests / live verification | Status and dependencies |
| --- | --- | --- | --- | --- | --- |
| A · Landing and auth | Landing, login, signup, reset, welcome and verification screens present | Firebase Auth; no password stored in MySQL | Protected route redirect; backend bearer auth | Landing, signup and reset navigation and guest redirect observed; repeat signed-in flows | Partial: contact, privacy/terms and mobile QA pending. Pricing remains illustrative, not billing |
| A · Shell and dashboard | Shell, theme, sidebar, breadcrumbs, quick create, owner project count, overdue report and project progress | Projects/report endpoints and GET /api/projects/progress aggregate existing task rows; theme stored locally | Owner-scoped data | SQL translation and frontend aggregation checks; signed-in progress verification pending | Partial: deadlines, activity and workload still pending |
| A · Workspaces | Create, switch, settings, members and projects | Workspace endpoints and dev migration 0001 | Active membership; settings and workspace project creation restricted to Owner/Admin | Offline query regression passed; user confirmed live two-account isolation passed | Isolation verified; no checkpoint commit requested |
| A · Existing projects and tasks | Project grid/list, search, Kanban/list, task CRUD | Owner-scoped API and existing tables | Owner checks remain in place | Retest current project/task flows with Firebase and dev MySQL | Implemented; live regression pending |
| B · Invitations | Generate, copy, cancel and accept invite links | Migration 0002 and permissions verified by user on teamflow_dev | Verified matching email and invitation role limits | User confirmed generation, acceptance, correct role and replay 404; cancellation, expiry, mismatch, database duplicate check and direct private-project access pending | Partial |
| B · Shared reads and member management | Workspace project browsing; gated role and removal controls | Existing project and membership tables; revocation retains membership rows | Active non-revoked membership for shared reads; personal projects remain owner-only; owners cannot be removed or demoted | Offline role policy and query translation; live role and removal tests pending | Flags default off; shared writes, assignee eligibility, My Tasks and workspace reports pending |
| C · Advanced projects | Overview/settings, dates, priority/status, member management, progress, archive/delete | Add project metadata and scoped activity; derive progress from tasks | Workspace/project lifecycle and membership policy | CRUD, visibility and progress tests | Not started; depends on B |
| C · Advanced tasks, Kanban, My Tasks | My Tasks groups/filters with detail links; board role-aware actions and assignee picker | Migration 0003 task versions; assignment options and scoped My Tasks queries | Shared writes default off; serializable task mutations; active non-viewer assignees; stale update rejection | Offline provider and regression checks; live role, assignment, revocation and conflict tests pending | Partial: drag/drop, quick status updates, advanced metadata and ordering pending |
| C · Workspace progress | Progress bars and project/task totals behind a UI flag | Scoped project completion endpoint using actual task counts | Active workspace membership required | Offline provider translation; live accuracy pending | Partial: status/priority distribution, workload and deadlines pending |
| D · Calendar and scheduling | Real due-date calendar with month/week/day, filters, overdue markers and task links | GET /api/calendar/tasks; existing task due dates only | Existing project read scope, including shared-read flag | Offline UTC range and SQL translation checks; live tenant verification pending | Partial: start dates, milestones, events and inline scheduling pending |
| D · Global search | Sidebar search, debounced queries, category filters, pagination, result links | GET /api/search searches projects, task titles/descriptions, workspaces and active member names | Filter tenant and resource access before matching and pagination | Production compilation passed; live cross-workspace search pending | Partial: suggestions, specialized keyboard navigation and authorized message/comment search pending |
| D · Attachments | Upload, download, delete and metadata | Size/type limits and local storage adapter; no arbitrary paths | Parent resource permissions on every operation | File validation, access and cleanup | Not started |
| E · Task comments | Task discussions retained | MySQL comments and notifications remain supported under existing flags | Existing task scope | Live checks tracked separately | Messaging deferred out of active product; endpoints disabled and migration 0006 retained but not required |

Workspace navigation now uses one sidebar switcher. Personal project lists, progress and calendar are separate from workspace routes. Workspace project links and board redirects use the authorized project workspace; search supports a workspace filter. Full live workspace switching and revocation verification remains pending.

Reports now use a separate authorized analytics endpoint with workspace/personal scope, filters, charts, a performance table and CSV export. The creation-date chart does not imply historical completion. Help & Support has a protected in-app route; live session and browser-history verification remain pending.

The public landing page was rebuilt with a clearly labeled illustrative dashboard, responsive navigation, feature details and FAQs. Shared tokens and responsive controls refresh the authenticated shell, forms, reports and boards without changing APIs. Full signed-in visual and workflow verification remains pending.
| E · Notifications and activity | Inbox, unread badge polling, mark read/all and dismiss | Migration 0005; comment-added task activity and notification to eligible assignee; project activity read API | Recipient and current project visibility on every inbox request | Offline checks; transactional persistence and live role/revocation pending | Flagged off; other event sources, mentions, preferences and activity UI pending |
| F · Analytics and settings | Charts/CSV, workload/trends, profile image/edit, account and notification preferences, support | Scoped aggregates, activity history and persistence for preferences | Report capabilities and profile ownership | Accurate real-data metrics, exports and preference persistence | Owner overdue report only; profile verification and local theme present |
| G · Task assistant | Read-only deadline and priority suggestions plus project progress | Reuses My Tasks and project progress APIs; no external requests | Existing task/project scopes; no mutations | Deterministic recommendation test; signed-in verification pending | Partial: workload, summaries, templates and provider interface pending |

Calendar now supports rescheduling existing due dates through the versioned task update API, with a permission check and stale-version detection. Search supports arrow keys and Enter for navigation through returned results. Live permission and conflict tests remain pending. No new migration or flag was added for these changes.

MySQL task discussions are implemented behind `Comments__MySqlEnabled` and `VITE_COMMENT_MODE=mysql` with Firestore disabled. Migration `0004_task_comments.sql` is pending approval. Live persistence, author/moderator CRUD, Viewer restrictions, outsider denial and removal/revocation checks are pending. Existing Firestore comments are untouched.
| H · Hardening and delivery | Accessibility, browser E2E and deployment docs | Health, limits, redacted telemetry, Docker and deployment configuration | Least privilege, audit and recovery drills | CI, migration rehearsals and staging smoke tests | Offline CI exists; no paid provisioning or external deployment without approval |

## Phase A exit gate

1. Start the API with `backend/Start-TeamFlowDev.ps1` and keep Firestore disabled. Use only the dedicated development database. Start Vite from `frontend`.
2. In the signed-in browser, check overview and sidebar, light/dark and narrow layout, workspace creation/settings, and project/task writes and reads using disposable dev data.
3. Run `backend/Test-WorkspaceIsolation.ps1` with a real owner and a different Firebase account. Do not paste tokens into chat. Expect owner 200 and outsider 404 for detail, members and projects, and no listing leak.
4. Collect both builds and regression results and create the local checkpoint only when the live gate passes. Do not push automatically.

### Header, account profile and deadline reminder milestone

Implemented compact navigation, a polling bell, Firebase display-name updates and
account actions, browser-local theme preferences, authorized task-change notifications,
and an opt-in UTC deadline reminder worker. Migration 0007 has not been applied.
Live verification remains pending for reminder persistence, parallel-worker
deduplication, account switching, and responsive keyboard navigation. Workspace
membership notifications, persisted notification preferences, and extended profile
fields remain open.

### Security and database foundation

Task writes and assignment options now share a project-specific eligibility query.
Shared access stays gated. PUT requires a version for every authorized task
update, with current versions read by board and calendar clients. Existing
assignment data is preserved. Notification polling retries transient errors
and cancels on unmount. A configurable fresh-install SQL generator and read-only
startup schema prerequisites cover the active MySQL features.

Pending live verification: isolated installation, MySQL assignment and version
regression checks, two-account and four-role API matrix, and signed-in browser
notification recovery. No migration was applied in this milestone.

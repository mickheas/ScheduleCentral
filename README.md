# ScheduleCentral

**Multi-tenant university timetabling, constraint-based schedule optimization, and institutional workflow platform.**

ScheduleCentral combines an automated **Google OR-Tools CP-SAT** timetabling engine with a complete multi-tenant academic operations suite: institution onboarding, department course-offering preparation, asynchronous schedule solving, interactive drag-and-drop grid editing with live conflict validation, executive approval & publication, instructor availability & swap workflows, student/public timetable viewing with email alerts, security audit logging, and an OpenAPI-documented REST API.

<p align="center">
  <a href="https://schedulecentral.onrender.com/">Live Application</a> ·
  <a href="https://schedulecentral.onrender.com/Demo/Guide">Interactive Demo Guide</a> ·
  <a href="https://schedulecentral.onrender.com/api-docs">OpenAPI Docs</a> ·
  <a href="https://github.com/mickheas/ScheduleCentral">Source Code</a>
</p>

---

## Table of Contents

1. [The Problem & Solution](#the-problem--solution)
2. [Two-Stage Multi-Tenant SaaS Architecture](#two-stage-multi-tenant-saas-architecture)
3. [Role-Based Access & Institutional Lifecycle](#role-based-access--institutional-lifecycle)
4. [Two-Stage CP-SAT Solver Engine](#two-stage-cp-sat-solver-engine)
5. [Solver Performance & Benchmarks](#solver-performance--benchmarks)
6. [Asynchronous Background Job Queue](#asynchronous-background-job-queue)
7. [OpenAPI & Public REST API](#openapi--public-rest-api)
8. [Audit Trail & Security Isolation](#audit-trail--security-isolation)
9. [Demo Mode & Live Benchmark UI](#demo-mode--live-benchmark-ui)
10. [Responsive Viewport Design](#responsive-viewport-design)
11. [Technology Stack & Data Model](#technology-stack--data-model)
12. [Repository Structure](#repository-structure)
13. [Local Development & CLI Reference](#local-development--cli-reference)
14. [Project Creator & License](#project-creator--license)

---

## The Problem & Solution

University timetabling requires assigning every section's course meetings into weekly day/slot combinations and physical rooms simultaneously without violating institutional rules:

- **Zero section clashes:** A student section cannot attend two meetings at once.
- **Zero instructor clashes:** An instructor cannot teach two overlapping classes.
- **Zero room clashes:** A room cannot host two meetings simultaneously.
- **Programme timetable windows:** Regular (daytime weekday), Extension Night (evening weekday), and Extension Weekend (Saturday–Sunday) sections obey distinct scheduling grids and lunch-break boundaries.
- **Room & department constraints:** Lab/lecture/studio room-type requirements, fixed room overrides, session-splitting across different days, and Architecture multi-instructor studio blocks must all be honored.
- **Soft availability preferences:** Instructor teaching-block availability (`Mon-AM`, `Tue-PM`, `Wed-Night`, etc.) is optimized as a soft objective rather than causing hard infeasibility when constraints are tight.

ScheduleCentral wraps this combinatorial optimization problem inside a governed operational workflow so generated timetables always remain drafts until reviewed, adjusted, and authorized by institutional leadership.

---

## Two-Stage Multi-Tenant SaaS Architecture

ScheduleCentral operates as an isolated multi-tenant SaaS platform (`Institution` entity) with a **two-stage access-context sign-in flow**:

1. **Stage 1 — Institution Context (`/Institution/Access` & `/Institution/Register`):**
   - Institutions can self-register (`Sign Up Institution`), provisioning an isolated tenant workspace (`Name`, normalized `Code`, Admin credentials, active academic period, and default `RoomTypes`).
   - Returning users enter their Institution Code or select an active workspace to set the active tenant context in session (`ActiveInstitutionId` / `ActiveInstitutionCode`).
2. **Stage 2 — Role Sign-In & Instructor Registration (`/Identity/Account/Login` & `/Account/RegisterInstructor`):**
   - Users authenticate into the selected institution's role workspace (`Admin`, `ProgramOfficer`, `Department`, `Instructor`, `TopManagement`).
   - Instructors can self-register (`RegisterInstructor`) for their institution; accounts remain pending until verified and approved by a Program Officer (`ProgramOfficer/InstructorApprovals`).
3. **Platform Administration (`/Platform/Tenants`):**
   - SuperAdmins can inspect platform-wide institutions, toggle active tenant status, and review tenant isolation health without leaking tenant records across organizations.

---

## Role-Based Access & Institutional Lifecycle

Each role receives tailored dashboards (`HomeController`), analytics (`AnalyticsController`), navigation menus, and workflow permissions:

| Role | Primary Responsibilities | Key Routes |
|---|---|---|
| **System Admin** | Manage institutional users, departments, rooms, room types, system audit logs, and solver benchmarks | `/Admin/ListUsers`, `/Admin/ManageDepartments`, `/Schedule/Audit`, `/Schedule/Benchmarks` |
| **Department Head** | Maintain department course catalog, build offerings by academic year/semester, configure batches/sections, assign instructors & room types, submit offerings | `/CourseCatalog`, `/CourseOffering` |
| **Program Officer** | Review/approve offerings, approve self-registered instructors, trigger background CSP solver, tweak draft grids via drag-and-drop with live conflict checks, process instructor swap requests, submit schedule for approval | `/ProgramOfficer`, `/ProgramOfficer/Index1`, `/ProgramOfficer/InstructorApprovals`, `/Schedule`, `/SwapRequest` |
| **Top Management** | Review submitted schedules, inspect historical schedules and audit logs, approve & publish (or reject with feedback) | `/ScheduleApproval`, `/Schedule/MeetingsHistory`, `/Schedule/Audit`, `/Schedule/Benchmarks` |
| **Instructor** | View personal weekly teaching schedule, configure AM/PM/Night availability preferences, propose empty-slot moves or peer instructor swaps | `/Instructor/MySchedule`, `/Instructor/Availability`, `/SwapRequest` |
| **Student / Public** | Search published schedules by year, programme, programme type, and section; export timetables to PDF; subscribe by email for schedule updates | `/Schedule/Public`, `/ScheduleSubscription`, `/api/v1/schedules/public` |

### End-to-End Scheduling Lifecycle

1. **Course Offerings (`Department`)** → Department Head configures courses, year batches, section counts, instructors, and room requirements, then submits (`OfferingStatus.Submitted`).
2. **Offering Approval (`ProgramOfficer`)** → Program Officer reviews contact hours and faculty load limits, approves offerings (`OfferingStatus.Approved`), and syncs `SemesterCourseAssignments`.
3. **Asynchronous Solving & Drag-and-Drop (`ProgramOfficer`)** → Program Officer queues CSP schedule generation (`POST /Schedule/Generate` → `202 Accepted`), monitors live completion via polling, and refines draft meetings on interactive section grids (`SchedulePublicationStatus.DraftGenerated`).
4. **Executive Authorization (`ProgramOfficer` → `TopManagement`)** → Submitted schedules (`Submitted`) are reviewed by Top Management and approved (`Approved`) or returned (`Rejected`).
5. **Publication, Swaps & Notifications (`Student` / `Instructor`)** → Approved timetables become immediately visible on `/Schedule/Public`, `/Instructor/MySchedule`, and `/api/v1/schedules/public`. Email subscribers (`ScheduleEmailSubscription`) receive update notifications whenever schedules publish or approved swap/move requests modify meetings.

---

## Two-Stage CP-SAT Solver Engine

Implementation: [`Services/ScheduleSolverService.cs`](Services/ScheduleSolverService.cs)

### Timeline Encoding

All candidate teaching slots are mapped onto a unified `0..65` flat timeline:

| Programme Format | Days | Slots per Day | Flat Index Range | Notes |
|---|---|---|---|---|
| **Regular** | Monday–Friday | 8 (`08:30–17:20`) | `0..39` | Lunch break guard between slot 4 (`12:20`) and slot 5 (`13:30`) for multi-slot non-Architecture sessions |
| **Extension Night** | Monday–Friday | 2 (`18:30–20:20`) | `40..49` | Weekday evening classes |
| **Extension Weekend** | Saturday–Sunday | 8 (`08:30–17:20`) | `50..65` | Weekend daytime classes with lunch-break boundary guard |

### Optimization Architecture

To scale cleanly beyond small single-department inputs, `SolveInternalWithStatus` uses a **two-stage decomposition** with an automatic **joint fallback**:

1. **Stage 1 — Exact Time Placement & Cumulative Room-Pool Capacity (`SolveDecomposedWithStatus`):**
   - Narrows each session's `startVar` domain explicitly via `Google.OrTools.Util.Domain.FromValues(candidateStarts)`.
   - Creates **one mandatory `FixedSizeIntervalVar`** per meeting session for section and instructor `AddNoOverlap` constraints (eliminating the `O(rooms)` duplicate optional interval blowup that previously multiplied section/instructor propagation cost).
   - Enforces `AddNoOverlap` on fixed-room assignments (`FixedRoomId`), enforces same-course different-day rules (`sessionDayVars[i] != sessionDayVars[j]`), and adds `AddCumulative(capacity)` bounds over every candidate room pool and over total campus rooms.
   - Minimizes soft instructor availability violations (`availabilityViolationLits`) across all available worker threads (`num_search_workers:0`).
2. **Stage 2 — Conflict-Free Room Assignment (`AssignRoomsToFixedIntervals`):**
   - Assigns concrete room IDs to Stage 1's fixed time intervals, prioritizing fixed rooms and tightest candidate sets first via fast deterministic interval coloring.
   - If greedy coloring encounters overlapping cross-type constraints, executes a compact Stage-2 CP-SAT room graph coloring pass over the fixed intervals (`max_time_in_seconds:3`).
3. **Joint Fallback (`SolveJointWithStatus`):**
   - If rare asymmetric union-of-room-types Hall conditions prevent Stage 2 room matching, falls back automatically to the monolithic joint CP-SAT formulation seeded with single-interval section/instructor propagators and `AddCumulative` pool constraints.

---

## Solver Performance & Benchmarks

Implementation: [`Services/SolverBenchmarkService.cs`](Services/SolverBenchmarkService.cs) · Live UI: `/Schedule/Benchmarks`

ScheduleCentral includes a reproducible benchmark runner (`SolverBenchmarkRunner`) that builds realistic multi-department, multi-room-type universities with varied Mon–Sun instructor availability patterns inside isolated in-memory SQLite databases and verifies `ConflictCount == 0` across every scheduled meeting.

### Observed Benchmark Results (`ScheduleCentral.exe --benchmark-solver`)

| Scenario | Before Refactor (`O(rooms)` optional intervals) | After Two-Stage Decomposed Solver | Output & Conflict Check |
|---|---|---|---|
| **Medium Campus** (3 Depts, 12 Sections, 48 Assignments, 18 Rooms, 20 Instructors) | `7681.5 ms` (`Optimal`) | **`1753.9 ms`** (`Optimal`, `2213.8 ms` total pipeline, `+63.17 MB`) | **48 / 48** scheduled · **96** meetings · **0 conflicts** |
| **Large University** (6 Depts, 36 Sections, 144 Assignments, 40 Rooms, 48 Instructors) | `16718.5 ms` (`Unknown`, timed out) | **`24279.4 ms`** (`Feasible`, `24368.0 ms` total pipeline, `+16.77 MB`) | **144 / 144** scheduled · **288** meetings · **0 conflicts** |

### Running Benchmarks

- **In-App UI:** Open `/Schedule/Benchmarks` (available in the sidebar as **Solver Performance** for `ProgramOfficer`, `TopManagement`, and `Admin`, and linked from the Schedule Workspace and Demo Guide) and click **Run Live Benchmark Suite**.
- **CLI:** `dotnet run -- --benchmark-solver` (prints JSON scenario metrics and exits).
- **REST API:** `GET /api/v1/benchmarks/solver` (`Admin` or `ProgramOfficer`).

---

## Asynchronous Background Job Queue

Implementation: [`Models/ScheduleGenerationJob.cs`](Models/ScheduleGenerationJob.cs), [`Services/ScheduleJobService.cs`](Services/ScheduleJobService.cs)

Running a 15–30 second CP-SAT optimization inside a synchronous HTTP POST request risks gateway timeouts and blocks request threads. ScheduleCentral decouples solving from HTTP requests:

1. `POST /Schedule/Generate` validates tenant permissions and term guards, enqueues a `ScheduleGenerationJob` into a bounded/unbounded in-memory `Channel<Guid>` (`IScheduleJobQueue`), records a `ScheduleGenerationQueued` audit event, and returns immediately (`202 Accepted` JSON `{ jobId, status }` for AJAX callers, or redirect with active job banner).
2. `ScheduleSolverBackgroundService` (`BackgroundService`) dequeues jobs sequentially, restores either the tenant's PostgreSQL context (`BackgroundInstitutionId`) or the originating Demo Mode SQLite connection (`DemoDbConnection`), runs `ScheduleSolverService`, updates `IScheduleJobStore`, and logs `ScheduleGenerationSucceeded` or `ScheduleGenerationFailed` to `AuditLogs`.
3. `Views/Schedule/Index.cshtml` polls `GET /Schedule/JobStatus?jobId=...` automatically until terminal status (`Succeeded` / `Failed`) and reloads the workspace with the new draft publication.

---

## OpenAPI & Public REST API

Implementation: [`Controllers/Api/PublicScheduleApiController.cs`](Controllers/Api/PublicScheduleApiController.cs)

Swashbuckle (`Swashbuckle.AspNetCore` `6.6.2`) exposes interactive API documentation and OpenAPI JSON for `[ApiController]` endpoints:

- **Swagger UI:** `/api-docs`
- **OpenAPI Specification:** `/swagger/v1/swagger.json`

| Method | Endpoint | Auth Scope | Description |
|---|---|---|---|
| `GET` | `/api/v1/institutions` | Public (`AllowAnonymous`) | Lists all active institutions (`Id`, `Code`, `Name`) |
| `GET` | `/api/v1/schedules/filters` | Public (`AllowAnonymous`) | Returns available academic years, departments/programs, and scheduled sections for an institution (`institutionCode` or `institutionId`) |
| `GET` | `/api/v1/schedules/public` | Public (`AllowAnonymous`) | Returns the latest `Approved` schedule publication meetings filtered by institution, year, semester, or `sectionId` |
| `GET` | `/api/v1/schedules/jobs/{jobId}` | `ProgramOfficer`, `Admin` | Returns status & metrics of a background solver job strictly scoped to `CurrentInstitutionId` (`404` across tenants) |
| `GET` | `/api/v1/benchmarks/solver` | `Admin`, `ProgramOfficer` | Executes `SolverBenchmarkRunner.RunStandardSuiteAsync` and returns JSON timing/conflict metrics |

---

## Audit Trail & Security Isolation

Implementation: [`Models/AuditLog.cs`](Models/AuditLog.cs), [`Services/IAuditService.cs`](Services/IAuditService.cs), [`Services/ITenantContext.cs`](Services/ITenantContext.cs)

### Comprehensive Audit Logging

Every tenant-scoped domain and security mutation writes an immutable `AuditLog` record indexed by `(InstitutionId, TimestampUtc)`:

- **Categories:** `Auth`, `Tenant`, `Platform`, `Offering`, `Approval`, `Swap`, `Admin`, `Solver`.
- **Tracked Events:** Login success/lockout/failures, instructor registration & approvals, institution onboarding & workspace switches, platform tenant toggles, offering approvals/rejections, draft schedule queueing/completion/submission, Top Management approvals/rejections, swap requests/reviews, department/user admin actions, and benchmark runs.
- **Audit Viewer (`/Schedule/Audit`):** Combines `SystemAuditLogs` (filterable by `auditCategory`) with meeting-level `ScheduleChangeLogs` for Top Management and Admins.

### Tenant Isolation Enforcement

- All domain entities implement `ITenantScoped` (`InstitutionId`).
- `ApplicationDbContext` applies automatic EF Core global query filters bound to `ITenantContext.CurrentInstitutionId` (supporting HTTP claims/session and background worker `BackgroundInstitutionId`).
- Active primary-key `.FindAsync(...)` lookups on tenant-scoped entities were audited and eliminated in favor of explicit `InstitutionId == instId` predicates; all `UserManager` lookups (`FindByIdAsync`, `GetUsersInRoleAsync`) explicitly assert `user.InstitutionId == instId`.
- Demo Mode exposes an explicit rate-limiting policy (`DemoRateLimit`, fixed window `30 req/min` per session) and clean HTTP status error pages (`401`, `403`, `404`, `500`) without leaking exception stack traces in production.

---

## Demo Mode & Live Benchmark UI

Implementation: [`Controllers/DemoController.cs`](Controllers/DemoController.cs), [`Middleware/DemoAuthMiddleware.cs`](Middleware/DemoAuthMiddleware.cs), [`Services/DemoDataSeeder.cs`](Services/DemoDataSeeder.cs)

Demo Mode lets evaluators switch roles instantaneously without creating accounts or affecting the live PostgreSQL database:

- **Session-Isolated SQLite Memory DB:** Each demo session receives a dedicated in-memory SQLite database (`DemoDbContextConnectionCache`) pre-seeded with realistic departments, rooms, courses, instructors, offerings, and assignments.
- **Interactive 7-Step Guide (`/Demo/Guide`):** Walks evaluators through:
  1. `Department` → Prepare & submit course offerings.
  2. `ProgramOfficer` → Approve offerings, run the async CSP solver, drag-and-drop tweak sessions, or launch `/Schedule/Benchmarks`.
  3. `ProgramOfficer` → Submit draft timetable for executive review.
  4. `TopManagement` → Authorize & publish (or reject) the schedule.
  5. `Instructor` → Manage availability and propose empty-slot/peer swap requests.
  6. `Student` → Filter published schedules, export PDF, and subscribe for email notifications.
  7. `Guest` → `ProgramOfficer` → Review multi-tenant portal flow and self-registered instructor approvals.
- **Role Switching & Reset:** Switch roles anytime while keeping your current session edits (`Demo/SwitchRole`), or wipe and re-seed via `POST /Demo/Reset`.

---

## Responsive Viewport Design

Layout rendering adapts automatically between operational grids and everyday user views via `ViewData["MobileViewport"]`:

- **Mobile-Responsive (`width=device-width, initial-scale=1.0`):** Landing page (`Home/Index`), Feature pages (`Home/Feature`), Demo Guide (`Demo/Guide`), Institution & Identity Auth (`Institution/Access`, `Institution/Register`, `Identity/*`, `Account/RegisterInstructor`, `Account/RegistrationPending`), Public Schedule Viewer (`Schedule/Public`), and Instructor portals (`Instructor/MySchedule`, `Instructor/Availability`, `SwapRequest/Index`, `SwapRequest/Create`).
- **Desktop Workspace Default (`width=1200`):** Dense multi-column scheduling grids, offering planning tables, audit logs, and analytics dashboards.

---

## Technology Stack & Data Model

| Layer | Technology |
|---|---|
| Backend Framework | ASP.NET Core 8.0 MVC & Razor Pages |
| Optimization Solver | Google OR-Tools CP-SAT (`Google.OrTools` `9.11.4210`) |
| ORM & Database | Entity Framework Core 8 + PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`) |
| Demo & Benchmark Store | In-Memory SQLite (`Microsoft.EntityFrameworkCore.Sqlite`) |
| Auth & Identity | ASP.NET Core Identity + Custom Claims Principal Factory + Two-Stage Tenant Session |
| API Documentation | Swashbuckle / OpenAPI (`Swashbuckle.AspNetCore` `6.6.2`) |
| Frontend Assets | Bootstrap 5, Bootstrap Icons, custom harmonized stylesheets (`wwwroot/css`), TypeScript/React tooling (`package.json`, `webpack.config.js`) |
| Deployment | Docker (`Dockerfile`), Linux/Windows compatible |

### EF Core Migrations

- `20260519083438_InitialCommit` — Core scheduling, academic structure, Identity, publications, meetings, swap requests, and subscriptions schema.
- `20261211081245_AddMultiTenantInstitutions` — `Institutions` table, `InstitutionId` tenant columns, indexes, and multi-tenant isolation wiring.
- `20261211172214_AddAuditLogs` — `AuditLogs` table and `(InstitutionId, TimestampUtc)` composite index.

---

## Repository Structure

```text
ScheduleCentral/
├── Areas/Identity/Pages/        # Sign-in, profile settings, and 2FA Razor Pages
├── Controllers/
│   ├── Api/                     # PublicScheduleApiController (/api/v1/* + OpenAPI DTOs)
│   └── *.cs                     # MVC controllers (Home, Institution, Platform, Demo, Schedule, ProgramOfficer, Admin, Analytics, ...)
├── Data/                        # ApplicationDbContext (tenant query filters) & design-time factory
├── Middleware/                  # DemoAuthMiddleware (session SQLite DB + ClaimsPrincipal)
├── Migrations/                  # EF Core PostgreSQL migrations
├── Models/                      # Domain entities (Institution, AuditLog, ScheduleGenerationJob, ScheduleMeeting, ...)
├── Services/
│   ├── ScheduleSolverService.cs # Two-stage CP-SAT solver & timeline/session engine
│   ├── ScheduleJobService.cs    # Channel-based background solver worker & tenant job store
│   ├── SolverBenchmarkService.cs# Reproducible Medium & Large university benchmark runner
│   ├── IAuditService.cs         # Tenant-scoped audit logger
│   ├── ITenantContext.cs        # HTTP + background worker tenant resolution
│   └── *.cs                     # DataSeeder, DemoDataSeeder, NotificationService, ScheduleSubscriptionService, ...
├── ViewModels/                  # Strongly typed MVC & analytics view models
├── Views/                       # Razor views (Home, Demo, Institution, Schedule, Instructor, SwapRequest, Analytics, ...)
├── wwwroot/                     # Static CSS/JS assets and compiled bundles
├── Dockerfile                   # Multi-stage container build
├── Program.cs                   # DI, Swagger/OpenAPI, RateLimiter, BackgroundService, CLI benchmark entrypoint
└── ScheduleCentral.csproj
```

---

## Local Development & CLI Reference

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL](https://www.postgresql.org/) (for persistent multi-tenant mode; Demo Mode runs out-of-the-box with in-memory SQLite even without PostgreSQL)
- [Node.js & npm](https://nodejs.org/) (if modifying frontend bundles)

### Setup & Run

```bash
# 1. Clone the repository
git clone https://github.com/mickheas/ScheduleCentral.git
cd ScheduleCentral

# 2. Configure PostgreSQL connection string via user secrets
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=schedulecentral;Username=YOUR_USER;Password=YOUR_PASSWORD"

# 3. Restore dependencies & build frontend assets
dotnet restore
npm ci
npm run build

# 4. Apply Entity Framework Core migrations (optional if using auto-migrate on startup)
dotnet ef database update

# 5. Run the web application
dotnet run
```

### Useful Endpoints & CLI Commands

| Action | Command / URL |
|---|---|
| Run large-scale solver benchmark suite (CLI JSON output) | `dotnet run -- --benchmark-solver` |
| Open interactive Swagger UI | `http://localhost:<port>/api-docs` |
| Fetch raw OpenAPI JSON specification | `http://localhost:<port>/swagger/v1/swagger.json` |
| Launch guided Demo Mode | `http://localhost:<port>/Demo/Guide` |
| Open live Solver Benchmarks UI (in Demo PO/Admin or signed-in workspace) | `http://localhost:<port>/Schedule/Benchmarks` |
| Open System & Schedule Audit Trail | `http://localhost:<port>/Schedule/Audit` |

---

## Project Creator & License

**Created and developed by Micheás Aragaw.**

- Portfolio: <https://mikyashq.vercel.app/>
- Live Application: <https://schedulecentral.onrender.com/>
- Repository: <https://github.com/mickheas/ScheduleCentral>

Licensed under the **MIT License**.

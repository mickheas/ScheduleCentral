# ScheduleCentral

**Constraint-based university timetabling and academic schedule management.**

ScheduleCentral is a university scheduling platform built around a difficult resource-allocation problem: assigning course meetings to days, time slots, instructors, and rooms while respecting institutional rules and avoiding collisions.

It combines an automated scheduling engine with the operational workflow around a university timetable: course-offering preparation, schedule generation, human review, executive approval, publication, instructor coordination, and student access.

<p align="center">
  <a href="https://schedulecentral.onrender.com/">Live Application</a> ·
  <a href="https://schedulecentral.onrender.com/Demo/Guide">Guided Demo</a> ·
  <a href="https://schedulecentral.onrender.com/Home/Feature/automated-scheduling">How Scheduling Works</a> ·
  <a href="https://github.com/mickheas/ScheduleCentral">Source Code</a>
</p>

---

## The problem

A university timetable is not simply a list of classes placed into a weekly grid. Every scheduled meeting consumes several shared resources at once:

- A student section must not be assigned two classes at the same time.
- An instructor cannot teach two meetings that overlap.
- A room cannot host two meetings at once.
- Course contact hours must be represented by the required meeting sessions.
- Room assignments and available time windows must be compatible with the course and academic programme.
- Regular, evening-extension, and weekend-extension programmes can follow different timetable structures.

These dependencies make university course timetabling a combinatorial optimization problem. ScheduleCentral models a scheduling instance as a constraint-based optimization problem and uses Google OR-Tools CP-SAT to search for a feasible assignment.

The goal is not only to produce a timetable grid. It is to make schedule generation part of a controlled institutional process.

## Try the application

The hosted application includes a role-based demo mode. The guided walkthrough is the best starting point because it demonstrates how the roles and workflows connect.

1. Open the [ScheduleCentral application](https://schedulecentral.onrender.com/).
2. Choose **Try Demo Mode**.
3. Select a role or start the [step-by-step demo guide](https://schedulecentral.onrender.com/Demo/Guide).
4. Follow the lifecycle from course-offering submission to schedule publication and student access.

Demo mode keeps changes made while switching roles within the same demo session. Use the reset control in the demo interface to start the walkthrough again.

## Core capabilities

### 1. Constraint-based schedule generation

The scheduling engine uses **Google OR-Tools CP-SAT**. It models each meeting session with a candidate start time and a room assignment, then applies constraints to the resulting intervals.

The current implementation includes:

- No-overlap constraints for each student section, instructor, and room.
- Candidate time slots based on the programme's timetable format.
- Session-length handling based on assigned course contact hours and course-specific rules.
- Session separation rules for split meetings.
- Room candidate selection based on fixed room assignments and configured room requirements.
- Instructor availability preferences represented as a soft objective.

The solver minimizes the number of selected meeting sessions that fall outside an instructor's recorded availability. Availability is therefore a **soft preference in the current implementation**, not an absolute prohibition. This allows the model to return a feasible timetable when strict adherence to every preference would otherwise make the instance infeasible.

The solver currently has a 10-second time limit. It accepts both `FEASIBLE` and `OPTIMAL` solver outcomes. A feasible result satisfies the model's hard constraints, but it does not imply that the solver proved the globally best possible timetable before the time limit.

Implementation: [`ScheduleSolverService.cs`](https://github.com/mickheas/ScheduleCentral/blob/master/Services/ScheduleSolverService.cs).

### 2. Academic timetable formats

The solver uses separate time ranges for the supported programme structures:

| Programme format | Scheduling window |
|---|---|
| Regular | Monday–Friday, 8 periods per day |
| Extension night | Monday–Friday, 2 evening periods per day |
| Extension weekend | Saturday–Sunday, 8 periods per day |

The timetable model also accounts for session boundaries and the lunch break configured for applicable regular and weekend sessions.

### 3. Academic offering and section management

Department Heads prepare course offerings for an academic period. Offerings can include year batches, sections, assigned instructors, contact-hour information, and room requirements. Submitted offerings move to the Program Officer for review before they are used for schedule generation.

The system represents academic structures such as departments, courses, offerings, batches, sections, rooms, semester assignments, and scheduled meetings as separate domain concepts.

### 4. Human review and timetable adjustment

Automated generation produces a draft schedule workspace rather than publishing a timetable immediately. Program Officers can inspect the generated grids and make manual adjustments using the timetable interface. The application checks for scheduling conflicts during these adjustments.

This keeps the solver responsible for generating a candidate arrangement while preserving institutional review and decision-making.

### 5. Approval, publication, and audit history

The scheduling lifecycle includes a multi-stage workflow:

1. A Department Head submits course offerings.
2. A Program Officer reviews and approves the offerings.
3. The Program Officer generates and adjusts a draft timetable.
4. The Program Officer submits the schedule for authorization.
5. Top Management approves or rejects the proposed publication.
6. Approved schedules become available through instructor and public timetable views.

The application also provides schedule history and audit views for reviewing timetable changes and publication decisions.

### 6. Instructor coordination

Instructors can view their published schedules, record weekly availability preferences, and submit requests to move a meeting to an empty slot or swap meetings with another instructor. Program Officers review these requests. Approved changes update the published timetable and trigger subscriber notifications.

Instructor self-registration is also supported. Newly registered instructors remain pending until a Program Officer or System Admin verifies and approves the account.

### 7. Student and public timetable access

Students and public visitors can search published timetables by academic year, programme, programme type, and section. The public schedule view supports PDF export and email subscriptions for schedule publication or update notifications.

### 8. Role-based access

The application exposes dedicated workflows for the following roles:

| Role | Main responsibilities |
|---|---|
| System Admin | Manage system users and departments |
| Program Officer | Review offerings, generate and adjust schedules, manage instructor approvals and swap requests, submit schedules for authorization |
| Department Head | Manage the department course catalog, prepare offerings, configure batches and sections, assign instructors and room requirements |
| Instructor | View assigned schedules, maintain availability preferences, request schedule moves or swaps |
| Top Management | Review, approve, or reject schedule publication and inspect audit information |
| Student / Public | Browse published schedules, export timetables, and subscribe to updates |

## How the scheduling model works

At a high level, the scheduling service follows this process:

1. **Load the active academic period.** The service retrieves semester assignments associated with approved course offerings.
2. **Prepare solver inputs.** It gathers section, course, instructor, room, contact-hour, and availability information.
3. **Create meeting-session decisions.** Course assignments are expanded into one or more sessions according to the current session-splitting rules.
4. **Build candidate placements.** Each session receives candidate start times within the applicable timetable window and candidate rooms based on its room data.
5. **Build the CP-SAT model.** The model selects one start time and one room for each session and applies interval no-overlap constraints across sections, instructors, and rooms.
6. **Optimize the soft preference.** The objective minimizes the number of selected sessions that violate recorded instructor availability preferences.
7. **Solve and persist a draft.** A feasible or optimal solution is saved as a draft schedule publication. It still passes through the Program Officer and Top Management workflow before publication.

This separation between schedule generation and publication is deliberate: a solver can produce a mathematically valid candidate, while institutional users remain responsible for reviewing and authorizing the timetable.

## Technology stack

| Layer | Technology |
|---|---|
| Application backend | ASP.NET Core 8 MVC and Razor Pages |
| Scheduling | Google OR-Tools CP-SAT |
| Authentication and authorization | ASP.NET Core Identity with role support |
| Data access | Entity Framework Core 8 |
| Persistent database | PostgreSQL through Npgsql |
| Demo data store | SQLite-backed demo context |
| Interactive frontend components | React, TypeScript tooling, Webpack, Headless UI, Heroicons |
| Deployment | Docker-compatible application, hosted on Render |

The application uses PostgreSQL for its normal configured database connection. Demo mode selects a separate SQLite connection for the active demo session.

## Repository structure

```text
ScheduleCentral/
├── Areas/Identity/Pages/  # Identity UI pages
├── Controllers/           # MVC controllers
├── Data/                  # EF Core context and data initialization
├── Middleware/            # Request middleware, including demo handling
├── Migrations/            # Entity Framework Core migrations
├── Models/                # Domain and persistence models
├── Services/              # Scheduling, instructor, notification, and support services
├── ViewModels/            # View-specific models
├── Views/                 # MVC views
├── wwwroot/               # Static assets and compiled frontend resources
├── Dockerfile
├── Program.cs             # Dependency injection and application pipeline
├── ScheduleCentral.csproj
├── package.json
└── webpack.config.js
```

## Run locally

### Prerequisites

- .NET 8 SDK
- PostgreSQL
- Node.js and npm
- Git

### 1. Clone the repository

```bash
git clone https://github.com/mickheas/ScheduleCentral.git
cd ScheduleCentral
```

### 2. Configure the database connection

The application reads its persistent PostgreSQL connection from `ConnectionStrings:DefaultConnection`.

For local development, configure it with .NET user secrets rather than committing credentials:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=schedulecentral;Username=YOUR_USER;Password=YOUR_PASSWORD"
```

Create the PostgreSQL database before starting the application. Keep credentials and any production service configuration out of source control.

### 3. Restore .NET dependencies

```bash
dotnet restore
```

### 4. Install and build frontend dependencies

```bash
npm ci
npm run build
```

### 5. Start the application

```bash
dotnet run
```

On startup, the application runs the configured Entity Framework Core migrations and initializes seed data. Check the console output for the local URL and any database or configuration errors.

## Project design

A few design choices shape the application:

- **Institutional ownership of the timetable:** Program Officers coordinate schedule generation and changes. Instructors can request changes, but do not independently publish or own the institutional timetable.
- **Solver output is a draft:** Generated schedules pass through review and authorization before becoming public.
- **Hard constraints and preferences are treated differently:** Resource and section overlaps are hard constraints; instructor availability is currently optimized as a soft preference.
- **Operational workflows are part of the product:** Course offerings, approvals, schedule history, instructor coordination, and student subscriptions are integrated with the scheduling engine rather than treated as unrelated modules.
- **Academic entities are modelled separately:** Courses, offerings, sections, rooms, instructors, and schedule publications have distinct responsibilities in the domain model.

## Current solver notes

These implementation details are worth understanding when evaluating or extending the project:

- The CP-SAT search is capped at 10 seconds in the current service.
- The application accepts a feasible solution even when optimality has not been proven.
- Instructor availability is a soft objective. It is not currently enforced as a hard constraint.
- When no room matches a configured room-type requirement, the current candidate-room builder falls back to the full room list. If strict room-type enforcement is required, this behavior should be changed to report an infeasible room requirement instead.
- No benchmark results are published in this README. Solver performance should be evaluated against reproducible scheduling instances before making scalability or optimality claims.

## Potential research and engineering directions

- Publish benchmark instances and measure solve time as the number of sessions, instructors, and rooms increases.
- Compare feasible and optimal outcomes under different solver time limits.
- Improve diagnostics for infeasible or difficult scheduling instances.
- Experiment with weighted preferences for instructor availability and other institutional priorities.
- Evaluate alternative search parameters and modelling strategies in OR-Tools CP-SAT.
- Add automated tests for constraint validity and regression cases.

## Project creator

**Created and developed by Micheás Aragaw.**

The project brings together constraint-based optimization, backend engineering, relational data modelling, role-based workflows, and the design of a usable academic scheduling product.

- Portfolio: <https://mikyashq.vercel.app/>
- Live application: <https://schedulecentral.onrender.com/>
- Repository: <https://github.com/mickheas/ScheduleCentral>

## License

This project is licensed under the MIT License.
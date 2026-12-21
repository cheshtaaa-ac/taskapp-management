# TaskApp: Hierarchical Task Management for Companies

A responsive, multi-user task management web application. A company administrator registers a workspace, adds employees with roles and reporting managers, and authorised managers assign work down their reporting tree. Employees update the tasks assigned to them, and dashboards show workload, overdue work and progress.

- **Live application:** https://taskapp-management.onrender.com/
- **Repository:** https://github.com/cheshtaaa-ac/taskapp-management

## Features

- **Authentication:** Sign up, sign in, sign out, password reset by email link, password hashing (ASP.NET Core Identity), protected routes and anti-forgery tokens on all forms.
- **Company workspace:** Each company is an isolation boundary. Every user and task belongs to one company, and every query is scoped by company.
- **Company registration:** GSTIN is mandatory for the owner. The format is validated, duplicate GSTINs are rejected, and the details are shown on a read-only review screen. The company is created only after the owner confirms. The lookup source and timestamp are stored with the company.
- **Employee management (Admin):** Add employees, edit name, team and role, set the reporting manager, and deactivate with confirmation. Reporting cycles are rejected on the server.
- **Hierarchy and permissions:** Admin, Manager, Team Lead and Employee roles, enforced on the server.
- **Tasks:** Create, view, edit, assign, reassign, set priority and due date, and update status (Todo, In progress, In review, Done).
- **Task visibility:** A user sees tasks they created, tasks assigned to them, and tasks assigned to people they supervise.
- **Dashboard:** Assigned to me, created by me, overdue, in progress and completed, each linking to a filtered task list.
- **Responsive UI:** Sidebar on desktop, slide-in menu on tablet and phone, tables scroll inside their own container, colour-coded status and priority tags.

## Tech stack

| Layer | Choice |
|---|---|
| Framework | ASP.NET Core MVC (C#), Razor views |
| Data access | Entity Framework Core |
| Authentication | ASP.NET Core Identity (cookie sessions, PBKDF2 password hashing) |
| Database | PostgreSQL in production (Neon), SQLite for local development |
| UI | Bootstrap 5 with a custom stylesheet (`wwwroot/css/site.css`) |
| Hosting | Render (Docker) and Neon (PostgreSQL) |

**Why a relational database:** The data is strongly relational (company, users, a manager that points to another user, tasks that point to a creator and an assignee). Foreign keys, unique indexes (GSTIN, email) and transactions keep that data consistent. SQLite is used locally so no database server is needed to run the project.

## Architecture

```text
Controllers/   Account, Employees, Tasks, Home (request handling and validation)
Models/        Company, AppUser, WorkTask
Data/          Db (EF Core and Identity context, relationships, unique index on GSTIN)
Services/      Hierarchy (who can see and assign to whom), Mailer, IGstLookup (lookup abstraction), Fmt
Views/         Razor views, one folder per controller, shared layout
wwwroot/       Static files and site.css
Program.cs     Service registration, middleware, role seeding
```

The reporting-scope rules live in one place, `Services/Hierarchy.cs`. Controllers call it for both the task list and the dashboard, so the same rule decides what a user can see and whom they can assign to.

## Roles and permission matrix

| Action | Admin | Manager | Team Lead | Employee |
|---|---|---|---|---|
| Manage employees, roles, reporting lines | Yes | No | No | No |
| View tasks | All company tasks | Own, created and all downstream reports' tasks | Own, created and direct reports' tasks | Tasks assigned to them |
| Create a task | Yes | Yes | Yes | No |
| Assign a task to | Any active user in the company | Any downstream report | Direct reports only | Nobody |
| Edit or reassign a task | Any company task | Tasks they created or downstream tasks | Tasks they created or direct reports' tasks | No |
| Update task status | Any visible task | Any visible task | Any visible task | Their assigned tasks |

All checks run on the server. The assignee in a create or reassign request must be inside the caller's allowed set, and every task and employee lookup is filtered by the caller's company, so changing an ID in a URL or form returns 404 or 403.

## Data model

- **Company:** Id, Gstin (unique), LegalName, TradeName, Status, Address, FetchSource, FetchedAt.
- **AppUser (extends IdentityUser):** FullName, CompanyId, ManagerId (self reference), Department, Active.
- **WorkTask:** Title, Details, Status, Priority, Due, CompanyId, CreatorId, AssigneeId.
- Foreign keys from tasks and users use restricted deletes. Email is unique through Identity, and GSTIN is unique through a database index.

## Local setup

Requirements: [.NET SDK](https://dotnet.microsoft.com/download) (the version in `TaskApp.csproj`) and Git.

```bash
git clone https://github.com/cheshtaaa-ac/taskapp-management.git
cd taskapp-management
dotnet restore
dotnet run
```

Open the URL printed in the terminal (for example, `http://localhost:5010`).

- On first start the app creates `app.db` (SQLite) and the four roles automatically. There is no separate migration step.
- To start with a clean database, stop the app and delete `app.db`.
- Password reset: if SMTP is not configured, the reset link is printed in the terminal instead of being emailed.

Optional local email settings (stored outside the repository):

```bash
dotnet user-secrets init
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:User" "you@example.com"
dotnet user-secrets set "Smtp:Pass" "your-app-password"
```

## Configuration

All secrets come from environment variables. See `.env.example` for the names. Never commit real values.

| Variable | Purpose |
|---|---|
| `ConnectionStrings__Pg` | PostgreSQL connection string. When empty, the app uses local SQLite. |
| `Smtp__Host`, `Smtp__User`, `Smtp__Pass` | Mail server for password reset emails. |
| `PORT` | Port the app listens on. Render sets this automatically. |

## Deployment (Render and Neon)

1. **Database:** Create a free project on [Neon](https://neon.tech) and copy the connection string. The app converts the PostgreSQL URL format itself.
2. **Source:** Push this repository to GitHub.
3. **Web service:** On [Render](https://render.com), choose **New > Web Service**, connect the repository, pick the **Docker** runtime and the **Free** instance type. Render builds from the `Dockerfile` in the repository root.
4. **Environment variables:** Add `ConnectionStrings__Pg`, `Smtp__Host`, `Smtp__User` and `Smtp__Pass`.
5. **Deploy:** Render builds and starts the service. The first start creates the tables in Neon and seeds the roles.
6. Every push to the main branch redeploys automatically.

Production notes:

- The free Render instance sleeps after about 15 minutes without traffic, so the first request afterwards can take around a minute.
- HTTPS is terminated by Render. The app reads the forwarded headers so generated links (such as password reset) use `https`.
- Data lives in Neon, so restarting or redeploying the service does not delete it.

## Demo accounts

| Role | Email | Password |
|---|---|---|
| Admin | `testcompany@example.com` | `Test@12345` |
| Manager | `demo.manager@test.com` | `Manager@123` |
| Team Lead | `demo.lead@test.com` | `Lead@123` |
| Employee | `demo.employee@test.com` | `Employee@123` |

These are demo credentials. They must match the accounts created in the deployed application. Change temporary passwords before using real company data.

## GST lookup

The user enters a GSTIN. The server opens the official Search Taxpayer page in headless Chromium (Playwright), shows the portal's CAPTCHA image, and submits what the user types. The details are read from the result page, held in the server session, and saved only after the owner confirms. The source URL, a SHA-256 of the result page text and the fetch time are stored with the company. The CAPTCHA is never solved, stored or logged.

First-time local setup: `dotnet build`, then `dotnet run -- install-browser`.

Limitations: This automates the public portal page and is not an official API, so it can break if the page changes. At most 2 lookups run at once, sessions last 5 minutes, and the app must run as a single instance. Automated access should only be used if permitted by the portal's applicable terms.

## Known limitations

- Employees are added by the admin with a temporary password; there is no emailed invitation link.
- Comments, activity timeline, notifications, attachments and CSV/PDF export are not implemented.
- Task filters are the dashboard categories (assigned, created, overdue, in progress, completed); there is no free-text search or column sorting.
- Deactivating an employee blocks new sign-ins, but an employee who is already signed in stays signed in until their session expires.
- A non-admin opening an Admin-only page sees a 404 page instead of a styled "access denied" page. No data is exposed.
- Sessions on the free Render instance can reset when the service restarts, so users may need to sign in again.
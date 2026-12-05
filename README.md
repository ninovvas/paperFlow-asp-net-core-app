# PaperFlow

> A research paper management web application for discovering publications, organizing a personal library, and tracking reading progress.

![.NET Version](https://img.shields.io/badge/.NET-10-purple)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET_Core_MVC-10-blue)
![Database](https://img.shields.io/badge/Database-SQL_Server-lightgrey)
![License](https://img.shields.io/badge/License-MIT-green)
![Docker](https://img.shields.io/badge/Docker-Compose-blue)

## Table of Contents

- [About the Project](#about-the-project)
- [Technologies Used](#technologies-used)
- [Prerequisites](#prerequisites)
- [Getting Started](#getting-started)
- [Project Structure](#project-structure)
- [Architecture Overview](#architecture-overview)
- [Database Schema](#database-schema)
- [Features](#features)
- [Usage](#usage)
- [Database Setup](#database-setup)
- [Configuration](#configuration)
- [User Roles and Administration](#user-roles-and-administration)
- [Password Recovery and Email Configuration](#password-recovery-and-email-configuration)
- [Docker Deployment](#docker-deployment)
- [Test Results and Code Coverage](#test-results-and-code-coverage)
- [Additional Implemented Features](#additional-implemented-features)
- [Security and Deployment](#security-and-deployment)
- [License](#license)
- [Contact](#contact)

## About the Project

PaperFlow helps students and researchers keep track of scientific publications without maintaining a separate collection of bookmarks, PDFs, and reading notes. Users can search arXiv, Crossref and OpenAlex, import publications, manually create paper records, and manage a private research library. Reading status, page progress, deadlines, notes, ratings, and statistics make it easier to follow ongoing research work.

PaperFlow uses ASP.NET Core MVC, Entity Framework Core with SQL Server, and ASP.NET Core Identity. It includes a public landing page and information pages, while personal research functions require an account. In addition to the main MVC application, PaperFlow provides administrative workflows, real-time import notifications, password recovery and a local Docker Compose deployment.

## Technologies Used

| Technology | Version / Details | Purpose |
|---|---|---|
| C# / .NET | .NET 10 (`net10.0`) | Application runtime and language |
| ASP.NET Core MVC | .NET 10 | Controllers and Razor Views |
| ASP.NET Core Identity | .NET 10 | Registration, authentication and account management |
| Entity Framework Core | 10.x | SQL Server ORM, relationships, and migrations |
| Microsoft SQL Server / SQL Server LocalDB | Local installation | Persistent relational database |
| SQL Server 2022 Express (container) | Docker deployment | Database in the containerized environment |
| Bootstrap | Bootstrap 5 | Responsive page layout and forms |
| Razor Views and Razor Pages | ASP.NET Core | MVC UI and Identity account pages |
| JavaScript / jQuery Validation | Bundled frontend assets | Interactive search and form validation |
| Chart.js | Statistics dashboard | Library and reading activity charts |
| Modernize | Customized Bootstrap-based theme | Application layout, sidebar and dark mode |
| arXiv API | External service | Publication search and import |
| Crossref REST API | External service | Publication and DOI metadata search |
| OpenAlex API | External service | Scholarly works search and import |
| ASP.NET Core SignalR | .NET 10 | Real-time, user-specific import notifications |
| SMTP / Mailpit | Configurable / local development | Password recovery email delivery and testing |
| Docker Compose | Compose v2 | Multi-container deployment |
| Caddy | Docker image | Local HTTPS reverse proxy and WebSocket forwarding |
| NUnit and ASP.NET Core test infrastructure | Test projects | Unit, web and integration tests |


## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Visual Studio 2022](https://visualstudio.microsoft.com/) with ASP.NET and web development workload, or VS Code with the C# extension
- SQL Server Express (`.\SQLEXPRESS`, tested), Developer Edition, or SQL Server LocalDB (Windows alternative)
- [Git](https://git-scm.com/)
- An internet connection for restoring NuGet packages and searching arXiv
- `dotnet-ef` CLI tool if applying migrations using the command line
- For the alternative Docker deployment: Docker Desktop with Linux containers / WSL2, or Docker Engine and Compose v2
- For local password recovery testing: Mailpit (can run as a Docker container)

## Getting Started

### 1. Clone the repository

```powershell
git clone https://github.com/ninovvas/paperFlow-asp-net-core-app.git
cd paperFlow-asp-net-core-app
```

### 2. Restore dependencies

Run from the repository root:

```powershell
dotnet restore PaperFlow.Web/PaperFlow.Web.csproj
```

### 3. Configure SQL Server

PaperFlow reads **`ConnectionStrings:DefaultConnection`**. A local SQL Server Express installation can use the database name `PaperFlowDb`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=PaperFlowDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;Encrypt=False;"
  }
}
```

Use the connection string in `PaperFlow.Web/appsettings.Development.json`, or supply it through the environment variable `ConnectionStrings__DefaultConnection` (see [Configuration](#configuration)). Do not commit personal credentials. Start the local `SQL Server (SQLEXPRESS)` service before applying migrations.

**LocalDB alternative:**

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=PaperFlowDb;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

The same configuration can be supplied through an environment variable named `ConnectionStrings__DefaultConnection`. Do not commit credentials or machine-specific private configuration.

> The database name `PaperFlowDb` is just the database name; the `--context` command argument must use the C# context class `PowerFlowDbContext`. The default connection string must point to an available SQL Server instance.

### 4. Apply the existing migrations

If the EF Core CLI tool is not installed:

```powershell
dotnet tool install --global dotnet-ef --version "10.*"
```

Check the installed tool and, if needed, list the existing migrations:

```powershell
dotnet ef --version
dotnet ef migrations list --project PaperFlow.Data/PaperFlow.Data.csproj --startup-project PaperFlow.Web/PaperFlow.Web.csproj --context PowerFlowDbContext
```

Then run from the repository root:

```powershell
dotnet ef database update --project PaperFlow.Data/PaperFlow.Data.csproj --startup-project PaperFlow.Web/PaperFlow.Web.csproj --context PowerFlowDbContext
```

The repository includes the existing ASP.NET Core Identity and PaperFlow domain-model migrations.

### 5. Run the application

```powershell
dotnet run --project PaperFlow.Web/PaperFlow.Web.csproj --launch-profile https
```

The configured development URLs are:

- **HTTPS:** `https://localhost:7184`
- **HTTP:** `http://localhost:5205`

If the local HTTPS development certificate is not trusted, use:

```powershell
dotnet dev-certs https --trust
```

On first launch, open the public landing page and register an account to access personal research features.

## Project Structure

```text
PaperFlow.Common/                 Shared constants and enums
PaperFlow.Data.Models/            Paper, Author, Category, ResearchSource and link entities
PaperFlow.Data/                   EF Core DbContext, SQL Server registration and migrations
PaperFlow.Services/               Research search, import, CRUD and statistics services
  Interfaces/                     Service contracts
  Models/                         Service-level data transfer models
  Providers/                      arXiv, Crossref and OpenAlex providers / coordination
PaperFlow.Web/                    ASP.NET Core MVC presentation project
  Controllers/                    MVC actions and library search endpoints
  ViewModels/                     Form and view-specific models
  Views/                          Razor MVC views and partials
  Areas/Identity/                 ASP.NET Core Identity and password recovery pages
  Infrastructure/Email/            Configurable SMTP email sender
  Hubs/                           SignalR notification endpoint
  wwwroot/                        CSS, JavaScript, themes and static resources
  appsettings.json                Application configuration
  Program.cs                      Dependency injection, middleware and routes
  PaperFlow.Web.slnx              Visual Studio solution
PaperFlow.Services.Tests/          Unit tests for application services
PaperFlow.Web.Tests/               Controller, Identity and web tests
PaperFlow.IntegrationTests/        Integration and end-to-end application tests
deployment/                        Dockerfile, Compose and local/production Caddy files
.dockerignore                      Excludes local/build/secret data from Docker build context
```

## Architecture Overview

PaperFlow follows a layered **ASP.NET Core MVC** architecture with a clear separation between presentation, business logic, data access, and domain models. This structure keeps the project easier to maintain, extend, and explain during evaluation.

### Solution layers

- **PaperFlow.Web**: presentation layer with MVC controllers, Razor views, Identity pages, navigation, and client-side interaction.
- **PaperFlow.Services**: business logic for paper management, search integration, reading progress, validation, and statistics.
- **PaperFlow.Data**: data access layer with Entity Framework Core, `PowerFlowDbContext`, and migrations.
- **PaperFlow.Data.Models**: domain and database entities such as `Paper`, `Author`, `Category`, `ResearchSource`, and join entities.
- **PaperFlow.Common**: shared constants and reusable helper values used across the solution.

### Architecture diagram

The main application layers are shown below:

![PaperFlow Architecture](./PaperFlow.Web/docs/images/paperflow-architecture.png)


### Request and data flow

1. The user interacts with **PaperFlow.Web** through MVC pages and forms.
2. Controllers call **PaperFlow.Services** to execute application logic.
3. Services use **PaperFlow.Data** to read and write data with Entity Framework Core.
4. **PaperFlow.Data.Models** define the entities stored in SQL Server.
5. For external search, the services layer communicates with **arXiv, Crossref and OpenAlex**. After a successful import, the application can send a user-specific SignalR notification.

### Database schema

PaperFlow uses SQL Server together with Entity Framework Core Code-First. The main domain tables are:

- `Papers`
- `Authors`
- `Categories`
- `ResearchSources`
- `PaperAuthors`
- `PaperCategories`
- `AspNetUsers`

## Database Schema

![PaperFlow Database Schema](./PaperFlow.Web/docs/images/paperflow-database-schema.png)


### Research sources

- **arXiv**: publication search and import with handling for API limits and service errors.
- **Crossref**: DOI and publication metadata search and import.
- **OpenAlex**: scientific publication discovery and import.

External providers may impose rate limits or experience outages. Already imported papers remain available independently of provider availability.

## Features

### Available

- Account registration, login, logout, profile management and password change with ASP.NET Core Identity.
- Password recovery with token-based reset links, a configurable SMTP sender and PaperFlow-styled account pages.
- Public landing page, About PaperFlow and Research Sources information pages.
- Publication search and import from arXiv, Crossref and OpenAlex, including external-service error handling.
- Single-paper and multiple-paper import workflows, with duplicate detection.
- Manual paper creation and complete paper CRUD (create, view, edit, delete).
- Personal library with search by title, DOI, authors, category and abstract; filtering, sorting and pagination.
- Header search with suggestions for saved papers.
- Author and category associations, DOI normalization and duplicate protection.
- Reading status, reading deadline, completed progress, current/total pages, ratings and personal notes.
- Research statistics such as monthly additions, completed papers, categories and sources.
- Dashboard and responsive dark/light theme, with saved browser theme preference.
- Real-time, user-specific SignalR notifications after successful new paper imports.
- Administration area for authorized users and research source management.
- Server-side and client-side validation, authorization and user-scoped database queries.
- Docker Compose deployment with the .NET application, SQL Server Express and Caddy over local HTTPS.
- Automated unit, MVC/web and integration tests.

### HTTP Error Handling

PaperFlow includes application-specific error pages to provide consistent feedback when requests cannot be completed.

- **404 Not Found:** A dedicated Razor view is displayed when the requested resource is not available.
- **500 Internal Server Error:** A dedicated Razor view is used for unexpected server errors.
- **400 Bad Request, 401 Unauthorized and 403 Forbidden:** These status codes are presented through the shared `HttpError.cshtml` view.
- **Other 4xx and 5xx responses:** The `ErrorController` provides the application error-handling flow and generic error presentation.
- **Error page styling:** Custom CSS maintains the PaperFlow layout and visual appearance across the error pages.

The application uses ASP.NET Core exception and status-code handling to route errors to the appropriate user-facing response. Detailed exception information is not intended for public production pages.

### Deployment scope

The documented Docker Compose setup runs locally with persistent database storage. It is not configured as a permanently available public cloud service.

## Usage

1. Visit `/` to read about PaperFlow, available features and planned research sources.
2. Register a user account and log in.
3. Use **Search Papers** to find publications through arXiv, Crossref or OpenAlex and import selected results.
4. Use **Add Paper Manually** to create a record without an external provider.
5. Open **My Papers** to filter, search, open, edit or delete papers.
6. Open an individual paper to update **Reading Information**, including progress, rating and notes.
7. Open **Statistics** to review personal research activity and library distributions.
8. Use the header search to locate papers already stored in your own library.
9. When a new paper import succeeds, review the real-time SignalR notification.
10. If you forget your password, use the **Forgot Password** link on the login page. A configured email sender is required to receive the reset link.


## Database Setup

PaperFlow follows the Entity Framework Core Code-First approach and uses `PowerFlowDbContext` in `PaperFlow.Data`.

Main entities:

- `Paper`: publication metadata, user ownership, reading progress and notes.
- `Author` and `PaperAuthor`: authors and many-to-many relationships.
- `Category` and `PaperCategory`: research categories and many-to-many relationships.
- `ResearchSource`: origin of imported papers.
- ASP.NET Core Identity tables: accounts and authentication.

The `DefaultConnection` configuration key is required. Apply the **existing** migrations with:

```powershell
dotnet ef database update --project PaperFlow.Data/PaperFlow.Data.csproj --startup-project PaperFlow.Web/PaperFlow.Web.csproj --context PowerFlowDbContext
```

## Configuration

| Setting | Required | Description |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | Yes | SQL Server or LocalDB connection string used by `PowerFlowDbContext` |
| `ASPNETCORE_ENVIRONMENT` | For development profile | `Development` for local developer settings |
| `ASPNETCORE_URLS` | Optional | Overrides listening URLs if not using a launch profile |
| `ConnectionStrings__DefaultConnection` | Optional alternative | Environment-variable representation of `DefaultConnection` |
| `AdminSeed:Enabled` | Optional | Enables initial administrator account provisioning when set to `true` |
| `AdminSeed:Email` | Required when enabled | Email used for the initial administrator account |
| `AdminSeed:Password` | Required when enabled | Initial password, supplied securely outside source control |

Example using PowerShell environment variables for the current session:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=PaperFlowDb;Trusted_Connection=True;TrustServerCertificate=True"
```

No arXiv API key is required for the current arXiv integration. Avoid committing SQL credentials, tokens, passwords, User Secrets contents or personal data. Environment variables and ASP.NET Core User Secrets can be used for private development settings.

## User Roles and Administration

PaperFlow uses ASP.NET Core Identity with role-based authorization. Two application roles are defined in `PaperFlow.Common/Constants/RoleConstants.cs`: `User` and `Administrator`.

| Role | Assignment | Permissions |
|---|---|---|
| `User` | Assigned during normal account registration | Access to the authenticated personal library, paper search and import, reading progress, statistics and account management; access to other users' papers is restricted |
| `Administrator` | Assigned to the initial administrator account by the configured seeder | Access to the administration area, including its dashboard, user management and research source management |

The administrative controllers under `PaperFlow.Web/Areas/Admin/Controllers/` use `[Authorize(Roles = RoleConstants.Administrator)]`. The normal paper-management functions also rely on authenticated user identity and user-scoped database queries rather than role checks alone.

### Initial roles and administrator account

At application initialization, `RoleSeeder` checks whether the `User` and `Administrator` roles already exist and creates missing roles using ASP.NET Core Identity's `RoleManager`. `AdministratorSeeder` can create one initial administrator account and assign the `Administrator` role. It does not promote an existing non-administrator account simply because its email matches the configured address. Existing administrator accounts are left unchanged.

Administrator provisioning can be configured with the following values. Use a unique password stored outside the committed repository:

```json
"AdminSeed": {
  "Enabled": true,
  "Email": "admin@paperflow.de",
  "Password": "<SET_A_STRONG_LOCAL_PASSWORD>"
}
```

The setting can be provided in a private development configuration or through ASP.NET Core User Secrets. To avoid putting the password in a tracked JSON file, an equivalent PowerShell setup for the current terminal session is:

```powershell
$env:AdminSeed__Enabled = "true"
$env:AdminSeed__Email = "admin@paperflow.de"
$env:AdminSeed__Password = "<SET_A_STRONG_LOCAL_PASSWORD>"
dotnet run --project PaperFlow.Web/PaperFlow.Web.csproj --launch-profile https
```

The password is deliberately not published in this README. Supply a unique, strong password outside version control. Disable the seeder (`AdminSeed:Enabled=false`) when the initial administrator has been created or if the deployment does not require automatic provisioning. Changing the seeder password does not reset an already existing administrator account.

## Password Recovery and Email Configuration

PaperFlow uses the ASP.NET Core Identity password reset workflow. A registered user requests a reset link, receives a time-limited token by email and creates a new password on the Reset Password page. The confirmation page does not disclose whether an account exists for the submitted email address.

The account pages use the PaperFlow authentication layout. Password reset is separate from the change-password workflow for already authenticated users.

### Development email configuration with Mailpit

Run Mailpit in a separate terminal. This exposes the SMTP listener and the browser inbox only on the local machine:

```powershell
docker run --rm --name paperflow-mailpit `
  -p 127.0.0.1:1025:1025 `
  -p 127.0.0.1:8025:8025 `
  axllent/mailpit
```

Set the following section in `PaperFlow.Web/appsettings.Development.json` (merge it into the existing JSON object):

```json
"Email": {
  "FromAddress": "noreply@paperflow.local",
  "FromName": "PaperFlow",
  "Smtp": {
    "Host": "localhost",
    "Port": 1025,
    "EnableSsl": false
  }
}
```

Start the application with its `https` launch profile and open the locally displayed HTTPS URL, normally `https://localhost:7184/Identity/Account/ForgotPassword`. Mailpit displays intercepted messages at `http://localhost:8025`. No real email is delivered through this test server.

The password recovery flow and local SMTP delivery were exercised successfully in December 2026.

For a real deployment, configure a trusted SMTP provider using secure environment variables or .NET User Secrets. `Email:Smtp:Host`, `Email:Smtp:Port`, `Email:Smtp:EnableSsl`, `Email:Smtp:Username` and `Email:Smtp:Password` are the relevant settings. Their environment-variable forms use double underscores, for example `Email__Smtp__Host`. Never commit SMTP credentials. A production container cannot use `localhost:1025` to reach Mailpit on the Windows host; `localhost` points to the container itself. The SMTP configuration must be adjusted and secure TLS enabled for a production email provider. Without an email sender, password recovery emails cannot be delivered.

## Docker Deployment

### Overview

The local Docker Compose setup runs three services:

| Service | Container role | Network access |
|---|---|---|
| `web` | ASP.NET Core PaperFlow application (.NET 10) | Internal HTTP port 8080 |
| `db` | SQL Server 2022 Express | Internal TCP 1433; not exposed to the host |
| `caddy` | Reverse proxy for HTTPS and SignalR WebSockets | Host HTTPS `https://localhost:8443` |

Docker is an alternative to the local SQL Server Express setup described above. The Docker database is named `PaperFlowDemo`; the Windows development database is commonly named `PaperFlowDb`. They are separate databases and do not automatically share users or papers.

All commands below run from the **repository root**, the folder containing `PaperFlow.Web/` and `deployment/`. Docker Desktop must be running in Linux-container mode.

### 1. Configure the environment file

Copy the example deployment settings:

```powershell
Copy-Item deployment/.env.example deployment/.env
```

Open `deployment/.env` and set a long, unique SQL Server administrator password. For local Docker, use the following settings (replace the password placeholder before starting):

```dotenv
MSSQL_SA_PASSWORD=REPLACE_WITH_YOUR_OWN_STRONG_PASSWORD
DOMAIN=localhost
CADDYFILE=Caddyfile.local
HTTPS_BIND=127.0.0.1:8443
HTTP_BIND=127.0.0.1:8085
```

The password must meet SQL Server's complexity requirements. `deployment/.env` must be excluded from Git and should never be uploaded or shared. For this deployment, the SQL connection string is supplied to the `web` container through `ConnectionStrings__DefaultConnection`, using the `db` service name and the database `PaperFlowDemo`.

### 2. Start the containers

```powershell
docker compose --env-file deployment/.env -f deployment/compose.yaml config

docker compose --env-file deployment/.env -f deployment/compose.yaml up -d --build

docker compose --env-file deployment/.env -f deployment/compose.yaml ps
```

The first build downloads images and compiles the application. The SQL Server startup and first EF Core migration may take longer than subsequent launches. The deployment configuration uses `ASPNETCORE_ENVIRONMENT=Production` and `Deployment__ApplyMigrationsOnStartup=true`, so the database schema must be migrated before Identity roles or users are seeded. A separate `Docker` ASP.NET Core environment is not required.

Once the containers are running, open **https://localhost:8443**. Caddy uses a local certificate authority for localhost, so a browser can display a certificate warning until that authority is trusted. The warning is expected for this local test and is not suitable for a public website.

### 3. Stop, restart or rebuild

```powershell
# Restart all services without deleting data
docker compose --env-file deployment/.env -f deployment/compose.yaml restart

# Stop and remove containers while keeping named volumes
docker compose --env-file deployment/.env -f deployment/compose.yaml down

# Start existing or newly created containers
docker compose --env-file deployment/.env -f deployment/compose.yaml up -d

# Rebuild the web image after application code changes
docker compose --env-file deployment/.env -f deployment/compose.yaml up -d --build web

# Show container status
docker compose --env-file deployment/.env -f deployment/compose.yaml ps
```

Changes to C# or Razor code require a Docker image rebuild. Local changes made in `Development` are not visible in the existing Docker image until rebuilt. A Compose `restart` alone does not rebuild the image or apply modified Compose configuration; use `up -d --force-recreate` when configuration changes need to be applied.

**Do not run `docker compose down -v` unless you deliberately want to delete the SQL database and other named volumes.** A normal `restart` or `down` without `-v` preserves those volumes.

### 4. Logging and troubleshooting

```powershell
# All services
docker compose --env-file deployment/.env -f deployment/compose.yaml logs --tail=100

# Follow web application logs
docker compose --env-file deployment/.env -f deployment/compose.yaml logs -f --tail=100 web

# Inspect database and proxy logs
docker compose --env-file deployment/.env -f deployment/compose.yaml logs --tail=100 db caddy
```

| Problem | Possible cause and solution |
|---|---|
| `HTTP 502` from Caddy | The `web` application is not reachable or has crashed. Inspect `web` logs and confirm the application listens on port 8080. |
| Missing `DefaultConnection` | Set `ConnectionStrings__DefaultConnection` on the `web` service. For the container, use `Server=db,1433`, not the Windows SQL Server connection. |
| SQL Server error 18456 / 4060; cannot open `PaperFlowDemo` | Check that SQL Server is ready and that EF Core migrations create the schema before Identity seeding. Inspect database and web logs. |
| `A path base can only be configured using IApplicationBuilder.UsePathBase()` | Kestrel's listening URL contains a path or trailing slash. Use `ASPNETCORE_URLS=http://+:8080` (without a trailing slash), or `ASPNETCORE_HTTP_PORTS=8080`. |
| Data Protection keys may not persist | Check that the mounted key directory and the actual ASP.NET Core key storage location match. Persistent Docker volumes alone do not ensure keys are saved in the expected path. |
| Password reset emails missing inside Docker | The local Mailpit settings are not automatically available to the Production container. Configure a reachable SMTP host and secure transport. |
| Connection errors during first startup | Check Docker resources, database readiness, migrations and the SQL Server password. |

### 5. Persistence and HTTPS

The Compose file defines named volumes for SQL Server data and Caddy state, and a volume intended for ASP.NET Core Data Protection keys. Confirm that the configured key-ring path uses the mounted volume; otherwise authentication cookies may be invalidated after a container replacement. SQL persistence was manually confirmed after restarting the Docker stack.

Caddy proxies traffic to the private `web` service and supports SignalR WebSocket connections. For a public deployment, configure a real domain, a trusted HTTPS certificate, appropriate forwarded headers and firewall rules. This repository's documented deployment is local, not a publicly hosted application.

## Test Results and Code Coverage

PaperFlow includes automated unit, MVC/web and integration tests for business logic, publication management, authentication and authorization, user-specific data access, research integrations, SignalR and password recovery.

The test suite was executed in Visual Studio. All 500 tests passed, with no failures or skipped tests.

| Test project | Passed | Failed | Skipped |
|---|---:|---:|---:|
| `PaperFlow.IntegrationTests` | 76 | 0 | 0 |
| `PaperFlow.Services.Tests` | 219 | 0 | 0 |
| `PaperFlow.Web.Tests` | 205 | 0 | 0 |
| **Total** | **500** | **0** | **0** |

### Code coverage (5 December 2026)

The following results come from the Visual Studio code coverage report. Coverage is measured per assembly; test-project coverage is not a measure of production-code coverage. The data-layer result includes generated EF Core migration and model-snapshot code.

| Assembly | Line coverage | Block coverage |
|---|---:|---:|
| `PaperFlow.Common` | 90.91% | 95.24% |
| `PaperFlow.Data.Models` | 100.00% | 100.00% |
| `PaperFlow.Data` | 6.59% | 13.29% |
| **`PaperFlow.Services`** | **68.63%** | **73.42%** |
| `PaperFlow.Web` | 44.90% | 54.42% |
| `PaperFlow.Services.Tests` | 99.24% | 99.60% |
| `PaperFlow.Web.Tests` | 98.84% | 99.20% |
| `PaperFlow.IntegrationTests` | 98.07% | 98.38% |

## Additional Implemented Features

Additional features implemented in PaperFlow include:

- Added Crossref and OpenAlex research search alongside arXiv.
- Expanded import workflows, including multiple results and duplicate handling.
- Added user-specific SignalR notifications for successfully imported papers.
- Extended the automated test suite with service, controller, security, password recovery and integration tests, with **500 passing tests** as of 5 December 2026.
- Added password recovery with a PaperFlow-styled user interface, Identity reset tokens and configurable SMTP delivery; tested locally with Mailpit.
- Added the Docker Compose deployment with .NET 10, SQL Server 2022 Express and Caddy HTTPS.
- Implemented dedicated 404 and 500 error views, a shared `HttpError.cshtml` view for other HTTP errors, `ErrorController` handling and custom error-page styling.
- Implemented two ASP.NET Core Identity roles (`User` and `Administrator`), guarded administrative controllers and added configurable initial administrator provisioning.
- Retained the existing ASP.NET Core dependency injection and service abstractions. AutoMapper is not required; the application uses explicit mapping where appropriate.

## Security and Deployment

- Authentication uses ASP.NET Core Identity. Private library operations must enforce user ownership and appropriate authorization.
- Password recovery links contain sensitive tokens; do not log or share them. Unknown email addresses must not reveal account existence.
- Do not commit `deployment/.env`, real `appsettings.*` secrets, SMTP passwords, SQL credentials, access tokens or personal research data.
- Development Mailpit is for local testing only. Real email delivery requires a trusted SMTP provider and TLS.
- Docker exposes Caddy's local HTTPS endpoint; database port 1433 and application port 8080 should remain private.
- SQL Server volume persistence is not a database backup. Back up important data independently before removing a Docker host or its volumes.
- A local Caddy certificate does not replace a trusted public HTTPS certificate.
- When deploying behind Caddy, validate HTTPS scheme forwarding and secure cookie behavior before accepting real users.
- The project currently documents a local Docker deployment rather than continuous public hosting.

## License

PaperFlow is licensed under the **MIT License**. See the [LICENSE](LICENSE) file for the full terms. Copyright (c) 2026 Vasil Ninov.

Third-party components and frontend assets retain their own licenses.

## Contact

- **Author:** Vasil Ninov
- **Project repository:** [PaperFlow on GitHub](https://github.com/ninovvas/paperFlow-asp-net-core-app)



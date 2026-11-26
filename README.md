# ERP Management System

Full-stack Enterprise Resource Planning (ERP) platform built with a **.NET 10** REST API and an **Angular 22** SPA. It covers inventory, sales, invoicing, purchasing, HR, and RBAC administration in a bilingual **English / Arabic (RTL)** interface using **EGP** as its configured currency.

## Key Features

- **Catalog and Inventory:** Products, categories, unique SKUs, reorder levels, and manual stock adjustments.
- **Sales and Invoicing:** Customers, multi-line orders with authoritative server-side catalog pricing (stock deducted on creation, restored on cancellation or pending-order deletion), standalone or order-linked invoices with per-line tax calculation, and server-side PDF export (QuestPDF).
- **Purchasing:** Suppliers and purchase orders (`Draft → Submitted → Approved → Received` / `Cancelled`) with **maker-checker Segregation of Duties** (creators cannot approve their own POs), separate `Approve` and `Receive` permissions, and automatic stock replenishment on receipt via domain events.
- **Human Resources:** Departments and employees, with an optional unique link to an Identity user account.
- **Authentication and Authorization:** ASP.NET Core Identity, granular permission-based RBAC, short-lived JWT access tokens, SHA-256 hashed rotating refresh tokens in `HttpOnly` cookies with token-family reuse detection, account lockout (`5` failed attempts / `15 min`), auth rate limiting (`10 req/min/IP`), role anti-escalation guards, and last-administrator protection. Self-service endpoints (`/me`, `/change-password`, `/logout-all`, `/forgot-password`, `/reset-password`) are implemented in the API; the Angular UI currently exposes `/auth/login`.
- **Dashboard and Reporting:** Permission-aware KPI overview (non-cancelled order revenue, entity counts), recent orders, low-stock alerts, and downloadable invoice PDFs.

## Tech Stack & Architecture

| Layer | Stack |
|---|---|
| Backend | .NET 10, ASP.NET Core, Clean Architecture + DDD, MediatR + FluentValidation, EF Core 10 (SQL Server), Redis (`StackExchange.Redis`), Serilog, QuestPDF |
| Frontend | Angular 22 (standalone components, Signals), Angular Material, RxJS, Vitest |
| Infrastructure | Docker Compose: SQL Server 2022, Redis 7, ASP.NET Core API, Nginx (SPA hosting + `/api/` reverse proxy) |

```text
backend/
├── ERP.Domain/           # Entities, value objects (Money, Email), domain events (no dependencies)
├── ERP.Application/      # CQRS commands/queries, handlers, validators, pipeline behaviors, abstractions
├── ERP.Infrastructure/   # EF Core, Identity, repositories, caching, QuestPDF, seeders, migrations
├── ERP.Api/              # Controllers, exception handling, rate limiting, Swagger, Program.cs
└── tests/
    ├── ERP.Domain.Tests/ # xUnit unit tests (domain + application handlers/validators)
    └── ERP.Api.Tests/    # WebApplicationFactory integration + security tests
frontend/                 # Angular 22 SPA (Vitest specs co-located under src/)
```

**Dependency flow:** `Api → Application, Infrastructure` · `Infrastructure → Application, Domain` · `Application → Domain`.

- **CQRS & Validation:** MediatR pipeline executes `LoggingBehavior` (including `>500ms` slow-request warnings) and `ValidationBehavior` (FluentValidation across both typed and void `IRequest` commands).
- **Transactions & Concurrency:** `UnitOfWork` dispatches domain events before committing a single EF Core transaction, keeping order and PO stock updates atomic. SQL Server `rowversion` is configured on `Product`, `Order`, `Invoice`, `PurchaseOrder`, and `RefreshToken` (guarding concurrent in-flight writes, mapped to `409 Conflict`; `RowVersion` is not round-tripped in client update DTOs). `Users` and `Roles` use Identity's `ConcurrencyStamp`.
- **Caching:** Uses `InMemoryCacheService` when `ConnectionStrings:RedisConnection` is unset. When Redis is configured, `RedisCacheService` (`AbortOnConnectFail = false`) logs a warning and degrades to uncached database queries if Redis is unreachable.
- **Frontend:** Lazy-loaded routes protected by `authGuard` and `permissionGuard`, startup session recovery (`provideAppInitializer`), `authInterceptor` `401` refresh queuing with `BroadcastChannel` cross-tab logout sync, RFC 7807 `ProblemDetails` error normalization with form-control error mapping, and dynamic EN/AR RTL localization.

## Database Schema

Soft-deletable tables (including `Users` and `Roles`) carry audit columns (`CreatedAt/By`, `LastModifiedAt/By`, `IsDeleted`, `DeletedAt/By`), global query filters, and filtered unique indexes on active rows. `Products`, `Orders`, `Invoices`, `PurchaseOrders`, and `RefreshTokens` use SQL Server `rowversion`. Standard ASP.NET Identity tables (`UserClaims`, `UserLogins`, `RoleClaims`, `UserTokens`) are omitted below for readability.

```mermaid
erDiagram
    Users {
        int Id PK
        string UserName UK
        string Email
        bool IsActive
    }
    Roles {
        int Id PK
        string Name UK
        string Permissions "JSON array"
    }
    UserRoles {
        int UserId PK, FK
        int RoleId PK, FK
    }
    RefreshTokens {
        int Id PK
        int UserId FK
        string TokenHash UK
        guid TokenFamilyId
        datetime ExpiresAt
        datetime RevokedAt
    }
    Departments {
        int Id PK
        string Name UK
    }
    Employees {
        int Id PK
        int DepartmentId FK
        int UserId FK, UK "nullable"
        string Email UK
    }
    Categories {
        int Id PK
        string Name UK
    }
    Products {
        int Id PK
        int CategoryId FK
        string Name
        string Sku UK
        decimal UnitPrice
        int StockQuantity
    }
    Customers {
        int Id PK
        string Name
        string Email UK
    }
    Orders {
        int Id PK
        int CustomerId FK
        string Status
        decimal TotalAmount
    }
    OrderLines {
        int Id PK
        int OrderId FK
        int ProductId FK
        int Quantity
        decimal UnitPrice
    }
    Invoices {
        int Id PK
        int CustomerId FK
        int OrderId FK "nullable"
        string Status
        decimal TotalAmount
    }
    InvoiceLines {
        int Id PK
        int InvoiceId FK
        int Quantity
        decimal UnitPrice
        decimal TaxRate
    }
    Suppliers {
        int Id PK
        string CompanyName
        string Email UK
    }
    PurchaseOrders {
        int Id PK
        int SupplierId FK
        int ApprovedByUserId FK "nullable"
        int ReceivedByUserId FK "nullable"
        string Status
        decimal TotalAmount
    }
    PurchaseOrderLines {
        int Id PK
        int PurchaseOrderId FK
        int ProductId FK
        int Quantity
        decimal UnitCost
    }

    Users ||--o{ UserRoles : "has"
    Roles ||--o{ UserRoles : "granted via"
    Users ||--o{ RefreshTokens : "owns"
    Users |o--o| Employees : "linked to"
    Users |o--o{ PurchaseOrders : "approves"
    Users |o--o{ PurchaseOrders : "receives"
    Departments ||--o{ Employees : "employs"
    Categories ||--o{ Products : "groups"
    Customers ||--o{ Orders : "places"
    Customers ||--o{ Invoices : "billed"
    Orders |o--o{ Invoices : "optionally invoiced"
    Orders ||--o{ OrderLines : "contains"
    Products ||--o{ OrderLines : "sold in"
    Invoices ||--o{ InvoiceLines : "contains"
    Suppliers ||--o{ PurchaseOrders : "supplies"
    PurchaseOrders ||--o{ PurchaseOrderLines : "contains"
    Products ||--o{ PurchaseOrderLines : "bought in"
```

## Docker Quick Start

**Prerequisites:** Git and Docker Desktop (or Docker Engine with Compose V2). No `.env` file or manual setup is required for a local demo.

### 1. Clone and Start
```sh
git clone https://github.com/Khaled91067/ERP-Management-System.git
cd ERP-Management-System
docker compose up -d --build
```

`docker-compose.yml` ships with **local demo-only defaults** (`ASPNETCORE_ENVIRONMENT=Development`, demo SQL/Redis/JWT secrets) so migrations and seed data run automatically on first boot. Never use these defaults outside local evaluation.

Wait for SQL Server, Redis, and database initialization to finish:
```sh
docker compose ps                   # confirm erp-sqlserver and erp-redis show (healthy)
docker compose logs -f erp-backend  # wait for "Database initialization completed successfully."
```

### 2. Access the Application

| Service | URL |
|---|---|
| Frontend SPA (Nginx + `/api/` proxy) | http://localhost:4200 |
| Backend API | http://localhost:8080 |
| Swagger UI | http://localhost:8080/swagger |

SQL Server (`1433`) and Redis (`6379`) run internally on the Docker network with no published host ports.

### 3. Demo Accounts (Demo Use Only)
Seeded automatically on first startup (`backend/ERP.Infrastructure/Persistence/SeedData/users.json`):

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@erpco.com` | `Admin123456` |
| Administrator | `omar.saleh@erpco.com` | `Password123!` |
| Sales / Warehouse / Purchasing / Finance / HR | `sara.ibrahim@` / `ahmed.nasser@` / `purchasing@` / `finance@` / `hr@erpco.com` | `Password123!` |

### 4. Useful Commands & Optional `.env` Overrides
```sh
docker compose stop                 # Stop containers without deleting persisted data
docker compose start                # Start stopped containers again
docker compose up -d --build        # Rebuild after code changes (preserves data)
docker compose logs -f erp-backend  # Follow backend logs
```

To customize secrets, environment, or host ports (`FRONTEND_PORT`, `BACKEND_PORT`), copy `.env.example` to `.env` and edit the values.

### 5. Troubleshooting
- **Port `4200` or `8080` already in use:** Override with `FRONTEND_PORT=4201 BACKEND_PORT=8081 docker compose up -d` (or set them in `.env`).
- **Login fails with `401 Unauthorized` right after startup:** Wait until `docker compose logs erp-backend` prints `"Database initialization completed successfully."`.
- **SQL Server login failure after adding a custom `.env` later:** SQL Server persists the `sa` password in the `mssql_data` volume on first boot and ignores later `MSSQL_SA_PASSWORD` changes. Either keep the original password, rotate it in-place (`ALTER LOGIN sa`), or—only if you want to wipe demo data—reset the volume with `docker compose down -v` (**deletes all persisted database data**).

## Local Development & Testing

Prerequisites: **.NET 10 SDK**, **Node.js 22+**, and **SQL Server / LocalDB** (Redis optional).

```sh
# Backend (Development auto-migrates/seeds; port 8080 matches frontend dev config)
# Start Redis on localhost:6379, or set ConnectionStrings:RedisConnection="" for in-memory cache.
dotnet run --project backend/ERP.Api --urls http://localhost:8080

# Frontend (http://localhost:4200)
cd frontend && npm install && npm start
```

```sh
# Backend unit tests — 236 tests, no database required (cross-platform)
dotnet test backend/tests/ERP.Domain.Tests

# Backend API & security integration tests — 34 tests (Windows SQL Server LocalDB required)
dotnet test backend/tests/ERP.Api.Tests

# Full backend solution suite (270 tests)
dotnet test backend/ERP-Management-System.slnx

# Frontend Vitest suite — 29 tests across 7 specs
cd frontend && npx ng test --watch=false
```

## Production Notes

- **Migrations vs. demo seeding:** `DATABASE_AUTO_MIGRATE=true` runs **both** EF Core migrations and all seeders (including demo accounts with known passwords). Keep `DATABASE_AUTO_MIGRATE=false` in production and apply migrations manually (requires the `dotnet-ef` CLI tool):
  ```sh
  dotnet ef database update --project backend/ERP.Infrastructure --startup-project backend/ERP.Api
  ```
- **HTTPS & cookies:** Set `AUTH_REQUIRE_SECURE_COOKIES=true` behind TLS and restrict `CORS_ALLOWED_ORIGIN` to your production frontend origin.
- **Reverse proxy trust:** `ForwardedHeadersOptions` clears `KnownProxies`/`KnownIPNetworks`, so do not expose port `8080` directly to untrusted clients in production (`X-Forwarded-For` could be spoofed to bypass auth rate limiting).
- **Email delivery:** `IEmailSender` is currently wired to `LoggingEmailSender` (logs password-reset tokens rather than sending emails).
- **Currency:** Configured as single-currency **EGP** (`CurrencyConstants.DefaultCurrency`); multi-currency is not implemented.

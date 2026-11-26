# ERP Management System

A full-stack ERP built with a .NET 10 REST API and an Angular 22 SPA. It covers catalog, sales, purchasing, HR and identity management in one bilingual (English / Arabic) admin UI.

## Key Features

- **Catalog & Inventory:** products, categories, SKUs, reorder levels, manual stock adjustment.
- **Sales:** customers, orders (stock deducted on creation, restored on cancellation), invoices with tax lines and PDF export. Prices are always taken from the catalog on the server.
- **Purchasing:** suppliers and purchase orders (`Draft → Submitted → Approved → Received`). **Maker-checker SoD:** the creator cannot approve their own PO, and `Approve` and `Receive` are separate permissions. Receiving a PO increases stock.
- **HR:** departments and employees, optionally linked to a user account.
- **Identity & RBAC:** ASP.NET Core Identity, permission-based roles, short-lived JWT access token plus a hashed, rotating refresh token in an **HttpOnly cookie** (token-family reuse detection), role anti-escalation guards, last-administrator protection.
- **Bilingual UI:** English / Arabic with full RTL support.

## Tech Stack & Architecture

| Layer | Stack |
|---|---|
| Backend | .NET 10, ASP.NET Core, Clean Architecture + DDD, CQRS (MediatR + FluentValidation), EF Core 10 (SQL Server), Redis cache (in-memory fallback), Serilog, QuestPDF |
| Frontend | Angular 22 (standalone components, Signals), Angular Material, RxJS, Vitest |
| Infra | Docker Compose: SQL Server 2022, Redis 7, API, Nginx (serves the SPA and proxies `/api/`) |

```text
backend/
├── ERP.Domain/          # Entities, value objects (Money, Email), domain events - no dependencies
├── ERP.Application/     # Commands, queries, handlers, validators, abstractions
├── ERP.Infrastructure/  # EF Core, Identity, repositories, cache, seeding, migrations
├── ERP.Api/             # Controllers, auth, middleware, Program.cs
└── tests/
    ├── ERP.Domain.Tests/  # xUnit unit tests (domain + application handlers/validators)
    └── ERP.Api.Tests/     # WebApplicationFactory integration + security tests
frontend/                  # Angular app (specs live next to their sources)
```

Dependency flow: `Api → Application, Infrastructure` · `Infrastructure → Application, Domain` · `Application → Domain`.

## Database Schema

Soft-deletable entities also carry audit columns (`CreatedAt/By`, `LastModifiedAt/By`, `IsDeleted`, `DeletedAt/By`), omitted below for brevity. Aggregates use `rowversion` concurrency tokens.

```mermaid
erDiagram
    Users {
        int Id PK
        string Email UK
        string FirstName
        string LastName
        string PasswordHash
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
        string Position
        decimal Salary
    }
    Categories {
        int Id PK
        string Name UK
    }
    Products {
        int Id PK
        int CategoryId FK
        string Sku UK
        decimal UnitPrice
        decimal CostPrice
        int StockQuantity
        int ReorderLevel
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
        string PaymentMethod
        decimal TotalAmount
    }
    OrderLines {
        int Id PK
        int OrderId FK
        int ProductId FK
        int Quantity
        decimal UnitPrice
        decimal DiscountPercentage
    }
    Invoices {
        int Id PK
        int CustomerId FK
        int OrderId FK "nullable"
        string Status
        datetime DueDate
        decimal TotalAmount
    }
    InvoiceLines {
        int Id PK
        int InvoiceId FK
        string Description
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
    Users |o--o{ PurchaseOrders : "approves / receives"
    Departments ||--o{ Employees : "employs"
    Categories ||--o{ Products : "groups"
    Customers ||--o{ Orders : "places"
    Customers ||--o{ Invoices : "billed"
    Orders |o--o{ Invoices : "optionally invoiced"
    Orders ||--|{ OrderLines : "contains"
    Products ||--o{ OrderLines : "sold in"
    Invoices ||--|{ InvoiceLines : "contains"
    Suppliers ||--o{ PurchaseOrders : "supplies"
    PurchaseOrders ||--|{ PurchaseOrderLines : "contains"
    Products ||--o{ PurchaseOrderLines : "bought in"
```

## Quick Start with Docker (Recommended)

Requires Docker Desktop (Compose V2).

```sh
# 1. Create your env file (Linux/macOS: cp)
copy .env.example .env

# 2. Edit .env:
#    - replace MSSQL_SA_PASSWORD, REDIS_PASSWORD and JWT_SECRET (32+ chars)
#    - set DATABASE_AUTO_MIGRATE=true to apply migrations and seed demo data
#    - (optional) set ASPNETCORE_ENVIRONMENT=Development to enable Swagger

# 3. Build and start
docker compose up --build
```

| Service | URL / Port |
|---|---|
| Frontend (Nginx + `/api` proxy) | http://localhost:4200 |
| Backend API | http://localhost:8080 (Swagger at `/swagger` when `Development`) |
| SQL Server | `localhost:1433` |
| Redis | `localhost:6379` (password protected) |

> [!NOTE]
> With the default `.env.example` (`Production`, `DATABASE_AUTO_MIGRATE=false`) the database is **not** migrated or seeded, so there is nothing to log in with. Enable `DATABASE_AUTO_MIGRATE=true` for the first run.

**Seeded accounts** (created when seeding runs):

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@erpco.com` | `Admin123456` |
| Sales / Purchasing / Finance / HR / Warehouse | `sara.ibrahim@` / `purchasing@` / `finance@` / `hr@` / `ahmed.nasser@erpco.com` | `Password123!` |

Change or remove these accounts before any real deployment.

## Local Development & Running Tests

Prerequisites: .NET 10 SDK, Node.js 22+, SQL Server or LocalDB. Redis is optional.

```sh
# Backend (Development: auto-migrates and seeds). Port 8080 is what the dev frontend expects.
# Start Redis on localhost:6379, or set ConnectionStrings:RedisConnection to "" for in-memory cache.
dotnet run --project backend/ERP.Api --urls http://localhost:8080

# Frontend (http://localhost:4200)
cd frontend
npm install
npm start
```

```sh
# Tests
dotnet test backend/ERP-Management-System.slnx          # unit + integration (LocalDB required)
cd frontend && npx ng test --watch=false                # Vitest
```

Useful extras: `dotnet build backend/ERP-Management-System.slnx`, `npm run build` (frontend production build).

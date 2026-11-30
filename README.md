# ERP Management System

Full-stack Enterprise Resource Planning (ERP) platform built with a **.NET 10** REST API and an **Angular 22** SPA. It covers sales & orders, catalog & inventory, purchasing & suppliers, finance & invoicing, HR & departments, analytics reporting, RBAC administration, in-app notifications, immutable audit logging, and an outbound webhooks engine in a bilingual **English / Arabic (RTL)** interface using **EGP** as its configured currency.

---

## Tech Stack

| Layer | Stack |
|---|---|
| **Backend** | .NET 10, ASP.NET Core Web API, Clean Architecture + DDD, MediatR CQRS, FluentValidation, EF Core 10 (SQL Server), Redis (`StackExchange.Redis`), QuestPDF, Serilog, ASP.NET Core Data Protection |
| **Frontend** | Angular 22 (Zoneless, Standalone Components, Signals, strict TypeScript + `strictTemplates`), Angular Material M3, RxJS, Bilingual EN/AR with dynamic RTL (`AppDirectionality`), Vitest |
| **Infrastructure** | Docker Compose: SQL Server 2022, Redis 7, ASP.NET Core API, Nginx (SPA hosting, `/api/` reverse proxy, security headers) |

---

## Core ERP Modules

- **Sales & Orders:** Customers, multi-line orders with authoritative server-side catalog pricing, automatic stock deduction on creation and restoration on cancellation/pending-order deletion, and order detail dialogs.
- **Inventory & Catalog:** Products, categories, unique SKUs, reorder levels, low-stock threshold alerts, and manual stock adjustment dialogs.
- **Purchasing & Suppliers:** Suppliers and purchase orders (`Draft → Submitted → Approved → Received` / `Cancelled`) with **maker-checker Segregation of Duties** (creators cannot approve POs `>= 10,000 EGP`), separate `Approve` and `Receive` permissions, and automatic stock replenishment on receipt via domain events.
- **Finance & Invoicing:** Standalone or order-linked invoices with per-line tax calculation, lifecycle controls (`Draft → Sent → Paid` / `Overdue` / `Cancelled`), server-side PDF export (QuestPDF), and a filtered unique index preventing duplicate active invoices per order.
- **HR & Departments:** Departments and employees with optional unique 1:1 linkage to an ASP.NET Core Identity user account.
- **Dashboard & Analytics Reports:** Permission-aware KPI overview, recent orders, low-stock alerts, and dedicated Sales, Inventory Valuation, and Finance/AR Aging reports with **CSV export**.
- **RBAC Administration (30 Granular Permissions):** Role & permission management across all modules (`Customers`, `Orders`, `Products`, `Categories`, `Suppliers`, `PurchaseOrders`, `Invoices`, `Employees`, `Departments`, `Users`, `Roles`, `AuditLogs`, `Reports`, `Webhooks`), role anti-escalation guards, last-administrator protection, and automatic `Administrator` permission sync on startup.
- **In-App Notifications:** Real-time header notification center (Unread/All filters, mark-as-read / mark-all-read, click-through routing) triggered by low stock, PO approvals/receipts, overdue invoices (via `DailyMaintenanceBackgroundService`), and auto-disabled webhooks.
- **Immutable Audit Logs:** Automatic EF Core `SaveChangesAsync` audit trail recording `Created`, `Updated`, `SoftDeleted`, and `Deleted` actions with field-level before/after JSON diffs, real post-insert entity IDs, sensitive-field redaction (`PasswordHash`, `SecurityStamp`, `EncryptedSecret`, etc.), and a filterable Audit Logs UI.
- **Outbound Webhooks:** Signed real-time HTTP event delivery with transactional outbox, SSRF protection, secret encryption & rotation, exponential-backoff retry worker, and Angular management UI.

---

## Architecture & Engineering Highlights

```text
backend/
├── Directory.Build.props       # Centralized net10.0, Nullable, ImplicitUsings, latest-recommended analyzers
├── .editorconfig               # File-scoped namespaces, IDE0005, formatting rules (0 warnings)
├── ERP.Domain/                 # Pure DDD entities, value objects (Money, Email), domain events (zero external deps)
├── ERP.Application/            # CQRS commands/queries, handlers, FluentValidation, MediatR pipeline behaviors
├── ERP.Infrastructure/         # EF Core, Identity, repositories, Redis/InMemory cache, QuestPDF, Webhooks, migrations
├── ERP.Api/                    # Thin controllers, GlobalExceptionHandler, rate limiting, Swagger, Program.cs
└── tests/
    ├── ERP.Domain.Tests/       # xUnit domain & application unit tests (cross-platform, no DB required)
    └── ERP.Api.Tests/          # WebApplicationFactory SQL Server integration & security tests
frontend/                       # Angular 22 SPA (standalone signals, EN/AR i18n, Vitest specs under src/)
```

**Dependency direction:** `Api → Application, Infrastructure` · `Infrastructure → Application, Domain` · `Application → Domain`.

### Security Hardening
- **Immediate JWT Revocation:** Short-lived JWT access tokens validated against a cached `SecurityStamp` (`IUserSecurityStampCache`) so role changes, deactivation, password resets, or `logout-all` invalidate active tokens immediately.
- **Refresh Token Security:** SHA-256 hashed rotating refresh tokens stored in `HttpOnly` cookies with token-family reuse detection, account lockout (`5` failed attempts / `15 min`), and auth rate limiting (`10 req/min/IP`).
- **Reverse Proxy & Transport Hardening:** `UseForwardedHeaders()` executes before rate limiting and authentication; Nginx configures `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, and `Permissions-Policy`.
- **CSV Formula-Injection & Log Redaction:** Report CSV exports sanitize leading `=`, `+`, `-`, `@`, `\t`, `\r` payloads; `LoggingBehavior` redacts sensitive properties in non-Development environments.

### Data Integrity & Performance
- **End-to-End Optimistic Concurrency:** SQL Server `rowversion` on `Product`, `Order`, `Invoice`, `PurchaseOrder`, `RefreshToken`, and `WebhookEndpoint` is round-tripped in client update DTOs and mapped to `409 Conflict` on concurrent modification (`Users` and `Roles` use Identity's `ConcurrencyStamp`).
- **Relational Integrity & Read Optimization:** Filtered unique index prevents duplicate active invoices per order; all read queries use `AsNoTracking()`; batched lookups eliminate N+1 queries; Redis caching (`StackExchange.Redis`, graceful fallback to `InMemoryCacheService`) performs cross-entity cache invalidation.
- **Frontend Performance & Responsiveness:** Zoneless Angular 22 with signal-driven state, memoized `TranslatePipe` and cached `Intl` formatters, `authInterceptor` `401` refresh queuing with `BroadcastChannel` cross-tab logout sync, and responsive mobile-to-wide-desktop (`320px`–`1920px`) LTR/RTL layouts.

### Outbound Webhooks Engine
- **Transactional Outbox:** `CreateOrderCommandHandler` (`order.created`, `inventory.low_stock`), `PayInvoiceCommandHandler` (`invoice.paid`), `AdjustStockCommandHandler` (`inventory.low_stock`), and `UpdatePurchaseOrderStatusCommandHandler` (`purchase_order.received`) enqueue `WebhookDelivery` rows inside the same `SaveChangesAsync` transaction as the business mutation.
- **Cryptographic Signing & Replay Protection:** Every delivery signs `{unixTimestamp}.{payloadJson}` with `HMAC-SHA256` and sends `X-Webhook-Signature: t={unix},v1={hex}`, `X-Webhook-Timestamp`, `X-Webhook-Event`, `X-Webhook-Id`, and `Idempotency-Key`.
- **SSRF Defense-in-Depth:** `WebhookUrlValidator` blocks malformed URLs, embedded credentials, `localhost`/`*.local`/`*.internal`, non-HTTPS URLs in Production, and DNS-resolved or literal loopback/private/link-local/cloud-metadata IPv4 & IPv6 addresses — validated both at registration/update and again immediately before each outbound POST. The named `HttpClient` enforces `AllowAutoRedirect = false` and a 10-second timeout.
- **Secret Protection:** Signing secrets (`whsec_<64-hex>`) are encrypted at rest via ASP.NET Core Data Protection (`ERP.Webhooks.SigningSecret.v1`), revealed once on creation or rotation, never returned by `GET` endpoints, and redacted in `AuditLogs`.
- **Background Delivery & Circuit Breaker:** `WebhookDeliveryBackgroundService` polls due deliveries every 5s with exponential backoff (`1m → 5m → 15m → 1h → 6h`), supports manual retry on `Failed`/`Retrying` deliveries, and automatically disables endpoints after **10 consecutive failures** while alerting `Webhooks.Manage` admins via in-app notification.

---

## Database Schema

Soft-deletable tables carry audit columns (`CreatedAt/By`, `LastModifiedAt/By`, `IsDeleted`, `DeletedAt/By`), global query filters, and filtered unique indexes on active rows. Standard ASP.NET Identity claim/login/token tables are omitted for readability.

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
    Notifications {
        int Id PK
        int UserId FK
        string Type
        string Title
        bool IsRead
        datetime CreatedAt
    }
    AuditLogs {
        long Id PK
        datetime TimestampUtc
        string Actor
        string Action
        string EntityType
        string EntityId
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
        int OrderId FK "nullable, filtered UK"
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
    WebhookEndpoints {
        int Id PK
        string Url
        string EventTypesJson
        string EncryptedSecret
        bool IsEnabled
        int ConsecutiveFailures
    }
    WebhookDeliveries {
        int Id PK
        int WebhookEndpointId FK
        string EventId UK
        string EventType
        string Status
        int AttemptCount
        datetime NextAttemptAt
    }

    Users ||--o{ UserRoles : "has"
    Roles ||--o{ UserRoles : "granted via"
    Users ||--o{ RefreshTokens : "owns"
    Users ||--o{ Notifications : "receives"
    Users |o--o| Employees : "linked to"
    Users |o--o{ PurchaseOrders : "approves"
    Users |o--o{ PurchaseOrders : "receives"
    Departments ||--o{ Employees : "employs"
    Categories ||--o{ Products : "groups"
    Customers ||--o{ Orders : "places"
    Customers ||--o{ Invoices : "billed"
    Orders |o--o| Invoices : "active invoice"
    Orders ||--o{ OrderLines : "contains"
    Products ||--o{ OrderLines : "sold in"
    Invoices ||--o{ InvoiceLines : "contains"
    Suppliers ||--o{ PurchaseOrders : "supplies"
    PurchaseOrders ||--o{ PurchaseOrderLines : "contains"
    Products ||--o{ PurchaseOrderLines : "bought in"
    WebhookEndpoints ||--o{ WebhookDeliveries : "dispatches"
```

---

## API Overview

| Endpoint Group | Base Route | Key Operations |
|---|---|---|
| **Auth** | `/api/auth` | `login`, `refresh`, `logout`, `logout-all`, `me`, `change-password`, `forgot-password`, `reset-password` |
| **Users & Roles** | `/api/admin/users`, `/api/admin/roles` | User CRUD, role assignment, permission matrix CRUD (30 permissions) |
| **Catalog** | `/api/products`, `/api/categories` | Product & category CRUD, stock adjustments (`POST /api/products/{id}/adjust-stock`) |
| **Sales** | `/api/orders`, `/api/customers` | Customer CRUD, multi-line orders, order status transitions |
| **Purchasing** | `/api/purchase-orders`, `/api/suppliers` | Supplier CRUD, PO lifecycle (`Submit`, `Approve`, `Receive`, `Cancel`) |
| **Finance** | `/api/invoices` | Invoice CRUD, generate from order, `send`, `pay`, `pdf` download |
| **HR** | `/api/employees`, `/api/departments` | Department & employee CRUD |
| **Reports** | `/api/reports/*` | `sales`, `inventory`, `invoices` analytics + CSV export endpoints |
| **Notifications** | `/api/notifications` | Paginated feed, unread count, `read`, `read-all` |
| **Audit Logs** | `/api/audit-logs` | Filterable immutable audit trail (`entityType`, `entityId`, `action`, `actor`, date range) |
| **Outbound Webhooks** | `/api/webhook-endpoints`, `/api/webhook-deliveries` | Endpoint CRUD, `rotate-secret`, `test`, paginated `deliveries`, `POST /api/webhook-deliveries/{id}/retry` |

---

## Quick Start

### Option 1: Docker Compose (Zero-Config Local Demo)

**Prerequisites:** Git and Docker Desktop (or Docker Engine with Compose V2). No `.env` file is required for local evaluation.

```sh
git clone https://github.com/Khaled91067/ERP-Management-System.git
cd ERP-Management-System
docker compose up -d --build
```

Verify containers and database initialization:
```sh
docker compose ps                   # confirm erp-sqlserver and erp-redis show (healthy)
docker compose logs -f erp-backend  # wait for "Database initialization completed successfully."
```

| Service | URL |
|---|---|
| Frontend SPA (Nginx + `/api/` proxy) | http://localhost:4200 |
| Backend API | http://localhost:8080 |
| Swagger UI | http://localhost:8080/swagger |

SQL Server (`1433`) and Redis (`6379`) run internally on the Docker network with no published host ports. To customize secrets or host ports (`FRONTEND_PORT`, `BACKEND_PORT`), copy `.env.example` to `.env`.

#### Default Demo Accounts (Local Demo Only)
Seeded automatically on first startup (`backend/ERP.Infrastructure/Persistence/SeedData/users.json`):

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@erpco.com` | `Admin123456` |
| Administrator | `omar.saleh@erpco.com` | `Password123!` |
| Sales / Warehouse / Purchasing / Finance / HR | `sara.ibrahim@` / `ahmed.nasser@` / `purchasing@` / `finance@` / `hr@erpco.com` | `Password123!` |

### Option 2: Local Development

**Prerequisites:** **.NET 10 SDK**, **Node.js 22+**, and **SQL Server / LocalDB** (Redis optional).

```sh
# Backend API (Development auto-migrates/seeds on http://localhost:8080)
# Set ConnectionStrings:RedisConnection="" to use in-memory cache without Redis.
dotnet run --project backend/ERP.Api --urls http://localhost:8080

# Frontend SPA (http://localhost:4200)
cd frontend && npm install && npm start
```

---

## Testing & Quality Verification

All builds pass with **0 warnings / 0 errors**, and all **348 automated tests** pass:

```sh
# Clean backend build (0 warnings, 0 errors)
dotnet build backend/ERP-Management-System.slnx --no-incremental

# Backend unit tests — 258 passed (cross-platform, no database required)
dotnet test backend/tests/ERP.Domain.Tests

# Backend API & security integration tests — 60 passed (SQL Server / LocalDB required)
dotnet test backend/tests/ERP.Api.Tests

# Full backend suite — 318 passed
dotnet test backend/ERP-Management-System.slnx

# Frontend production build (0 errors) & Vitest unit suite — 30 passed across 7 specs
cd frontend && npm run build && npm test -- --watch=false
```

---

## Production Notes

- **Migrations vs. demo seeding:** Keep `DATABASE_AUTO_MIGRATE=false` in production (`docker-compose.yml` defaults to `false`, while `Development` auto-migrates/seeds) and apply migrations explicitly:
  ```sh
  dotnet ef database update --project backend/ERP.Infrastructure --startup-project backend/ERP.Api
  ```
- **HTTPS, cookies & CORS:** Set `AUTH_REQUIRE_SECURE_COOKIES=true` behind TLS, restrict `CORS_ALLOWED_ORIGIN` to your production frontend origin, and override all demo secrets (`MSSQL_SA_PASSWORD`, `REDIS_PASSWORD`, `JWT_SECRET`).
- **Reverse proxy trust:** Configure trusted proxies/networks if exposing the API behind a load balancer; do not expose port `8080` directly to untrusted clients.
- **Email delivery:** `IEmailSender` is currently wired to `LoggingEmailSender` for local development.

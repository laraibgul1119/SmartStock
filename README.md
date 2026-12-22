# SmartStock

Web-based inventory and sales management for small shops and retail businesses.
Built with ASP.NET Core MVC, Entity Framework Core, SQL Server, ASP.NET Core Identity,
Bootstrap 5 and Chart.js.

## What the app does

SmartStock covers the full shop loop - from buying stock to handing over an invoice:

- Identity login/registration with **Admin (shop owner)** and **Cashier** roles
- Role-based dashboards with live KPIs and Chart.js charts
- Seeded roles/default accounts and optional sample catalogue/sales history
- **Product management** - add, edit and delete products with SKU, pricing, stock and reorder levels
- **Category and supplier CRUD**, with guards that protect products already in use
- **Purchase recording** - receive stock from a supplier, update landed cost and raise quantities automatically
- **Invoices** - timestamped invoice numbers, printable invoice/receipt pages, sale history and search
- Low-stock / out-of-stock detection with reorder levels
- **Business reports** - revenue, profit, top products, category mix, payment mix and CSV exports
- **User administration** - create cashier or shop-owner accounts
- **Generic repository** (`IRepository<T>` / `Repository<T>`)
- **View components** for the stock-alert bell and the cashier cart
- **Server-side sessions** for the cashier quick-sale cart
- **SignalR** push notifications for live stock alerts
- **In-memory caching** for dashboard aggregates, stock alerts and catalogue options, with automatic invalidation after every save
- **Production middleware** - forwarded headers, global exception handling, status-code pages, and security headers
- **Azure-ready deployment** - App Service, Azure SQL and Key Vault (managed identity) provisioned with Bicep, plus a GitHub Actions deploy workflow
- Cashier quick sale with discount, tax, cash tendered, change, stock decrement and printed receipt

## Default accounts

SmartStock seeds default Admin and Cashier accounts on startup (idempotent), so a fresh deployment always has an owner login. The credentials are configured in the `Seed` section of configuration (or environment variables / Key Vault-backed configuration in production).

| Role | Default email (local/dev config) | Default password (local/dev config) |
| --- | --- | --- |
| Shop owner | `admin@smartstock.com` | `Admin123!` |
| Cashier | `cashier@smartstock.com` | `Cashier123!` |

For production, override these values before first deployment:

```powershell
dotnet user-secrets set "Seed:AdminEmail" "owner@yourshop.com"
dotnet user-secrets set "Seed:AdminPassword" "<strong-password>"
dotnet user-secrets set "Seed:CashierEmail" "cashier@yourshop.com"
dotnet user-secrets set "Seed:CashierPassword" "<strong-password>"
dotnet user-secrets set "Seed:IncludeSampleData" "false"
```

The database is created and seeded automatically on first run (LocalDB by default).
New migrations are applied on startup, so an existing database is upgraded in place.
Sample catalogue/sales seed data is enabled in development and disabled by default in production config.

## Run

```powershell
dotnet run
```

Then open the HTTPS URL from `Properties/launchSettings.json`
(`https://localhost:7220`). The HTTP profile runs at `http://localhost:5225`.

## Deploy to Azure

The app is ready to run on **Azure App Service (Linux, .NET 10)** with
**Azure SQL Database** and **Azure Key Vault**. `infra/main.bicep` provisions:

- a Linux App Service plan and web app
- an Azure SQL server and `SmartStock` database (the app applies EF migrations and seeds on startup)
- a Key Vault holding `ConnectionStrings--DefaultConnection`
- a user-assigned managed identity with Key Vault `get`/`list` access

No connection string is stored in source control or App Service settings. At
startup `Program.cs` detects `Azure:KeyVaultUri`, loads the secret through
`DefaultAzureCredential` (managed identity in Azure, Azure CLI/Visual Studio
identity locally), and exposes it as `ConnectionStrings:DefaultConnection`.

### Provision with the Azure Developer CLI

```powershell
azd auth login
azd init            # accept the existing azure.yaml when prompted
azd env set SQL_ADMIN_LOGIN smartstockadmin
azd env set SQL_ADMIN_PASSWORD "<a strong password>"
azd up              # provisions infra and deploys the web app
```

`azd up` uses `infra/main.bicep` and the service definition in `azure.yaml`.
You can also deploy the template directly:

```powershell
az deployment group create `
  --resource-group <resource-group> `
  --template-file infra/main.bicep `
  --parameters environmentName=prod `
               sqlAdminPassword="<a strong password>"
```

### Continuous deployment

`.github/workflows/azure-deploy.yml` builds, publishes and deploys on every push
to `main`. Configure a federated credential between the repository and an Azure
app registration, then add these repository secrets:

| Secret | Value |
| --- | --- |
| `AZURE_CLIENT_ID` | app registration (service principal) client id |
| `AZURE_TENANT_ID` | Microsoft Entra tenant id |
| `AZURE_SUBSCRIPTION_ID` | target subscription id |
| `AZURE_WEBAPP_NAME` | web app name output by the Bicep deployment |

The deployment identity also needs permission to deploy the web app (for
example **Website Contributor** on the resource group or web app).

### Azure configuration

| Setting | Purpose |
| --- | --- |
| `Azure__KeyVaultUri` | Key Vault URI; set automatically by Bicep |
| `Seed__AdminEmail` / `Seed__AdminPassword` | default shop-owner account seeded on startup (override for production) |
| `Seed__CashierEmail` / `Seed__CashierPassword` | default cashier account seeded on startup (override for production) |
| `Seed__IncludeSampleData` | seed demo catalogue/sales history (`false` recommended for production) |
| `Caching__Enabled` | master switch for the in-memory cache |
| `Caching__DashboardTtlSeconds` | dashboard cache lifetime |
| `Caching__StockTtlSeconds` | stock-alert cache lifetime |
| `ConnectionStrings__DefaultConnection` | optional override for local/non-Key-Vault runs |

To load secrets from Key Vault while debugging locally, sign in with the Azure
CLI (`az login`) and set the vault URI with user secrets:

```powershell
dotnet user-secrets set "Azure:KeyVaultUri" "https://<your-vault>.vault.azure.net/"
```

The vault must contain `ConnectionStrings--DefaultConnection` and the signed-in
identity needs `get`/`list` permission. When generating the SQL password for the
Bicep deployment, avoid the `;` character because the password becomes part of
the connection string secret.

## Architecture

```
Controllers/
  AdminController.cs        owner dashboard
  ProductsController.cs     product CRUD with SKU validation
  CategoriesController.cs   category CRUD
  SuppliersController.cs    supplier CRUD
  PurchasesController.cs    record stock received and raise inventory
  SalesController.cs        owner sales ledger and printable invoices
  ReportsController.cs      date-range reports and CSV exports
  UsersController.cs        create cashier / shop-owner accounts
  CashierController.cs      counter dashboard, session cart, checkout, receipt, sales history
  InventoryController.cs    JSON low-stock endpoint
  CacheController.cs        admin cache diagnostics and clear endpoint
  AccountController.cs      MVC authentication

Models/
  Product, Category, Supplier, Sale, SaleItem, Purchase, PurchaseItem, CartItem

Models/Repositories/
  IRepository.cs            generic CRUD/query contract
  Repository.cs             EF Core implementation (open generic DI registration)
  IProductRepository.cs     product-specific queries
  ProductRepository.cs      low-stock projection built on IRepository<Product>

Data/
  ApplicationDbContext.cs   EF Core model + relationships
  CacheInvalidationInterceptor.cs  flushes the in-memory cache after every save
  SeedData.cs               roles, default users, optional catalogue and sales history

Services/
  CartService.cs            session-backed quick-sale cart (JSON in ISession)
  StockNotificationService.cs  stock snapshot + SignalR broadcast
  Caching/
    CacheSettings.cs        TTLs bound from the Caching configuration section
    CacheKeys.cs            single source of truth for cache keys
    ICacheService.cs        cache contract + statistics
    MemoryCacheService.cs   IMemoryCache implementation with request coalescing

Hubs/
  StockHub.cs               authenticated SignalR hub at /hubs/stock

Middleware/
  GlobalExceptionMiddleware.cs    logs unhandled errors; JSON for AJAX/API-style requests
  SecurityHeadersMiddleware.cs    baseline security headers (CSP, nosniff, frame deny, etc.)

ViewComponents/
  StockAlertBellViewComponent.cs   notification bell in the dashboard top bar
  CartSummaryViewComponent.cs      cart panel, re-rendered after each cart action

Views/Shared/Components/    Razor markup for both view components

infra/main.bicep            App Service + Azure SQL + Key Vault + managed identity
azure.yaml                  Azure Developer CLI service definition
.github/workflows/          build and deploy pipeline
```

### Generic repository

`IRepository<T>` exposes a composable `Query()` plus async CRUD helpers.
`Repository<T>` is registered once as an open generic:

```csharp
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
```

Any entity can now be injected as `IRepository<Product>`, `IRepository<Sale>`, etc.
`ProductRepository` uses it for the low-stock projection, and the stock service,
cart and checkout flow all resolve their data through it.

### Sessions

`AddSession` / `UseSession` configure a 30-minute server-side session.
`CartService` stores the cashier's cart as JSON under `SmartStock.QuickSale.Cart`.
The cart survives navigation, is isolated per browser session and is cleared on
checkout, sign-out or session expiry.

### Middleware & production hardening

The request pipeline is configured for production use:

- `UseForwardedHeaders()` honors Azure/App Service forwarded proto headers.
- `UseExceptionHandler("/Home/Error")` + `UseHsts()` in non-development.
- `UseGlobalExceptionHandling()` logs unhandled exceptions and returns JSON for AJAX/JSON requests.
- `UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}")` provides friendly 404/other status pages.
- `UseHttpsRedirection()` and `UseSecurityHeaders()` enforce HTTPS and baseline response headers.
- Auth/session/antiforgery cookies are HttpOnly with secure policy; same-site is Lax for auth/session and Strict for antiforgery.

### In-memory caching

`AddMemoryCache()` + `ICacheService` cache the read-heavy screens that otherwise
run the same aggregate queries on every request:

| Cached data | Cache key | Default TTL |
| --- | --- | --- |
| owner dashboard (KPI cards, charts, top products) | `SmartStock:dashboard:admin` | 30 s |
| cashier dashboard (today's sales + product lookup) | `SmartStock:dashboard:cashier` | 30 s |
| public home KPIs | `SmartStock:dashboard:home` | 60 s |
| stock-alert bell / SignalR snapshot | `SmartStock:stock:summary:{take}` | 15 s |
| low-stock JSON endpoint | `SmartStock:stock:low` | 15 s |
| category, supplier and product dropdowns | `SmartStock:options:*` | 300 s |

`MemoryCacheService` gives each key a `SemaphoreSlim`, so ten concurrent misses
run the database query once and share the result. TTLs live in the `Caching`
section of `appsettings.json` and can be overridden per environment.

Cache invalidation is automatic: `CacheInvalidationInterceptor` is registered as
an EF Core `SaveChangesInterceptor` and calls `RemoveByPrefix(CacheKeys.Prefix)`
after every successful save. Product edits, category/supplier changes, purchases,
checkout and identity writes therefore invalidate the whole application cache in
one place.

Admins can inspect the cache (hit/miss counts, hit rate, entry count) at
`GET /Cache` and clear it with a validated `POST /Cache/Clear`.

### View components

- `StockAlertBell` renders the top-bar bell with live counts and the top five alerts.
- `CartSummary` renders the session cart. Cart POST endpoints return
  `ViewComponent("CartSummary")`, and `cart.js` swaps the returned markup in place,
  so adding/updating/removing items does not reload the page.

### SignalR notifications

The dashboard layout connects to `/hubs/stock`. On connect (and after every sale)
the server pushes a `stockAlertsUpdated` payload containing low/out counts and the
alert list. `stock-notifications.js` updates the bell, and the admin low-stock panel
refreshes through the `smartstock:stock-updated` browser event.

To scale beyond a single server, replace `AddDistributedMemoryCache()` with a
durable distributed cache (for example Azure Cache for Redis) and add a SignalR
backplane. The application cache is intentionally in-process; each App Service
instance keeps its own copy and invalidates it after writes on that instance.

### Stock, purchases and invoices

Every sale writes line snapshots (`ProductName`, `UnitPrice`, `UnitCost`) so historical
profit never drifts when a product changes later. Every purchase writes the received
quantity and updates the product's on-hand stock and latest landed cost inside the
same save. Both actions re-broadcast the low-stock summary over SignalR.

Invoices capture subtotal, discount, tax, amount tendered and change. Cashiers can
reprint any past receipt from **Sales history**; owners get a full ledger at
**Sales & invoices** with an internal cost/profit summary on each invoice.

### Dynamic UI

- `checkout.js` recalculates discount, tax, total and change as the cashier types,
  and survives the cart panel being swapped by `cart.js`.
- `purchases.js` adds/removes purchase lines, auto-fills the latest cost and keeps a
  live purchase total without a page reload.
- `site.js` asks for confirmation on `data-confirm` delete forms and auto-dismisses
  flash messages.
- The cashier product lookup filters rows instantly as the search box changes.

## Technology

- .NET 10 / ASP.NET Core MVC
- Entity Framework Core + SQL Server (LocalDB locally, Azure SQL in the cloud)
- ASP.NET Core Identity
- In-memory caching (`IMemoryCache`) with EF Core save invalidation
- Azure App Service, Azure SQL Database and Azure Key Vault (managed identity), provisioned with Bicep
- Bootstrap 5, Chart.js, vanilla JavaScript
- SignalR

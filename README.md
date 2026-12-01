# SmartStock

Web-based inventory and sales management for small shops and retail businesses.
Built with ASP.NET Core MVC, Entity Framework Core, SQL Server, ASP.NET Core Identity,
Bootstrap 5 and Chart.js.

## Current milestone (~50%)

The application currently covers the core counter loop:

- Identity login/registration with **Admin (shop owner)** and **Cashier** roles
- Role-based dashboards with live KPIs and Chart.js charts
- Seeded catalogue (categories, suppliers, products) and two weeks of sales history
- Low-stock / out-of-stock detection with reorder levels
- **Generic repository** (`IRepository<T>` / `Repository<T>`)
- **View components** for the stock-alert bell and the cashier cart
- **Server-side sessions** for the cashier quick-sale cart
- **SignalR** push notifications for live stock alerts
- Cashier quick sale: add to session cart, check stock, record a sale, decrement stock,
  print a receipt

Still on the roadmap: product/category/supplier CRUD screens, purchase recording,
user administration, downloadable reports and persisted notification history.

## Demo accounts

| Role | Email | Password |
| --- | --- | --- |
| Shop owner | `admin@smartstock.com` | `Admin123!` |
| Cashier | `cashier@smartstock.com` | `Cashier123!` |

The database is created and seeded automatically on first run (LocalDB by default).

## Run

```powershell
dotnet run
```

Then open the HTTPS URL from `Properties/launchSettings.json`
(`https://localhost:7220`). The HTTP profile runs at `http://localhost:5225`.

## Architecture

```
Controllers/
  AdminController.cs        owner dashboard
  CashierController.cs      counter dashboard, session cart, checkout, receipt
  InventoryController.cs    JSON low-stock endpoint
  AccountController.cs      MVC authentication

Models/Repositories/
  IRepository.cs            generic CRUD/query contract
  Repository.cs             EF Core implementation (open generic DI registration)
  IProductRepository.cs     product-specific queries
  ProductRepository.cs      low-stock projection built on IRepository<Product>

Services/
  CartService.cs            session-backed quick-sale cart (JSON in ISession)
  StockNotificationService.cs  stock snapshot + SignalR broadcast

Hubs/
  StockHub.cs               authenticated SignalR hub at /hubs/stock

ViewComponents/
  StockAlertBellViewComponent.cs   notification bell in the dashboard top bar
  CartSummaryViewComponent.cs      cart panel, re-rendered after each cart action

Views/Shared/Components/    Razor markup for both view components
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
durable distributed cache (for example Redis) and add a SignalR backplane.

## Technology

- .NET 10 / ASP.NET Core MVC
- Entity Framework Core + SQL Server (LocalDB)
- ASP.NET Core Identity
- Bootstrap 5, Chart.js, vanilla JavaScript
- SignalR

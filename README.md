# PnL Reporting solution

.NET 8 solution with separate MVC, Web API, Worker, Domain, Application, and Infrastructure projects.

## Included

- Cookie login and registration for MVC; API registration and two-hour JWT login.
- Roles seeded at startup: Admin, Operator, Viewer. New registrations receive Viewer. Feed upload/publish requires Admin or Operator; reports require authentication.
- CSV upload accepts `SourceSystem,AccountNumber,PnLAmount`. Positive amounts go to `ValidatedPnL`; zero, negative, and malformed account/source records go to `ExcludedPnL` with a reason.
- RabbitMQ publish endpoint `POST /api/feed/publish` and worker consumer.
- SQL-backed report query endpoints, paged at 20 rows, source/account/date filtering in the validated endpoints; excluded reports can filter negative or zero.
- Authenticated SignalR private delivery at `/hubs/chat`; messages are stored in `ChatMessages`, and JWT API supports user listing and private history.

## Local prerequisites

- .NET 8 SDK
- SQL Server Express at `localhost\SQLEXPRESS`
- RabbitMQ at `localhost`
- NuGet access to restore EF Core, Identity EF, JWT, Swagger, and RabbitMQ packages

Update connection strings and JWT key using user secrets/environment variables before deployment. The checked-in JWT key is a development placeholder. Starting either web app creates the schema via EF `EnsureCreated` and seeds roles. Create an Admin by assigning an existing account to the Admin role in `AspNetUserRoles` after registration.

Run `dotnet run --project Pnl.Web`, `dotnet run --project Pnl.Api`, and `dotnet run --project Pnl.Worker` in separate terminals. API Swagger is enabled at `/swagger`.

## Current scope notes

This is a starter implementation. Feed-file hash/history, scheduled import, durable dead-letter/retry policy, Excel export, dashboard aggregates and browser-side SignalR chat/report refresh remain to be completed. `EnsureCreated` is suitable for a fresh local database; use EF migrations for managed schema upgrades. NuGet restore/build could not be completed in the restricted environment because nuget.org access is blocked.

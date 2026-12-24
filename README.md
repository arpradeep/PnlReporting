# PnL Reporting solution

.NET 8 solution with separate MVC, Web API, Worker, Domain, Application, and Infrastructure projects.

## Included

- Cookie login and registration for MVC; API registration and two-hour JWT login.
- Roles seeded at startup: Admin, Operator, Viewer. New registrations receive Viewer. Feed upload/publish requires Admin or Operator; reports require authentication.
- CSV upload accepts `SourceSystem,AccountNumber,PnLAmount,MessageDateTime`. Positive amounts go to `ValidatedPnL`; zero and invalid account/source records go to `ExcludedPnL`; negative amounts go to `NegativePnL`.
- Admin and Operator access can be requested during registration. Requests receive Viewer access until an existing Admin approves them from **Role requests**.
- The worker automatically watches `C:\Users\arpra\Downloads\message` for new `.csv` files, publishes their rows to RabbitMQ, then moves completed files into the `processed` subfolder. Configure `FeedFiles:Folder` and `FeedFiles:ArchiveFolder` for another machine.
- RabbitMQ publish endpoint `POST /api/feed/publish` and worker consumer.
- SQL-backed report query endpoints, paged at 20 rows, source/account/date filtering in the validated endpoints; excluded reports can filter negative or zero.
- Authenticated SignalR private delivery at `/hubs/chat`; messages are stored in `ChatMessages`, and JWT API supports user listing and private history.

## Local prerequisites

- .NET 8 SDK
- SQL Server Express at `localhost\SQLEXPRESS`
- RabbitMQ available at `localhost:5672` (for Docker, publish the AMQP port with `-p 5672:5672`; the management UI can use `-p 15672:15672`)
- NuGet access to restore EF Core, Identity EF, JWT, Swagger, and RabbitMQ packages

Update connection strings and JWT key using user secrets/environment variables before deployment. The checked-in JWT key is a development placeholder. API startup creates a fresh schema and applies additive updates for `RequestedRole`, `RoleApproved`, and `NegativePnL` to existing local databases, then seeds roles. Existing role-request accounts remain Viewer until Admin approval.

Start RabbitMQ on this machine with `docker compose up -d rabbitmq`, then run `dotnet run --project Pnl.Web`, `dotnet run --project Pnl.Api`, and `dotnet run --project Pnl.Worker` in separate terminals. API Swagger is enabled at `/swagger`. Put CSVs into `C:\Users\arpra\Downloads\message` for automatic pickup. Expected header: `SourceSystem,AccountNumber,PnLAmount,MessageDateTime`; timestamps should be ISO 8601 with timezone, such as `2026-12-24T09:15:00+05:30`. The timestamp is saved as received time and supplies the business date. If omitted, file creation time is used. RabbitMQ management UI is at `http://localhost:15672` (guest/guest for local development).

## Current scope notes

This is a starter implementation. Feed-file hash/history, scheduled import, durable dead-letter/retry policy, Excel export, dashboard aggregates and browser-side SignalR chat/report refresh remain to be completed. `EnsureCreated` is suitable for a fresh local database; use EF migrations for managed schema upgrades. NuGet restore/build could not be completed in the restricted environment because nuget.org access is blocked.

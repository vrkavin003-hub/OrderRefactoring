# Order Refactoring

[![Order API CI](https://github.com/vrkavin003-hub/OrderRefactoring/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/vrkavin003-hub/OrderRefactoring/actions/workflows/ci.yml)

## Objective

Refactor the Thinkschool Day 1 order endpoint from a single method into separate HTTP, business logic, and database layers. Use regression tests to demonstrate the fixes and preserve valid pricing behavior.

## Technology stack

C#, .NET 10, ASP.NET Core MVC, EF Core 10, SQLite, xUnit, `WebApplicationFactory`, and GitHub Actions.

## Architecture

`OrderController` -> `OrderService` -> `OrderRepository` -> EF Core -> SQLite

- **Controller** accepts `POST /api/orders` and maps the service result to HTTP.
- **Service** validates input, calculates pricing, checks references, and requests persistence.
- **Repository** runs asynchronous EF Core queries and saves orders in SQLite.

## Main fixes

- Every order item is validated and included in the total. Items priced at `120` and `50` now total `170` for standard delivery in India.
- Missing customer email returns a validation error before trimming.
- Quantity validation enforces the inclusive range `1` to `100`.
- The endpoint returns `201 Created` after a successful save. Duplicate references return `409 Conflict`, and unexpected persistence failures return a safe `500` response.

## Run in VS Code

Install the .NET 10 SDK and open the repository folder in VS Code. Run these commands in the integrated PowerShell terminal.

```powershell
dotnet restore OrderRefactoring.sln
dotnet run --project OrderApi/OrderApi.csproj -- --urls http://127.0.0.1:5080
```

## Test the API

With the API running, open a second PowerShell terminal.

```powershell
$body = @{
    reference = [guid]::NewGuid().ToString('N').Substring(0, 16)
    customerEmail = 'student@example.com'
    country = 'IN'
    express = $false
    items = @(
        @{ sku = 'BOOK'; quantity = 1; unitPrice = 120 }
        @{ sku = 'PEN'; quantity = 1; unitPrice = 50 }
    )
} | ConvertTo-Json -Depth 4

$response = Invoke-WebRequest -UseBasicParsing -Method Post `
    -Uri 'http://127.0.0.1:5080/api/orders' -ContentType 'application/json' -Body $body
$response.StatusCode
$response.Content
```

Expect HTTP `201`, two items, and subtotal and total of `170`.

## Run automated tests

From the repository root:

```powershell
dotnet test OrderRefactoring.sln
```

## Assignment evidence

- [Exact initial prompt](INITIAL_PROMPT.md)
- [Original controller](Original/OrderController.cs)
- [Refactoring notes and 16 findings](REFACTOR_NOTES.md)
- [Before-refactoring test output](evidence/BEFORE_REFACTOR_TESTS.txt)
- [After-refactoring test output](evidence/AFTER_REFACTOR_TESTS.txt)

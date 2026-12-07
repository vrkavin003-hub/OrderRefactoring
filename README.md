# Order Refactoring

Order API is a small ASP.NET Core application that accepts an order, validates its items, calculates the price, and saves it to SQLite. The refactored `POST /api/orders` endpoint keeps HTTP handling, business rules, and database access in separate layers.

## Thinkschool Day 1 objective

Start with a working but deliberately flawed god-method controller, identify its code smells, and write tests that expose the bugs. Refactor the controller into layers and run the same checks again to prove that the behavior improved.

The project uses C#, .NET 10, ASP.NET Core MVC, EF Core 10, SQLite, xUnit, `WebApplicationFactory`, and GitHub Actions.

## Architecture

The [original controller](Original/OrderController.cs) put request validation, reference and customer history queries, pricing, persistence, and response formatting in one action. A change to any of those responsibilities meant editing the same method.

```mermaid
flowchart LR
    Client[HTTP client] --> Controller[OrderController]
    Controller --> Service[OrderService]
    Service --> Repository[OrderRepository]
    Repository --> EF[EF Core]
    EF --> SQLite[(SQLite)]
```

- **Controller** accepts the request and maps service outcomes to HTTP `201`, `400`, or `409`.
- **Service** validates orders, normalizes input, applies pricing rules, and asks the repository to save the order.
- **Repository** runs EF Core queries and writes. The database enforces unique order references, including when two requests compete to create the same reference.

ASP.NET Core supplies `IOrderService` to the controller and `IOrderRepository` to the service through dependency injection. The service, repository, and database context are scoped, so each HTTP request gets its own scope. In unit tests the service receives a fake repository. [Startup configuration](OrderApi/Program.cs)

`await` lets the request wait for repository operations through the EF Core async APIs. ASP.NET Core provides a `CancellationToken` tied to the request, and the controller passes it through the service and repository to EF Core. Cancellation is cooperative and a completed save stays committed. [Controller](OrderApi/Controllers/OrderController.cs) · [Repository](OrderApi/Repositories/OrderRepository.cs)

The repository logs a reference collision with a named `OrderReference` field and returns a conflict. Unexpected exceptions reach the central exception handler, which sends a safe `500 ProblemDetails` body to the client. The application returns `201` after the save succeeds. [Repository](OrderApi/Repositories/OrderRepository.cs) · [Exception configuration](OrderApi/Program.cs)

## Legacy findings

| Severity | Documented findings |
| --- | --- |
| Critical | **1.** The loop skipped the last item. **2.** A failed save could still produce `201`. |
| High | **3.** A missing customer email could throw. **4.** Quantity zero passed validation. **5.** Four empty catches hid database failures. **6.** The async action used synchronous database calls. **7.** The baseline had no automated tests. |
| Medium | **8.** One giant action handled the full workflow. **9.** Business rules and HTTP response handling were mixed. **10.** The controller was directly coupled to EF Core. **11.** The action returned `Task<object>`. **12.** The request had no cancellation token. **13.** Discount calculations were duplicated. **14.** Pricing and validation used magic numbers. **15.** Shipping conditions were deeply nested. |
| Low | **16.** Short variable names hid the meaning of values. |

The three confirmed bugs were:

1. **Off-by-one.** For two items priced at `120` and `50`, the loop visited only index `0`, producing `120` instead of `170`. The corrected loop includes both items.
2. **Null email.** `.Trim()` ran on a null email before validation. The `!` operator silenced a compiler warning but still allowed a runtime exception. The service now validates before trimming.
3. **Zero quantity.** The condition rejected quantities below zero while the error message promised a minimum of one. The service now enforces `1` through `100` inclusive.

[Full code smells, original line numbers, and the 16-finding verification table](REFACTOR_NOTES.md)

## Regression results

| Original regression test | Before the refactor | After the refactor |
| --- | --- | --- |
| Unit · two-item order | Subtotal `120`, total `120`, one line | Subtotal `170`, total `170`, two lines |
| Unit · null customer email | `NullReferenceException`, zero saves | `customerEmail` validation failure, zero saves |
| Unit · zero quantity on the first item | `201` and one save to the fake | `items[0].quantity` validation failure, zero saves |
| Integration · POST and persistence | `201`, total `120` and one line in the response and database | `201`, total `170` and two lines in the response and database |

The original run recorded **4 failed tests**. The final suite recorded **30 passed tests**, with **0 build warnings and 0 build errors**, and all 30 passed again in the local Release run. The unit tests use a fake repository. The integration tests run the real ASP.NET Core app with a private in-memory SQLite database. [Before output](evidence/BEFORE_REFACTOR_TESTS.txt) · [After output](evidence/AFTER_REFACTOR_TESTS.txt)

## Run locally

Install the .NET 10 SDK. From the repository root, run the following PowerShell commands.

```powershell
dotnet restore OrderRefactoring.sln
dotnet run --project OrderApi/OrderApi.csproj -- --urls http://127.0.0.1:5080
```

The app creates `orders.db` on startup if needed. Send requests to `http://127.0.0.1:5080/api/orders`. Use a fresh order reference for each successful request. Repeating the same reference returns `409 Conflict`.

To run the same Release commands as the CI workflow:

```powershell
dotnet restore OrderRefactoring.sln
dotnet build OrderRefactoring.sln --configuration Release --no-restore
dotnet test OrderRefactoring.sln --configuration Release --no-build --no-restore --logger trx --results-directory TestResults
```

The `.trx` result file contains the individual test outcomes. Git ignores the local `TestResults/` directory.

## API example

Send `POST /api/orders` with `Content-Type: application/json`.

```json
{
  "reference": "readme-001",
  "customerEmail": "student@example.com",
  "country": "IN",
  "express": false,
  "items": [
    { "sku": "BOOK", "quantity": 1, "unitPrice": 120 },
    { "sku": "PEN", "quantity": 1, "unitPrice": 50 }
  ]
}
```

Successful response, `201 Created`. SQLite assigns the ID, and the UTC timestamp is specific to each order.

```json
{
  "id": 1,
  "reference": "README-001",
  "customerEmail": "student@example.com",
  "country": "IN",
  "express": false,
  "subtotal": 170,
  "discount": 0,
  "shipping": 0,
  "total": 170,
  "createdAtUtc": "2026-12-07T08:13:54.6089818Z",
  "items": [
    { "sku": "BOOK", "quantity": 1, "unitPrice": 120, "lineTotal": 120 },
    { "sku": "PEN", "quantity": 1, "unitPrice": 50, "lineTotal": 50 }
  ],
  "ok": true
}
```

With a fresh reference and `customerEmail` set to `null`, the response is `400 Bad Request`.

```json
{
  "field": "customerEmail",
  "message": "Enter a customer email address.",
  "ok": false
}
```

## Repository layout

```text
OrderRefactoring/
├── .github/workflows/ci.yml
├── OrderRefactoring.sln
├── OrderApi/
│   ├── Controllers/
│   ├── Data/
│   ├── Models/
│   ├── Repositories/
│   ├── Requests/
│   ├── Responses/
│   ├── Services/
│   ├── OrderApi.csproj
│   ├── Program.cs
│   └── appsettings.json
├── OrderApi.Tests/
│   ├── OrderApi.Tests.csproj
│   ├── OrderRequests.cs
│   ├── OrderServiceTests.cs
│   └── OrdersEndpointTests.cs
├── Original/OrderController.cs
├── evidence/
│   ├── BEFORE_REFACTOR_TESTS.txt
│   └── AFTER_REFACTOR_TESTS.txt
├── INITIAL_PROMPT.md
├── REFACTOR_NOTES.md
├── MENTOR_REVIEW.md
├── README.md
└── SUBMISSION.md
```

[Initial assignment prompt](INITIAL_PROMPT.md) · [Archived controller](Original/OrderController.cs) · [Submission](SUBMISSION.md) · [Mentor review](MENTOR_REVIEW.md)

## GitHub Actions and CI badge

The [Order API CI workflow](.github/workflows/ci.yml) runs on Ubuntu after pushes to `main` or `master` and on pull requests targeting those branches. The Actions tab also supports a manual run. The job builds and tests in Release and uploads the TRX results as `order-api-test-results`, including when a test fails. Remote CI status is pending until the workflow runs on GitHub.

Local verification covered the Release build and all 30 tests on Windows, workflow linting, exact-case project paths, and a `linux-x64` cross-build of both projects. Running the suite on Ubuntu is pending the remote workflow.

After the repository is available, open **Actions → Order API CI**. Open the run for the submitted commit, verify the run succeeded, and copy its `/actions/runs/<run-id>` URL into [SUBMISSION.md](SUBMISSION.md). The run page shows the build and test steps and the downloadable test artifact. [GitHub run history instructions](https://docs.github.com/en/actions/how-tos/monitor-workflows/view-workflow-run-history)

To add the badge, choose **Create status badge** on the workflow page, select `main`, and paste the generated Markdown below the README title. You can also replace `OWNER` and `REPOSITORY` in this template with the verified URL components. For the assigned organization and suggested repository name, those values are `thinkbridge-thinkschool` and `OrderRefactoring`. [GitHub badge instructions](https://docs.github.com/en/actions/how-tos/monitor-workflows/add-a-status-badge)

```markdown
[![Order API CI](https://github.com/OWNER/REPOSITORY/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/OWNER/REPOSITORY/actions/workflows/ci.yml)
```

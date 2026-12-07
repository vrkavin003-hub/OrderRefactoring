# Mentor review questions

### 1. What is a god method, and where was ours?

A god method tries to do too many jobs. The original `Post` action validated input, calculated prices, queried SQLite, saved the order, and built the HTTP response in one method. [Original controller](Original/OrderController.cs#L12)

### 2. What is a code smell? Can you give an example?

A code smell is a sign that code may be hard to understand or change. The original controller calculated the same discount in two places. If a developer updated just one copy, the same order could get different discounts in different countries. [Original discount branches](Original/OrderController.cs#L168)

### 3. What does the Single Responsibility Principle mean here?

Each part should have one main reason to change. A new shipping fee belongs in the service. A change to how an error is represented over HTTP belongs in the controller. [Service shipping rules](OrderApi/Services/OrderService.cs#L152) · [HTTP response mapping](OrderApi/Controllers/OrderController.cs#L17)

### 4. What are the controller, service, and repository responsible for?

The controller receives HTTP requests and chooses a status code. The service applies the order rules. The repository reads and writes data through EF Core. [Controller](OrderApi/Controllers/OrderController.cs) · [Service](OrderApi/Services/OrderService.cs) · [Repository](OrderApi/Repositories/OrderRepository.cs)

### 5. What is dependency injection?

The framework supplies the objects a class needs. `OrderController` asks for `IOrderService`, and startup tells ASP.NET Core to provide an `OrderService`. This also lets a test create the service with a fake repository. [Service registration](OrderApi/Program.cs#L10) · [Controller constructor](OrderApi/Controllers/OrderController.cs#L9)

### 6. What does scoped lifetime mean?

ASP.NET Core creates a scope for each HTTP request. A scoped dependency is reused inside that scope, and another request gets its own scope. The service, repository, and EF Core context use this lifetime. [Startup registrations](OrderApi/Program.cs#L8)

### 7. What do `async` and `await` do in this project?

An async method returns a task. `await` lets the code continue when the task completes and lets an error reach the caller. The service waits for the repository save before it builds the success response. [Awaited save](OrderApi/Services/OrderService.cs#L128)

### 8. What is a `CancellationToken`, and where does it go?

It is a signal that work should stop when possible, such as after a client disconnects. The controller passes the request token to the service, which passes it to the repository and then EF Core. A test checks that the same token reaches each repository call. [Controller](OrderApi/Controllers/OrderController.cs#L12) · [Repository](OrderApi/Repositories/OrderRepository.cs#L12) · [Cancellation test](OrderApi.Tests/OrderServiceTests.cs#L75)

### 9. What does EF Core do?

EF Core lets the application work with C# objects and translates queries and writes into database operations. `OrderDbContext` exposes the orders and order lines and configures the unique reference index. [OrderDbContext.cs](OrderApi/Data/OrderDbContext.cs)

### 10. Why use SQLite for this assignment?

SQLite can store application data in a local file, so the app can run without a separate database server. Integration tests can use the same database engine in memory, with a fresh database for each case. [SQLite configuration](OrderApi/appsettings.json) · [Test database setup](OrderApi.Tests/OrdersEndpointTests.cs#L21)

### 11. What is a typed response?

A typed response has a named C# model. The action returns `ActionResult<OrderResponse>`, so someone reading the code can find the fields for a successful order. Error statuses still use their own response bodies. [OrderController.cs](OrderApi/Controllers/OrderController.cs#L12) · [OrderResponse.cs](OrderApi/Responses/OrderResponse.cs)

### 12. What is `ProblemDetails`?

It is a standard JSON shape for HTTP errors. If an unexpected database failure occurs, the application returns a `500` with a safe error body. The integration test checks that internal database details stay out of that body. [Exception handler](OrderApi/Program.cs#L16) · [Save failure test](OrderApi.Tests/OrdersEndpointTests.cs#L133)

### 13. How does the app handle exceptions now?

The repository catches the specific SQLite uniqueness violation so the controller can return `409 Conflict`. Other unexpected failures reach the central exception handler, which returns `500`. The successful `201` path requires a completed save. [Repository catch](OrderApi/Repositories/OrderRepository.cs#L18) · [Exception handler](OrderApi/Program.cs#L16)

### 14. What is structured logging?

Structured logging gives values names inside a log message. On a duplicate insert, the repository passes the reference as a separate `OrderReference` field. That field gives log tools a value they can filter. [Reference log](OrderApi/Repositories/OrderRepository.cs#L30)

### 15. What does a unit test check here?

A unit test checks one part of the app in isolation. The service unit tests check pricing and validation with a fake repository, so they can exercise the rules without starting an HTTP server or opening SQLite. [OrderServiceTests.cs](OrderApi.Tests/OrderServiceTests.cs)

### 16. What does an integration test check here?

An integration test checks how multiple parts work together. The order endpoint test sends a POST, checks `201` and the response total, then queries SQLite to confirm that both items were saved. [OrdersEndpointTests.cs](OrderApi.Tests/OrdersEndpointTests.cs#L39)

### 17. What is a fake repository?

It is a small test implementation of `IOrderRepository`. The fake stores orders in a list and records the tokens it receives, making it easy for the test to check what the service did. [Repository interface](OrderApi/Repositories/IOrderRepository.cs) · [Fake repository](OrderApi.Tests/OrderServiceTests.cs#L152)

### 18. What does `WebApplicationFactory` do?

It starts the real ASP.NET Core application for tests and gives them an HTTP client connected to that app. The test factory replaces the database setup with an in-memory SQLite connection. [Test factory](OrderApi.Tests/OrdersEndpointTests.cs#L158)

### 19. What is regression testing?

A regression test records behavior that should keep working after a change. The two-item order test originally failed because the last item was skipped. Keeping the `170` and two-item assertions guards against the bug returning. [Two-item test](OrderApi.Tests/OrderServiceTests.cs#L14) · [Before output](evidence/BEFORE_REFACTOR_TESTS.txt) · [After output](evidence/AFTER_REFACTOR_TESTS.txt)

### 20. What does GitHub Actions CI do for this project?

Continuous integration runs checks automatically after a push or pull request. The workflow restores packages, builds in Release, runs the tests, and uploads a TRX report. A failed build or test causes the workflow to fail. [Order API CI workflow](.github/workflows/ci.yml)

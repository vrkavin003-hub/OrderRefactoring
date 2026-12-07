# Legacy order controller refactoring notes

These findings describe the original `POST /api/orders` implementation. **Critical** covers an incorrect order or a false report of success. **High** covers request failures, hidden database errors, or major gaps in reliability. **Medium** covers design and maintenance problems. **Low** covers readability. The verification steps describe checks to perform after the relevant changes.

## Critical

### 1. Off-by-one error skips the last item

**Source** `Original/OrderController.cs:123–126`

```csharp
decimal a = 0;
for (var i = 0; i < x.Items.Count - 1; i++)
{
    var y = x.Items[i];
```

**Problem and consequence.** List positions start at zero. With two items, `i < 2 - 1` allows only position `0`. For a standard India order with quantity `1` each at `120` and `50`, shipping and discount are both zero. The original POST returned `120` instead of `170` and included only the first item. A one-item order skips the loop entirely. The skipped item also bypasses validation.

**Intended fix.** Process every item. If using an index for validation messages, loop while `i < items.Count`.

**Verification.** Submit the same two-item order and check that the response and database contain both items and a total of `170`. Also check that a one-item order processes its single item.

### 2. The action can report success after a failed save

**Source** `Original/OrderController.cs:253–272`

```csharp
try
{
    db.Orders.Add(o);
    db.SaveChanges();
}
catch { }

var v = o;
try
{
    v = db.Orders.AsNoTracking()
        .Include(q => q.Lines)
        .FirstOrDefault(q => q.Id == o.Id) ?? o;
}
catch { }

return StatusCode(201, new
{
    ok = true,
    id = v.Id,
```

**Problem and consequence.** The success response is reached even if saving throws. `v` starts as the order in memory, so the response can describe an order that was never stored. A client may treat it as a completed purchase.

**Intended fix.** Return `201 Created` only after the repository confirms the save completed. Let unexpected persistence errors reach the error handler, which logs the failure and returns safe `ProblemDetails`.

**Verification.** Force the repository save to throw. Check that the endpoint returns a safe `500` response for the unexpected error and sends no success payload.

## High

### 3. Missing email can throw a null reference exception

**Source** `Original/OrderController.cs:48–49`

```csharp
var e = x.CustomerEmail!.Trim().ToLowerInvariant();
if (e.Length == 0 || !e.Contains('@'))
```

**Problem and consequence.** `!` is the null-forgiving operator. It tells the compiler to suppress a possible-null warning for this expression. At runtime the value can still be `null`, so calling `.Trim()` throws `NullReferenceException` before the validation `if` runs. An omitted or explicitly null email can become a server error.

**Intended fix.** Check for null or blank email before trimming or normalizing it. Return a validation failure for `customerEmail`.

**Verification.** Submit requests with an omitted email, a null email, and a whitespace-only email. Each should return `400 Bad Request` with a field-specific error and leave the database empty.

### 4. Quantity zero passes a rule that says the minimum is one

**Source** `Original/OrderController.cs:137–145`

```csharp
if (y.Quantity < 0 || y.Quantity > 100)
{
    return BadRequest(new
    {
        ok = false,
        field = $"items[{i}].quantity",
        message = "Quantity must be between 1 and 100."
    });
}
```

**Problem and consequence.** The condition rejects negative quantities but lets zero through. A processed item can be stored with quantity `0` and a line total of `0`.

**Intended fix.** Enforce the inclusive range `1` through `100` in business validation.

**Verification.** Put quantity `0` on the first of two items to isolate this defect from the legacy loop bug. Check that the fixed implementation rejects `0` and `101` and accepts `1` and `100` when the rest of the order is valid.

### 5. Four empty catch blocks hide database failures

**Source** `Original/OrderController.cs:90–112, 253–267`. The four catches are on lines `95`, `112`, `258`, and `267`.

```csharp
var b = false;
try
{
    b = db.Orders.Any(q => q.Reference == r);
}
catch { }
```

**Problem and consequence.** Each bare `catch` discards the exception. If the duplicate lookup fails, `b` stays `false`. If the order-history lookup fails, `n` stays `0`, which can lower a customer's discount. The other two catches hide save and read-back failures. These blocks leave no exception details in the application log.

**Intended fix.** Remove the empty catches. Let unexpected exceptions reach the central error handler. Where a local catch serves a specific purpose, catch the specific exception, log useful context with `ILogger<T>`, and use `throw;` when rethrowing.

**Verification.** Inspect the active code for empty catches. Force a reference or history lookup to fail, then check for a recorded exception and a safe error response.

### 6. Synchronous database calls inside an async action

**Source** `Original/OrderController.cs:13–15, 93, 110, 255–256, 263–265`

```csharp
public async Task<object> Post([FromBody] CreateOrderRequest? x)
{
    await Task.CompletedTask;
```

**Problem and consequence.** `Task.CompletedTask` has already finished. The actual database operations use synchronous `Any`, `Count`, `SaveChanges`, and `FirstOrDefault`. A slow database operation can hold up the thread handling the request.

**Intended fix.** Remove the placeholder await. Await the repository methods, using EF Core async APIs such as `AnyAsync`, `CountAsync`, and `SaveChangesAsync` for the database work the request still needs.

**Verification.** Trace the active POST flow and inspect each database call for its async EF Core equivalent. Run an integration test to exercise that path.

### 7. Missing automated baseline for order behavior

**Source** The tracked files in commit `337103a` contain no test project or automated test files. The controller behavior below is one example that needs coverage.

`Original/OrderController.cs:124–126`

```csharp
for (var i = 0; i < x.Items.Count - 1; i++)
{
    var y = x.Items[i];
```

**Problem and consequence.** The baseline has no repeatable automated check for what the API calculates, validates, or saves. A later edit can reintroduce a bug without a test failing.

**Intended fix.** In the next phase, add at least three xUnit regression tests and one `WebApplicationFactory` integration test with an isolated database. Assert the intended behavior before refactoring.

**Verification.** Confirm the original runs fail at assertions tied to the documented defects. After refactoring, rerun the same behavioral assertions and confirm they pass.

## Medium

### 8. One giant action handles the entire workflow

**Source** `Original/OrderController.cs:12–290`

```csharp
[HttpPost]
public async Task<object> Post([FromBody] CreateOrderRequest? x)
```

**Problem and consequence.** The method spans lines `13–290`. Finding the total, for example, means following input checks, database calls, the item loop, and several pricing branches in the same method. A small change takes more work to review.

**Intended fix.** Make the action a short entry point that delegates order creation to a service. Keep calculations and validation in clearly named service code.

**Verification.** Read the action from top to bottom and locate the order creation call and response mapping without tracing any pricing branches or EF queries.

### 9. The controller mixes business rules and HTTP responses

**Source** `Original/OrderController.cs:137–145`

```csharp
if (y.Quantity < 0 || y.Quantity > 100)
{
    return BadRequest(new
    {
        ok = false,
        field = $"items[{i}].quantity",
        message = "Quantity must be between 1 and 100."
    });
}
```

**Problem and consequence.** The same block decides which quantities the business accepts and how to represent a rejection in HTTP. The Single Responsibility Principle asks each part to have one main reason to change. Here, a business rule change and an HTTP response change both affect the controller. The rule cannot be called on its own.

**Intended fix.** Have `OrderService` return a validation result. Let the controller turn that result into a `400` response.

**Verification.** Test the quantity rule by calling the service directly. Use an endpoint test to check the HTTP status and error payload.

### 10. The controller depends directly on EF Core

**Source** `Original/OrderController.cs:10, 93, 110, 255–256, 263–265`

```csharp
public class OrderController(OrderDbContext db) : ControllerBase
```

**Problem and consequence.** The constructor takes the EF Core database context, and the action writes queries and saves through it. Exercising the current order workflow requires setting up the context, even when the rule under test is about pricing or validation.

**Intended fix.** Inject `IOrderService` into the controller and `IOrderRepository` into the service. Keep EF queries and saves in `OrderRepository`.

**Verification.** Check that the controller constructor takes `IOrderService`. Run a service test with a fake repository and an API integration test with the real repository and isolated SQLite.

### 11. The action returns `Task<object>`

**Source** `Original/OrderController.cs:13, 269–289`

```csharp
public async Task<object> Post([FromBody] CreateOrderRequest? x)
```

**Problem and consequence.** The signature gives the caller no name or shape for a successful response. The action builds that response as an anonymous object, so the expected fields are harder to find and review as an API contract.

**Intended fix.** Return `Task<ActionResult<OrderResponse>>` and use named DTOs for the successful order and its items. Map validation and conflict outcomes to their HTTP responses in the controller.

**Verification.** Inspect the return signature and check the `201` response by deserializing it as `OrderResponse` and checking its fields.

### 12. The request has no cancellation token

**Source** `Original/OrderController.cs:13, 255–256`

```csharp
db.Orders.Add(o);
db.SaveChanges();
```

**Problem and consequence.** The action takes no `CancellationToken` and passes none to database work. A client can disconnect while the server continues doing work for that request.

**Intended fix.** Accept the request token in the controller and pass it to the service, the repository, and every applicable async EF Core operation. Cancellation is cooperative. A completed save stays committed.

**Verification.** Capture the token in a fake repository and check that it matches the token received by the service. Inspect each applicable EF call for that token argument.

### 13. Discount rules are duplicated across destinations

**Source** `Original/OrderController.cs:172–182, 198–208`. These are the same discount block inside the India and international branches.

```csharp
if (a >= 500m)
{
    if (n >= 3)
    {
        d = Math.Round(a * 0.10m, 2, MidpointRounding.AwayFromZero);
    }
    else
    {
        d = Math.Round(a * 0.05m, 2, MidpointRounding.AwayFromZero);
    }
}
```

**Problem and consequence.** Both branches apply the same threshold, rates, and rounding. Changing only one copy would give different discounts for the same order history and subtotal.

**Intended fix.** Calculate the discount once, independently of destination-specific shipping.

**Verification.** Check the discount for India and the US at subtotal `500`, with two and three previous orders. Both destinations should yield `25` and `50`, respectively.

### 14. Business thresholds and prices appear as magic numbers

**Source** `Original/OrderController.cs:80, 172–180, 214–225`

```csharp
if (a >= 1000m)
{
    s = 80m;
}
else
{
    s = 120m;
}
```

**Problem and consequence.** Values such as `1000m`, `80m`, and `120m` have meaning only from their surroundings. A reader has to infer which one is a threshold and which ones are fees. Editing a number without understanding the rule can change customer charges.

**Intended fix.** Give business thresholds, limits, and fees meaningful names where they clarify the code, such as `ReducedExpressShippingThreshold`.

**Verification.** Check that each changed threshold or fee still matches the original rule. For example, US express shipping should cost `120` just below subtotal `1000` and `80` at `1000`.

### 15. Shipping rules are deeply nested

**Source** `Original/OrderController.cs:196–246`, excerpt from `210–220`

```csharp
if (c == "US")
{
    if (x.Express)
    {
        if (a >= 1000m)
        {
            s = 80m;
        }
        else
        {
            s = 120m;
```

**Problem and consequence.** To understand the `80` fee, the reader must track the international branch, US destination, express delivery, and the subtotal threshold. Editing one branch can affect a different delivery option if the conditions are easy to misread.

**Intended fix.** Put shipping in a named calculation in the service and use simpler branches or early returns.

**Verification.** Compare fees for all three supported countries with standard and express delivery. Include subtotals just below and at `100` for standard India and `1000` for express US and GB.

## Low

### 16. Short variable names hide what the values mean

**Source** `Original/OrderController.cs:248–251`

```csharp
o.Subtotal = a;
o.Discount = d;
o.Shipping = s;
o.Total = a - d + s;
```

**Problem and consequence.** The reader must look up what `a`, `d`, `s`, and `o` represent. The formula is harder to review and a future edit is more likely to mix up similar values.

**Intended fix.** Use `order`, `subtotal`, `discount`, and `shipping` so the formula reads in business terms.

**Verification.** Read the calculation without tracing variable declarations. An order with a subtotal of `500`, a discount of `25`, and shipping of `55` should total `530`.

## Phase 3 testability seam

The legacy controller took an `OrderDbContext` directly. To call the action in a unit test without SQLite or an EF Core provider, the active controller now has an internal constructor that accepts `ILegacyOrderData`. The interface covers the four existing database operations. Unit tests supply a fake that records orders passed to `Save` in a list.

ASP.NET Core still uses the public constructor that takes `OrderDbContext`. That constructor creates `LegacyOrderData`, which runs the same synchronous EF Core queries and save. The action keeps the original validation, price calculations, response shape, and four catch blocks. `InternalsVisibleTo` lets the test project access the internal constructor and the app's `Program` entry point for `WebApplicationFactory`.

The integration test starts the actual application and replaces the database options before startup initializes the schema. A private, open SQLite connection holds the test database in memory. The test reads the persisted order through a fresh EF Core scope after sending the HTTP request.

### Observed baseline results

`dotnet test .\OrderRefactoring.sln --no-restore --logger 'console;verbosity=normal'` compiled both projects and ran all four tests. All four failed at checks for the documented defects. See [the captured test output](evidence/BEFORE_REFACTOR_TESTS.txt).

| Test | Expected | Actual |
| --- | --- | --- |
| Unit, both items in the calculation | Subtotal `170`, total `170`, two response items | Subtotal `120`, total `120`, one response item. The loop skipped the second item. |
| Unit, null customer email | `400` with a `customerEmail` validation error, no exception, zero saves | `NullReferenceException` from `.Trim()` and zero saves. The validation response was never reached. |
| Unit, zero quantity on the first item | `400` with an `items[0].quantity` validation error for the range 1–100 and zero saves | `201` and one save to the fake. The first item was processed, but the quantity condition accepted zero. |
| Integration, HTTP response and SQLite persistence | `201`, total `170` and two lines in both response and database | `201`, total `120` and one line in both response and database. The missing second item was never saved. |

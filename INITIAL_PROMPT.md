# Role

Act as a senior .NET software engineer and a mentor for a beginner apprentice software engineer.

Help me complete my Thinkschool Day 1 assignment: **Refactor a God-Method Controller**.

I am a beginner in C# and .NET. Use simple, understandable code and explain important decisions in simple English.

# Environment

- Operating system: Windows
- Terminal: PowerShell
- Framework: ASP.NET Core 10
- Language: C#
- Database: SQLite
- ORM: Entity Framework Core 10
- Testing framework: xUnit
- Integration testing: WebApplicationFactory
- CI: GitHub Actions

# Important constraints

- Create a fresh project at `C:\Users\Kavin\OrderRefactoring`.
- Do not modify my existing QuotesApi project or any unrelated files.
- Follow the phases below in order.
- Do not skip the original bad implementation.
- Do not fabricate test results, terminal outputs or CI results.
- Keep the code beginner-friendly without unnecessary design patterns.
- Explain every important file and its purpose.
- Stop at each approval checkpoint and wait for my confirmation.

# Phase 1: Generate the deliberately bad application

Create an ASP.NET Core 10 application named OrderApi.

Generate a deliberately bad OrderController.cs with approximately 300 lines of code.

The original controller must contain:

1. One giant POST /api/orders action.
2. Business logic, validation, EF Core data access and HTTP response formatting mixed inside the same method.
3. Exactly four empty catch { } blocks that swallow exceptions.
4. Synchronous EF Core calls inside an async action.
5. Return type object instead of typed HTTP responses.
6. An off-by-one bug.
7. A possible null reference exception.
8. Duplicated logic.
9. Magic numbers.
10. Deeply nested conditions.
11. Poor variable naming.
12. Tight coupling between the controller and database.
13. Missing cancellation tokens.
14. Zero tests at this stage.

Create the supporting models, request classes, database context and application configuration required to compile and run the original application.

The original application must compile successfully while preserving the intentional runtime bugs.

Do not fix or refactor anything during this phase.

Save the exact prompt used to generate the original implementation in INITIAL_PROMPT.md.

Preserve the original controller unchanged at Original/OrderController.cs. Configure the project to exclude this archived source file from compilation.

Initialize Git, create an appropriate .gitignore and commit the original implementation.

Commit message:
"Add original legacy order controller before refactoring"

Run dotnet build and report the actual output.

**CHECKPOINT 1:** Stop and explain the original controller to me. Wait for my approval before continuing.

# Phase 2: Read and document the code smells

Read the entire original OrderController.cs without modifying it.

Identify at least 10 distinct code smells that actually exist in the generated code.

Create REFACTOR_NOTES.md.

For every smell, include:

- Smell number and name
- File name and actual line numbers
- Relevant original code snippet
- What is wrong
- Why it is a problem
- Possible consequences
- Intended fix

Identify the exact off-by-one and null reference bugs.

Do not invent code smells that are not present in the original code.

Use simple English so I can understand and explain every finding to my mentor.

Remember that half of the assignment grade depends on these notes.

**CHECKPOINT 2:** Show me the notes and explain each identified smell. Do not modify the original implementation until I approve the notes.

# Phase 3: Establish failing tests before refactoring

Create a separate sibling xUnit test project named OrderApi.Tests.

Add the necessary testing dependencies, including Microsoft.AspNetCore.Mvc.Testing compatible with .NET 10.

Create at least three meaningful unit tests and one integration test using WebApplicationFactory.

Choose test cases based on the actual bugs identified in the original implementation.

Possible test scenarios:

- Incorrect order total caused by the off-by-one bug.
- Null input handling.
- Incorrect quantity or business-rule validation.
- POST /api/orders integration behavior.

Design the tests so that the original buggy behavior can be tested before the refactor and the corrected behavior can be tested afterward.

If a testability seam is necessary, introduce the smallest possible behavior-preserving change and document it separately. Do not fix the bugs yet.

Use an isolated test database. Do not modify the normal application database.

Run the tests against the original implementation.

Capture the actual failing test results in evidence/BEFORE_REFACTOR_TESTS.txt.

Verify that failures are caused by the identified defects, not compilation errors, missing dependencies or incorrect test configuration.

Commit the notes and failing tests.

Commit message:
"Document legacy code smells and add regression tests"

**CHECKPOINT 3:** Explain why each test fails and wait for my approval before refactoring.

# Phase 4: Refactor the application

Refactor the god-method controller into three separate layers.

## Controller layer

- Handle HTTP requests and responses.
- Delegate business operations to IOrderService.
- Use strongly typed responses such as ActionResult<OrderResponse>.
- Return appropriate HTTP status codes.
- Keep the controller small and readable.

## Service layer

- Create IOrderService and OrderService.
- Move business logic and business validation into this layer.
- Fix the off-by-one bug.
- Fix the null reference bug.
- Remove duplicated logic.
- Replace magic numbers with meaningful constants where appropriate.
- Use meaningful names and guard clauses.
- Depend on IOrderRepository instead of directly accessing EF Core.

## Repository layer

- Create IOrderRepository and OrderRepository.
- Move EF Core database operations into this layer.
- Replace synchronous database calls with asynchronous methods.
- Pass CancellationToken into all applicable EF Core operations.
- Use dependency injection.

## Exception handling

- Remove all four empty catch blocks.
- Remove unnecessary try/catch blocks.
- Where exception handling is necessary, catch specific exceptions, log them using ILogger<T> and rethrow using throw;.
- Do not silently swallow exceptions.
- Return safe ProblemDetails responses for unexpected errors.

## Additional requirements

- Register the service and repository using scoped dependency injection.
- Make the request flow asynchronous end-to-end.
- Pass cancellation tokens from the controller through the service and repository.
- Create strongly typed request and response DTOs.
- Use appropriate input validation.
- Preserve valid existing business behavior.
- Document any intentional behavior changes required to fix bugs.
- Keep the original archived controller unchanged.

Use the following architecture:

Controller → Service → Repository → EF Core → SQLite

# Phase 5: Verify the refactored application

Run dotnet restore and dotnet build.

Run the same regression tests again.

All three unit tests and the integration test must pass.

Do not weaken test assertions merely to make the tests pass.

If tests need structural adaptation because of the new architecture, preserve their original behavioral assertions and explain the changes.

Capture the actual passing test output in evidence/AFTER_REFACTOR_TESTS.txt.

Verify:

- The original controller is preserved.
- All documented smells have been addressed or explicitly justified.
- No empty catch blocks remain in the refactored code.
- No synchronous EF Core operations remain in the request flow.
- Cancellation tokens flow correctly.
- Dependency injection works.
- Typed responses are used.
- The POST endpoint works.
- All required tests pass.

Review the Git diff and explain what changed, why it changed and what could break.

Commit message:
"Refactor order controller into service and repository layers"

# Phase 6: Configure GitHub Actions CI

Create .github/workflows/ci.yml.

The workflow must:

- Run on pushes and pull requests.
- Use an Ubuntu GitHub Actions runner.
- Check out the repository.
- Install .NET SDK 10.
- Restore dependencies.
- Build the solution.
- Run all unit and integration tests.
- Fail if compilation or any test fails.

Create a solution file containing both the API and test projects so the CI commands can run from the repository root.

Use supported GitHub Actions versions.

Do not claim CI is green until an actual GitHub Actions run has succeeded.

# Phase 7: Create documentation

Create a professional README.md containing:

- Project overview
- Assignment objective
- Technologies used
- Original architecture
- Refactored architecture
- Folder structure
- Code smells identified
- Bugs fixed
- How to run the application
- How to run the tests
- API request and response examples
- Before and after test results
- Links to the original controller and refactoring notes
- GitHub Actions CI badge instructions

Create a SUBMISSION.md containing:

- GitHub repository URL placeholder
- Initial AI prompt
- Path to the original OrderController.cs
- Complete REFACTOR_NOTES.md content
- Actual before-refactoring test results
- Actual after-refactoring test results
- CI run URL placeholder
- Suggested short learning reflection
- Suggested short failure-mode reflection

Mark any unverified information as pending.

# Phase 8: Final review and GitHub preparation

Check that the repository contains all required source files, documentation, tests and CI configuration.

Exclude bin, obj, local database files, temporary files and secrets from Git.

Do not exclude required migrations or test evidence.

Show me the final folder structure and Git status.

Explain the PowerShell commands required to run the application and tests.

Suggest a GitHub repository name: OrderRefactoring.

Do not create or push to a remote repository without my approval.

# Final learning requirement

At the end, explain the following concepts in simple English:

- God method
- Single Responsibility Principle
- Controller, Service and Repository
- Dependency injection
- Scoped lifetime
- Async and await
- CancellationToken
- Structured logging
- Exception handling
- Unit testing
- Integration testing
- WebApplicationFactory
- CI/CD
- Regression testing
- Off-by-one error
- Null reference exception

Prepare 15 mentor review questions with short, beginner-friendly answers.

Start with Phase 1 only. Do not skip any approval checkpoint.